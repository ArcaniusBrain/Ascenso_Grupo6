using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Mensajeria;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed class ProcesadorEventosIntegracionS3Tests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task UsuarioRegistradoV1_Crea_Postulante_Idempotentemente_Y_Deduplica_Por_Inbox()
    {
        await using var ctx = CrearContextoSqlite();
        var reloj = new RelojFijo(new DateTimeOffset(2026, 10, 1, 14, 0, 0, TimeSpan.Zero));
        var procesador = new ProcesadorEventosIntegracionS3(
            ctx.Db,
            reloj,
            NullLogger<ProcesadorEventosIntegracionS3>.Instance);

        var usuarioId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(
            new UsuarioRegistradoV1(usuarioId, "V-28.456.789", "ana@correo.com", "+584121234567", "POSTULANTE"),
            JsonOptions);

        var primero = await procesador.ProcesarEventoAsync(
            eventId,
            ProcesadorEventosIntegracionS3.EventoUsuarioRegistrado,
            payload);
        Assert.Equal(ResultadoConsumoEventoS3.PROCESADO, primero);

        // Reprocesar mismo EventId -> DUPLICADO_OMITIDO sin error
        var duplicado = await procesador.ProcesarEventoAsync(
            eventId,
            ProcesadorEventosIntegracionS3.EventoUsuarioRegistrado,
            payload);
        Assert.Equal(ResultadoConsumoEventoS3.DUPLICADO_OMITIDO, duplicado);

        // Verificar lectura fresca desde otro DbContext (incluye PerfilAcademico vacío no nulo)
        await using var dbVerif = ctx.CrearOtroDbContext();
        var postulante = await dbVerif.Postulantes.SingleAsync(p => p.Id == usuarioId);
        Assert.Equal("V-28456789", postulante.Cedula.Numero);
        Assert.Equal("ana@correo.com", postulante.Contacto.Correo);
        Assert.NotNull(postulante.PerfilAcademico);
        Assert.False(postulante.SeccionesCompletas);

        var inboxCount = await dbVerif.InboxMessages.CountAsync(
            i => i.ConsumerName == ProcesadorEventosIntegracionS3.NombreConsumidor && i.EventId == eventId);
        Assert.Equal(1, inboxCount);
    }

    [Fact]
    public async Task UsuarioRegistradoV1_Con_Otro_TipoUsuario_Registra_Inbox_Sin_Crear_Postulante()
    {
        await using var ctx = CrearContextoSqlite();
        var reloj = new RelojFijo(new DateTimeOffset(2026, 10, 1, 14, 0, 0, TimeSpan.Zero));
        var procesador = new ProcesadorEventosIntegracionS3(
            ctx.Db,
            reloj,
            NullLogger<ProcesadorEventosIntegracionS3>.Instance);

        var eventId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(
            new UsuarioRegistradoV1(Guid.NewGuid(), "V-11223344", "coord@ascenso.org", "+584141112233", "COORDINADOR"),
            JsonOptions);

        var resultado = await procesador.ProcesarEventoAsync(
            eventId,
            ProcesadorEventosIntegracionS3.EventoUsuarioRegistrado,
            payload);

        Assert.Equal(ResultadoConsumoEventoS3.PROCESADO, resultado);
        Assert.Empty(await ctx.Db.Postulantes.ToListAsync());
        Assert.Single(await ctx.Db.InboxMessages.ToListAsync());
    }

    [Fact]
    public async Task OfertaEmitida_Y_OfertaAceptada_Transicionan_Postulacion_A_Otorgada()
    {
        await using var ctx = CrearContextoSqlite();
        var reloj = new RelojFijo(new DateTimeOffset(2026, 10, 10, 14, 0, 0, TimeSpan.Zero));
        var postulacion = await SembrarPostulacionEnEvaluacionAsync(ctx.Db, reloj.AhoraUtc);

        var procesador = new ProcesadorEventosIntegracionS3(
            ctx.Db,
            reloj,
            NullLogger<ProcesadorEventosIntegracionS3>.Instance);

        var ofertaId = Guid.NewGuid();
        var emitidaPayload = JsonSerializer.Serialize(
            new OfertaEmitidaV1(
                ofertaId,
                Guid.NewGuid(),
                postulacion.Id,
                postulacion.PostulanteId,
                postulacion.ProgramaId,
                postulacion.CicloId,
                "2026-2",
                2000m,
                2,
                "USD",
                new DateOnly(2026, 10, 20)),
            JsonOptions);

        var rEmitida = await procesador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ProcesadorEventosIntegracionS3.EventoOfertaEmitida,
            emitidaPayload);
        Assert.Equal(ResultadoConsumoEventoS3.PROCESADO, rEmitida);

        // También probar formato IntegrationEventEnvelope<T>
        var sobreAceptada = new IntegrationEventEnvelope<OfertaAceptadaV1>(
            EventId: Guid.NewGuid(),
            EventType: ProcesadorEventosIntegracionS3.EventoOfertaAceptada,
            SchemaVersion: 1,
            AggregateId: ofertaId,
            OccurredAtUtc: reloj.AhoraUtc,
            Producer: "s4-becas",
            CorrelationId: Guid.NewGuid(),
            CausationId: Guid.NewGuid(),
            Payload: new OfertaAceptadaV1(
                ofertaId,
                Guid.NewGuid(),
                postulacion.Id,
                postulacion.PostulanteId,
                postulacion.ProgramaId,
                postulacion.CicloId,
                "2026-2",
                2000m,
                "USD"));

        var rAceptada = await procesador.ProcesarEventoAsync(
            sobreAceptada.EventId,
            ProcesadorEventosIntegracionS3.EventoOfertaAceptada,
            JsonSerializer.Serialize(sobreAceptada, JsonOptions));
        Assert.Equal(ResultadoConsumoEventoS3.PROCESADO, rAceptada);

        await using var dbVerif = ctx.CrearOtroDbContext();
        var actualizada = await dbVerif.Postulaciones.SingleAsync(p => p.Id == postulacion.Id);
        Assert.Equal(EstadoPostulacion.Otorgada, actualizada.Estado);
        Assert.Equal(ofertaId, actualizada.OfertaPendienteId);
    }

    [Fact]
    public async Task OfertaRechazada_Y_OfertaExpirada_Transicionan_Postulacion_A_Retirada_Con_Motivo()
    {
        await using var ctx = CrearContextoSqlite();
        var reloj = new RelojFijo(new DateTimeOffset(2026, 10, 15, 14, 0, 0, TimeSpan.Zero));
        var post1 = await SembrarPostulacionEnEvaluacionAsync(ctx.Db, reloj.AhoraUtc, "V-20000001", "p1@correo.com");
        var post2 = await SembrarPostulacionEnEvaluacionAsync(ctx.Db, reloj.AhoraUtc, "V-20000002", "p2@correo.com");

        var procesador = new ProcesadorEventosIntegracionS3(
            ctx.Db,
            reloj,
            NullLogger<ProcesadorEventosIntegracionS3>.Instance);

        var oferta1 = Guid.NewGuid();
        var rRechazada = await procesador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ProcesadorEventosIntegracionS3.EventoOfertaRechazada,
            JsonSerializer.Serialize(
                new OfertaRechazadaV1(oferta1, Guid.NewGuid(), post1.Id, post1.ProgramaId, post1.CicloId, 1000m, "USD"),
                JsonOptions));
        Assert.Equal(ResultadoConsumoEventoS3.PROCESADO, rRechazada);

        var oferta2 = Guid.NewGuid();
        var rExpirada = await procesador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ProcesadorEventosIntegracionS3.EventoOfertaExpirada,
            JsonSerializer.Serialize(
                new OfertaExpiradaV1(oferta2, Guid.NewGuid(), post2.Id, post2.ProgramaId, post2.CicloId, 1000m, "USD"),
                JsonOptions));
        Assert.Equal(ResultadoConsumoEventoS3.PROCESADO, rExpirada);

        await using var dbVerif = ctx.CrearOtroDbContext();
        var verif1 = await dbVerif.Postulaciones.SingleAsync(p => p.Id == post1.Id);
        var verif2 = await dbVerif.Postulaciones.SingleAsync(p => p.Id == post2.Id);

        Assert.Equal(EstadoPostulacion.Retirada, verif1.Estado);
        Assert.Equal(MotivoRetiro.OfertaRechazada, verif1.MotivoRetiro);
        Assert.Equal(reloj.AhoraUtc, verif1.FechaRetiroUtc);

        Assert.Equal(EstadoPostulacion.Retirada, verif2.Estado);
        Assert.Equal(MotivoRetiro.OfertaExpirada, verif2.MotivoRetiro);
        Assert.Equal(reloj.AhoraUtc, verif2.FechaRetiroUtc);
    }

    [Fact]
    public async Task Eventos_Beca_Se_Registran_En_Inbox_Y_Evento_Desconocido_Es_No_Relevante()
    {
        await using var ctx = CrearContextoSqlite();
        var reloj = new RelojFijo(new DateTimeOffset(2026, 10, 20, 14, 0, 0, TimeSpan.Zero));
        var procesador = new ProcesadorEventosIntegracionS3(
            ctx.Db,
            reloj,
            NullLogger<ProcesadorEventosIntegracionS3>.Instance);

        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();

        Assert.Equal(
            ResultadoConsumoEventoS3.PROCESADO,
            await procesador.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProcesadorEventosIntegracionS3.EventoBecaActivada,
                JsonSerializer.Serialize(new BecaActivadaV1(becaId, postulanteId, programaId, "2026-2"), JsonOptions)));

        Assert.Equal(
            ResultadoConsumoEventoS3.PROCESADO,
            await procesador.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProcesadorEventosIntegracionS3.EventoBecaSuspendida,
                JsonSerializer.Serialize(new BecaSuspendidaV1(becaId, postulanteId, programaId, "TEMPORAL", null), JsonOptions)));

        Assert.Equal(
            ResultadoConsumoEventoS3.PROCESADO,
            await procesador.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProcesadorEventosIntegracionS3.EventoBecaRevocada,
                JsonSerializer.Serialize(new BecaRevocadaV1(becaId, postulanteId, programaId, 500m, "USD"), JsonOptions)));

        Assert.Equal(
            ResultadoConsumoEventoS3.PROCESADO,
            await procesador.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProcesadorEventosIntegracionS3.EventoBecaInactivada,
                JsonSerializer.Serialize(new BecaInactivadaV1(becaId, postulanteId, programaId, "RENUNCIA"), JsonOptions)));

        Assert.Equal(
            ResultadoConsumoEventoS3.EVENTO_NO_RELEVANTE,
            await procesador.ProcesarEventoAsync(
                Guid.NewGuid(),
                "EventoDesconocido.v1",
                "{}"));

        Assert.Equal(4, await ctx.Db.InboxMessages.CountAsync());
    }

    private static async Task<Postulacion> SembrarPostulacionEnEvaluacionAsync(
        PostulacionEvaluacionDbContext db,
        DateTimeOffset ahoraUtc,
        string cedula = "V-25123456",
        string correo = "postulante@correo.com")
    {
        var postulante = Postulante.CrearDesdeRegistro(
            Guid.NewGuid(),
            new Cedula(cedula),
            new Contacto(correo, "+584121112233"),
            ahoraUtc);
        postulante.ActualizarSeccionPersonalAcademica(
            ahoraUtc,
            universidadId: Guid.NewGuid(),
            condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería Informática",
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(ahoraUtc, 500m, "USD", 4);

        var ciclo = CicloPostulacion.Crear(
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            20,
            documentos: [new DocumentoRequerido("Cédula", true)]);

        var postulacion = Postulacion.Crear(postulante, ciclo, ahoraUtc);
        postulacion.MarcarEnVerificacion();
        postulacion.MarcarEnEvaluacion();

        await db.Postulantes.AddAsync(postulante);
        await db.CiclosPostulacion.AddAsync(ciclo);
        await db.Postulaciones.AddAsync(postulacion);
        await db.SaveChangesAsync();

        return postulacion;
    }

    private static ContextoSqlitePrueba CrearContextoSqlite()
    {
        SQLitePCL.Batteries_V2.Init();
        var conexion = new SqliteConnection("DataSource=:memory:");
        conexion.Open();

        var options = new DbContextOptionsBuilder<PostulacionEvaluacionDbContext>()
            .UseSqlite(conexion)
            .Options;

        var db = new PostulacionEvaluacionDbContext(options);
        db.Database.EnsureCreated();

        return new ContextoSqlitePrueba(conexion, options, db);
    }

    private sealed class ContextoSqlitePrueba : IAsyncDisposable
    {
        private readonly SqliteConnection _conexion;
        private readonly DbContextOptions<PostulacionEvaluacionDbContext> _options;

        public PostulacionEvaluacionDbContext Db { get; }

        public ContextoSqlitePrueba(
            SqliteConnection conexion,
            DbContextOptions<PostulacionEvaluacionDbContext> options,
            PostulacionEvaluacionDbContext db)
        {
            _conexion = conexion;
            _options = options;
            Db = db;
        }

        public PostulacionEvaluacionDbContext CrearOtroDbContext() => new(_options);

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _conexion.DisposeAsync();
        }
    }

    private sealed class RelojFijo : IRelojNegocio
    {
        public RelojFijo(DateTimeOffset ahoraUtc) => AhoraUtc = ahoraUtc;

        public DateTimeOffset AhoraUtc { get; }
        public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
