using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.S3.PostulacionEvaluacion.Api.Endpoints;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Academico;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Almacenamiento;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed class DocumentosYElegibilidadApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CrearJsonOptions();

    private static JsonSerializerOptions CrearJsonOptions()
    {
        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        opts.Converters.Add(new JsonStringEnumConverter());
        return opts;
    }

    [Fact]
    public async Task HU03_1_Carga_Completitud_Falla_Almacenamiento_Descarga_Y_Auditoria_Evaluador_No_Asignado()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 15, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas));
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var otroPostulanteId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var evaluadorAsignadoId = Guid.NewGuid();
        var evaluadorNoAsignadoId = Guid.NewGuid();

        await using var factory = new DocumentosApiFactory(reloj, programaId, universidadId);
        using var client = factory.CreateClient();

        var postulacion = await SembrarPostulacionAsync(
            factory, postulanteId, programaId, universidadId, "Ingeniería Civil", evaluadorAsignadoId: evaluadorAsignadoId);

        var docIdentificacion = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        var docIngresos = postulacion.Documentos.First(d => d.Nombre == "Constancia de ingresos");

        // HU-03.1 E6: recién creada muestra todos los documentos como faltantes
        var respInicial = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/postulaciones/{postulacion.Id}/documentos",
            "POSTULANTE",
            postulanteId));
        Assert.Equal(HttpStatusCode.OK, respInicial.StatusCode);
        var listaInicial = (await respInicial.Content.ReadFromJsonAsync<ListaDocumentosPostulacionDto>(JsonOptions))!;
        Assert.False(listaInicial.Completa);
        Assert.All(listaInicial.Documentos, d => Assert.Equal(EstadoDocumentoCargado.Faltante, d.Estado));

        // HU-03.1 E2: falla al guardar mantiene documento faltante y devuelve 503 con mensaje literal
        factory.Almacenamiento.SimularFallaGuardado = true;
        var respFalla = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{docIdentificacion.Id}/cargar",
            "POSTULANTE",
            postulanteId,
            body: new CargarDocumentoRequest("cedula.pdf", "application/pdf", Convert.ToBase64String(Encoding.UTF8.GetBytes("PDF-1")))));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, respFalla.StatusCode);
        Assert.Contains("No pudimos guardar el documento. Intenta de nuevo.", await respFalla.Content.ReadAsStringAsync());
        factory.Almacenamiento.SimularFallaGuardado = false;

        // HU-03.1 E1 + E3: cargar 1 de 2 obligatorios -> incompleta con mensaje exacto
        var respCarga1 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{docIdentificacion.Id}/cargar",
            "POSTULANTE",
            postulanteId,
            body: new CargarDocumentoRequest("cedula.pdf", "application/pdf", Convert.ToBase64String(Encoding.UTF8.GetBytes("PDF-1")))));
        Assert.Equal(HttpStatusCode.OK, respCarga1.StatusCode);
        var carga1 = (await respCarga1.Content.ReadFromJsonAsync<CargaDocumentoResultadoDto>(JsonOptions))!;
        Assert.Equal(EstadoPostulacion.Recibida, carga1.EstadoPostulacion);
        Assert.Equal("Tu postulación está incompleta. Falta 1 documento obligatorio: Constancia de ingresos.", carga1.MensajeEstado);

        // HU-03.1 descarga autorizada mediante enlace temporal (titular, coordinador, evaluador asignado)
        foreach (var (rol, uid, progs) in new[]
        {
            ("POSTULANTE", postulanteId, (Guid[]?)null),
            ("COORDINADOR", coordinadorId, new[] { programaId }),
            ("EVALUADOR", evaluadorAsignadoId, (Guid[]?)null)
        })
        {
            var respDesc = await client.SendAsync(CrearSolicitud(
                HttpMethod.Get,
                $"/api/v1/postulaciones/{postulacion.Id}/documentos/{docIdentificacion.Id}/descarga",
                rol,
                uid,
                programasAsignados: progs));
            Assert.Equal(HttpStatusCode.OK, respDesc.StatusCode);
            var enlace = (await respDesc.Content.ReadFromJsonAsync<EnlaceDescargaDocumentoDto>(JsonOptions))!;
            Assert.NotEmpty(enlace.UrlTemporal);
            Assert.True(enlace.ExpiraEnUtc > reloj.AhoraUtc);
        }

        // HU-03.1 aislamiento horizontal entre postulantes -> 403
        var respOtroPost = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/postulaciones/{postulacion.Id}/documentos",
            "POSTULANTE",
            otroPostulanteId));
        Assert.Equal(HttpStatusCode.Forbidden, respOtroPost.StatusCode);

        // HU-03.1 E8: evaluador no asignado bloqueado con 403 y auditoría en auditoria_accesos_denegados
        var respEvalNoAsig = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{docIdentificacion.Id}/descarga",
            "EVALUADOR",
            evaluadorNoAsignadoId));
        Assert.Equal(HttpStatusCode.Forbidden, respEvalNoAsig.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var audit = await db.AuditoriaAccesosDenegados
                .Where(a => a.ActorUsuarioId == evaluadorNoAsignadoId && a.Accion == "DESCARGAR_DOCUMENTO")
                .ToListAsync();
            Assert.Single(audit);
        }

        // HU-03.1 E4: cargar 2do obligatorio sin cargar opcional -> completa y EnVerificacion
        var respCarga2 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{docIngresos.Id}/cargar",
            "POSTULANTE",
            postulanteId,
            body: new CargarDocumentoRequest("ingresos.pdf", "application/pdf", Convert.ToBase64String(Encoding.UTF8.GetBytes("PDF-2")))));
        Assert.Equal(HttpStatusCode.OK, respCarga2.StatusCode);
        var carga2 = (await respCarga2.Content.ReadFromJsonAsync<CargaDocumentoResultadoDto>(JsonOptions))!;
        Assert.True(carga2.Completa);
        Assert.Equal(EstadoPostulacion.EnVerificacion, carga2.EstadoPostulacion);
        Assert.Equal("Tu postulación está completa.", carga2.MensajeEstado);
    }

    [Fact]
    public async Task HU03_2_Rechazo_Autorizacion_Motivo_Obligatorio_Y_Resubida_UTC4_2330_Vs_0010()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 15, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas));
        var programaId = Guid.NewGuid();
        var otroProgramaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var coordinadorAjenoId = Guid.NewGuid();

        await using var factory = new DocumentosApiFactory(reloj, programaId, universidadId);
        using var client = factory.CreateClient();

        // Dos postulaciones para probar 00:10 vencida y 23:30 aceptada
        var postA = await SembrarPostulacionAsync(factory, postulanteId, programaId, universidadId, "Ingeniería Civil");
        var docA1 = postA.Documentos.First(d => d.Nombre == "Identificación");
        var docA2 = postA.Documentos.First(d => d.Nombre == "Constancia de ingresos");

        await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA1.Id}/cargar",
            "POSTULANTE",
            postulanteId,
            body: new CargarDocumentoRequest("id.pdf", "application/pdf", Convert.ToBase64String([1, 2, 3]))));

        // Postulante no puede rechazar su propio documento -> 403
        var respPostRech = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA1.Id}/rechazar",
            "POSTULANTE",
            postulanteId,
            body: new RechazarDocumentoRequest("Auto rechazo", new DateOnly(2026, 10, 20))));
        Assert.Equal(HttpStatusCode.Forbidden, respPostRech.StatusCode);

        // Coordinador de otro programa -> 403
        var respCoordAjeno = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA1.Id}/rechazar",
            "COORDINADOR",
            coordinadorAjenoId,
            programasAsignados: [otroProgramaId],
            body: new RechazarDocumentoRequest("Ajeno", new DateOnly(2026, 10, 20))));
        Assert.Equal(HttpStatusCode.Forbidden, respCoordAjeno.StatusCode);

        // Rechazo sin motivo -> 400 con mensaje exacto
        var respSinMotivo = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA1.Id}/rechazar",
            "COORDINADOR",
            coordinadorId,
            programasAsignados: [programaId],
            body: new RechazarDocumentoRequest("   ", new DateOnly(2026, 10, 20))));
        Assert.Equal(HttpStatusCode.BadRequest, respSinMotivo.StatusCode);
        Assert.Contains("Indica el motivo del rechazo.", await respSinMotivo.Content.ReadAsStringAsync());

        // Rechazo exitoso con motivo y fecha límite 2026-10-20 -> 200 + RegistroDecision DOCUMENTO_RECHAZADO
        var respRechazo = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA1.Id}/rechazar",
            "COORDINADOR",
            coordinadorId,
            programasAsignados: [programaId],
            body: new RechazarDocumentoRequest("Documento ilegible", new DateOnly(2026, 10, 20))));
        Assert.Equal(HttpStatusCode.OK, respRechazo.StatusCode);

        // Cargar el segundo documento obligatorio para que solo falte docA1
        await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA2.Id}/cargar",
            "POSTULANTE",
            postulanteId,
            body: new CargarDocumentoRequest("ingresos.pdf", "application/pdf", Convert.ToBase64String([4, 5, 6]))));

        // 00:10 UTC-4 del 21 de octubre de 2026 -> rechazada con mensaje exacto
        reloj.Establecer(new DateTimeOffset(2026, 10, 21, 0, 10, 0, RelojSistemaCaracas.DesfaseCaracas));
        var respVencida = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA1.Id}/cargar",
            "POSTULANTE",
            postulanteId,
            body: new CargarDocumentoRequest("id-tarde.pdf", "application/pdf", Convert.ToBase64String([7, 8, 9]))));
        Assert.Equal(HttpStatusCode.Conflict, respVencida.StatusCode);
        Assert.Contains("La fecha límite para volver a subir este documento venció el 20 de octubre de 2026.", await respVencida.Content.ReadAsStringAsync());

        // 23:30 UTC-4 del 20 de octubre de 2026 -> aceptada (R20) y completa postulación -> EnVerificacion
        reloj.Establecer(new DateTimeOffset(2026, 10, 20, 23, 30, 0, RelojSistemaCaracas.DesfaseCaracas));
        var respATiempo = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postA.Id}/documentos/{docA1.Id}/cargar",
            "POSTULANTE",
            postulanteId,
            body: new CargarDocumentoRequest("id-nitido.pdf", "application/pdf", Convert.ToBase64String([9, 9, 9]))));
        Assert.Equal(HttpStatusCode.OK, respATiempo.StatusCode);
        var resATiempo = (await respATiempo.Content.ReadFromJsonAsync<CargaDocumentoResultadoDto>(JsonOptions))!;
        Assert.Equal(EstadoPostulacion.EnVerificacion, resATiempo.EstadoPostulacion);
        Assert.True(resATiempo.Completa);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var decisiones = await db.Set<RegistroDecision>()
            .Where(d => d.Tipo == TipoDecision.DOCUMENTO_RECHAZADO)
            .ToListAsync();
        Assert.Single(decisiones);
    }

    [Fact]
    public async Task HU04_1_Y_HU04_2_Verificacion_Elegibilidad_API_Manual_Ausente_Y_Anulacion_NoElegible()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 15, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas));
        var programaId = Guid.NewGuid();
        var otroProgramaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var coordinadorAjenoId = Guid.NewGuid();
        var evaluadorId = Guid.NewGuid();
        var sistemaId = Guid.NewGuid();

        await using var factory = new DocumentosApiFactory(reloj, programaId, universidadId);
        using var client = factory.CreateClient();

        // 1. Postulación incompleta en Recibida -> 409 POSTULACION_INCOMPLETA
        var postulanteIncompleto = Guid.NewGuid();
        var postIncompleta = await SembrarPostulacionAsync(factory, postulanteIncompleto, programaId, universidadId, "Ingeniería Civil");
        var respIncompleta = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postIncompleta.Id}/verificar",
            "SISTEMA",
            sistemaId));
        Assert.Equal(HttpStatusCode.Conflict, respIncompleta.StatusCode);
        Assert.Contains("POSTULACION_INCOMPLETA", await respIncompleta.Content.ReadAsStringAsync());

        // 2. Ciclo sin documentos obligatorios en Recibida -> IniciarVerificacionSiCompleta + verifica elegible con promedio API > manual
        var postulanteApi = Guid.NewGuid();
        var postSinObligatorios = await SembrarPostulacionAsync(
            factory, postulanteApi, programaId, universidadId, "Ingeniería Civil",
            criterios: [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")],
            sinObligatorios: true);

        // Primero promedio ausente -> mantiene EnVerificacion
        var respPendiente = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postSinObligatorios.Id}/verificar",
            "SISTEMA",
            sistemaId));
        Assert.Equal(HttpStatusCode.OK, respPendiente.StatusCode);
        var dtoPendiente = (await respPendiente.Content.ReadFromJsonAsync<VerificacionElegibilidadResultadoDto>(JsonOptions))!;
        Assert.True(dtoPendiente.PendientePromedio);
        Assert.Equal(EstadoPostulacion.EnVerificacion, dtoPendiente.Estado);

        // Registrar manual 10 y API 16 -> prevalece API (R35) -> EnEvaluacion
        factory.FuenteAcademica.RegistrarPromedioManual(postulanteApi, universidadId, "2026-2", 10m, "Manual", reloj.AhoraUtc);
        factory.FuenteAcademica.RegistrarPromedioApi(postulanteApi, universidadId, "2026-2", 16m, "API-UCAB", reloj.AhoraUtc);

        var respApi = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postSinObligatorios.Id}/verificar",
            "SISTEMA",
            sistemaId));
        Assert.Equal(HttpStatusCode.OK, respApi.StatusCode);
        var dtoApi = (await respApi.Content.ReadFromJsonAsync<VerificacionElegibilidadResultadoDto>(JsonOptions))!;
        Assert.True(dtoApi.Elegible);
        Assert.Equal(EstadoPostulacion.EnEvaluacion, dtoApi.Estado);
        Assert.Equal(ViaDatosAcademicos.API_UNIVERSIDAD, dtoApi.ViaEntradaPromedio);
        Assert.Null(dtoApi.MotivoNoElegibilidad);

        // 3. Postulación con carrera "Derecho" + promedio manual 12 -> NoElegible con mensaje exacto y aislamiento horizontal
        var postulanteDerecho = Guid.NewGuid();
        var otroPostulante = Guid.NewGuid();
        var postDerecho = await SembrarPostulacionAsync(
            factory, postulanteDerecho, programaId, universidadId, "Derecho",
            criterios: [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")],
            sinObligatorios: true);
        factory.FuenteAcademica.RegistrarPromedioManual(postulanteDerecho, universidadId, "2026-2", 12m, "Registro manual Coordinación", reloj.AhoraUtc);

        var respNoElegible = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postDerecho.Id}/verificar",
            "COORDINADOR",
            coordinadorId,
            programasAsignados: [programaId]));
        Assert.Equal(HttpStatusCode.OK, respNoElegible.StatusCode);
        var dtoNoElegible = (await respNoElegible.Content.ReadFromJsonAsync<VerificacionElegibilidadResultadoDto>(JsonOptions))!;
        Assert.False(dtoNoElegible.Elegible);
        Assert.Equal(EstadoPostulacion.NoElegible, dtoNoElegible.Estado);
        Assert.Equal(ViaDatosAcademicos.REGISTRO_MANUAL, dtoNoElegible.ViaEntradaPromedio);
        Assert.Contains(
            "La carrera Derecho no está entre las carreras elegibles de esta convocatoria.",
            dtoNoElegible.MotivoNoElegibilidad!.CriteriosIncumplidos);

        // Aislamiento horizontal del motivo
        var respOtroVer = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/postulaciones/{postDerecho.Id}",
            "POSTULANTE",
            otroPostulante));
        Assert.Equal(HttpStatusCode.Forbidden, respOtroVer.StatusCode);

        // 4. HU-04.2: Anulación de NoElegible
        // Sin justificación -> 400 con mensaje exacto
        var respSinJust = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postDerecho.Id}/anular-no-elegible",
            "COORDINADOR",
            coordinadorId,
            programasAsignados: [programaId],
            body: new AnularNoElegibleRequest("   ")));
        Assert.Equal(HttpStatusCode.BadRequest, respSinJust.StatusCode);
        Assert.Contains("Indica la justificación para anular este resultado.", await respSinJust.Content.ReadAsStringAsync());

        // Evaluador y coordinador de otro programa bloqueados -> 403
        var respEval = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postDerecho.Id}/anular-no-elegible",
            "EVALUADOR",
            evaluadorId,
            body: new AnularNoElegibleRequest("Intento evaluador")));
        Assert.Equal(HttpStatusCode.Forbidden, respEval.StatusCode);

        var respCoordAjeno = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postDerecho.Id}/anular-no-elegible",
            "COORDINADOR",
            coordinadorAjenoId,
            programasAsignados: [otroProgramaId],
            body: new AnularNoElegibleRequest("Intento otro programa")));
        Assert.Equal(HttpStatusCode.Forbidden, respCoordAjeno.StatusCode);

        // Coordinador del programa anula -> 200 EnEvaluacion + ANULACION_NO_ELEGIBLE
        var respAnular = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postDerecho.Id}/anular-no-elegible",
            "COORDINADOR",
            coordinadorId,
            programasAsignados: [programaId],
            body: new AnularNoElegibleRequest("Cambio de carrera aprobado por su universidad")));
        Assert.Equal(HttpStatusCode.OK, respAnular.StatusCode);
        var dtoAnular = (await respAnular.Content.ReadFromJsonAsync<AnulacionNoElegibleResultadoDto>(JsonOptions))!;
        Assert.Equal(EstadoPostulacion.EnEvaluacion, dtoAnular.Estado);

        // Doble anulación bloqueada -> 409
        var respDoble = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postDerecho.Id}/anular-no-elegible",
            "COORDINADOR",
            coordinadorId,
            programasAsignados: [programaId],
            body: new AnularNoElegibleRequest("Segundo intento")));
        Assert.Equal(HttpStatusCode.Conflict, respDoble.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        Assert.Single(await db.Set<RegistroDecision>().Where(d => d.Tipo == TipoDecision.NO_ELEGIBLE).ToListAsync());
        Assert.Single(await db.Set<RegistroDecision>().Where(d => d.Tipo == TipoDecision.ANULACION_NO_ELEGIBLE).ToListAsync());
    }

    // ── Helpers y Factory ────────────────────────────────────────────────────

    private static HttpRequestMessage CrearSolicitud(
        HttpMethod method,
        string ruta,
        string rol,
        Guid usuarioId,
        Guid[]? programasAsignados = null,
        object? body = null)
    {
        var req = new HttpRequestMessage(method, ruta);
        req.Headers.Add("X-Actor-Usuario-Id", usuarioId.ToString());
        req.Headers.Add("X-Actor-Rol", rol);
        if (programasAsignados is { Length: > 0 })
        {
            req.Headers.Add("X-Actor-Programas", string.Join(",", programasAsignados));
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body, options: JsonOptions);
        }

        CiclosPostulacionApiTests.FirmarExpediente(req);
        return req;
    }

    private static async Task<Postulacion> SembrarPostulacionAsync(
        DocumentosApiFactory factory,
        Guid postulanteId,
        Guid programaId,
        Guid universidadId,
        string carrera,
        IEnumerable<CriterioElegibilidad>? criterios = null,
        Guid? evaluadorAsignadoId = null,
        bool sinObligatorios = false)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();

        var cedulaNumero = $"V-{Random.Shared.Next(10_000_000, 29_999_999)}";
        var postulante = Postulante.CrearDesdeRegistro(
            postulanteId,
            new Cedula(cedulaNumero),
            new Contacto($"{postulanteId:N}@ucab.edu.ve", "+584121234567"),
            factory.Reloj.AhoraUtc);
        postulante.ActualizarSeccionPersonalAcademica(
            factory.Reloj.AhoraUtc,
            universidadId: universidadId,
            condicion: CondicionMatricula.Matriculado,
            carrera: carrera,
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            factory.Reloj.AhoraUtc,
            ingresoFamiliar: 400m,
            monedaIngreso: "USD",
            composicionFamiliar: 4);

        var documentos = sinObligatorios
            ? new[] { new DocumentoRequerido("Carta de recomendación", obligatorio: false) }
            : new[]
            {
                new DocumentoRequerido("Identificación", obligatorio: true),
                new DocumentoRequerido("Constancia de ingresos", obligatorio: true),
                new DocumentoRequerido("Carta de recomendación", obligatorio: false)
            };

        var ciclo = CicloPostulacion.Crear(
            programaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            criterios: criterios,
            documentos: documentos);

        var postulacion = Postulacion.Crear(postulante, ciclo, factory.Reloj.AhoraUtc);
        if (evaluadorAsignadoId.HasValue)
        {
            postulacion.AsignarEvaluador(evaluadorAsignadoId.Value);
        }

        await db.Postulantes.AddAsync(postulante);
        await db.CiclosPostulacion.AddAsync(ciclo);
        await db.Postulaciones.AddAsync(postulacion);
        await db.SaveChangesAsync();

        return postulacion;
    }

    private sealed class RelojPruebaMutable(DateTimeOffset ahoraCaracas) : IRelojNegocio
    {
        private DateTimeOffset _ahoraCaracas = ahoraCaracas;
        public DateTimeOffset AhoraCaracas => _ahoraCaracas;
        public DateTimeOffset AhoraUtc => _ahoraCaracas.ToUniversalTime();
        public DateOnly HoyCaracas => DateOnly.FromDateTime(_ahoraCaracas.DateTime);
        public void Establecer(DateTimeOffset nuevoCaracas) => _ahoraCaracas = nuevoCaracas;
    }

    private sealed class AlmacenamientoPruebaConFalla(IRelojNegocio reloj) : IAlmacenamientoArchivos
    {
        private readonly AlmacenamientoArchivosPrivadoAdapter _interno = new(reloj);
        public bool SimularFallaGuardado { get; set; }

        public Task<ReferenciaArchivo> GuardarAsync(SolicitudGuardadoArchivo solicitud, CancellationToken ct = default)
        {
            if (SimularFallaGuardado)
            {
                throw new IOException("Falla simulada de almacenamiento.");
            }

            return _interno.GuardarAsync(solicitud, ct);
        }

        public Task<EnlaceDescargaTemporal> GenerarEnlaceTemporalAsync(
            ReferenciaArchivo referencia,
            TimeSpan vigencia,
            CancellationToken ct = default)
            => _interno.GenerarEnlaceTemporalAsync(referencia, vigencia, ct);
    }

    private sealed class CatalogoS2Prueba(Guid programaId, Guid universidadId) : IConsultorCatalogoS2
    {
        public Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ProgramaExisteAsync(Guid id, CancellationToken ct = default) => Task.FromResult(id == programaId);
        public Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(Guid uid, string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult<DateOnly?>(null);

        public Task<ResumenProgramaS2?> ObtenerProgramaAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult<ResumenProgramaS2?>(new ResumenProgramaS2(
                id,
                "Becas Ingeniería",
                AlcancePrograma.Completo,
                PermiteAcumulacion: false,
                MontoPeriodo: 1000m,
                Moneda: "USD",
                UniversidadesPermitidas: [universidadId],
                CarrerasPermitidas: ["Ingeniería Civil", "Ingeniería Industrial"],
                Activo: true));

        public Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(Guid uid, string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult<ResumenUniversidadS2?>(new ResumenUniversidadS2(
                uid,
                "UCAB",
                Activa: uid == universidadId,
                CarrerasHabilitadas: ["Ingeniería Civil", "Ingeniería Industrial", "Derecho"]));
    }

    private sealed class DocumentosApiFactory : WebApplicationFactory<Program>, IAsyncDisposable
    {
        private readonly SqliteConnection _conexion;
        public RelojPruebaMutable Reloj { get; }
        public AlmacenamientoPruebaConFalla Almacenamiento { get; }
        public FuenteAcademicaS3Configurable FuenteAcademica { get; } = new();
        private readonly CatalogoS2Prueba _catalogo;

        public DocumentosApiFactory(RelojPruebaMutable reloj, Guid programaId, Guid universidadId)
        {
            Reloj = reloj;
            Almacenamiento = new AlmacenamientoPruebaConFalla(reloj);
            _catalogo = new CatalogoS2Prueba(programaId, universidadId);
            _conexion = new SqliteConnection("DataSource=:memory:");
            _conexion.Open();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SesionToken:SigningKey", CiclosPostulacionApiTests.JwtKey);
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<PostulacionEvaluacionDbContext>>();
                services.RemoveAll<PostulacionEvaluacionDbContext>();
                services.RemoveAll<IRelojNegocio>();
                services.RemoveAll<IAlmacenamientoArchivos>();
                services.RemoveAll<IFuenteAcademicaS3>();
                services.RemoveAll<IConsultorCatalogoS2>();

                services.AddSingleton<IRelojNegocio>(Reloj);
                services.AddSingleton<IAlmacenamientoArchivos>(Almacenamiento);
                services.AddSingleton<IFuenteAcademicaS3>(FuenteAcademica);
                services.AddSingleton<IConsultorCatalogoS2>(_catalogo);

                services.AddDbContext<PostulacionEvaluacionDbContext>((sp, options) =>
                {
                    options.UseSqlite(_conexion);
                    options.AddInterceptors(
                        sp.GetRequiredService<Ascenso.Messaging.Outbox.AppendOnlyRegistroDecisionInterceptor>(),
                        sp.GetRequiredService<AppendOnlyAuditoriaAccesoDenegadoInterceptor>());
                });

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
                db.Database.EnsureCreated();
            });
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            await _conexion.DisposeAsync();
        }
    }
}
