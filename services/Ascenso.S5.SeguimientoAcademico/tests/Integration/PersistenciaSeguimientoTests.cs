using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.IntegrationTests;

/// <summary>Persistencia, referencias locales y consumidor Inbox de S5 sobre SQLite (tareas 5.1, 5.3 y 5.4).</summary>
public sealed class PersistenciaSeguimientoTests : IAsyncLifetime
{
    private BaseDatosPrueba _bd = null!;

    public async Task InitializeAsync()
    {
        _bd = await BaseDatosPrueba.CrearAsync();
        await using var db = _bd.CrearContexto();
        await Datos.SembrarAsync(db);
    }

    public async Task DisposeAsync() => await _bd.DisposeAsync();

    [Fact]
    public async Task PlazoYReporte_SeGuardanYSeReleen()
    {
        var plazo = PlazoReporte.Registrar(Guid.NewGuid(), Datos.BecasIngenieria, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 20));
        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(), Datos.BecaLucia, new CodigoPeriodo("2026-2"), 15.75m, 5, 1, "Regular",
            OrigenReporte.ENLACE_UNIVERSIDAD, Datos.UniversidadNorte, Datos.EnlaceNorteA, plazo,
            Datos.Caracas(2027, 2, 22, 10), new ClasificadorEstadoMatricula());

        await using (var db = _bd.CrearContexto())
        {
            await new PlazoReporteRepositoryEfCore(db).AgregarAsync(plazo);
            await new ReporteAcademicoRepositoryEfCore(db).AgregarAsync(reporte);
            await db.SaveChangesAsync();
        }

        await using (var db = _bd.CrearContexto())
        {
            var plazoDb = await new PlazoReporteRepositoryEfCore(db)
                .ObtenerPorProgramaYPeriodoAsync(Datos.BecasIngenieria, new CodigoPeriodo("2026-2"));
            Assert.NotNull(plazoDb);
            Assert.Equal(new DateOnly(2027, 2, 20), plazoDb!.FechaLimite.Fecha);

            var reporteDb = Assert.Single(await new ReporteAcademicoRepositoryEfCore(db).ListarPorBecaAsync(Datos.BecaLucia));
            Assert.Equal(15.75m, reporteDb.Promedio.Valor);
            Assert.Equal("Regular", reporteDb.Matricula.TextoOriginal);
            Assert.Equal(EstadoMatricula.INSCRITO, reporteDb.Matricula.Clasificacion);
            Assert.Equal(OrigenReporte.ENLACE_UNIVERSIDAD, reporteDb.Origen);
            Assert.Equal(Datos.UniversidadNorte, reporteDb.UniversidadOrigenId);
            Assert.Equal(Datos.EnlaceNorteA, reporteDb.AutorId);
            Assert.True(reporteDb.Tardio);
        }
    }

    [Fact]
    public async Task PlazoDuplicadoSimultaneo_ElIndiceUnicoLoRechaza()
    {
        await using (var db = _bd.CrearContexto())
        {
            await new PlazoReporteRepositoryEfCore(db).AgregarAsync(
                PlazoReporte.Registrar(Guid.NewGuid(), Datos.BecasIngenieria, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 20)));
            await new UnidadTrabajoSeguimientoEfCore(db).ConfirmarAsync([]);
        }

        await using (var db = _bd.CrearContexto())
        {
            await new PlazoReporteRepositoryEfCore(db).AgregarAsync(
                PlazoReporte.Registrar(Guid.NewGuid(), Datos.BecasIngenieria, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 25)));

            var ex = await Assert.ThrowsAsync<ExcepcionPlazoDuplicado>(() => new UnidadTrabajoSeguimientoEfCore(db).ConfirmarAsync([]));
            Assert.Equal("PLAZO_YA_REGISTRADO", ex.Codigo);
        }
    }

    [Fact]
    public async Task HU24_2_E5_UnReporteGuardadoNoSePuedeModificarNiEliminarEnLaBase()
    {
        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(), Datos.BecaLucia, new CodigoPeriodo("2026-2"), 15m, 5, 0, "Inscrito",
            OrigenReporte.ENLACE_UNIVERSIDAD, Datos.UniversidadNorte, Datos.EnlaceNorteA, null,
            Datos.Caracas(2027, 2, 15, 10), new ClasificadorEstadoMatricula());

        await using (var db = _bd.CrearContexto())
        {
            await db.ReportesAcademicos.AddAsync(reporte);
            await db.SaveChangesAsync();
        }

        await using (var db = _bd.CrearContexto())
        {
            await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
                "UPDATE reportes_academicos SET autor_id = {0}", Datos.EnlaceNorteB));
            await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM reportes_academicos"));

            var intacto = await db.ReportesAcademicos.AsNoTracking().SingleAsync();
            Assert.Equal(Datos.EnlaceNorteA, intacto.AutorId);
        }
    }

    [Fact]
    public async Task HU24_1_E4_y_HU24_2_E3_LasListasSoloTraenLoPermitido()
    {
        await using var db = _bd.CrearContexto();
        var consultas = new ReferenciasSeguimientoEfCore(db);

        var dePedro = await consultas.ListarPorPropietarioAsync(Datos.UsuarioPedro);
        Assert.Equal([Datos.BecaPedro], dePedro.Select(b => b.BecaId));

        var delNorte = await consultas.ListarPorUniversidadAsync(Datos.UniversidadNorte);
        Assert.Equal([Datos.BecaLucia], delNorte.Select(b => b.BecaId));

        Assert.Equal(["2026-1", "2026-2"], await consultas.ListarAsync());
        Assert.True(await consultas.EstaRegistradoAsync("2026-2"));
        Assert.False(await consultas.EstaRegistradoAsync("2027-1"));
    }

    [Fact]
    public async Task ReportesTardios_SoloDeLosProgramasPedidos()
    {
        await using (var db = _bd.CrearContexto())
        {
            db.ReportesAcademicos.Add(ReporteAcademico.Registrar(
                Guid.NewGuid(), Datos.BecaPedro, new CodigoPeriodo("2026-2"), 16.5m, 6, 0, "Inscrito",
                OrigenReporte.BECARIO, null, Datos.UsuarioPedro,
                PlazoReporte.Registrar(Guid.NewGuid(), Datos.BecasIngenieria, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 20)),
                Datos.Caracas(2027, 2, 25, 9), new ClasificadorEstadoMatricula()));
            await db.SaveChangesAsync();
        }

        await using (var db = _bd.CrearContexto())
        {
            IConsultaReportesSeguimiento consultas = new ReferenciasSeguimientoEfCore(db);

            var tardio = Assert.Single(await consultas.ListarTardiosAsync([Datos.BecasIngenieria], "2026-2"));
            Assert.Equal(Datos.UsuarioPedro, tardio.PostulanteId);
            Assert.Empty(await consultas.ListarTardiosAsync([Datos.BecasArte], null));
            Assert.Empty(await consultas.ListarTardiosAsync([Datos.BecasIngenieria], "2026-1"));
        }
    }

    [Fact]
    public async Task MatriculaNoReconocida_FiltraPorProgramaYUniversidadEnLaConsulta()
    {
        var becaArteLucia = Guid.NewGuid();
        var becaArtePedro = Guid.NewGuid();
        await using (var db = _bd.CrearContexto())
        {
            db.ReferenciasBecas.AddRange(
                new ReferenciaBecaSeguimiento
                {
                    BecaId = becaArteLucia, ProgramaId = Datos.BecasArte, UniversidadId = Datos.UniversidadNorte,
                    PostulanteId = Datos.UsuarioLucia, PropietarioUsuarioId = Datos.UsuarioLucia, CodigoPeriodo = "2026-2"
                },
                new ReferenciaBecaSeguimiento
                {
                    BecaId = becaArtePedro, ProgramaId = Datos.BecasArte, UniversidadId = Datos.UniversidadSur,
                    PostulanteId = Datos.UsuarioPedro, PropietarioUsuarioId = Datos.UsuarioPedro, CodigoPeriodo = "2026-2"
                });
            foreach (var (becaId, universidad) in new[]
                     {
                         (Datos.BecaLucia, Datos.UniversidadNorte),
                         (becaArteLucia, Datos.UniversidadNorte),
                         (Datos.BecaPedro, Datos.UniversidadSur),
                         (becaArtePedro, Datos.UniversidadSur)
                     })
            {
                db.ReportesAcademicos.Add(ReporteAcademico.Registrar(
                    Guid.NewGuid(), becaId, new CodigoPeriodo("2026-2"), 15m, 5, 0, "En trámite especial",
                    OrigenReporte.API_UNIVERSIDAD, universidad, Guid.NewGuid(), null,
                    Datos.Caracas(2027, 2, 15, 10), new ClasificadorEstadoMatricula()));
            }

            await db.SaveChangesAsync();
        }

        await using (var db = _bd.CrearContexto())
        {
            IConsultaReportesSeguimiento consultas = new ReferenciasSeguimientoEfCore(db);

            var ingenieria = await consultas.ListarMatriculaNoReconocidaAsync(
                [Datos.BecasIngenieria, Datos.BecasArte], null, Datos.BecasIngenieria, "2026-2");
            Assert.All(ingenieria, r => Assert.Equal(Datos.BecasIngenieria, r.ProgramaId));
            Assert.Equal(
                new[] { Datos.BecaPedro, Datos.BecaLucia }.Order(),
                ingenieria.Select(r => r.BecaId).Order());

            Assert.Equal(4, (await consultas.ListarMatriculaNoReconocidaAsync(
                [Datos.BecasIngenieria, Datos.BecasArte], null, null, null)).Count);

            var delNorte = await consultas.ListarMatriculaNoReconocidaAsync(null, Datos.UniversidadNorte, null, null);
            Assert.Equal(
                new[] { Datos.BecaLucia, becaArteLucia }.Order(),
                delNorte.Select(r => r.BecaId).Order());

            var delNorteEnArte = Assert.Single(await consultas.ListarMatriculaNoReconocidaAsync(
                null, Datos.UniversidadNorte, Datos.BecasArte, null));
            Assert.Equal(becaArteLucia, delNorteEnArte.BecaId);
            Assert.Equal(Datos.BecasArte, delNorteEnArte.ProgramaId);
        }
    }

    [Fact]
    public async Task Consumidor_BecaActivadaSinUniversidad_ConUniversidadYDuplicado()
    {
        var becaNueva = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var eventoSinUniversidad = Guid.NewGuid();
        var eventoConUniversidad = Guid.NewGuid();

        // Mensaje v1 anterior sin UniversidadId, con el payload solo (como publica S2).
        var jsonAnterior = JsonSerializer.Serialize(new { BecaId = becaNueva, PostulanteId = postulante, ProgramaId = Datos.BecasIngenieria, CodigoPeriodo = "2026-2" });

        await using (var db = _bd.CrearContexto())
        {
            var resultado = await new ProyectorReferenciasSeguimiento(db, new RelojFijo(Datos.Caracas(2027, 1, 10, 9)))
                .ProcesarEventoAsync(eventoSinUniversidad, "BecaActivada.v1", jsonAnterior);
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        }

        // Mensaje con UniversidadId, dentro del sobre común (como publica S4).
        var sobre = new IntegrationEventEnvelope<BecaActivadaV1>(
            eventoConUniversidad, "BecaActivada.v1", 1, becaNueva, DateTimeOffset.UtcNow, "S4", Guid.NewGuid(), Guid.NewGuid(),
            new BecaActivadaV1(becaNueva, postulante, Datos.BecasIngenieria, "2026-2", Datos.UniversidadNorte));
        var jsonSobre = JsonSerializer.Serialize(sobre, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        await using (var db = _bd.CrearContexto())
        {
            var proyector = new ProyectorReferenciasSeguimiento(db, new RelojFijo(Datos.Caracas(2027, 1, 10, 9)));
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, await proyector.ProcesarEventoAsync(eventoConUniversidad, "BecaActivada.v1", jsonSobre));
        }

        await using (var db = _bd.CrearContexto())
        {
            var proyector = new ProyectorReferenciasSeguimiento(db, new RelojFijo(Datos.Caracas(2027, 1, 10, 9)));
            Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await proyector.ProcesarEventoAsync(eventoConUniversidad, "BecaActivada.v1", jsonSobre));
            Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, await proyector.ProcesarEventoAsync(Guid.NewGuid(), "OfertaEmitida.v1", "{}"));
        }

        await using (var db = _bd.CrearContexto())
        {
            var referencia = await db.ReferenciasBecas.AsNoTracking().SingleAsync(b => b.BecaId == becaNueva);
            Assert.Equal(Datos.UniversidadNorte, referencia.UniversidadId);
            Assert.Equal(postulante, referencia.PropietarioUsuarioId);
            Assert.Equal(2, await db.InboxMessages.CountAsync(i => i.ConsumerName == ProyectorReferenciasSeguimiento.NombreConsumidor));
        }
    }

    [Fact]
    public async Task Consumidor_PeriodoMarcadoActual_RegistraLosPeriodos()
    {
        var json = JsonSerializer.Serialize(new PeriodoMarcadoActualV1(Guid.NewGuid(), "2027-1", "2026-2"));

        await using (var db = _bd.CrearContexto())
        {
            await new ProyectorReferenciasSeguimiento(db, new RelojFijo(Datos.Caracas(2027, 3, 1, 9)))
                .ProcesarEventoAsync(Guid.NewGuid(), "PeriodoMarcadoActual.v1", json);
        }

        await using (var db = _bd.CrearContexto())
        {
            Assert.Equal(["2026-1", "2026-2", "2027-1"], await new ReferenciasSeguimientoEfCore(db).ListarAsync());
        }
    }

    [Fact]
    public async Task Sembrador_EsIdempotenteYNoInventaDatos()
    {
        var opciones = new SembradorReferenciasDesarrollo.Opciones
        {
            Periodos = ["2026-2", "2027-1"],
            Universidades = [new() { UniversidadId = Guid.NewGuid(), Nombre = "UCAB", ViaDatosAcademicos = "api" }]
        };

        await using var db = _bd.CrearContexto();
        Assert.Equal(2, await SembradorReferenciasDesarrollo.SembrarAsync(db, opciones));
        Assert.Equal(0, await SembradorReferenciasDesarrollo.SembrarAsync(db, opciones));
        Assert.Equal("API", (await db.ReferenciasUniversidades.SingleAsync(u => u.Nombre == "UCAB")).ViaDatosAcademicos);
    }
}
