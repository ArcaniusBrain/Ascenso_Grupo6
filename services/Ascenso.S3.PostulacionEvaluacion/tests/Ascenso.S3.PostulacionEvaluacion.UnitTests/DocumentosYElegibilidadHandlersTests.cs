using System.Text;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class DocumentosYElegibilidadHandlersTests
{
    private static readonly Guid ProgramaIngenieriaId = Guid.Parse("11111111-1111-4111-8111-111111111101");
    private static readonly Guid ProgramaArtesId = Guid.Parse("11111111-1111-4111-8111-111111111102");
    private static readonly Guid UniversidadId = Guid.Parse("22222222-2222-4222-8222-222222222201");
    private static readonly Guid Postulante1Id = Guid.Parse("31111111-1111-4111-8111-111111111101");
    private static readonly Guid Postulante2Id = Guid.Parse("31111111-1111-4111-8111-111111111102");
    private static readonly Guid EvaluadorAsignadoId = Guid.Parse("41111111-1111-4111-8111-111111111101");
    private static readonly Guid EvaluadorNoAsignadoId = Guid.Parse("41111111-1111-4111-8111-111111111102");
    private static readonly Guid CoordinadorIngenieriaId = Guid.Parse("51111111-1111-4111-8111-111111111101");
    private static readonly Guid CoordinadorArtesId = Guid.Parse("51111111-1111-4111-8111-111111111102");
    private static readonly Guid SistemaId = Guid.Parse("99999999-9999-4999-8999-999999999999");
    private static readonly DateTimeOffset AhoraCaracas = new(2026, 10, 15, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas);

    // ── Doubles en memoria ───────────────────────────────────────────────────

    private sealed class RelojFijo(DateTimeOffset ahoraCaracas) : IRelojNegocio
    {
        public DateTimeOffset AhoraCaracas { get; set; } = ahoraCaracas;
        public DateTimeOffset AhoraUtc => AhoraCaracas.ToUniversalTime();
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class PostulacionRepoEnMemoria : IPostulacionRepository
    {
        public List<Postulacion> Postulaciones { get; } = [];
        public int Guardados { get; private set; }

        public Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken ct = default)
            => Task.FromResult(Postulaciones.FirstOrDefault(p => p.Id == postulacionId));

        public Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(Postulaciones.Where(p => p.PostulanteId == postulanteId).ToList());

        public Task<IReadOnlyList<Postulacion>> ListarPorProgramasAsync(
            IReadOnlyCollection<Guid>? programasPermitidos = null,
            Guid? evaluadorUsuarioId = null,
            Guid? cicloId = null,
            CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(Postulaciones);

        public Task<IReadOnlyList<Postulacion>> ListarRetiradasPorCicloAsync(Guid cicloId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>([]);

        public Task AgregarAsync(Postulacion postulacion, CancellationToken ct = default)
        {
            Postulaciones.Add(postulacion);
            return Task.CompletedTask;
        }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }
    }

    private sealed class CicloRepoEnMemoria : ICicloPostulacionRepository
    {
        public List<CicloPostulacion> Ciclos { get; } = [];

        public Task<CicloPostulacion?> ObtenerPorIdAsync(Guid cicloId, CancellationToken ct = default)
            => Task.FromResult(Ciclos.FirstOrDefault(c => c.Id == cicloId));

        public Task<IReadOnlyList<CicloPostulacion>> ListarAsync(
            Guid? programaId = null,
            string? codigoPeriodo = null,
            bool soloPublicados = false,
            IReadOnlyCollection<Guid>? programasPermitidos = null,
            CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<CicloPostulacion>>(Ciclos);

        public Task AgregarAsync(CicloPostulacion ciclo, CancellationToken ct = default)
        {
            Ciclos.Add(ciclo);
            return Task.CompletedTask;
        }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default) => Task.FromResult(1);
    }

    private sealed class AlmacenamientoEnMemoria : IAlmacenamientoArchivos
    {
        public bool SimularFallaGuardado { get; set; }
        public string? ReferenciaFija { get; set; }
        public List<ReferenciaArchivo> ReferenciasGuardadas { get; } = [];

        public Task<ReferenciaArchivo> GuardarAsync(SolicitudGuardadoArchivo solicitud, CancellationToken ct = default)
        {
            if (SimularFallaGuardado)
            {
                throw new IOException("Falla simulada de almacenamiento privado.");
            }

            var ruta = ReferenciaFija
                ?? $"postulaciones/{solicitud.PostulacionId}/documentos/{solicitud.DocumentoId}/{Guid.NewGuid():N}";
            var referencia = new ReferenciaArchivo(ruta);
            ReferenciasGuardadas.Add(referencia);
            return Task.FromResult(referencia);
        }

        public Task<EnlaceDescargaTemporal> GenerarEnlaceTemporalAsync(
            ReferenciaArchivo referencia,
            TimeSpan vigencia,
            CancellationToken ct = default)
        {
            var expira = AhoraCaracas.ToUniversalTime().Add(vigencia);
            return Task.FromResult(new EnlaceDescargaTemporal(
                UrlTemporal: $"https://storage.privado.ascenso.local/firmado/{Uri.EscapeDataString(referencia.RutaFirebase)}?token=temporal",
                ExpiraEnUtc: expira));
        }
    }

    private sealed class AuditoriaEnMemoria : IRegistroAuditoriaAccesoDenegado
    {
        public List<EntradaAuditoriaAccesoDenegado> Entradas { get; } = [];

        public Task RegistrarAsync(EntradaAuditoriaAccesoDenegado entrada, CancellationToken ct = default)
        {
            Entradas.Add(entrada);
            return Task.CompletedTask;
        }
    }

    private sealed class UnidadAtomicaEnMemoria : IUnidadAtomicaPostulacionEvaluacion
    {
        public List<RegistroDecision> Decisiones { get; } = [];

        public async Task<RegistroDecision> ConfirmarConDecisionAsync(
            Func<CancellationToken, Task<RegistroDecision>> ejecutarOperacion,
            CancellationToken ct = default)
        {
            var decision = await ejecutarOperacion(ct);
            Decisiones.Add(decision);
            return decision;
        }
    }

    private sealed class CatalogoS2Stub : IConsultorCatalogoS2
    {
        public ResumenProgramaS2? Programa { get; set; } = new(
            ProgramaIngenieriaId,
            "Becas Ingeniería",
            AlcancePrograma.Completo,
            PermiteAcumulacion: false,
            MontoPeriodo: 1000m,
            Moneda: "USD",
            UniversidadesPermitidas: [UniversidadId],
            CarrerasPermitidas: ["Ingeniería Civil", "Ingeniería Industrial"],
            Activo: true);

        public ResumenUniversidadS2? Universidad { get; set; } = new(
            UniversidadId,
            "UCAB",
            Activa: true,
            CarrerasHabilitadas: ["Ingeniería Civil", "Ingeniería Industrial", "Derecho"]);

        public Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default) => Task.FromResult(true);
        public Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult<DateOnly?>(null);
        public Task<ResumenProgramaS2?> ObtenerProgramaAsync(Guid programaId, CancellationToken ct = default)
            => Task.FromResult(Programa);
        public Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult(Universidad);
    }

    private sealed class FuenteAcademicaStub(PromedioCertificado? promedio = null) : IFuenteAcademicaS3
    {
        public PromedioCertificado? Promedio { get; set; } = promedio;

        public Task<PromedioCertificado?> ObtenerPromedioAsync(
            Guid postulanteId,
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default)
            => Task.FromResult(Promedio);
    }

    // ── HU-03.1: Listar, cargar y descargar documentos ───────────────────────

    [Fact]
    public async Task HU03_1_ListarDocumentos_Muestra_Faltantes_Y_Mensajes_Exactos_De_Completitud()
    {
        var (postulacion, _) = CrearPostulacionYCiclo();
        var repo = new PostulacionRepoEnMemoria();
        repo.Postulaciones.Add(postulacion);
        var auditoria = new AuditoriaEnMemoria();
        var reloj = new RelojFijo(AhoraCaracas);
        var almacenamiento = new AlmacenamientoEnMemoria();

        var listarHandler = new ListarDocumentosPostulacionHandler(
            repo, auditoria, reloj, NullLogger<ListarDocumentosPostulacionHandler>.Instance);
        var cargarHandler = new CargarDocumentoHandler(
            repo, almacenamiento, auditoria, reloj, NullLogger<CargarDocumentoHandler>.Instance);

        var titular = new ActorActual(Postulante1Id, PoliticaAutorizacionPostulaciones.RolPostulante);

        // Recién creada: todos faltantes
        var inicial = await listarHandler.Handle(new ListarDocumentosPostulacionQuery(titular, postulacion.Id), CancellationToken.None);
        Assert.False(inicial.Completa);
        Assert.Equal(2, inicial.FaltantesObligatorios.Count);
        Assert.All(inicial.Documentos, d => Assert.Equal(EstadoDocumentoCargado.Faltante, d.Estado));

        // Cargar 1 de 2 obligatorios -> mensaje exacto E3
        var docId = postulacion.Documentos.First(d => d.Nombre == "Identificación").Id;
        await cargarHandler.Handle(new CargarDocumentoCommand(
            titular, postulacion.Id, docId, "cedula.pdf", "application/pdf", Encoding.UTF8.GetBytes("PDF-1")), CancellationToken.None);

        var parcial = await listarHandler.Handle(new ListarDocumentosPostulacionQuery(titular, postulacion.Id), CancellationToken.None);
        Assert.False(parcial.Completa);
        Assert.Equal("Tu postulación está incompleta. Falta 1 documento obligatorio: Constancia de ingresos.", parcial.MensajeEstado);

        // Cargar 2do obligatorio (sin opcional) -> completa y EnVerificacion (E4)
        var docIngresosId = postulacion.Documentos.First(d => d.Nombre == "Constancia de ingresos").Id;
        var resCarga = await cargarHandler.Handle(new CargarDocumentoCommand(
            titular, postulacion.Id, docIngresosId, "ingresos.pdf", "application/pdf", Encoding.UTF8.GetBytes("PDF-2")), CancellationToken.None);

        Assert.True(resCarga.Completa);
        Assert.Equal(EstadoPostulacion.EnVerificacion, resCarga.EstadoPostulacion);
        Assert.Equal("Tu postulación está completa.", resCarga.MensajeEstado);
    }

    [Fact]
    public async Task HU03_1_E2_Falla_De_Almacenamiento_Mantiene_Faltante_Con_Mensaje_Exacto()
    {
        var (postulacion, _) = CrearPostulacionYCiclo();
        var repo = new PostulacionRepoEnMemoria();
        repo.Postulaciones.Add(postulacion);
        var almacenamiento = new AlmacenamientoEnMemoria { SimularFallaGuardado = true };
        var auditoria = new AuditoriaEnMemoria();
        var reloj = new RelojFijo(AhoraCaracas);

        var handler = new CargarDocumentoHandler(
            repo, almacenamiento, auditoria, reloj, NullLogger<CargarDocumentoHandler>.Instance);

        var titular = new ActorActual(Postulante1Id, PoliticaAutorizacionPostulaciones.RolPostulante);
        var doc = postulacion.Documentos.First(d => d.Nombre == "Identificación");

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new CargarDocumentoCommand(titular, postulacion.Id, doc.Id, "id.pdf", "application/pdf", [1, 2, 3]),
            CancellationToken.None));

        Assert.Equal("ERROR_ALMACENAMIENTO_DOCUMENTO", ex.Codigo);
        Assert.Equal("No pudimos guardar el documento. Intenta de nuevo.", ex.Message);
        Assert.Equal(EstadoDocumentoCargado.Faltante, doc.Estado);
        Assert.Equal(0, repo.Guardados);
    }

    [Fact]
    public async Task HU03_1_E7_E8_Autorizacion_Y_Auditoria_En_Listado_Y_Descarga_De_Documentos()
    {
        var (postulacion, _) = CrearPostulacionYCiclo();
        postulacion.AsignarEvaluador(EvaluadorAsignadoId);
        var doc = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        postulacion.CargarDocumento(
            doc.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            512,
            DateOnly.FromDateTime(AhoraCaracas.DateTime),
            AhoraCaracas.ToUniversalTime());

        var repo = new PostulacionRepoEnMemoria();
        repo.Postulaciones.Add(postulacion);
        var almacenamiento = new AlmacenamientoEnMemoria();
        var auditoria = new AuditoriaEnMemoria();
        var reloj = new RelojFijo(AhoraCaracas);

        var listarHandler = new ListarDocumentosPostulacionHandler(
            repo, auditoria, reloj, NullLogger<ListarDocumentosPostulacionHandler>.Instance);
        var descargarHandler = new ObtenerEnlaceDescargaDocumentoHandler(
            repo, almacenamiento, auditoria, reloj, NullLogger<ObtenerEnlaceDescargaDocumentoHandler>.Instance);

        // Titular, coordinador del programa y evaluador asignado pueden descargar
        var titular = new ActorActual(Postulante1Id, PoliticaAutorizacionPostulaciones.RolPostulante);
        var coord = new ActorActual(CoordinadorIngenieriaId, PoliticaAutorizacionCiclos.RolCoordinador, [ProgramaIngenieriaId]);
        var evalAsignado = new ActorActual(EvaluadorAsignadoId, PoliticaAutorizacionPostulaciones.RolEvaluador);

        var enlaceTitular = await descargarHandler.Handle(new ObtenerEnlaceDescargaDocumentoQuery(titular, postulacion.Id, doc.Id), CancellationToken.None);
        var enlaceCoord = await descargarHandler.Handle(new ObtenerEnlaceDescargaDocumentoQuery(coord, postulacion.Id, doc.Id), CancellationToken.None);
        var enlaceEval = await descargarHandler.Handle(new ObtenerEnlaceDescargaDocumentoQuery(evalAsignado, postulacion.Id, doc.Id), CancellationToken.None);

        Assert.NotEmpty(enlaceTitular.UrlTemporal);
        Assert.NotEmpty(enlaceCoord.UrlTemporal);
        Assert.NotEmpty(enlaceEval.UrlTemporal);
        Assert.Empty(auditoria.Entradas);

        // Otro postulante bloqueado con auditoría
        var otroPostulante = new ActorActual(Postulante2Id, PoliticaAutorizacionPostulaciones.RolPostulante);
        var exOtro = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            descargarHandler.Handle(new ObtenerEnlaceDescargaDocumentoQuery(otroPostulante, postulacion.Id, doc.Id), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_POSTULACION", exOtro.Codigo);

        // Evaluador NO asignado bloqueado con auditoría en listar y descargar (HU-03.1 E8)
        var evalNoAsignado = new ActorActual(EvaluadorNoAsignadoId, PoliticaAutorizacionPostulaciones.RolEvaluador);
        var exListar = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            listarHandler.Handle(new ListarDocumentosPostulacionQuery(evalNoAsignado, postulacion.Id), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_DOCUMENTOS", exListar.Codigo);

        var exDescarga = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            descargarHandler.Handle(new ObtenerEnlaceDescargaDocumentoQuery(evalNoAsignado, postulacion.Id, doc.Id), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_DOCUMENTOS", exDescarga.Codigo);

        Assert.Equal(3, auditoria.Entradas.Count);
        Assert.Contains(auditoria.Entradas, e => e.ActorUsuarioId == EvaluadorNoAsignadoId && e.Accion == "LISTAR_DOCUMENTOS");
        Assert.Contains(auditoria.Entradas, e => e.ActorUsuarioId == EvaluadorNoAsignadoId && e.Accion == "DESCARGAR_DOCUMENTO");
    }

    // ── HU-03.2: Rechazo de documento ────────────────────────────────────────

    [Fact]
    public async Task HU03_2_RechazarDocumento_Registra_Decision_Inmutable_Y_Bloquea_Actores_No_Autorizados()
    {
        var (postulacion, _) = CrearPostulacionYCiclo();
        var doc = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        postulacion.CargarDocumento(
            doc.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            512,
            DateOnly.FromDateTime(AhoraCaracas.DateTime),
            AhoraCaracas.ToUniversalTime());

        var repo = new PostulacionRepoEnMemoria();
        repo.Postulaciones.Add(postulacion);
        var unidad = new UnidadAtomicaEnMemoria();
        var reloj = new RelojFijo(AhoraCaracas);

        var handler = new RechazarDocumentoHandler(repo, unidad, reloj);

        // Postulante no puede rechazar su propio documento
        var titular = new ActorActual(Postulante1Id, PoliticaAutorizacionPostulaciones.RolPostulante);
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new RechazarDocumentoCommand(titular, postulacion.Id, doc.Id, "Intento", new DateOnly(2026, 10, 20)),
            CancellationToken.None));

        // Coordinador de otro programa no puede rechazar
        var coordArtes = new ActorActual(CoordinadorArtesId, PoliticaAutorizacionCiclos.RolCoordinador, [ProgramaArtesId]);
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new RechazarDocumentoCommand(coordArtes, postulacion.Id, doc.Id, "Intento ajeno", new DateOnly(2026, 10, 20)),
            CancellationToken.None));

        // Coordinador del programa rechaza exitosamente
        var coordIng = new ActorActual(CoordinadorIngenieriaId, PoliticaAutorizacionCiclos.RolCoordinador, [ProgramaIngenieriaId]);
        var res = await handler.Handle(
            new RechazarDocumentoCommand(coordIng, postulacion.Id, doc.Id, "Documento ilegible", new DateOnly(2026, 10, 20)),
            CancellationToken.None);

        Assert.Equal(EstadoDocumentoCargado.Rechazado, res.Documento.Estado);
        Assert.Equal("Documento ilegible", res.Documento.MotivoRechazo);
        Assert.Equal(new DateOnly(2026, 10, 20), res.Documento.FechaLimiteResubida);

        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.DOCUMENTO_RECHAZADO, decision.Tipo);
        Assert.Equal("Documento ilegible", decision.Justificacion.Texto);
        Assert.NotNull(decision.DatosJson);
        Assert.Contains("2026-10-20", decision.DatosJson);
    }

    // ── HU-04.1: Verificación de elegibilidad ────────────────────────────────

    [Fact]
    public async Task HU04_1_VerificarElegibilidad_API_Elegible_Manual_NoElegible_Y_Promedio_Ausente()
    {
        var (postulacion, ciclo) = CrearPostulacionYCiclo(
            carrera: "Ingeniería Civil",
            criterios: [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")]);

        // Completar documentos para llegar a EnVerificacion
        CompletarDocumentos(postulacion);

        var repo = new PostulacionRepoEnMemoria();
        repo.Postulaciones.Add(postulacion);
        var cicloRepo = new CicloRepoEnMemoria();
        cicloRepo.Ciclos.Add(ciclo);
        var catalogo = new CatalogoS2Stub();
        var fuente = new FuenteAcademicaStub(promedio: null);
        var unidad = new UnidadAtomicaEnMemoria();
        var reloj = new RelojFijo(AhoraCaracas);

        var handler = new VerificarElegibilidadHandler(repo, cicloRepo, catalogo, fuente, unidad, reloj);
        var sistema = new ActorActual(SistemaId, PoliticaAutorizacionPostulaciones.RolSistema);

        // 1. Promedio ausente -> mantiene EnVerificacion sin registrar NO_ELEGIBLE
        var pendiente = await handler.Handle(new VerificarElegibilidadCommand(sistema, postulacion.Id), CancellationToken.None);
        Assert.True(pendiente.PendientePromedio);
        Assert.Equal(EstadoPostulacion.EnVerificacion, pendiente.Estado);
        Assert.Empty(unidad.Decisiones);

        // 2. Promedio API >= 14 -> EnEvaluacion con trazabilidad API_UNIVERSIDAD
        fuente.Promedio = new PromedioCertificado(new Promedio(16m), ViaDatosAcademicos.API_UNIVERSIDAD, "API-UCAB", AhoraCaracas.ToUniversalTime());
        var elegible = await handler.Handle(new VerificarElegibilidadCommand(sistema, postulacion.Id), CancellationToken.None);
        Assert.True(elegible.Elegible);
        Assert.Equal(EstadoPostulacion.EnEvaluacion, elegible.Estado);
        Assert.Null(elegible.MotivoNoElegibilidad);
        Assert.Equal(ViaDatosAcademicos.API_UNIVERSIDAD, elegible.ViaEntradaPromedio);
        Assert.Equal("API-UCAB", elegible.OrigenPromedio);

        // 3. Otra postulación con promedio manual 12 -> NoElegible con decisión atómica y via_entrada REGISTRO_MANUAL
        var (postManual, ciclo2) = CrearPostulacionYCiclo(
            carrera: "Ingeniería Civil",
            criterios: [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")]);
        CompletarDocumentos(postManual);
        repo.Postulaciones.Add(postManual);
        cicloRepo.Ciclos.Add(ciclo2);
        fuente.Promedio = new PromedioCertificado(new Promedio(12m), ViaDatosAcademicos.REGISTRO_MANUAL, "Registro manual Coordinación", AhoraCaracas.ToUniversalTime());

        var noElegible = await handler.Handle(new VerificarElegibilidadCommand(sistema, postManual.Id), CancellationToken.None);
        Assert.False(noElegible.Elegible);
        Assert.Equal(EstadoPostulacion.NoElegible, noElegible.Estado);
        Assert.Equal(ViaDatosAcademicos.REGISTRO_MANUAL, noElegible.ViaEntradaPromedio);

        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.NO_ELEGIBLE, decision.Tipo);
        Assert.True(decision.Actor.EsSistema);
        Assert.Equal("VerificadorElegibilidad", decision.Actor.Rol);
        using var json = JsonDocument.Parse(decision.DatosJson!);
        Assert.Equal("REGISTRO_MANUAL", json.RootElement.GetProperty("via_entrada").GetString());
    }

    [Fact]
    public async Task HU04_1_VerificarElegibilidad_Bloquea_Incompleta_Y_Actores_Sin_Permiso()
    {
        var (postulacion, ciclo) = CrearPostulacionYCiclo();
        var repo = new PostulacionRepoEnMemoria();
        repo.Postulaciones.Add(postulacion);
        var cicloRepo = new CicloRepoEnMemoria();
        cicloRepo.Ciclos.Add(ciclo);

        var handler = new VerificarElegibilidadHandler(
            repo, cicloRepo, new CatalogoS2Stub(), new FuenteAcademicaStub(), new UnidadAtomicaEnMemoria(), new RelojFijo(AhoraCaracas));

        var coordArtes = new ActorActual(CoordinadorArtesId, PoliticaAutorizacionCiclos.RolCoordinador, [ProgramaArtesId]);
        var exPermiso = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new VerificarElegibilidadCommand(coordArtes, postulacion.Id), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_VERIFICACION", exPermiso.Codigo);

        var coordIng = new ActorActual(CoordinadorIngenieriaId, PoliticaAutorizacionCiclos.RolCoordinador, [ProgramaIngenieriaId]);
        var exIncompleta = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new VerificarElegibilidadCommand(coordIng, postulacion.Id), CancellationToken.None));
        Assert.Equal("POSTULACION_INCOMPLETA", exIncompleta.Codigo);
        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
    }

    // ── HU-04.2: Anulación de NoElegible y visibilidad de motivo ─────────────

    [Fact]
    public async Task HU04_2_AnularNoElegible_Solo_Coordinador_Del_Programa_Registra_Decision_Y_Oculta_Motivo_Tras_Anular()
    {
        var (postulacion, _) = CrearPostulacionYCiclo(carrera: "Derecho");
        CompletarDocumentos(postulacion);
        postulacion.RegistrarVerificacion(
            ResultadoVerificacionElegibilidad.NoElegible(
                new MotivoNoElegibilidad(
                [
                    new DetalleIncumplimientoElegibilidad(
                        VerificadorElegibilidad.CodigoCarreraNoElegible,
                        VerificadorElegibilidad.ConstruirMensajeCarreraNoElegible("Derecho"))
                ])),
            AhoraCaracas.ToUniversalTime());

        var repo = new PostulacionRepoEnMemoria();
        repo.Postulaciones.Add(postulacion);
        var unidad = new UnidadAtomicaEnMemoria();
        var auditoria = new AuditoriaEnMemoria();
        var reloj = new RelojFijo(AhoraCaracas);

        var detalleHandler = new ObtenerPostulacionDetalleHandler(
            repo, auditoria, reloj, NullLogger<ObtenerPostulacionDetalleHandler>.Instance);
        var anularHandler = new AnularNoElegibleHandler(repo, unidad, reloj);

        // Titular ve el motivo cuando está NoElegible
        var titular = new ActorActual(Postulante1Id, PoliticaAutorizacionPostulaciones.RolPostulante);
        var detalleAntes = await detalleHandler.Handle(new ObtenerPostulacionDetalleQuery(titular, postulacion.Id), CancellationToken.None);
        Assert.Equal("La carrera Derecho no está entre las carreras elegibles de esta convocatoria.", detalleAntes.MotivoNoElegibilidad?.Resumen);

        // Evaluador y coordinador de otro programa bloqueados
        var eval = new ActorActual(EvaluadorAsignadoId, PoliticaAutorizacionPostulaciones.RolEvaluador);
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() => anularHandler.Handle(
            new AnularNoElegibleCommand(eval, postulacion.Id, "Intento evaluador"), CancellationToken.None));

        var coordArtes = new ActorActual(CoordinadorArtesId, PoliticaAutorizacionCiclos.RolCoordinador, [ProgramaArtesId]);
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() => anularHandler.Handle(
            new AnularNoElegibleCommand(coordArtes, postulacion.Id, "Intento otro programa"), CancellationToken.None));

        // Coordinador del programa anula con justificación
        var coordIng = new ActorActual(CoordinadorIngenieriaId, PoliticaAutorizacionCiclos.RolCoordinador, [ProgramaIngenieriaId]);
        var res = await anularHandler.Handle(
            new AnularNoElegibleCommand(coordIng, postulacion.Id, "Cambio de carrera aprobado por su universidad"),
            CancellationToken.None);

        Assert.Equal(EstadoPostulacion.EnEvaluacion, res.Estado);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.ANULACION_NO_ELEGIBLE, decision.Tipo);
        Assert.Equal("Cambio de carrera aprobado por su universidad", decision.Justificacion.Texto);
        Assert.Equal(CoordinadorIngenieriaId, decision.Actor.UsuarioId);

        // En EnEvaluacion ya no expone motivo de no elegibilidad
        var detalleDespues = await detalleHandler.Handle(new ObtenerPostulacionDetalleQuery(titular, postulacion.Id), CancellationToken.None);
        Assert.Equal(EstadoPostulacion.EnEvaluacion, detalleDespues.Estado);
        Assert.Null(detalleDespues.MotivoNoElegibilidad);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static (Postulacion Postulacion, CicloPostulacion Ciclo) CrearPostulacionYCiclo(
        string carrera = "Ingeniería Civil",
        IEnumerable<CriterioElegibilidad>? criterios = null)
    {
        var postulante = Postulante.CrearDesdeRegistro(
            Postulante1Id,
            new Cedula("V-12345678"),
            new Contacto("ana@ucab.edu.ve", "+584121234567"),
            AhoraCaracas.ToUniversalTime());
        postulante.ActualizarSeccionPersonalAcademica(
            AhoraCaracas.ToUniversalTime(),
            universidadId: UniversidadId,
            condicion: CondicionMatricula.Matriculado,
            carrera: carrera,
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            AhoraCaracas.ToUniversalTime(),
            ingresoFamiliar: 400m,
            monedaIngreso: "USD",
            composicionFamiliar: 4);

        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            criterios: criterios,
            documentos:
            [
                new DocumentoRequerido("Identificación", obligatorio: true),
                new DocumentoRequerido("Constancia de ingresos", obligatorio: true),
                new DocumentoRequerido("Carta de recomendación", obligatorio: false)
            ]);

        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraCaracas.ToUniversalTime());
        return (postulacion, ciclo);
    }

    private static void CompletarDocumentos(Postulacion postulacion)
    {
        foreach (var doc in postulacion.Documentos.Where(d => d.Obligatorio).ToList())
        {
            postulacion.CargarDocumento(
                doc.Id,
                new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc.Id}/archivo.pdf"),
                $"{doc.Nombre}.pdf",
                "application/pdf",
                1024,
                DateOnly.FromDateTime(AhoraCaracas.DateTime),
                AhoraCaracas.ToUniversalTime());
        }
    }
}
