using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.Consecuencias;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Consecuencia por incumplimiento de permanencia con EF Core sobre SQLite (RF-25, HU-25.2): entidad en la beca,
/// proyecciones de la política (S2) y de los casos (S5) con Inbox, y pendientes con <i>anti join</i>.
/// </summary>
public sealed class PersistenciaConsecuenciasTests : IAsyncLifetime
{
    private static readonly Guid Programa = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Ahora = new(2026, 12, 17, 9, 0, 0, TimeSpan.FromHours(-4));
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

    private async Task<Guid> SembrarBecaAsync(Guid? programaId = null)
    {
        await using var db = CrearContexto();
        var postulanteId = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(), postulanteId, programaId ?? Programa, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(2000m, "USD"), OrigenTramo.Oferta)]);
        db.Becas.Add(beca);
        db.ReferenciasPersonas.Add(new ReferenciaPersona(postulanteId, $"V-{Random.Shared.Next(1_000_000, 9_999_999)}", "Lucía Pérez"));
        await db.SaveChangesAsync();
        return beca.Id;
    }

    private async Task<ResultadoConsumoEvento> ProcesarAsync(Guid eventId, string eventType, object payload, bool enSobre = false)
    {
        await using var db = CrearContexto();
        var procesador = new ProcesadorReferenciasConsecuencias(db, new RelojFijoIntegracion(Ahora));
        var json = enSobre
            ? JsonSerializer.Serialize(
                new IntegrationEventEnvelope<object>(
                    eventId, eventType, 1, Guid.NewGuid(), Ahora, "S5", Guid.NewGuid(), Guid.NewGuid(), payload),
                JsonOptions)
            : JsonSerializer.Serialize(payload, JsonOptions);
        return await procesador.ProcesarEventoAsync(eventId, eventType, json);
    }

    private Task<ResultadoConsumoEvento> ProyectarPoliticaAsync(DateTimeOffset actualizado, params string[] contempladas) =>
        ProcesarAsync(
            Guid.NewGuid(),
            ProcesadorReferenciasConsecuencias.EventoPoliticaConsecuencias,
            new PoliticaConsecuenciasConfiguradaV1(Programa, contempladas, "Política del programa", actualizado));

    private async Task<Guid> ProyectarCasoAsync(Guid becaId)
    {
        var evaluacionId = Guid.NewGuid();
        var resultado = await ProcesarAsync(
            Guid.NewGuid(),
            ProcesadorReferenciasConsecuencias.EventoIncumplimientoDetectado,
            new IncumplimientoDetectadoV1(evaluacionId, Guid.NewGuid(), becaId, "2026-2", ["Promedio mínimo 14"]),
            enSobre: true);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        return evaluacionId;
    }

    private async Task<ConsecuenciaAplicadaDto> AplicarAsync(Guid becaId, Guid evaluacionId, string consecuencia, Guid? operationId = null)
    {
        await using var db = CrearContexto();
        var handler = new AplicarConsecuenciaHandler(
            new BecaRepositoryEfCore(db),
            new ConsultaCasosIncumplimientoEfCore(db),
            new ConsultaPoliticasConsecuenciasEfCore(db),
            new ValidadorOtpAceptaTodo(),
            new UnidadTrabajoBecasEfCore(db),
            new RelojFijoIntegracion(Ahora));

        return await handler.Handle(
            new AplicarConsecuenciaCommand(
                new ActorActual(Guid.NewGuid(), "COORDINADOR", [Programa]),
                becaId,
                evaluacionId,
                consecuencia,
                "Presentar plan de recuperación académica",
                "Promedio por debajo del mínimo del programa",
                new DateOnly(2027, 3, 15),
                Guid.NewGuid(),
                "123456",
                operationId ?? Guid.NewGuid()),
            CancellationToken.None);
    }

    private async Task<IReadOnlyList<CasoPendienteConsecuencia>> PendientesAsync()
    {
        await using var db = CrearContexto();
        return await new ConsultaCasosIncumplimientoEfCore(db).ListarPendientesAsync([Programa]);
    }

    [Fact]
    public async Task HU25_2_E2_GuardaYReleeLaBecaConSuConsecuencia_EnUnaTransaccionConDecisionYEventos()
    {
        var becaId = await SembrarBecaAsync();
        await ProyectarPoliticaAsync(Ahora, "LLAMADO_ATENCION", "SUSPENSION");
        var evaluacionId = await ProyectarCasoAsync(becaId);

        var resultado = await AplicarAsync(becaId, evaluacionId, "SUSPENSION");

        Assert.Equal("Suspendida", resultado.Estado);
        Assert.Equal(1, resultado.Version);

        await using var db = CrearContexto();
        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
        var consecuencia = Assert.Single(beca!.ConsecuenciasPermanencia);
        Assert.Equal(Consecuencia.SUSPENSION, consecuencia.Tipo);
        Assert.Equal(evaluacionId, consecuencia.EvaluacionCumplimientoId);
        Assert.Equal(["Promedio mínimo 14"], consecuencia.CondicionesIncumplidas);
        Assert.Equal("2026-2", consecuencia.CodigoPeriodo.Valor);
        Assert.Equal("Presentar plan de recuperación académica", consecuencia.SiguientePaso);
        Assert.Equal("Promedio por debajo del mínimo del programa", consecuencia.Justificacion.Texto);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.True(beca.TieneConsecuenciaPara(evaluacionId));

        var decision = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.CONSECUENCIA_APLICADA).ToListAsync());
        Assert.Equal("Suspendida", decision.EstadoNuevo);
        var eventos = await db.OutboxMessages.Select(m => m.EventType).ToListAsync();
        Assert.Contains("BecaSuspendida.v1", eventos);
        Assert.Contains("ConsecuenciaPermanenciaAplicada.v1", eventos);
    }

    [Fact]
    public async Task HU25_2_MismoOperationId_UnSoloRegistroYUnaSolaConsecuencia()
    {
        var becaId = await SembrarBecaAsync();
        await ProyectarPoliticaAsync(Ahora, "REVOCACION");
        var evaluacionId = await ProyectarCasoAsync(becaId);
        var operationId = Guid.NewGuid();

        var primera = await AplicarAsync(becaId, evaluacionId, "REVOCACION", operationId);
        var segunda = await AplicarAsync(becaId, evaluacionId, "REVOCACION", operationId);

        Assert.Equal(primera, segunda);
        await using var db = CrearContexto();
        Assert.Single(await db.ConsecuenciasPermanencia.ToListAsync());
        Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "BecaRevocada.v1").ToListAsync());
    }

    [Fact]
    public async Task HU25_2_UnaSegundaConsecuenciaParaLaMismaEvaluacion_SeRechaza()
    {
        var becaId = await SembrarBecaAsync();
        await ProyectarPoliticaAsync(Ahora, "LLAMADO_ATENCION", "SUSPENSION");
        var evaluacionId = await ProyectarCasoAsync(becaId);
        await AplicarAsync(becaId, evaluacionId, "LLAMADO_ATENCION");

        var ex = await Assert.ThrowsAsync<Ascenso.SharedKernel.TiposBase.ExcepcionDeDominio>(() =>
            AplicarAsync(becaId, evaluacionId, "SUSPENSION"));

        Assert.Equal("CONSECUENCIA_YA_APLICADA", ex.Codigo);
    }

    [Fact]
    public async Task Politica_SeProyectaYUnaFotoMasViejaSeIgnora()
    {
        var resultado = await ProyectarPoliticaAsync(Ahora, "LLAMADO_ATENCION", "SUSPENSION", "REVOCACION");
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);

        await ProyectarPoliticaAsync(Ahora.AddHours(1), "LLAMADO_ATENCION", "SUSPENSION");
        await ProyectarPoliticaAsync(Ahora.AddMinutes(30), "REVOCACION");

        await using var db = CrearContexto();
        var contempladas = await new ConsultaPoliticasConsecuenciasEfCore(db).ObtenerContempladasAsync(Programa);
        Assert.Equal([Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION], contempladas!.Order().ToList());
        Assert.Null(await new ConsultaPoliticasConsecuenciasEfCore(db).ObtenerContempladasAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task EventoDuplicado_SeOmitePorInbox()
    {
        var becaId = await SembrarBecaAsync();
        var eventId = Guid.NewGuid();
        var evento = new IncumplimientoDetectadoV1(Guid.NewGuid(), Guid.NewGuid(), becaId, "2026-2", ["Promedio mínimo 14"]);

        var primero = await ProcesarAsync(eventId, ProcesadorReferenciasConsecuencias.EventoIncumplimientoDetectado, evento);
        var segundo = await ProcesarAsync(eventId, ProcesadorReferenciasConsecuencias.EventoIncumplimientoDetectado, evento);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, primero);
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, segundo);

        // Otro eventId con el mismo caso tampoco lo duplica (inserción idempotente).
        Assert.Equal(
            ResultadoConsumoEvento.PROCESADO,
            await ProcesarAsync(Guid.NewGuid(), ProcesadorReferenciasConsecuencias.EventoIncumplimientoDetectado, evento));

        await using var db = CrearContexto();
        Assert.Single(await db.CasosIncumplimiento.ToListAsync());
    }

    [Fact]
    public async Task EventoNoRelevante_NoSeProcesa()
    {
        Assert.Equal(
            ResultadoConsumoEvento.EVENTO_NO_RELEVANTE,
            await ProcesarAsync(Guid.NewGuid(), "BecaRevocada.v1", new { }));
    }

    [Fact]
    public async Task HU25_2_Pendientes_AntesYDespuesDeAplicarLaConsecuencia()
    {
        var becaId = await SembrarBecaAsync();
        var otraBecaDeOtroPrograma = await SembrarBecaAsync(Guid.NewGuid());
        await ProyectarPoliticaAsync(Ahora, "LLAMADO_ATENCION");
        var evaluacionId = await ProyectarCasoAsync(becaId);
        await ProyectarCasoAsync(otraBecaDeOtroPrograma);

        var antes = await PendientesAsync();
        var pendiente = Assert.Single(antes);
        Assert.Equal(evaluacionId, pendiente.EvaluacionCumplimientoId);
        Assert.Equal("Lucía Pérez", pendiente.NombreBecario);
        Assert.Equal(["Promedio mínimo 14"], pendiente.CondicionesIncumplidas);
        Assert.Equal("Activa", pendiente.EstadoBeca);

        await AplicarAsync(becaId, evaluacionId, "LLAMADO_ATENCION");

        Assert.Empty(await PendientesAsync());
        await using var db = CrearContexto();
        Assert.NotNull(await db.CasosIncumplimiento.SingleOrDefaultAsync(c => c.EvaluacionCumplimientoId == evaluacionId));
    }

    private sealed class ValidadorOtpAceptaTodo : IValidadorOtp
    {
        public Task ValidarYConsumirAsync(Guid usuarioId, TipoOperacionSensible operacion, Guid recursoId, Guid challengeId, string codigo, Guid operationId, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
