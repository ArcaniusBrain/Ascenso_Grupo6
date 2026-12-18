using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.DobleBeneficio;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Consumo de <c>BecaRevocada.v1</c> por S4 con Inbox idempotente sobre SQLite (excluir-beca-revocada-del-doble-beneficio,
/// HU-16.1, S6, HU-22.1, ADR-13).
/// </summary>
public sealed class ExclusionDobleBeneficioTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 20, 9, 0, 0, TimeSpan.FromHours(-4));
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

    /// <summary>Arma un alcance de DI con MediatR, el handler real, su repositorio y la unidad de trabajo EF Core.</summary>
    private ServiceProvider CrearProveedor()
    {
        var servicios = new ServiceCollection();
        servicios.AddScoped(_ => CrearContexto());
        servicios.AddScoped<IBeneficiosPersonaRepository, BeneficiosPersonaRepositoryEfCore>();
        servicios.AddScoped<IUnidadTrabajoBecas, UnidadTrabajoBecasEfCore>();
        servicios.AddSingleton<IRelojNegocio>(new RelojFijoIntegracion(Ahora));
        servicios.AddScoped<ProcesadorEventosBeneficios>();
        servicios.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(ExcluirBecaDelDobleBeneficioCommand).Assembly));
        return servicios.BuildServiceProvider();
    }

    private async Task<ResultadoConsumoEvento> ProcesarAsync(Guid eventId, string eventType, string payload)
    {
        await using var proveedor = CrearProveedor();
        await using var alcance = proveedor.CreateAsyncScope();
        var procesador = alcance.ServiceProvider.GetRequiredService<ProcesadorEventosBeneficios>();
        return await procesador.ProcesarEventoAsync(eventId, eventType, payload);
    }

    private static string PayloadRevocada(Guid becaId, Guid postulanteId) =>
        JsonSerializer.Serialize(
            new BecaRevocadaV1(becaId, postulanteId, Guid.NewGuid(), 2000m, "USD"), JsonOptions);

    private async Task<(Guid BecaId, Guid PostulanteId)> SembrarPersonaConBecaAsync()
    {
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        await using var db = CrearContexto();
        db.BeneficiosPersonas.Add(new BeneficiosPersona(
            Guid.NewGuid(),
            postulanteId,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), becaId, Guid.NewGuid(), Guid.NewGuid(),
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(2000m, "USD"), true)
            ]));
        await db.SaveChangesAsync();
        return (becaId, postulanteId);
    }

    [Fact]
    public async Task BecaRevocada_ApagaElBeneficioYRegistraElInbox()
    {
        var (becaId, postulanteId) = await SembrarPersonaConBecaAsync();
        var eventId = Guid.NewGuid();

        var resultado = await ProcesarAsync(eventId, "BecaRevocada.v1", PayloadRevocada(becaId, postulanteId));

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        await using var db = CrearContexto();
        var persona = await db.BeneficiosPersonas.Include(p => p.Beneficios).SingleAsync(p => p.PostulanteId == postulanteId);
        Assert.False(Assert.Single(persona.Beneficios).CuentaComoActiva);
        Assert.Equal(1, persona.Version);
        var inbox = Assert.Single(await db.InboxMessages.ToListAsync());
        Assert.Equal(ProcesadorEventosBeneficios.NombreConsumidor, inbox.ConsumerName);
        Assert.Equal(eventId, inbox.EventId);
    }

    [Fact]
    public async Task BecaRevocadaDentroDelSobreComun_SeDeserializaIgual()
    {
        var (becaId, postulanteId) = await SembrarPersonaConBecaAsync();
        var sobre = JsonSerializer.Serialize(
            new
            {
                eventId = Guid.NewGuid(),
                eventType = "BecaRevocada.v1",
                payload = new BecaRevocadaV1(becaId, postulanteId, Guid.NewGuid(), 2000m, "USD")
            },
            JsonOptions);

        var resultado = await ProcesarAsync(Guid.NewGuid(), "BecaRevocada.v1", sobre);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        await using var db = CrearContexto();
        Assert.False((await db.BeneficiosVigentes.SingleAsync(b => b.BecaId == becaId)).CuentaComoActiva);
    }

    [Fact]
    public async Task MismoEventId_SegundaVezEsDuplicadoYNoCambiaLaVersion()
    {
        var (becaId, postulanteId) = await SembrarPersonaConBecaAsync();
        var eventId = Guid.NewGuid();
        var payload = PayloadRevocada(becaId, postulanteId);

        await ProcesarAsync(eventId, "BecaRevocada.v1", payload);
        var segunda = await ProcesarAsync(eventId, "BecaRevocada.v1", payload);

        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, segunda);
        await using var db = CrearContexto();
        Assert.Equal(1, (await db.BeneficiosPersonas.SingleAsync(p => p.PostulanteId == postulanteId)).Version);
        Assert.Single(await db.InboxMessages.ToListAsync());
    }

    [Fact]
    public async Task BecaInactivadaFueraDelDobleBeneficio_ApagaElBeneficioYEsIdempotente()
    {
        // RF-26 / HU-26.2 (C3): una beca Inactiva por no renovarse deja de contar como activa.
        var (becaId, postulanteId) = await SembrarPersonaConBecaAsync();
        var eventId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(
            new BecaInactivadaV1(becaId, postulanteId, Guid.NewGuid(), "No solicitó la renovación dentro de la ventana"), JsonOptions);

        var primera = await ProcesarAsync(eventId, "BecaInactivada.v1", payload);
        var segunda = await ProcesarAsync(eventId, "BecaInactivada.v1", payload);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, primera);
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, segunda);
        await using var db = CrearContexto();
        var persona = await db.BeneficiosPersonas.Include(p => p.Beneficios).SingleAsync(p => p.PostulanteId == postulanteId);
        Assert.False(Assert.Single(persona.Beneficios).CuentaComoActiva);
        Assert.Equal(1, persona.Version);
    }

    [Fact]
    public async Task EventoDeOtroTipo_NoEsRelevanteYNoDejaInbox()
    {
        var resultado = await ProcesarAsync(Guid.NewGuid(), "BecaActivada.v1", "{}");

        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, resultado);
        await using var db = CrearContexto();
        Assert.Empty(await db.InboxMessages.ToListAsync());
    }

    private static string PayloadInactivada(Guid becaId, Guid postulanteId) =>
        JsonSerializer.Serialize(
            new BecaInactivadaV1(becaId, postulanteId, Guid.NewGuid(), "PAUSA_VENCIDA"), JsonOptions);

    [Fact]
    public async Task HU27_2_BecaInactivaExcluidaDelDobleBeneficio_PuedeAceptarOtroProgramaCompleto()
    {
        // Pausa vencida sin reactivar (RF-27): S4 consume su propio BecaInactivada.v1 (C3, S6).
        var (becaId, postulanteId) = await SembrarPersonaConBecaAsync();

        var resultado = await ProcesarAsync(Guid.NewGuid(), "BecaInactivada.v1", PayloadInactivada(becaId, postulanteId));

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        await using var db = CrearContexto();
        var persona = await db.BeneficiosPersonas.Include(p => p.Beneficios).SingleAsync(p => p.PostulanteId == postulanteId);
        Assert.False(Assert.Single(persona.Beneficios).CuentaComoActiva);

        // La beca Inactiva ya no bloquea aceptar la oferta de otro programa «completo» (HU-16.1, C2).
        persona.RegistrarAceptacion(
            new BeneficioVigente(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(2000m, "USD"), true),
            new Dinero(3000m, "USD"));
        Assert.Equal(2, persona.Beneficios.Count);
        Assert.Single(persona.Beneficios, b => b.CuentaComoActiva);
    }

    [Fact]
    public async Task BecaInactivadaConElMismoEventId_SegundaVezEsDuplicado()
    {
        var (becaId, postulanteId) = await SembrarPersonaConBecaAsync();
        var eventId = Guid.NewGuid();

        await ProcesarAsync(eventId, "BecaInactivada.v1", PayloadInactivada(becaId, postulanteId));
        var segunda = await ProcesarAsync(eventId, "BecaInactivada.v1", PayloadInactivada(becaId, postulanteId));

        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, segunda);
        await using var db = CrearContexto();
        var persona = await db.BeneficiosPersonas.SingleAsync(p => p.PostulanteId == postulanteId);
        Assert.Equal(1, persona.Version);
    }

    [Fact]
    public async Task PostulanteSinBeneficiosRegistrados_DejaSoloLaMarcaDeInbox()
    {
        var resultado = await ProcesarAsync(
            Guid.NewGuid(), "BecaRevocada.v1", PayloadRevocada(Guid.NewGuid(), Guid.NewGuid()));

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        await using var db = CrearContexto();
        Assert.Single(await db.InboxMessages.ToListAsync());
        Assert.Empty(await db.BeneficiosPersonas.ToListAsync());
    }
}

