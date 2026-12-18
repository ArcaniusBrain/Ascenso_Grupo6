using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Persistencia de la pausa (RF-27): solicitudes dentro de <see cref="Beca"/>, lecturas del coordinador y del proceso
/// programado, y proyección de la duración máxima de pausa desde S2 con Inbox, sobre SQLite.
/// </summary>
public sealed class PersistenciaPausaTests : IAsyncLifetime
{
    private static readonly Guid Programa = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid OtroPrograma = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset Aprobacion = new(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(-4));
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private async Task<Guid> SembrarBecaActivaAsync(Guid? programaId = null, string? nombre = null)
    {
        await using var db = CrearContexto();
        var postulante = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(), postulante, programaId ?? Programa, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);
        db.Becas.Add(beca);
        if (nombre is not null)
        {
            db.ReferenciasPersonas.Add(new ReferenciaPersona(postulante, "V-12345678", nombre));
        }

        await db.SaveChangesAsync();
        return beca.Id;
    }

    private async Task<(Guid BecaId, Guid SolicitudId)> SembrarSolicitudAsync(Guid? programaId = null, string? nombre = null)
    {
        var becaId = await SembrarBecaActivaAsync(programaId, nombre);
        await using var db = CrearContexto();
        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
        var solicitud = beca!.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, "Reposo médico", 4, Guid.NewGuid(), Aprobacion);
        await db.SaveChangesAsync();
        return (becaId, solicitud.Id);
    }

    private async Task AprobarAsync(Guid becaId, Guid solicitudId)
    {
        await using var db = CrearContexto();
        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
        beca!.AprobarPausa(solicitudId, "Constancia médica recibida", Guid.NewGuid(), Aprobacion);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task GuardaYRecargaUnaBecaConSolicitudAprobadaYSuPausa()
    {
        var (becaId, solicitudId) = await SembrarSolicitudAsync();
        await AprobarAsync(becaId, solicitudId);

        await using var db = CrearContexto();
        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);

        Assert.Equal(EstadoBeca.Suspendida, beca!.Estado);
        Assert.True(beca.EnPausa);
        Assert.Equal(2, beca.Version);
        var solicitud = Assert.Single(beca.SolicitudesPausa);
        Assert.Equal(solicitudId, solicitud.Id);
        Assert.Equal(EstadoSolicitudPausa.Aprobada, solicitud.Estado);
        Assert.Equal(MotivoPausa.LicenciaMedica, solicitud.Motivo);
        Assert.Equal("Reposo médico", solicitud.Explicacion);
        Assert.Equal("Constancia médica recibida", solicitud.JustificacionResolucion);
        var pausa = Assert.Single(beca.Suspensiones);
        Assert.Equal(pausa.Id, solicitud.SuspensionId);
        Assert.Equal(TipoSuspension.Pausa, pausa.Tipo);
        Assert.Equal(new DateOnly(2027, 3, 1), pausa.FechaRevision);
    }

    [Fact]
    public async Task ListaLasSolicitudesPendientesSoloDeLosProgramasDelCoordinador()
    {
        var (becaId, solicitudId) = await SembrarSolicitudAsync(nombre: "Pedro Pérez");
        await SembrarSolicitudAsync(OtroPrograma);

        await using var db = CrearContexto();
        var pendientes = await new ConsultaPausasBecaEfCore(db).ListarSolicitudesPendientesAsync([Programa]);

        var pendiente = Assert.Single(pendientes);
        Assert.Equal(solicitudId, pendiente.SolicitudId);
        Assert.Equal(becaId, pendiente.BecaId);
        Assert.Equal("Pedro Pérez", pendiente.NombreBecario);
        Assert.Equal("LICENCIA_MEDICA", pendiente.Motivo);
        Assert.Equal(3, pendiente.DuracionMeses);
    }

    [Fact]
    public async Task HU27_2_E4_E5_ElFlujoDeReactivacionSoloListaBecasEnPausa()
    {
        var (enPausa, solicitudId) = await SembrarSolicitudAsync();
        await AprobarAsync(enPausa, solicitudId);
        await SembrarBecaActivaAsync();
        var suspendidaPorOtroMotivo = await SembrarBecaActivaAsync();
        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(suspendidaPorOtroMotivo);
            beca!.Suspender("Incumplimiento académico", "Entregar el reporte", new DateOnly(2027, 1, 10), false, Aprobacion);
            await db.SaveChangesAsync();
        }

        await using var lectura = CrearContexto();
        var consulta = new ConsultaPausasBecaEfCore(lectura);
        var becas = await consulta.ListarBecasEnPausaAsync([Programa]);

        var unica = Assert.Single(becas);
        Assert.Equal(enPausa, unica.BecaId);
        Assert.Equal(new DateOnly(2027, 3, 1), unica.FechaVencimiento);

        Assert.Empty(await consulta.ListarIdsConPausaPorAvisarOVencidaAsync(new DateOnly(2027, 2, 28)));
        Assert.Equal([enPausa], await consulta.ListarIdsConPausaPorAvisarOVencidaAsync(new DateOnly(2027, 3, 1)));
    }

    // ── Proyección de la duración máxima de pausa (CondicionesPermanenciaConfiguradas.v1, S2 → S4) ─────────────

    private async Task<ResultadoConsumoEvento> ProcesarCondicionesAsync(Guid eventId, Guid programaId, int maxima, DateTimeOffset actualizado)
    {
        await using var db = CrearContexto();
        var procesador = new ProcesadorCondicionesPrograma(db, new RelojFijoIntegracion(Aprobacion));
        var payload = JsonSerializer.Serialize(
            new CondicionesPermanenciaConfiguradasV1(programaId, 14m, false, null, ["Notas"], maxima, "Renovación anual", actualizado),
            JsonOptions);
        return await procesador.ProcesarEventoAsync(eventId, ProcesadorCondicionesPrograma.EventoCondicionesPermanencia, payload);
    }

    private async Task<int?> DuracionMaximaAsync(Guid programaId)
    {
        await using var db = CrearContexto();
        return await new ConsultaDuracionMaxPausaEfCore(db).ObtenerAsync(programaId);
    }

    [Fact]
    public async Task CondicionesConfiguradas_ProyectaLaDuracionMaximaYRegistraElInbox()
    {
        var eventId = Guid.NewGuid();

        var resultado = await ProcesarCondicionesAsync(eventId, Programa, 4, Aprobacion);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        Assert.Equal(4, await DuracionMaximaAsync(Programa));
        Assert.Null(await DuracionMaximaAsync(OtroPrograma));
        await using var db = CrearContexto();
        var inbox = Assert.Single(await db.InboxMessages.ToListAsync());
        Assert.Equal(ProcesadorCondicionesPrograma.NombreConsumidor, inbox.ConsumerName);
        Assert.Equal(eventId, inbox.EventId);
    }

    [Fact]
    public async Task CondicionesMasRecientes_ActualizanYLasViejasSeDescartan()
    {
        await ProcesarCondicionesAsync(Guid.NewGuid(), Programa, 4, Aprobacion);

        await ProcesarCondicionesAsync(Guid.NewGuid(), Programa, 6, Aprobacion.AddHours(1));
        Assert.Equal(6, await DuracionMaximaAsync(Programa));

        await ProcesarCondicionesAsync(Guid.NewGuid(), Programa, 2, Aprobacion.AddMinutes(30));
        Assert.Equal(6, await DuracionMaximaAsync(Programa));

        await ProcesarCondicionesAsync(Guid.NewGuid(), Programa, 0, Aprobacion.AddHours(2));
        Assert.Equal(0, await DuracionMaximaAsync(Programa));
    }

    [Fact]
    public async Task CondicionesConElMismoEventId_SegundaVezEsDuplicado()
    {
        var eventId = Guid.NewGuid();
        await ProcesarCondicionesAsync(eventId, Programa, 4, Aprobacion);

        var segunda = await ProcesarCondicionesAsync(eventId, Programa, 8, Aprobacion.AddHours(1));

        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, segunda);
        Assert.Equal(4, await DuracionMaximaAsync(Programa));
    }

    [Fact]
    public async Task OtroEvento_NoEsRelevanteParaLasCondiciones()
    {
        await using var db = CrearContexto();
        var procesador = new ProcesadorCondicionesPrograma(db, new RelojFijoIntegracion(Aprobacion));

        var resultado = await procesador.ProcesarEventoAsync(Guid.NewGuid(), "BecaRevocada.v1", "{}");

        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, resultado);
        Assert.Empty(await db.InboxMessages.ToListAsync());
    }
}
