using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S1.Identidad.Application.CasosDeUso.Usuarios;
using Ascenso.S1.Identidad.Application.Puertos;
using Ascenso.S1.Identidad.Domain.Agregados;
using Ascenso.S1.Identidad.Infrastructure.Mensajeria;
using Ascenso.S1.Identidad.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S1.Identidad.IntegrationTests;

public sealed class MensajeriaIdentidadTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset BaseUtc = new(2026, 12, 25, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CrearUsuarioInterno_PublicaUsuarioRegistradoV1_EnOutbox_Atomicamente()
    {
        await using var ctx = CrearContextoSqlite();
        await SembradorIdentidadDesarrollo.SembrarTiposPredefinidosAsync(ctx.Db);

        var tipoDireccion = await ctx.Db.TiposUsuario.SingleAsync(t => t.NombreNormalizado == "DIRECCION");
        var tipoPostulante = await ctx.Db.TiposUsuario.SingleAsync(t => t.NombreNormalizado == "POSTULANTE");
        var tipoCoordinador = await ctx.Db.TiposUsuario.SingleAsync(t => t.NombreNormalizado == "COORDINADOR");

        var admin = Usuario.Crear(
            new Cedula("V-15000001"),
            "María Directora",
            new Contacto("directora@ascenso.org", "+584120000001"),
            new[] { tipoDireccion.Id });
        ctx.Db.Usuarios.Add(admin);
        await ctx.Db.SaveChangesAsync();

        var handler = new CrearUsuarioInternoHandler(
            new UsuarioRepositoryEfCore(ctx.Db),
            new TipoUsuarioRepositoryEfCore(ctx.Db),
            new KeycloakStub(),
            new UnidadTrabajoIdentidadEfCore(ctx.Db),
            new EscritorOutboxIdentidadEfCore(ctx.Db),
            new RelojFijo(BaseUtc));

        var postulante = await handler.Handle(
            new CrearUsuarioInternoCommand(
                admin.Id,
                "V-28111222",
                "Ana Postulante",
                "ana@correo.com",
                "+584141112233",
                new[] { tipoPostulante.Id }),
            CancellationToken.None);

        var coordinador = await handler.Handle(
            new CrearUsuarioInternoCommand(
                admin.Id,
                "V-20999888",
                "Carlos Coordinador",
                "carlos@ascenso.org",
                "+584129998877",
                new[] { tipoCoordinador.Id }),
            CancellationToken.None);

        var mensajes = await ctx.Db.OutboxMessages
            .Where(m => m.EventType == CrearUsuarioInternoHandler.NombreEventoUsuarioRegistrado)
            .ToListAsync();

        Assert.Equal(2, mensajes.Count);

        var payloads = mensajes
            .Select(m => JsonSerializer.Deserialize<UsuarioRegistradoV1>(m.PayloadJson, JsonOptions)!)
            .ToList();

        var evPostulante = Assert.Single(payloads, p => p.UsuarioId == postulante.Id);
        Assert.Equal("V-28111222", evPostulante.Cedula);
        Assert.Equal("ana@correo.com", evPostulante.Correo);
        Assert.Equal("+584141112233", evPostulante.Telefono);
        Assert.Equal("POSTULANTE", evPostulante.TipoUsuario);

        var evCoordinador = Assert.Single(payloads, p => p.UsuarioId == coordinador.Id);
        Assert.Equal("COORDINADOR", evCoordinador.TipoUsuario);
    }

    [Fact]
    public async Task ProcesadorEventosIdentidad_OfertaAceptada_PromuevePostulanteABecario_EsIdempotente_YSoportaEnvelope()
    {
        await using var ctx = CrearContextoSqlite();
        await SembradorIdentidadDesarrollo.SembrarTiposPredefinidosAsync(ctx.Db);

        var tipoPostulante = await ctx.Db.TiposUsuario.SingleAsync(t => t.NombreNormalizado == "POSTULANTE");
        var tipoBecario = await ctx.Db.TiposUsuario.SingleAsync(t => t.NombreNormalizado == "BECARIO");

        var usuario = Usuario.Crear(
            new Cedula("V-29333444"),
            "Luis Postulante",
            new Contacto("luis@correo.com", "+584143334455"),
            new[] { tipoPostulante.Id },
            keycloakUserId: "kc-luis");
        ctx.Db.Usuarios.Add(usuario);
        await ctx.Db.SaveChangesAsync();

        var selloInicial = usuario.SelloSeguridad;
        var versionInicial = usuario.Version;
        var keycloak = new KeycloakStub();

        var procesador = new ProcesadorEventosIdentidad(
            ctx.Db,
            keycloak,
            new RelojFijo(BaseUtc),
            NullLogger<ProcesadorEventosIdentidad>.Instance);

        var evento = new OfertaAceptadaV1(
            OfertaId: Guid.NewGuid(),
            ReservaId: Guid.NewGuid(),
            PostulacionId: Guid.NewGuid(),
            PostulanteId: usuario.Id,
            ProgramaId: Guid.NewGuid(),
            CicloId: Guid.NewGuid(),
            CodigoPeriodo: "2026-2",
            MontoTotal: 4000m,
            Moneda: "USD");

        var sobre = new IntegrationEventEnvelope<OfertaAceptadaV1>(
            EventId: Guid.NewGuid(),
            EventType: ProcesadorEventosIdentidad.EventoOfertaAceptada,
            SchemaVersion: 1,
            AggregateId: evento.OfertaId,
            OccurredAtUtc: BaseUtc,
            Producer: "s4-becas",
            CorrelationId: Guid.NewGuid(),
            CausationId: Guid.NewGuid(),
            Payload: evento);

        var jsonSobre = JsonSerializer.Serialize(sobre, JsonOptions);

        var res1 = await procesador.ProcesarEventoAsync(sobre.EventId, sobre.EventType, jsonSobre);
        Assert.Equal(ResultadoConsumoEventoS1.PROCESADO, res1);

        var actualizado = await ctx.Db.Usuarios.SingleAsync(u => u.Id == usuario.Id);
        Assert.Contains(tipoBecario.Id, actualizado.TipoUsuarioIds);
        Assert.DoesNotContain(tipoPostulante.Id, actualizado.TipoUsuarioIds);
        Assert.NotEqual(selloInicial, actualizado.SelloSeguridad);
        Assert.Equal(versionInicial + 1, actualizado.Version);
        Assert.Contains("kc-luis", keycloak.SesionesCerradas);

        var selloTrasPromocion = actualizado.SelloSeguridad;

        // Reprocesar mismo EventId -> idempotente (DUPLICADO_OMITIDO)
        var resDup = await procesador.ProcesarEventoAsync(sobre.EventId, sobre.EventType, jsonSobre);
        Assert.Equal(ResultadoConsumoEventoS1.DUPLICADO_OMITIDO, resDup);
        Assert.Single(keycloak.SesionesCerradas);
        Assert.Equal(selloTrasPromocion, (await ctx.Db.Usuarios.SingleAsync(u => u.Id == usuario.Id)).SelloSeguridad);

        // Evento irrelevante -> EVENTO_NO_RELEVANTE
        var resIrrelevante = await procesador.ProcesarEventoAsync(Guid.NewGuid(), "OtroEvento.v1", "{}");
        Assert.Equal(ResultadoConsumoEventoS1.EVENTO_NO_RELEVANTE, resIrrelevante);
    }

    private static ContextoSqlite CrearContextoSqlite()
    {
        SQLitePCL.Batteries_V2.Init();
        var conexion = new SqliteConnection("DataSource=:memory:");
        conexion.Open();

        var options = new DbContextOptionsBuilder<IdentidadDbContext>()
            .UseSqlite(conexion)
            .Options;

        var db = new IdentidadDbContext(options);
        db.Database.EnsureCreated();

        return new ContextoSqlite(conexion, db);
    }

    private sealed class ContextoSqlite(SqliteConnection conexion, IdentidadDbContext db) : IAsyncDisposable
    {
        public IdentidadDbContext Db { get; } = db;

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await conexion.DisposeAsync();
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; } = ahoraUtc;
        public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class KeycloakStub : IProveedorIdentidadKeycloak
    {
        public List<string> SesionesCerradas { get; } = [];

        public Task<ResultadoValidacionCredenciales> ValidarCredencialesAsync(string correo, string contrasena, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ResultadoValidacionCredenciales(true, $"kc-{correo}"));

        public Task<string> CrearUsuarioAsync(string correo, string nombreCompleto, string? contrasenaTemporal, CancellationToken cancellationToken = default) =>
            Task.FromResult($"kc-{Guid.NewGuid():N}");

        public Task CerrarSesionesUsuarioAsync(string keycloakUserId, CancellationToken cancellationToken = default)
        {
            SesionesCerradas.Add(keycloakUserId);
            return Task.CompletedTask;
        }
    }
}