/// <summary>
/// Escenario de punta a punta sobre la API de S4 (SQLite, reloj fijo, Hangfire desactivado): revocar por HTTP, procesar
/// el <c>BecaRevocada.v1</c> que quedó en el Outbox y aceptar por HTTP la oferta de otro programa «completo».
/// </summary>
public sealed class ExclusionDobleBeneficioApiTests : IAsyncLifetime
{
    private static readonly Guid Maria = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-1111-1111-1111-111111111111");
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly Guid Salud = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid Universidad = Guid.Parse("dddddddd-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4));

    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private Guid _becaSalud;

    private sealed class ValidadorOtpAceptaTodo : IValidadorOtp
    {
        public Task ValidarYConsumirAsync(
            Guid usuarioId,
            TipoOperacionSensible operacion,
            Guid recursoId,
            Guid challengeId,
            string codigo,
            Guid operationId,
            CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class PostulacionSiempreEnEvaluacion : IConsultaEstadoPostulacion
    {
        public Task<bool> EstaEnEvaluacionAsync(Guid postulacionId, CancellationToken ct = default) => Task.FromResult(true);
    }

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BecaDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<BecaDbContext>>();
                services.AddDbContext<BecaDbContext>(options => options.UseSqlite(_conexion));
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(new RelojFijoIntegracion(Ahora));
                services.RemoveAll<IValidadorOtp>();
                services.AddSingleton<IValidadorOtp>(new ValidadorOtpAceptaTodo());
                services.RemoveAll<IConsultaEstadoPostulacion>();
                services.AddSingleton<IConsultaEstadoPostulacion>(new PostulacionSiempreEnEvaluacion());
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(Ingenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual),
                new ReferenciaPrograma(Salud, "Becas Salud", Alcance.Completo, ModalidadPago.PorPeriodo));
            db.CostosMatriculaVigentes.Add(new ReferenciaCostoMatricula(Universidad, "2026-2", 3000m, "USD", Ahora));

            // María ya tiene una beca Activa de "Becas Salud" (programa completo) registrada en su BeneficiosPersona.
            var beca = new Beca(
                Guid.NewGuid(), Maria, Salud, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.PorPeriodo,
                [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), OrigenTramo.Oferta)]);
            db.Becas.Add(beca);
            db.BeneficiosPersonas.Add(new BeneficiosPersona(
                Guid.NewGuid(),
                Maria,
                [
                    new BeneficioVigente(
                        Guid.NewGuid(), beca.Id, beca.OfertaId, Salud,
                        Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), true)
                ]));
            _becaSalud = beca.Id;
            await db.SaveChangesAsync();
        }

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private async Task<Guid> SembrarOfertaIngenieriaAsync()
    {
        var oferta = new Oferta(
            Guid.NewGuid(), Guid.NewGuid(), Maria, Ingenieria, Universidad, Guid.NewGuid(), Guid.NewGuid(),
            new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), 4, false,
            new CondicionesPermanencia(15.0m, 20, "Notas semestrales"),
            new FechaLimite(new DateOnly(2026, 10, 15)), "firebase://ofertas/carta.pdf");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        db.Ofertas.Add(oferta);
        await db.SaveChangesAsync();
        return oferta.Id;
    }

    private async Task<HttpResponseMessage> PostAsync(string ruta, object cuerpo, Guid usuario, string rol, Guid? programa = null)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta) { Content = JsonContent.Create(cuerpo) };
        solicitud.Headers.Add("X-Actor-Usuario-Id", usuario.ToString());
        solicitud.Headers.Add("X-Actor-Rol", rol);
        if (programa is { } p)
        {
            solicitud.Headers.Add("X-Actor-Programas", p.ToString());
        }

        return await _client.SendAsync(solicitud);
    }

    private async Task ProcesarOutboxBecaRevocadaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        var mensaje = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.EventType == "BecaRevocada.v1");
        var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorEventosBeneficios>();
        Assert.Equal(
            ResultadoConsumoEvento.PROCESADO,
            await procesador.ProcesarEventoAsync(mensaje.Id, mensaje.EventType, mensaje.PayloadJson));
    }

    [Fact]
    public async Task Escenario_UnaBecaRevocadaNoBloqueaLaAceptacionDeOtroProgramaCompleto()
    {
        var ofertaIngenieria = await SembrarOfertaIngenieriaAsync();

        // Antes de revocar, la beca Activa de "Becas Salud" bloquea la oferta de otro programa completo.
        var bloqueada = await PostAsync(
            $"/api/v1/ofertas/{ofertaIngenieria}/aceptar", new { operationId = Guid.NewGuid() }, Maria, "POSTULANTE");
        Assert.NotEqual(HttpStatusCode.OK, bloqueada.StatusCode);

        var revocacion = await PostAsync(
            $"/api/v1/becas/{_becaSalud}/revocar",
            new
            {
                justificacion = "Retiro de la universidad",
                incumplimientoGrave = true, // HU-22.1: una beca Activa solo se revoca por incumplimiento grave.
                operationId = Guid.NewGuid(),
                otp = new { challengeId = Guid.NewGuid(), codigo = "482913" }
            },
            Coordinador,
            "COORDINADOR",
            Salud);
        Assert.Equal(HttpStatusCode.OK, revocacion.StatusCode);

        await ProcesarOutboxBecaRevocadaAsync();

        var aceptada = await PostAsync(
            $"/api/v1/ofertas/{ofertaIngenieria}/aceptar", new { operationId = Guid.NewGuid() }, Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.OK, aceptada.StatusCode);
    }
}
