using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Academico;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Almacenamiento;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed class DocumentosYElegibilidadPersistenciaTests
{
    private static readonly Guid ProgramaId = Guid.Parse("11111111-1111-4111-8111-111111111101");
    private static readonly Guid UniversidadId = Guid.Parse("22222222-2222-4222-8222-222222222201");
    private static readonly Guid PostulanteId = Guid.Parse("31111111-1111-4111-8111-111111111101");
    private static readonly Guid CoordinadorId = Guid.Parse("51111111-1111-4111-8111-111111111101");
    private static readonly Guid EvaluadorNoAsignadoId = Guid.Parse("41111111-1111-4111-8111-111111111102");
    private static readonly DateTimeOffset AhoraUtc = new(2026, 10, 15, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly HoyCaracas = new(2026, 10, 15);

    [Fact]
    public async Task Persiste_Y_Lee_DocumentoCargado_Con_Referencia_Motivo_FechaLimite_Y_MotivoNoElegibilidad()
    {
        await using var ctx = CrearContextoSqlite();
        var postulacion = await SembrarPostulacionAsync(ctx.Db, carrera: "Derecho");
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        var doc2 = postulacion.Documentos.First(d => d.Nombre == "Constancia de ingresos");

        var ref1 = new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf");
        postulacion.CargarDocumento(doc1.Id, ref1, "cedula.pdf", "application/pdf", 2048, HoyCaracas, AhoraUtc);
        postulacion.RechazarDocumento(doc1.Id, "Documento ilegible", new FechaLimite(new DateOnly(2026, 10, 20)), CoordinadorId, AhoraUtc.AddHours(1));
        await ctx.Db.SaveChangesAsync();

        await using (var dbLectura1 = ctx.CrearOtroDbContext())
        {
            var leida = await dbLectura1.Postulaciones
                .Include(p => p.Documentos)
                .SingleAsync(p => p.Id == postulacion.Id);
            var docLeido = leida.Documentos.Single(d => d.Id == doc1.Id);

            Assert.Equal(EstadoDocumentoCargado.Rechazado, docLeido.Estado);
            Assert.Equal(ref1, docLeido.Referencia);
            Assert.Equal("cedula.pdf", docLeido.NombreArchivoOriginal);
            Assert.Equal("application/pdf", docLeido.TipoMime);
            Assert.Equal(2048, docLeido.TamanoBytes);
            Assert.Equal("Documento ilegible", docLeido.MotivoRechazo?.Texto);
            Assert.Equal(new DateOnly(2026, 10, 20), docLeido.FechaLimiteResubida?.Fecha);
            Assert.Equal(CoordinadorId, docLeido.RechazadoPorUsuarioId);
        }

        // Resubir doc1 + cargar doc2 -> EnVerificacion -> NoElegible con MotivoNoElegibilidad
        var ref1Nuevo = new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/2.pdf");
        postulacion.CargarDocumento(doc1.Id, ref1Nuevo, "cedula-nitida.pdf", "application/pdf", 3072, HoyCaracas, AhoraUtc.AddHours(2));
        postulacion.CargarDocumento(doc2.Id, new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc2.Id}/1.pdf"), "ingresos.pdf", "application/pdf", 4096, HoyCaracas, AhoraUtc.AddHours(3));
        postulacion.RegistrarVerificacion(
            ResultadoVerificacionElegibilidad.NoElegible(
                new MotivoNoElegibilidad(
                [
                    new DetalleIncumplimientoElegibilidad(
                        VerificadorElegibilidad.CodigoCarreraNoElegible,
                        VerificadorElegibilidad.ConstruirMensajeCarreraNoElegible("Derecho"))
                ]),
                ViaDatosAcademicos.REGISTRO_MANUAL,
                "Registro manual Coordinación",
                new Promedio(13.5m)),
            AhoraUtc.AddHours(4));
        await ctx.Db.SaveChangesAsync();

        await using (var dbLectura2 = ctx.CrearOtroDbContext())
        {
            var leida = await dbLectura2.Postulaciones
                .Include(p => p.Documentos)
                .SingleAsync(p => p.Id == postulacion.Id);

            Assert.Equal(EstadoPostulacion.NoElegible, leida.Estado);
            Assert.Equal(
                "La carrera Derecho no está entre las carreras elegibles de esta convocatoria.",
                leida.MotivoNoElegibilidad?.Resumen);
            Assert.Equal(ViaDatosAcademicos.REGISTRO_MANUAL, leida.ViaPromedioVerificado);
            Assert.Equal("Registro manual Coordinación", leida.OrigenPromedioVerificado);
            Assert.Equal(AhoraUtc.AddHours(4), leida.VerificadaEnUtc);
        }
    }

    [Fact]
    public async Task UnidadAtomica_Persiste_RegistroDecision_Y_Outbox_Atomicamente_Y_Revierte_Ante_Falla()
    {
        await using var ctx = CrearContextoSqlite();
        var postulacion = await SembrarPostulacionAsync(ctx.Db, carrera: "Derecho");
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);
        await ctx.Db.SaveChangesAsync();

        var unidad = new UnidadAtomicaPostulacionEvaluacionEf(ctx.Db);

        // 1. Confirmación atómica de DOCUMENTO_RECHAZADO -> persiste Postulacion + RegistroDecision + OutboxMessage
        await unidad.ConfirmarConDecisionAsync(_ =>
        {
            postulacion.RechazarDocumento(doc1.Id, "Documento borroso", new FechaLimite(new DateOnly(2026, 10, 20)), CoordinadorId, AhoraUtc.AddHours(1));
            return Task.FromResult(RegistroDecision.Crear(
                TipoDecision.DOCUMENTO_RECHAZADO,
                SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, postulacion.Id),
                ActorDecision.Usuario(CoordinadorId, "COORDINADOR"),
                AhoraUtc.AddHours(1),
                "Documento borroso",
                "Ascenso.S3.PostulacionEvaluacion",
                Guid.NewGuid(),
                postulacion.ProgramaId,
                postulacion.PostulanteId,
                EstadoPostulacion.Recibida.ToString(),
                EstadoPostulacion.Recibida.ToString()));
        });

        await using (var dbVerif = ctx.CrearOtroDbContext())
        {
            var decisiones = await dbVerif.Set<RegistroDecision>().ToListAsync();
            var outbox = await dbVerif.OutboxMessages.ToListAsync();
            Assert.Single(decisiones, d => d.Tipo == TipoDecision.DOCUMENTO_RECHAZADO);
            Assert.Single(outbox, o => o.EventType.Contains("DecisionRegistrada", StringComparison.OrdinalIgnoreCase));
        }

        // 2. Rollback atómico si falla la operación antes de confirmar
        await Assert.ThrowsAsync<ExcepcionPersistenciaDecision>(() =>
            unidad.ConfirmarConDecisionAsync(_ =>
            {
                postulacion.CargarDocumento(
                    doc1.Id,
                    new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/2.pdf"),
                    "id2.pdf",
                    "application/pdf",
                    1024,
                    HoyCaracas,
                    AhoraUtc.AddHours(2));
                throw new InvalidOperationException("Falla simulada antes de commit.");
            }));

        await using (var dbVerif2 = ctx.CrearOtroDbContext())
        {
            var post = await dbVerif2.Postulaciones.Include(p => p.Documentos).SingleAsync(p => p.Id == postulacion.Id);
            Assert.Equal(EstadoDocumentoCargado.Rechazado, post.Documentos.Single(d => d.Id == doc1.Id).Estado);
        }
    }

    [Fact]
    public async Task ConcurrenciaOptimista_Lanza_DbUpdateConcurrencyException_Al_Mutar_Documento_Concurrentemente()
    {
        await using var ctx = CrearContextoSqlite();
        var postulacion = await SembrarPostulacionAsync(ctx.Db);
        var doc1Id = postulacion.Documentos.First(d => d.Nombre == "Identificación").Id;

        await using var db1 = ctx.CrearOtroDbContext();
        await using var db2 = ctx.CrearOtroDbContext();

        var p1 = await db1.Postulaciones.Include(p => p.Documentos).SingleAsync(p => p.Id == postulacion.Id);
        var p2 = await db2.Postulaciones.Include(p => p.Documentos).SingleAsync(p => p.Id == postulacion.Id);

        p1.CargarDocumento(doc1Id, new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1Id}/a.pdf"), "a.pdf", "application/pdf", 100, HoyCaracas, AhoraUtc);
        await db1.SaveChangesAsync();

        p2.CargarDocumento(doc1Id, new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1Id}/b.pdf"), "b.pdf", "application/pdf", 200, HoyCaracas, AhoraUtc.AddSeconds(1));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task AuditoriaAccesosDenegados_Es_AppendOnly_Y_Bloquea_Eliminacion()
    {
        await using var ctx = CrearContextoSqlite();
        var registro = new RegistroAuditoriaAccesoDenegadoEf(ctx.Db);

        await registro.RegistrarAsync(new EntradaAuditoriaAccesoDenegado(
            EvaluadorNoAsignadoId,
            "EVALUADOR",
            "DOCUMENTO_POSTULACION",
            Guid.NewGuid(),
            "DESCARGAR_DOCUMENTO",
            "Evaluador no asignado.",
            Guid.NewGuid(),
            AhoraUtc));

        var guardado = await ctx.Db.AuditoriaAccesosDenegados.SingleAsync();
        ctx.Db.AuditoriaAccesosDenegados.Remove(guardado);

        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task FuenteAcademicaS3Configurable_Respeta_Precedencia_Estricta_API_Sobre_Manual_Y_Almacenamiento_Privado()
    {
        var fuente = new FuenteAcademicaS3Configurable();

        // Solo manual -> devuelve manual
        fuente.RegistrarPromedioManual(PostulanteId, UniversidadId, "2026-2", 12.5m, "Coordinación", AhoraUtc);
        var soloManual = await fuente.ObtenerPromedioAsync(PostulanteId, UniversidadId, "2026-2");
        Assert.NotNull(soloManual);
        Assert.Equal(ViaDatosAcademicos.REGISTRO_MANUAL, soloManual!.ViaEntrada);
        Assert.Equal(12.5m, soloManual.Valor.Valor);

        // Se registra API -> prevalece API sobre manual
        fuente.RegistrarPromedioApi(PostulanteId, UniversidadId, "2026-2", 16.0m, "API-UCAB", AhoraUtc.AddMinutes(5));
        var conApi = await fuente.ObtenerPromedioAsync(PostulanteId, UniversidadId, "2026-2");
        Assert.Equal(ViaDatosAcademicos.API_UNIVERSIDAD, conApi!.ViaEntrada);
        Assert.Equal(16.0m, conApi.Valor.Valor);

        // Incluso si se vuelve a registrar un manual más reciente, API sigue prevaleciendo (R35)
        fuente.RegistrarPromedioManual(PostulanteId, UniversidadId, "2026-2", 19.0m, "Manual posterior", AhoraUtc.AddHours(1));
        var sigueApi = await fuente.ObtenerPromedioAsync(PostulanteId, UniversidadId, "2026-2");
        Assert.Equal(ViaDatosAcademicos.API_UNIVERSIDAD, sigueApi!.ViaEntrada);
        Assert.Equal(16.0m, sigueApi.Valor.Valor);

        // Almacenamiento privado devuelve ReferenciaArchivo interna (no URL pública) y enlace temporal firmado
        var reloj = new RelojSistemaCaracas();
        var storage = new AlmacenamientoArchivosPrivadoAdapter(reloj);
        var referencia = await storage.GuardarAsync(new SolicitudGuardadoArchivo(
            Guid.NewGuid(), Guid.NewGuid(), "constancia.pdf", "application/pdf", [1, 2, 3, 4]));
        Assert.StartsWith("postulaciones/", referencia.RutaFirebase);
        Assert.True(storage.Contiene(referencia));

        var enlace = await storage.GenerarEnlaceTemporalAsync(referencia, TimeSpan.FromMinutes(5));
        Assert.Contains("sig=", enlace.UrlTemporal);
        Assert.True(enlace.ExpiraEnUtc > reloj.AhoraUtc);
    }

    // ── Helpers SQLite in-memory ─────────────────────────────────────────────

    private static async Task<Postulacion> SembrarPostulacionAsync(
        PostulacionEvaluacionDbContext db,
        string carrera = "Ingeniería Civil")
    {
        var postulante = Postulante.CrearDesdeRegistro(
            PostulanteId,
            new Cedula("V-12345678"),
            new Contacto("ana@ucab.edu.ve", "+584121234567"),
            AhoraUtc);
        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc,
            universidadId: UniversidadId,
            condicion: CondicionMatricula.Matriculado,
            carrera: carrera,
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc,
            ingresoFamiliar: 400m,
            monedaIngreso: "USD",
            composicionFamiliar: 4);

        var ciclo = CicloPostulacion.Crear(
            ProgramaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            documentos:
            [
                new DocumentoRequerido("Identificación", obligatorio: true),
                new DocumentoRequerido("Constancia de ingresos", obligatorio: true),
                new DocumentoRequerido("Carta de recomendación", obligatorio: false)
            ]);

        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraUtc);

        await db.Postulantes.AddAsync(postulante);
        await db.CiclosPostulacion.AddAsync(ciclo);
        await db.Postulaciones.AddAsync(postulacion);
        await db.SaveChangesAsync();

        return postulacion;
    }

    private sealed class ContextoSqlite : IAsyncDisposable
    {
        private readonly SqliteConnection _conexion;
        private readonly DbContextOptions<PostulacionEvaluacionDbContext> _options;
        public PostulacionEvaluacionDbContext Db { get; }

        public ContextoSqlite()
        {
            _conexion = new SqliteConnection("DataSource=:memory:");
            _conexion.Open();

            _options = new DbContextOptionsBuilder<PostulacionEvaluacionDbContext>()
                .UseSqlite(_conexion)
                .AddInterceptors(
                    new AppendOnlyRegistroDecisionInterceptor(),
                    new AppendOnlyAuditoriaAccesoDenegadoInterceptor())
                .Options;

            Db = new PostulacionEvaluacionDbContext(_options);
            Db.Database.EnsureCreated();
        }

        public PostulacionEvaluacionDbContext CrearOtroDbContext() => new(_options);

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _conexion.DisposeAsync();
        }
    }

    private static ContextoSqlite CrearContextoSqlite() => new();
}
