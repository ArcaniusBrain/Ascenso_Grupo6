using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.IntegrationTests;

/// <summary>
/// Persistencia de EvaluacionCumplimiento, pendientes de evaluación y proyección de condiciones de permanencia sobre
/// SQLite (RF-25, HU-25.1; tareas 4.1, 4.2 y 4.3).
/// </summary>
public sealed class EvaluacionCumplimientoPersistenciaTests : IAsyncLifetime
{
    private static readonly Guid BecaArte = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000003");
    private static readonly DateTimeOffset Ahora = Datos.Caracas(2027, 3, 1, 9);

    private BaseDatosPrueba _bd = null!;

    public async Task InitializeAsync()
    {
        _bd = await BaseDatosPrueba.CrearAsync();
        await using var db = _bd.CrearContexto();
        await Datos.SembrarAsync(db);
        db.ReferenciasBecas.Add(new ReferenciaBecaSeguimiento
        {
            BecaId = BecaArte, ProgramaId = Datos.BecasArte, UniversidadId = Datos.UniversidadNorte,
            PostulanteId = Datos.UsuarioPedro, PropietarioUsuarioId = Datos.UsuarioPedro, CodigoPeriodo = "2026-2"
        });
        db.ReferenciasCondicionesPrograma.Add(new ReferenciaCondicionesPrograma
        {
            ProgramaId = Datos.BecasIngenieria, PromedioMinimo = 14m, ExigeHorasServicio = true, HorasServicio = 40,
            ReportesExigidos = "Entrega del reporte académico", ActualizadoEnUtc = Ahora.AddDays(-30)
        });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _bd.DisposeAsync();

    private async Task<ReporteAcademico> GuardarReporteAsync(Guid becaId, OrigenReporte origen = OrigenReporte.BECARIO, string periodo = "2026-2")
    {
        var universidad = origen == OrigenReporte.BECARIO ? (Guid?)null : Datos.UniversidadNorte;
        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(), becaId, new CodigoPeriodo(periodo), 12m, 5, 1, "Inscrito", origen, universidad,
            Guid.NewGuid(), null, Ahora.AddDays(-10), new ClasificadorEstadoMatricula());

        await using var db = _bd.CrearContexto();
        await new ReporteAcademicoRepositoryEfCore(db).AgregarAsync(reporte);
        await db.SaveChangesAsync();
        return reporte;
    }

    private static EvaluacionCumplimiento Evaluar(ReporteAcademico reporte, Guid programaId, bool cumplePromedio) =>
        EvaluacionCumplimiento.Evaluar(
            Guid.NewGuid(),
            reporte,
            programaId,
            CondicionesPermanenciaPrograma.Crear(14m, true, 40, ["Entrega del reporte académico"]),
            [
                new MarcaCondicion("Promedio mínimo 14", cumplePromedio),
                new MarcaCondicion("Horas de servicio 40", true),
                new MarcaCondicion("Entrega del reporte académico", true)
            ],
            Datos.Coordinador,
            Ahora);

