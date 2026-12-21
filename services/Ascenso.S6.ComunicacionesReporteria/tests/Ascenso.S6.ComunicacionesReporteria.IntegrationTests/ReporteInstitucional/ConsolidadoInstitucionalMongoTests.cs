using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.ReporteInstitucional;

/// <summary>Adaptador MongoDB, proyector y consumidor del consolidado institucional (RF-34, tareas 4.2 a 4.4).</summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class ConsolidadoInstitucionalMongoTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ColeccionesConsolidado _c;
    private readonly ProyectorConsolidadoInstitucional _proyector;
    private readonly ProyeccionConsolidadoMongo _lectura;

    public ConsolidadoInstitucionalMongoTests(MongoLecturaFixture mongo)
    {
        _c = new ColeccionesConsolidado(mongo.CrearBaseAislada("ci"));
        _proyector = new ProyectorConsolidadoInstitucional(_c, new RelojSistemaCaracas());
        _lectura = new ProyeccionConsolidadoMongo(_c);
    }

    // ── 4.2 Adaptador e índices ──

    [Fact]
    public async Task Indices_SeCreanAlArrancarYSonIdempotentes()
    {
        await _c.AsegurarIndicesAsync();
        await _c.AsegurarIndicesAsync();

        var indices = await (await _c.PostulacionesCol.Indexes.ListAsync()).ToListAsync();
        var nombres = indices.Select(i => i["name"].AsString).ToList();

        Assert.Contains("codigoPeriodo_1", nombres);
        Assert.Contains("universidadId_1", nombres);
        Assert.Contains("carreraNormalizada_1", nombres);
        Assert.Contains("programaId_1", nombres);
    }

    [Fact]
    public async Task Solicitudes_SeGuardanConsultanYListanLasPendientes()
    {
        var preparando = new SolicitudReporteInstitucional(Guid.NewGuid(), TipoDesglose.CARRERA, "Medicina", Guid.NewGuid(),
            EstadoSolicitudInstitucional.PREPARANDO, MensajesConsolidado.ReportePreparando, T0, null, null);
        var lista = preparando with
        {
            Id = Guid.NewGuid(),
            Estado = EstadoSolicitudInstitucional.LISTO,
            CompletadoEnUtc = T0.AddMinutes(1),
            Cifras = new CifrasConsolidado(3, 1, null, null, null, MensajesConsolidado.SinDesgloseMonetario, T0.AddMinutes(1))
        };

        await _lectura.GuardarAsync(preparando);
        await _lectura.GuardarAsync(lista);

        Assert.Equal(preparando.Id, Assert.Single(await _lectura.ListarPreparandoAsync()));
        var leida = await _lectura.ObtenerAsync(lista.Id);
        Assert.Equal(EstadoSolicitudInstitucional.LISTO, leida!.Estado);
        Assert.Equal(3, leida.Cifras!.TotalPostulantes);
        Assert.Null(leida.Cifras.PresupuestoGestionado);
        Assert.Equal(T0.AddMinutes(1), leida.Cifras.ActualizadoEnUtc);
        Assert.Null(await _lectura.ObtenerAsync(Guid.NewGuid()));
    }

    // ── 4.3 Proyector ──

    [Fact]
    public async Task Proyector_EventoDuplicado_SeOmite()
    {
        var eventId = Guid.NewGuid();
        var json = Json(new PostulacionRecibidaV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-1", Guid.NewGuid(), "Medicina", T0));

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(eventId, "PostulacionRecibida.v1", json));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await Procesar(eventId, "PostulacionRecibida.v1", json));

        Assert.Equal(1, await _c.PostulacionesCol.CountDocumentsAsync(FilterDefinition<PostulacionDocumento>.Empty));
    }

    [Fact]
    public async Task Proyector_ReprocesoTrasCaidaEntreEfectoEInbox_NoCuentaDosVeces()
    {
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var activacion = Guid.NewGuid();
        var pago = Guid.NewGuid();
        var jsonActivacion = Json(new BecaActivadaV1(becaId, postulanteId, Guid.NewGuid(), "2026-1"));
        var jsonPago = Json(new PagoConfirmadoV1(becaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 500m, "USD", "Ana", new DateOnly(2026, 3, 1), "2026-1"));
        await Procesar(activacion, "BecaActivada.v1", jsonActivacion);
        await Procesar(pago, "PagoConfirmado.v1", jsonPago);

        // Caída simulada: el efecto quedó guardado pero el Inbox no; el broker vuelve a entregar los mismos mensajes.
        await _c.InboxCol.DeleteManyAsync(FilterDefinition<InboxDocumento>.Empty);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(activacion, "BecaActivada.v1", jsonActivacion));
        await Procesar(pago, "PagoConfirmado.v1", jsonPago);

        var beca = await _c.BecasCol.Find(b => b.BecaId == becaId.ToString()).SingleAsync();
        Assert.Single(beca.Transiciones);

        var datos = await _lectura.CargarHechosAsync(CriterioDesglose.VistaGeneral);
        var r = CalculadoraConsolidadoInstitucional.Calcular(datos, CriterioDesglose.VistaGeneral, PoliticaConteoConsolidado.Provisional);
        Assert.Equal(1, r.BecariosActivos);
        Assert.Equal(500m, Assert.Single(r.PresupuestoDesembolsado!).Monto);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Proyector_PagoFallido_AntesODespuesDelConfirmado_NoSumaAlDesembolsado(bool fallidoPrimero)
    {
        var becaId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();
        var confirmado = Json(new PagoConfirmadoV1(becaId, Guid.NewGuid(), Guid.NewGuid(), pagoId, 500m, "USD", "Ana", new DateOnly(2026, 3, 1), "2026-1"));
        var fallido = Json(new PagoFallidoV1(becaId, Guid.NewGuid(), pagoId, "Marcado como fallido", "2026-1"));
        var otroPago = Json(new PagoConfirmadoV1(becaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1_000m, "USD", "Ana", new DateOnly(2026, 3, 2), "2026-1"));

        if (fallidoPrimero)
        {
            await Procesar(Guid.NewGuid(), "PagoFallido.v1", fallido);
            await Procesar(Guid.NewGuid(), "PagoConfirmado.v1", confirmado);
        }
        else
        {
            await Procesar(Guid.NewGuid(), "PagoConfirmado.v1", confirmado);
            await Procesar(Guid.NewGuid(), "PagoFallido.v1", fallido);
        }

        await Procesar(Guid.NewGuid(), "PagoConfirmado.v1", otroPago);

        var datos = await _lectura.CargarHechosAsync(CriterioDesglose.Crear(TipoDesglose.PERIODO, "2026-1"));
        var r = CalculadoraConsolidadoInstitucional.Calcular(datos, CriterioDesglose.Crear(TipoDesglose.PERIODO, "2026-1"), PoliticaConteoConsolidado.Provisional);
        Assert.Equal(1_000m, Assert.Single(r.PresupuestoDesembolsado!).Monto);
    }

    [Fact]
    public async Task Proyector_MensajeSinCodigoPeriodo_SeUbicaEnElPeriodoActualDeEseInstante()
    {
        await Procesar(Guid.NewGuid(), "PeriodoMarcadoActual.v1", Json(new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-1", null)), T0);
        await Procesar(Guid.NewGuid(), "PeriodoMarcadoActual.v1", Json(new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-2", "2026-1")), T0.AddMonths(6));

        var becaId = Guid.NewGuid();
        await Procesar(Guid.NewGuid(), "BecaActivada.v1", Json(new BecaActivadaV1(becaId, Guid.NewGuid(), Guid.NewGuid(), "2026-1")), T0.AddDays(1));
        // Mensaje v1 sin CodigoPeriodo, ocurrido cuando el actual era 2026-1.
        await Procesar(Guid.NewGuid(), "BecaInactivada.v1",
            $$"""{"becaId":"{{becaId}}","postulanteId":"{{Guid.NewGuid()}}","programaId":"{{Guid.NewGuid()}}","motivo":"NO_RENOVADA"}""",
            T0.AddMonths(2));

        var beca = await _c.BecasCol.Find(b => b.BecaId == becaId.ToString()).SingleAsync();
        Assert.Equal("2026-1", beca.Transiciones.Single(t => t.Estado == "Inactiva").CodigoPeriodo);
        Assert.True(await _lectura.ExistePeriodoAsync("2026-1"));
        Assert.True(await _lectura.ExistePeriodoAsync("2026-2"));
        Assert.Equal("2026-2", (await _lectura.CargarHechosAsync(CriterioDesglose.VistaGeneral)).PeriodoActual);
    }

    [Fact]
    public async Task Proyector_CambioDeEstadoConPeriodoFuturo_RigeDesdeElPeriodoActualDeEseInstante()
    {
        await Procesar(Guid.NewGuid(), "PeriodoMarcadoActual.v1", Json(new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-1", null)), T0);
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        await Procesar(Guid.NewGuid(), "BecaActivada.v1", Json(new BecaActivadaV1(becaId, postulanteId, Guid.NewGuid(), "2026-1")), T0.AddDays(1));
        await Procesar(Guid.NewGuid(), "BecaSuspendida.v1", Json(new BecaSuspendidaV1(becaId, postulanteId, Guid.NewGuid(), "Suspension", null)), T0.AddDays(2));
        // La reanudación publica el último tramo de la beca (2027-2), pero ocurre en 2026-1.
        await Procesar(Guid.NewGuid(), "BecaActivada.v1", Json(new BecaActivadaV1(becaId, postulanteId, Guid.NewGuid(), "2027-2")), T0.AddDays(3));

        var general = CalculadoraConsolidadoInstitucional.Calcular(
            await _lectura.CargarHechosAsync(CriterioDesglose.VistaGeneral), CriterioDesglose.VistaGeneral, PoliticaConteoConsolidado.Provisional);

        Assert.Equal(1, general.BecariosActivos);
        var beca = await _c.BecasCol.Find(b => b.BecaId == becaId.ToString()).SingleAsync();
        Assert.All(beca.Transiciones, t => Assert.Equal("2026-1", t.CodigoPeriodo));
    }

    [Fact]
    public async Task Proyector_PeriodoAbierto_RegistraUnPeriodoNuncaMarcadoComoActual()
    {
        Assert.False(await _lectura.ExistePeriodoAsync("2025-2"));

        await Procesar(Guid.NewGuid(), "PeriodoAbierto.v1", Json(new PeriodoAbiertoV1(Guid.NewGuid(), "2025-2", T0)));

        Assert.True(await _lectura.ExistePeriodoAsync("2025-2"));
        Assert.False(await _lectura.ExistePeriodoAsync("2028-1"));
    }

    [Fact]
    public async Task Proyector_AporteYPostulacion_AlimentanElDesglosePorCarrera()
    {
        var universidad = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        await Procesar(Guid.NewGuid(), "PostulacionRecibida.v1", Json(new PostulacionRecibidaV1(postulacionId, postulanteId, Guid.NewGuid(), Guid.NewGuid(), "2026-1", universidad, "Ingeniería Civil", T0)));
        await Procesar(Guid.NewGuid(), "BecaActivada.v1", Json(new BecaActivadaV1(Guid.NewGuid(), postulanteId, Guid.NewGuid(), "2026-1", null, postulacionId)));
        await Procesar(Guid.NewGuid(), "AporteRegistrado.v1", Json(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Fundación Horizonte", Guid.NewGuid(), "2026-1", 2_000m, "USD", T0)));

        var criterio = CriterioDesglose.Crear(TipoDesglose.CARRERA, "ingenieria civil");
        var r = CalculadoraConsolidadoInstitucional.Calcular(await _lectura.CargarHechosAsync(criterio), criterio, PoliticaConteoConsolidado.Provisional);

        Assert.Equal(1, r.TotalPostulantes);
        Assert.Equal(1, r.BecariosActivos);
        var porUniversidad = CriterioDesglose.Crear(TipoDesglose.UNIVERSIDAD, universidad.ToString());
        Assert.Equal(1, CalculadoraConsolidadoInstitucional.Calcular(await _lectura.CargarHechosAsync(porUniversidad), porUniversidad, PoliticaConteoConsolidado.Provisional).BecariosActivos);
        var general = CalculadoraConsolidadoInstitucional.Calcular(await _lectura.CargarHechosAsync(CriterioDesglose.VistaGeneral), CriterioDesglose.VistaGeneral, PoliticaConteoConsolidado.Provisional);
        Assert.Equal(2_000m, Assert.Single(general.PresupuestoGestionado!).Monto);
    }

    [Fact]
    public async Task Proyector_EventosDentroDelSobre_ProyectanBecaPagoPeriodoYCifras()
    {
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();

        await ProcesarEnSobre("PeriodoMarcadoActual.v1", new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-1", null), T0, "S2");
        await ProcesarEnSobre("BecaActivada.v1", new BecaActivadaV1(becaId, postulanteId, programaId, "2026-1"), T0.AddDays(1));
        await ProcesarEnSobre("PagoConfirmado.v1",
            new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoId, 750m, "USD", "Ana", new DateOnly(2026, 3, 2), "2026-1"),
            T0.AddDays(2));
        // S2 publica AporteRegistrado.v1 sin sobre; el proyector acepta las dos formas.
        await Procesar(Guid.NewGuid(), "AporteRegistrado.v1",
            Json(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Fundación Horizonte", programaId, "2026-1", 2_000m, "USD", T0)));

        var beca = await _c.BecasCol.Find(b => b.BecaId == becaId.ToString()).SingleAsync();
        Assert.Equal(postulanteId.ToString(), beca.PostulanteId);
        Assert.Equal(programaId.ToString(), beca.ProgramaId);
        var transicion = Assert.Single(beca.Transiciones);
        Assert.Equal(("Activa", "2026-1"), (transicion.Estado, transicion.CodigoPeriodo));

        var pago = await _c.PagosCol.Find(p => p.PagoId == pagoId.ToString()).SingleAsync();
        Assert.Equal((becaId.ToString(), programaId.ToString(), "2026-1", 750m, "USD", true),
            (pago.BecaId, pago.ProgramaId, pago.CodigoPeriodo, pago.Monto, pago.Moneda, pago.Confirmado));
        Assert.True(await _lectura.ExistePeriodoAsync("2026-1"));

        var r = CalculadoraConsolidadoInstitucional.Calcular(
            await _lectura.CargarHechosAsync(CriterioDesglose.VistaGeneral), CriterioDesglose.VistaGeneral, PoliticaConteoConsolidado.Provisional);
        Assert.Equal(1, r.BecariosActivos);
        Assert.Equal(new MontoPorMoneda("USD", 750m), Assert.Single(r.PresupuestoDesembolsado!));
        Assert.Equal(new MontoPorMoneda("USD", 2_000m), Assert.Single(r.PresupuestoGestionado!));
    }

    // ── 4.4 Despacho y consumidor ──

    [Fact]
    public async Task Proyector_DespachaSoloLosOnceEventosDelConsolidado()
    {
        Assert.Equal(11, ProyectorConsolidadoInstitucional.EventosConsumidos.Count);
        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE,
            await Procesar(Guid.NewGuid(), "OfertaEmitida.v1", "{}"));
        Assert.Equal(0, await _c.InboxCol.CountDocumentsAsync(FilterDefinition<InboxDocumento>.Empty));
    }

    [Fact]
    public async Task Consumidor_SinRabbitMqConfigurado_ArrancaInactivo()
    {
        using var proveedor = new ServiceCollection().BuildServiceProvider();
        var worker = new ConsumidorConsolidadoInstitucionalRabbitMqWorker(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new RabbitMqOptions { Host = string.Empty }),
            NullLogger<ConsumidorConsolidadoInstitucionalRabbitMqWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        Assert.True(worker.ExecuteTask.IsCompletedSuccessfully);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1_767_225_600), ConsumidorConsolidadoInstitucionalRabbitMqWorker.InstanteDelMensaje(1_767_225_600, T0));
        Assert.Equal(T0, ConsumidorConsolidadoInstitucionalRabbitMqWorker.InstanteDelMensaje(0, T0));
    }

    private Task<ResultadoConsumoEvento> Procesar(Guid eventId, string tipo, string json, DateTimeOffset? ocurrido = null) =>
        _proyector.ProcesarEventoAsync(eventId, tipo, json, ocurrido ?? T0);

    private Task<ResultadoConsumoEvento> ProcesarEnSobre(string tipo, object evento, DateTimeOffset ocurrido, string productor = "S4")
    {
        var eventId = Guid.NewGuid();
        return Procesar(eventId, tipo, SobreEventoPrueba.Serializar(eventId, tipo, evento, ocurrido, productor), ocurrido);
    }

    private static string Json<T>(T evento) => JsonSerializer.Serialize(evento, Web);
}
