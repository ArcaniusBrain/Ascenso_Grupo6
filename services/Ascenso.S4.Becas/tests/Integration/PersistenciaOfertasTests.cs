using System.Net;
using System.Net.Http.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Servicios;
using Ascenso.S4.Becas.Infrastructure.Integracion;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas de persistencia y concurrencia EF Core (SQLite) para Oferta, BeneficiosPersona, Beca y RF-35 (RF-16).
/// </summary>
public sealed class PersistenciaOfertasTests : IAsyncLifetime
{
    private static readonly Guid ProgramaIngenieria = Guid.Parse("11111111-aaaa-1111-1111-111111111111");
    private static readonly Guid ProgramaSalud = Guid.Parse("22222222-bbbb-2222-2222-222222222222");
    private static readonly Guid Universidad = Guid.Parse("33333333-cccc-3333-3333-333333333333");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4));

    private string _archivoDb = null!;
    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _archivoDb = Path.Combine(Path.GetTempPath(), $"ascenso-s4-ofertas-{Guid.NewGuid():N}.db");
        _conexion = new SqliteConnection($"Data Source={_archivoDb}");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasProgramas.AddRange(
            new ReferenciaPrograma(
                ProgramaIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual,
                exigeCompromiso: true, tieneCondicionesPermanencia: true, promedioMinimo: "15.0", horasServicio: 20, reportesExigidos: "Notas y constancia"),
            new ReferenciaPrograma(
                ProgramaSalud, "Becas Salud", Alcance.Completo, ModalidadPago.DirectoUniversidad,
                exigeCompromiso: false, tieneCondicionesPermanencia: true, promedioMinimo: "14.0", horasServicio: 0, reportesExigidos: "Notas"));
        db.CostosMatriculaVigentes.Add(
            new ReferenciaCostoMatricula(Universidad, "2026-2", 2500m, "USD", Ahora));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _conexion.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_archivoDb))
        {
            File.Delete(_archivoDb);
        }
    }

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite($"Data Source={_archivoDb}")
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(ahora);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private static AceptarOfertaHandler CrearAceptarHandler(BecaDbContext db) =>
        new(
            new OfertaRepositoryEfCore(db),
            new BeneficiosPersonaRepositoryEfCore(db),
            new ReferenciaProgramaOfertaEfCore(db),
            new ConsultaCostoMatriculaEfCore(db),
            new ConsultaEstadoPostulacionPorDefecto(),
            new BecaPorOfertaRepositoryEfCore(db),
            new UnidadTrabajoOfertasEfCore(db),
            new RelojFijo(Ahora));

    private static RechazarOfertaHandler CrearRechazarHandler(BecaDbContext db) =>
        new(
            new OfertaRepositoryEfCore(db),
            new UnidadTrabajoOfertasEfCore(db),
            new RelojFijo(Ahora));

    private async Task<Oferta> SembrarOfertaAsync(Guid postulanteId, Guid programaId, bool exigeCompromiso = true)
    {
        var oferta = new Oferta(
            Guid.NewGuid(),
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            4,
            exigeCompromiso,
            new CondicionesPermanencia(15.0m, 20, "Notas y constancia"),
            new FechaLimite(new DateOnly(2026, 10, 15)),
            "firebase://ofertas/carta.pdf");

        await using var db = CrearContexto();
        db.Ofertas.Add(oferta);
        await db.SaveChangesAsync();
        return oferta;
    }

    [Fact]
    public async Task HU16_1_E1_E11_AceptarConCompromiso_GuardaOfertaBeneficioBecaRegistroDecisionYOutbox()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = await SembrarOfertaAsync(postulanteId, ProgramaIngenieria, exigeCompromiso: true);
        var operationId = Guid.NewGuid();

        await using (var db = CrearContexto())
        {
            var res = await CrearAceptarHandler(db).Handle(
                new AceptarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, operationId),
                CancellationToken.None);

            Assert.Equal("Aceptada", res.Estado);
            Assert.Equal("Otorgada", res.EstadoBeca);
        }

        await using (var db = CrearContexto())
        {
            var ofertaDb = await db.Ofertas.FirstAsync(o => o.Id == oferta.Id);
            Assert.Equal(EstadoOferta.Aceptada, ofertaDb.Estado);
            Assert.Equal(1, ofertaDb.Version);

            var beneficiosDb = await db.BeneficiosPersonas.Include(b => b.Beneficios).FirstAsync(b => b.PostulanteId == postulanteId);
            var beneficio = Assert.Single(beneficiosDb.Beneficios);
            Assert.True(beneficio.CuentaComoActiva);

            var becaDb = await db.Becas.Include(b => b.Tramos).FirstAsync(b => b.OfertaId == oferta.Id);
            Assert.Equal(EstadoBeca.Otorgada, becaDb.Estado);
            Assert.Single(becaDb.Tramos);
            // registrar-reporte-academico: la beca persiste la universidad de su oferta (HU-24.2).
            Assert.NotNull(becaDb.UniversidadId);
            Assert.Equal(oferta.UniversidadId, becaDb.UniversidadId);

            var decision = await db.RegistrosDecision.FirstAsync(r => r.CorrelationId == operationId);
            Assert.Equal(TipoDecision.OFERTA_ACEPTADA, decision.Tipo);
            Assert.Equal(postulanteId, decision.PropietarioUsuarioId);

            Assert.Contains(await db.OutboxMessages.ToListAsync(), m => m.EventType == "OfertaAceptada.v1");

            // Inmutabilidad append-only RF-35.
            db.RegistrosDecision.Remove(decision);
            await Assert.ThrowsAsync<ExcepcionInmutabilidadRegistro>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task HU16_1_E2_E7_AceptarSinCompromisoEIdempotencia_ActivaBecaYNoDuplicaPorOperationId()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = await SembrarOfertaAsync(postulanteId, ProgramaSalud, exigeCompromiso: false);
        var operationId = Guid.NewGuid();

        await using (var db = CrearContexto())
        {
            var res = await CrearAceptarHandler(db).Handle(
                new AceptarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, operationId),
                CancellationToken.None);

            Assert.Equal("Activa", res.EstadoBeca);
        }

        // Reintento idempotente con el mismo operationId.
        await using (var db = CrearContexto())
        {
            var res = await CrearAceptarHandler(db).Handle(
                new AceptarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, operationId),
                CancellationToken.None);

            Assert.Equal("Activa", res.EstadoBeca);
        }

        await using (var db = CrearContexto())
        {
            Assert.Equal(1, await db.Becas.CountAsync(b => b.OfertaId == oferta.Id));
            var eventos = await db.OutboxMessages.Select(m => m.EventType).ToListAsync();
            Assert.Contains("OfertaAceptada.v1", eventos);
            Assert.Contains("BecaActivada.v1", eventos);
            Assert.Contains(
                await db.RegistrosDecision.ToListAsync(),
                r => r.Tipo == TipoDecision.ACTIVACION && r.CorrelationId == operationId);
        }
    }

    [Fact]
    public async Task HU16_1_E10_ContencionConcurrenteEntreDosDbContext_SoloUnaAceptacionGana()
    {
        var postulanteId = Guid.NewGuid();
        var oferta1 = await SembrarOfertaAsync(postulanteId, ProgramaIngenieria);
        var oferta2 = await SembrarOfertaAsync(postulanteId, ProgramaSalud);

        // Sembramos BeneficiosPersona inicial para que ambos contextos compitan por la misma Version (ADR-16).
        await using (var dbSeed = CrearContexto())
        {
            dbSeed.BeneficiosPersonas.Add(new BeneficiosPersona(Guid.NewGuid(), postulanteId));
            await dbSeed.SaveChangesAsync();
        }

        await using var db1 = CrearContexto();
        await using var db2 = CrearContexto();

        // Ambos cargan el estado inicial antes de que cualquiera confirme.
        var o1 = await db1.Ofertas.FirstAsync(o => o.Id == oferta1.Id);
        var b1 = await db1.BeneficiosPersonas.Include(x => x.Beneficios).FirstAsync(x => x.PostulanteId == postulanteId);
        var o2 = await db2.Ofertas.FirstAsync(o => o.Id == oferta2.Id);
        var b2 = await db2.BeneficiosPersonas.Include(x => x.Beneficios).FirstAsync(x => x.PostulanteId == postulanteId);

        var servicio = new ServicioAceptacionOferta();
        var becaId1 = Guid.NewGuid();
        var becaId2 = Guid.NewGuid();
        servicio.Aceptar(o1, b1, Alcance.Completo, new Dinero(3000m, "USD"), Ahora, becaId1);
        servicio.Aceptar(o2, b2, Alcance.Completo, new Dinero(3000m, "USD"), Ahora, becaId2);

        // El primero confirma en BD e incrementa Version de BeneficiosPersona.
        await new UnidadTrabajoOfertasEfCore(db1).ConfirmarDecisionAsync(
            RegistroDecision.Crear(
                TipoDecision.OFERTA_ACEPTADA,
                SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, o1.PostulacionId),
                ActorDecision.Usuario(postulanteId, "POSTULANTE"),
                Ahora,
                "Aceptación 1",
                "S4",
                Guid.NewGuid()),
            [],
            CancellationToken.None);

        // El segundo choca por control optimista sobre BeneficiosPersona.
        await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() =>
            new UnidadTrabajoOfertasEfCore(db2).ConfirmarDecisionAsync(
                RegistroDecision.Crear(
                    TipoDecision.OFERTA_ACEPTADA,
                    SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, o2.PostulacionId),
                    ActorDecision.Usuario(postulanteId, "POSTULANTE"),
                    Ahora,
                    "Aceptación 2",
                    "S4",
                    Guid.NewGuid()),
                [],
                CancellationToken.None));

        await using var dbCheck = CrearContexto();
        Assert.Equal(EstadoOferta.Aceptada, (await dbCheck.Ofertas.FirstAsync(o => o.Id == oferta1.Id)).Estado);
        Assert.Equal(EstadoOferta.Pendiente, (await dbCheck.Ofertas.FirstAsync(o => o.Id == oferta2.Id)).Estado);
        var beneficiosFinal = await dbCheck.BeneficiosPersonas.Include(x => x.Beneficios).FirstAsync(x => x.PostulanteId == postulanteId);
        Assert.Single(beneficiosFinal.Beneficios);
    }

    [Fact]
    public async Task HU16_2_E1_E7_RechazarPersisteOfertaRegistroDecisionYOutboxAtomicamente()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = await SembrarOfertaAsync(postulanteId, ProgramaIngenieria);
        var correlationId = Guid.NewGuid();

        await using (var db = CrearContexto())
        {
            var res = await CrearRechazarHandler(db).Handle(
                new RechazarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, "Elegí otra beca", correlationId),
                CancellationToken.None);

            Assert.Equal("Rechazada", res.Estado);
        }

        await using (var db = CrearContexto())
        {
            var ofertaDb = await db.Ofertas.FirstAsync(o => o.Id == oferta.Id);
            Assert.Equal(EstadoOferta.Rechazada, ofertaDb.Estado);
            Assert.Contains(
                await db.RegistrosDecision.ToListAsync(),
                r => r.Tipo == TipoDecision.OFERTA_RECHAZADA && r.CorrelationId == correlationId);
            Assert.Contains(
                await db.OutboxMessages.ToListAsync(),
                m => m.EventType == "OfertaRechazada.v1" && m.CorrelationId == correlationId);
        }
    }

    private sealed class ClienteReservasFalso(Guid reservaId) : IClienteReservasS2
    {
        public List<(Guid ReservaId, string Motivo)> Liberaciones { get; } = [];

        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId,
            Guid postulacionId,
            Guid cicloId,
            Guid operationId,
            string? codigoPeriodo,
            CancellationToken ct = default) =>
            Task.FromResult(new ResultadoReservaS2(reservaId, "RESERVADA", 9600m, 8, "USD"));

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId,
            Guid becaId,
            string codigoPeriodo,
            decimal monto,
            string moneda,
            Guid operationId,
            CancellationToken ct = default) =>
            throw new NotSupportedException("Las pruebas de ofertas no reservan renovaciones.");

        public Task<ResultadoReservaS2> LiberarReservaAsync(
            Guid idReserva,
            Guid operationId,
            string motivo,
            CancellationToken ct = default)
        {
            Liberaciones.Add((idReserva, motivo));
            return Task.FromResult(new ResultadoReservaS2(idReserva, "LIBERADA", 0m, 8, "USD"));
        }
    }

    private sealed class ManejadorHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(Uri? Uri, string? Auth, string Body)> Solicitudes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Solicitudes.Add((request.RequestUri, request.Headers.Authorization?.ToString(), body));
            return responder(request);
        }
    }

    private sealed class ProveedorTokenFijo(string? token) : IProveedorTokenServicio
    {
        public List<string> ScopesSolicitados { get; } = [];

        public Task<string?> ObtenerTokenAsync(CancellationToken ct = default) =>
            Task.FromResult(token);

        public Task<string?> ObtenerTokenAsync(string scope, string? claveTokenEstatico = null, CancellationToken ct = default)
        {
            ScopesSolicitados.Add(scope);
            return Task.FromResult(token);
        }
    }

    [Fact]
    public async Task HU15_1_E1_E8_E9_EmitirOferta_PersisteYProtegeIndiceUnicoParcial()
    {
        var coordinadorId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var reservaId = Guid.NewGuid();
        var operationId = Guid.NewGuid();

        await using (var dbSeed = CrearContexto())
        {
            dbSeed.PostulacionesSeleccionadas.Add(new ReferenciaPostulacionSeleccionada(
                postulacionId, postulanteId, ProgramaIngenieria, Universidad, cicloId, "2026-2", "EnEvaluacion"));
            await dbSeed.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var handler = new EmitirOfertaHandler(
                new OfertaRepositoryEfCore(db),
                new ConsultaPostulacionSeleccionadaEfCore(db),
                new ReferenciaProgramaOfertaEfCore(db),
                new ClienteReservasFalso(reservaId),
                new AlmacenamientoArchivosSimulado(),
                new UnidadTrabajoOfertasEfCore(db),
                new RelojFijo(Ahora));

            var res = await handler.Handle(
                new EmitirOfertaCommand(
                    new ActorActual(coordinadorId, "COORDINADOR", [ProgramaIngenieria]),
                    postulacionId,
                    new DateOnly(2026, 10, 15),
                    operationId),
                CancellationToken.None);

            Assert.Equal("PENDIENTE", res.Estado);
            Assert.Equal(reservaId, res.ReservaId);
        }

        await using (var dbCheck = CrearContexto())
        {
            var oferta = await new OfertaRepositoryEfCore(dbCheck).ObtenerPorReservaIdAsync(reservaId);
            Assert.NotNull(oferta);
            Assert.Equal(EstadoOferta.Pendiente, oferta!.Estado);
            Assert.Equal(9600m, oferta.MontoTotal.Cantidad);

            var decision = await dbCheck.RegistrosDecision.FirstAsync(r => r.CorrelationId == operationId);
            Assert.Equal(TipoDecision.OFERTA_EMITIDA, decision.Tipo);
            Assert.Contains(await dbCheck.OutboxMessages.ToListAsync(), m => m.EventType == "OfertaEmitida.v1");

            // Índice único parcial ux_ofertas_postulacion_ciclo_pendiente impide segunda Pendiente en BD.
            dbCheck.Ofertas.Add(new Oferta(
                Guid.NewGuid(), postulacionId, postulanteId, ProgramaIngenieria, Universidad, cicloId, Guid.NewGuid(),
                new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), 8, true,
                new CondicionesPermanencia(15.0m, 20, "Notas"), new FechaLimite(new DateOnly(2026, 10, 20)),
                "ofertas/duplicada.pdf"));
            await Assert.ThrowsAsync<DbUpdateException>(() => dbCheck.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task HU15_2_E1_E5_E6_ExpirarOfertaYCarreraConcurrenteEntreDosDbContext()
    {
        var postulanteId = Guid.NewGuid();
        var ofertaVencida = await SembrarOfertaAsync(postulanteId, ProgramaIngenieria);
        var fechaDespues = new DateTimeOffset(2026, 10, 16, 0, 5, 0, TimeSpan.FromHours(-4));

        // 1) Carrera real de concurrencia entre Aceptar (db1) y Expirar (db2) sobre la misma Oferta.
        await using var db1 = CrearContexto();
        await using var db2 = CrearContexto();

        var o1 = await db1.Ofertas.FirstAsync(o => o.Id == ofertaVencida.Id);
        var o2 = await db2.Ofertas.FirstAsync(o => o.Id == ofertaVencida.Id);

        o1.Aceptar(new DateTimeOffset(2026, 10, 15, 23, 58, 0, TimeSpan.FromHours(-4)));
        await new UnidadTrabajoOfertasEfCore(db1).ConfirmarDecisionAsync(
            RegistroDecision.Crear(
                TipoDecision.OFERTA_ACEPTADA,
                SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, o1.PostulacionId),
                ActorDecision.Usuario(postulanteId, "POSTULANTE"),
                Ahora,
                "Aceptación en el instante límite",
                "S4",
                Guid.NewGuid()),
            [],
            CancellationToken.None);

        o2.Expirar(fechaDespues);
        await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() =>
            new UnidadTrabajoOfertasEfCore(db2).ConfirmarDecisionAsync(
                RegistroDecision.CrearAutomatica(
                    TipoDecision.OFERTA_EXPIRADA,
                    SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, o2.PostulacionId),
                    fechaDespues,
                    MensajesOferta.MotivoOfertaExpirada,
                    "S4",
                    Guid.NewGuid()),
                [],
                CancellationToken.None));

        // 2) Una segunda oferta vencida sí expira por el job y libera reserva en S2.
        var otraVencida = await SembrarOfertaAsync(Guid.NewGuid(), ProgramaSalud);
        var clienteS2 = new ClienteReservasFalso(otraVencida.ReservaId);
        await using (var dbJob = CrearContexto())
        {
            var handler = new ExpirarOfertasVencidasHandler(
                new OfertaRepositoryEfCore(dbJob),
                new UnidadTrabajoOfertasEfCore(dbJob),
                clienteS2,
                new RelojFijo(fechaDespues));

            var res = await handler.Handle(new ExpirarOfertasVencidasCommand(), CancellationToken.None);
            Assert.Equal(1, res.Expiradas);
            Assert.Equal(0, res.OmitidasPorConcurrencia);
        }

        await using (var dbCheck = CrearContexto())
        {
            Assert.Equal(EstadoOferta.Aceptada, (await dbCheck.Ofertas.FirstAsync(o => o.Id == ofertaVencida.Id)).Estado);
            Assert.Equal(EstadoOferta.Expirada, (await dbCheck.Ofertas.FirstAsync(o => o.Id == otraVencida.Id)).Estado);
            var decisionExp = await dbCheck.RegistrosDecision.FirstAsync(r => r.Tipo == TipoDecision.OFERTA_EXPIRADA);
            Assert.Equal(ActorDecision.Sistema().UsuarioId, decisionExp.Actor.UsuarioId);
            Assert.Equal("oferta expirada", decisionExp.Justificacion.Texto);
            Assert.Contains(await dbCheck.OutboxMessages.ToListAsync(), m => m.EventType == "OfertaExpirada.v1");
            Assert.Equal((otraVencida.ReservaId, "EXPIRACION"), Assert.Single(clienteS2.Liberaciones));
        }
    }

    [Fact]
    public async Task ClienteReservasS2Http_OkConflictoYFailClosed()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosInternos:S2CatalogoBaseUrl"] = "http://s2.internal:8080"
            })
            .Build();
        var proveedor = new ProveedorTokenFijo("tok-s2");

        var reservaId = Guid.NewGuid();
        var handlerOk = new ManejadorHttpFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ResultadoReservaS2(reservaId, "RESERVADA", 9600m, 8, "USD"))
        });

        var clienteOk = new ClienteReservasS2Http(
            new HttpClient(handlerOk), config, proveedor, NullLogger<ClienteReservasS2Http>.Instance);

        var ok = await clienteOk.ReservarOfertaAsync(ProgramaIngenieria, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2");
        Assert.Equal(reservaId, ok.ReservaId);
        Assert.Equal("fondos.reservar", Assert.Single(proveedor.ScopesSolicitados));
        Assert.Equal("Bearer tok-s2", Assert.Single(handlerOk.Solicitudes).Auth);

        var handler409 = new ManejadorHttpFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = JsonContent.Create(new { title = "Conflicto", detail = "Presupuesto insuficiente (800 USD)." })
        });
        var cliente409 = new ClienteReservasS2Http(
            new HttpClient(handler409), config, proveedor, NullLogger<ClienteReservasS2Http>.Instance);

        var ex409 = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cliente409.ReservarOfertaAsync(ProgramaIngenieria, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2"));
        Assert.Equal("PRESUPUESTO_O_CUPO_INSUFICIENTE", ex409.Codigo);
        Assert.Equal("Presupuesto insuficiente (800 USD).", ex409.Message);

        var handler503 = new ManejadorHttpFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var cliente503 = new ClienteReservasS2Http(
            new HttpClient(handler503), config, proveedor, NullLogger<ClienteReservasS2Http>.Instance);

        var ex503 = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cliente503.LiberarReservaAsync(reservaId, Guid.NewGuid(), "EXPIRACION"));
        Assert.Equal("RESERVA_S2_NO_DISPONIBLE", ex503.Codigo);
        Assert.Equal("fondos.liberar", proveedor.ScopesSolicitados[^1]);
    }
}