    private static RegistroDecision Decision(EvaluacionCumplimiento evaluacion) =>
        RegistroDecision.Crear(
            TipoDecision.CUMPLIMIENTO_EVALUADO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, evaluacion.BecaId),
            ActorDecision.Usuario(Datos.Coordinador, "COORDINADOR"),
            Ahora,
            "Evaluación de permanencia del periodo 2026-2.",
            "S5",
            Guid.NewGuid(),
            programaId: evaluacion.ProgramaId);

    private async Task ConfirmarAsync(EvaluacionCumplimiento evaluacion)
    {
        await using var db = _bd.CrearContexto();
        await new EvaluacionCumplimientoRepositoryEfCore(db).AgregarAsync(evaluacion);
        await new UnidadTrabajoSeguimientoEfCore(db).ConfirmarDecisionAsync(Decision(evaluacion), []);
    }

    [Fact]
    public async Task Evaluacion_SeGuardaYSeRelee_ConSusResultadosEnOrden()
    {
        var reporte = await GuardarReporteAsync(Datos.BecaLucia);
        var evaluacion = Evaluar(reporte, Datos.BecasIngenieria, cumplePromedio: false);
        await ConfirmarAsync(evaluacion);

        await using var db = _bd.CrearContexto();
        var releida = await new EvaluacionCumplimientoRepositoryEfCore(db).ObtenerPorReporteAsync(reporte.Id);

        Assert.NotNull(releida);
        Assert.Equal(evaluacion.Id, releida!.Id);
        Assert.Equal(ResultadoGlobal.NO_CUMPLE, releida.Resultado);
        Assert.Equal(Datos.BecasIngenieria, releida.ProgramaId);
        Assert.Equal("2026-2", releida.Periodo.Valor);
        Assert.Equal(Datos.Coordinador, releida.EvaluadorId);
        Assert.Equal(
            ["Promedio mínimo 14", "Horas de servicio 40", "Entrega del reporte académico"],
            releida.Resultados.Select(r => r.Condicion));
        Assert.Equal(["Promedio mínimo 14"], releida.CondicionesIncumplidas);
        Assert.True(await new EvaluacionCumplimientoRepositoryEfCore(db).ExisteParaReporteAsync(reporte.Id));
        Assert.Equal(1, await db.RegistrosDecision.CountAsync(r => r.Tipo == TipoDecision.CUMPLIMIENTO_EVALUADO));
    }

    [Fact]
    public async Task HU25_1_E8_DosEvaluacionesDelMismoReporte_ElIndiceUnicoRechazaLaSegunda()
    {
        var reporte = await GuardarReporteAsync(Datos.BecaPedro);
        await ConfirmarAsync(Evaluar(reporte, Datos.BecasIngenieria, cumplePromedio: true));

        var ex = await Assert.ThrowsAsync<ExcepcionEvaluacionDuplicada>(() =>
            ConfirmarAsync(Evaluar(reporte, Datos.BecasIngenieria, cumplePromedio: false)));
        Assert.Equal("EVALUACION_YA_REGISTRADA", ex.Codigo);

        await using var db = _bd.CrearContexto();
        var unica = await db.EvaluacionesCumplimiento.AsNoTracking().SingleAsync(e => e.ReporteId == reporte.Id);
        Assert.Equal(ResultadoGlobal.CUMPLE, unica.Resultado);
        // La transacción perdedora no dejó registro de decisión.
        Assert.Equal(1, await db.RegistrosDecision.CountAsync(r => r.Tipo == TipoDecision.CUMPLIMIENTO_EVALUADO));
    }

    [Fact]
    public async Task HU25_1_E10_y_E11_PendientesSoloDeLosProgramasPedidos_DeCualquierOrigenYSinEvaluar()
    {
        var reporteBecario = await GuardarReporteAsync(Datos.BecaPedro);
        var reporteEnlace = await GuardarReporteAsync(Datos.BecaLucia, OrigenReporte.ENLACE_UNIVERSIDAD);
        var reporteApi = await GuardarReporteAsync(Datos.BecaLucia, OrigenReporte.API_UNIVERSIDAD);
        var reporteOtroPeriodo = await GuardarReporteAsync(Datos.BecaLucia, periodo: "2026-1");
        var reporteArte = await GuardarReporteAsync(BecaArte);
        await ConfirmarAsync(Evaluar(reporteBecario, Datos.BecasIngenieria, cumplePromedio: true));

        await using var db = _bd.CrearContexto();
        var consulta = new ConsultaEvaluacionesSeguimientoEfCore(db);

        var ingenieria = await consulta.ListarPendientesAsync([Datos.BecasIngenieria], "2026-2");
        Assert.Equal(
            new[] { reporteEnlace.Id, reporteApi.Id }.Order(),
            ingenieria.Select(p => p.ReporteId).Order());
        Assert.Contains(ingenieria, p => p.Origen == OrigenReporte.API_UNIVERSIDAD);
        Assert.All(ingenieria, p => Assert.Equal(Datos.BecasIngenieria, p.ProgramaId));

        var todosLosPeriodos = await consulta.ListarPendientesAsync([Datos.BecasIngenieria], null);
        Assert.Contains(todosLosPeriodos, p => p.ReporteId == reporteOtroPeriodo.Id);
        Assert.DoesNotContain(todosLosPeriodos, p => p.ReporteId == reporteArte.Id);

        var arte = await consulta.ListarPendientesAsync([Datos.BecasArte], null);
        Assert.Equal(reporteArte.Id, Assert.Single(arte).ReporteId);

        Assert.Empty(await consulta.ListarPendientesAsync([], null));
    }

    [Fact]
    public async Task CondicionesDelPrograma_SeLeenComoValueObject()
    {
        await using var db = _bd.CrearContexto();
        var consulta = new ConsultaEvaluacionesSeguimientoEfCore(db);

        var condiciones = await consulta.ObtenerAsync(Datos.BecasIngenieria);

        Assert.NotNull(condiciones);
        Assert.Equal(["Promedio mínimo 14", "Horas de servicio 40", "Entrega del reporte académico"], condiciones!.Enumerar());
        Assert.Null(await consulta.ObtenerAsync(Datos.BecasArte));
    }

    [Fact]
    public async Task Consumidor_CondicionesPermanencia_AltaDuplicadoVersionNuevaYVieja()
    {
        var programa = Guid.NewGuid();
        var eventoAlta = Guid.NewGuid();
        var opciones = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        string Sobre(Guid eventId, CondicionesPermanenciaConfiguradasV1 payload) =>
            JsonSerializer.Serialize(
                new IntegrationEventEnvelope<CondicionesPermanenciaConfiguradasV1>(
                    eventId, "CondicionesPermanenciaConfiguradas.v1", 1, programa, payload.ActualizadoEnUtc, "S2",
                    Guid.NewGuid(), Guid.NewGuid(), payload),
                opciones);

        CondicionesPermanenciaConfiguradasV1 Foto(decimal promedio, DateTimeOffset actualizado, params string[] reportes) =>
            new(programa, promedio, false, null, reportes, 4, "Renovar cada periodo", actualizado);

        async Task<ResultadoConsumoEvento> ProcesarAsync(Guid eventId, string json)
        {
            await using var db = _bd.CrearContexto();
            return await new ProyectorReferenciasSeguimiento(db, new RelojFijo(Ahora))
                .ProcesarEventoAsync(eventId, ProyectorReferenciasSeguimiento.EventoCondicionesPermanencia, json);
        }

        async Task<IReadOnlyList<string>> CondicionesAsync()
        {
            await using var db = _bd.CrearContexto();
            return (await new ConsultaEvaluacionesSeguimientoEfCore(db).ObtenerAsync(programa))!.Enumerar();
        }

        // Alta
        var alta = Sobre(eventoAlta, Foto(14m, Ahora.AddDays(-2), "Entrega del reporte académico"));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(eventoAlta, alta));
        Assert.Equal(["Promedio mínimo 14", "Entrega del reporte académico"], await CondicionesAsync());

        // Mismo eventId: se omite
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await ProcesarAsync(eventoAlta, alta));

        // Versión más nueva: reemplaza la foto completa
        Assert.Equal(ResultadoConsumoEvento.PROCESADO,
            await ProcesarAsync(Guid.NewGuid(), Sobre(Guid.NewGuid(), Foto(15m, Ahora.AddDays(-1)))));
        Assert.Equal(["Promedio mínimo 15"], await CondicionesAsync());

        // Versión más vieja que llega tarde: se registra en el Inbox, pero no cambia la foto
        var eventoViejo = Guid.NewGuid();
        Assert.Equal(ResultadoConsumoEvento.PROCESADO,
            await ProcesarAsync(eventoViejo, Sobre(eventoViejo, Foto(10m, Ahora.AddDays(-5), "Otro"))));
        Assert.Equal(["Promedio mínimo 15"], await CondicionesAsync());

        await using var verificacion = _bd.CrearContexto();
        Assert.Equal(3, await verificacion.InboxMessages.CountAsync(i =>
            i.ConsumerName == ProyectorReferenciasSeguimiento.NombreConsumidor
            && i.EventType == ProyectorReferenciasSeguimiento.EventoCondicionesPermanencia));
    }

    [Fact]
    public async Task HU25_2_Consumidor_ConsecuenciaAplicada_DosVecesUnSoloRegistro()
    {
        var reporte = await GuardarReporteAsync(Datos.BecaLucia);
        var evaluacion = Evaluar(reporte, Datos.BecasIngenieria, cumplePromedio: false);
        await ConfirmarAsync(evaluacion);
        var opciones = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var payload = new ConsecuenciaPermanenciaAplicadaV1(
            evaluacion.Id, Datos.BecaLucia, "2026-2", ["Promedio mínimo 14"], "SUSPENSION",
            "Presentar plan de recuperación académica", Ahora.AddDays(1));

        string Sobre(Guid eventId) =>
            JsonSerializer.Serialize(
                new IntegrationEventEnvelope<ConsecuenciaPermanenciaAplicadaV1>(
                    eventId, ProyectorReferenciasSeguimiento.EventoConsecuenciaAplicada, 1, Datos.BecaLucia,
                    Ahora.AddDays(1), "S4", Guid.NewGuid(), Guid.NewGuid(), payload),
                opciones);

        async Task<ResultadoConsumoEvento> ProcesarAsync(Guid eventId)
        {
            await using var db = _bd.CrearContexto();
            return await new ProyectorReferenciasSeguimiento(db, new RelojFijo(Ahora))
                .ProcesarEventoAsync(eventId, ProyectorReferenciasSeguimiento.EventoConsecuenciaAplicada, Sobre(eventId));
        }

        var eventId = Guid.NewGuid();
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(eventId));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await ProcesarAsync(eventId));
        // Reentrega con otro eventId: el agregado es idempotente y no cambia ni sube la versión.
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(Guid.NewGuid()));

        await using var verificacion = _bd.CrearContexto();
        var guardada = await verificacion.EvaluacionesCumplimiento.SingleAsync(e => e.Id == evaluacion.Id);
        Assert.Equal(Consecuencia.SUSPENSION, guardada.Consecuencia);
        Assert.Equal("Presentar plan de recuperación académica", guardada.SiguientePaso);
        Assert.Equal(Ahora.AddDays(1), guardada.ConsecuenciaAplicadaUtc);
        Assert.Equal(1, guardada.Version);
        Assert.Empty(await verificacion.RegistrosDecision
            .Where(r => r.Tipo == TipoDecision.CONSECUENCIA_APLICADA)
            .ToListAsync());
    }

    [Fact]
    public async Task Sembrador_AgregaCondicionesSinPisarLasRecibidasPorEvento()
    {
        var programaNuevo = Guid.NewGuid();
        var opciones = new SembradorReferenciasDesarrollo.Opciones
        {
            Condiciones =
            [
                new() { ProgramaId = Datos.BecasIngenieria, PromedioMinimo = 10m },
                new() { ProgramaId = programaNuevo, PromedioMinimo = 14.5m, ReportesExigidos = ["Entrega del reporte académico"] }
            ]
        };

        await using var db = _bd.CrearContexto();
        Assert.Equal(1, await SembradorReferenciasDesarrollo.SembrarAsync(db, opciones));
        Assert.Equal(0, await SembradorReferenciasDesarrollo.SembrarAsync(db, opciones));

        var consulta = new ConsultaEvaluacionesSeguimientoEfCore(db);
        Assert.Equal("Promedio mínimo 14", (await consulta.ObtenerAsync(Datos.BecasIngenieria))!.Enumerar()[0]);
        Assert.Equal(["Promedio mínimo 14,5", "Entrega del reporte académico"], (await consulta.ObtenerAsync(programaNuevo))!.Enumerar());
    }
}
