using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed partial class CiclosPostulacionApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CrearJsonOptions();

    private static JsonSerializerOptions CrearJsonOptions()
    {
        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        opts.Converters.Add(new JsonStringEnumConverter());
        return opts;
    }

    [Fact]
    public async Task Health_Responde_200_Con_Servicio_S3()
    {
        await using var factory = new PostulacionEvaluacionApiFactory();
        using var client = factory.CreateClient();

        var resp = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Ascenso.S3.PostulacionEvaluacion", body);
    }

    [Fact]
    public async Task HU02_1_E1_E2_E8_E10_E12_E13_E14_Creacion_Y_Validaciones_Base_De_Ciclo()
    {
        var programaIngenieria = Guid.NewGuid();
        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaIngenieria);

        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: catalogo);
        using var client = factory.CreateClient();

        // HU-02.1 Escenario 1 y 14: ciclo creado sin publicar con ventana común (sin fechas por universidad)
        var reqCrear = CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20));

        var respCrear = await client.SendAsync(reqCrear);
        Assert.Equal(HttpStatusCode.Created, respCrear.StatusCode);

        var creado = await respCrear.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions);
        Assert.NotNull(creado);
        Assert.False(creado.Publicado);
        Assert.Equal(programaIngenieria, creado.ProgramaId);
        Assert.Equal("2026-2", creado.CodigoPeriodo);
        Assert.Equal(new DateOnly(2026, 10, 1), creado.FechaApertura);
        Assert.Equal(new DateOnly(2026, 10, 31), creado.FechaCierre);
        Assert.Equal(20, creado.CupoNuevos);
        Assert.Equal(0, creado.Version);

        // HU-02.1 Escenario 13: cupo del ciclo independiente del cupo total del programa (p. ej. 5 nuevos)
        var respCupo5 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                5)));
        Assert.Equal(HttpStatusCode.Created, respCupo5.StatusCode);
        var cicloCupo5 = await respCupo5.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions);
        Assert.NotNull(cicloCupo5);
        Assert.Equal(5, cicloCupo5.CupoNuevos);

        // HU-02.1 Escenario 2: cierre anterior a apertura
        var respCierreAntes = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 31),
                new DateOnly(2026, 10, 1),
                20)));
        Assert.Equal(HttpStatusCode.BadRequest, respCierreAntes.StatusCode);
        Assert.Contains("La fecha de cierre debe ser posterior a la fecha de apertura.", await respCierreAntes.Content.ReadAsStringAsync());

        // HU-02.1 Escenario 8: apertura y cierre iguales
        var respIguales = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 1),
                20)));
        Assert.Equal(HttpStatusCode.BadRequest, respIguales.StatusCode);
        Assert.Contains("La fecha de cierre debe ser posterior a la fecha de apertura.", await respIguales.Content.ReadAsStringAsync());

        // HU-02.1 Escenario 10: falta cupo disponible
        var respSinCupo = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                null)));
        Assert.Equal(HttpStatusCode.BadRequest, respSinCupo.StatusCode);
        Assert.Contains("Indica el cupo disponible del ciclo.", await respSinCupo.Content.ReadAsStringAsync());

        // HU-02.1 Escenario 12: periodo académico inexistente
        var respPeriodoInexistente = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2027-1",
                new DateOnly(2027, 2, 1),
                new DateOnly(2027, 2, 28),
                10)));
        Assert.Equal(HttpStatusCode.NotFound, respPeriodoInexistente.StatusCode);
    }

    [Fact]
    public async Task HU02_1_E4_E5_E6_E7_FA3_FA4_Criterios_Y_Documentos_Por_Programa()
    {
        var programaIngenieria = Guid.NewGuid();
        var programaSalud = Guid.NewGuid();
        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaIngenieria)
            .ConPrograma(programaSalud);

        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: catalogo);
        using var client = factory.CreateClient();

        // HU-02.1 Escenario 5: ciclo sin criterios adicionales es válido
        var respIng = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                15)));
        Assert.Equal(HttpStatusCode.Created, respIng.StatusCode);
        var cicloIng = (await respIng.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;
        Assert.Empty(cicloIng.Criterios);

        // HU-02.1 FA-3: criterio adicional sin valor rechazado con mensaje literal
        var respCriterioVacio = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/ciclos/{cicloIng.Id}",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new ActualizarCicloRequest(
                Criterios: [new CriterioElegibilidadDto(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "   ")])));
        Assert.Equal(HttpStatusCode.BadRequest, respCriterioVacio.StatusCode);
        Assert.Contains("Indica el valor de 'Promedio mínimo'.", await respCriterioVacio.Content.ReadAsStringAsync());

        // HU-02.1 FA-4: documento requerido sin nombre rechazado con mensaje literal
        var respDocVacio = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/ciclos/{cicloIng.Id}",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new ActualizarCicloRequest(
                Documentos: [new DocumentoRequeridoDto(" ", true)])));
        Assert.Equal(HttpStatusCode.BadRequest, respDocVacio.StatusCode);
        Assert.Contains("Indica el nombre del documento.", await respDocVacio.Content.ReadAsStringAsync());

        // HU-02.1 Escenarios 4 y 6: persistir criterios adicionales y documentos con marca de obligatorio
        var respConfig = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/ciclos/{cicloIng.Id}",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new ActualizarCicloRequest(
                Criterios:
                [
                    new CriterioElegibilidadDto(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14"),
                    new CriterioElegibilidadDto(TipoCriterioElegibilidad.CARRERA_ESPECIFICA, OperadorCriterio.IGUAL, "Ingeniería Civil")
                ],
                Documentos:
                [
                    new DocumentoRequeridoDto("Identificación", true),
                    new DocumentoRequeridoDto("Carta de recomendación", false),
                    new DocumentoRequeridoDto("Notas", true)
                ])));
        Assert.Equal(HttpStatusCode.OK, respConfig.StatusCode);

        var actualizadoIng = (await respConfig.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;
        Assert.Equal(2, actualizadoIng.Criterios.Count);
        Assert.Contains(actualizadoIng.Criterios, c => c.Tipo == TipoCriterioElegibilidad.PROMEDIO_MINIMO && c.Valor == "14");
        Assert.Contains(actualizadoIng.Criterios, c => c.Tipo == TipoCriterioElegibilidad.CARRERA_ESPECIFICA && c.Valor == "Ingeniería Civil");
        Assert.Equal(3, actualizadoIng.Documentos.Count);
        Assert.Contains(actualizadoIng.Documentos, d => d.Nombre == "Identificación" && d.Obligatorio);
        Assert.Contains(actualizadoIng.Documentos, d => d.Nombre == "Carta de recomendación" && !d.Obligatorio);

        // HU-02.1 Escenario 7: conjuntos distintos de documentos por programa ("Notas" solo en Becas Ingeniería)
        var respSalud = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaSalud],
            body: new CrearCicloRequest(
                programaSalud,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                10,
                Documentos: [new DocumentoRequeridoDto("Identificación", true)])));
        Assert.Equal(HttpStatusCode.Created, respSalud.StatusCode);
        var cicloSalud = (await respSalud.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, $"/api/v1/ciclos/{cicloIng.Id}/publicar", "COORDINADOR", [programaIngenieria]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, $"/api/v1/ciclos/{cicloSalud.Id}/publicar", "COORDINADOR", [programaSalud]))).StatusCode);

        var respPostulante = await client.SendAsync(CrearSolicitud(HttpMethod.Get, "/api/v1/ciclos", "POSTULANTE"));
        Assert.Equal(HttpStatusCode.OK, respPostulante.StatusCode);
        var convocatorias = (await respPostulante.Content.ReadFromJsonAsync<ListaCiclosDto>(JsonOptions))!;

        var convIng = Assert.Single(convocatorias.Ciclos, c => c.ProgramaId == programaIngenieria);
        var convSalud = Assert.Single(convocatorias.Ciclos, c => c.ProgramaId == programaSalud);
        Assert.Contains(convIng.Documentos, d => d.Nombre == "Notas");
        Assert.DoesNotContain(convSalud.Documentos, d => d.Nombre == "Notas");
    }

    [Fact]
    public async Task HU02_1_E9_E11_Y_HU02_2_E7_Control_De_Permisos_Por_Rol_Y_Programa()
    {
        var programaIngenieria = Guid.NewGuid();
        var programaArtes = Guid.NewGuid();
        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaIngenieria)
            .ConPrograma(programaArtes);

        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: catalogo);
        using var client = factory.CreateClient();

        // HU-02.1 Escenario 11: miembro del comité sin rol de coordinador no crea ciclos
        var respComiteCrear = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "EVALUADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20)));
        Assert.Equal(HttpStatusCode.Forbidden, respComiteCrear.StatusCode);

        // Crear ciclo con el coordinador asignado a Becas Ingeniería
        var respCrear = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20)));
        Assert.Equal(HttpStatusCode.Created, respCrear.StatusCode);
        var ciclo = (await respCrear.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;

        // HU-02.1 Escenario 9: coordinador de Becas Artes no consulta ni modifica borrador de Becas Ingeniería
        var respAjenoGet = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/ciclos/{ciclo.Id}",
            "COORDINADOR",
            programas: [programaArtes]));
        Assert.Equal(HttpStatusCode.Forbidden, respAjenoGet.StatusCode);

        var respAjenoPut = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/ciclos/{ciclo.Id}",
            "COORDINADOR",
            programas: [programaArtes],
            body: new ActualizarCicloRequest(CupoNuevos: 99)));
        Assert.Equal(HttpStatusCode.Forbidden, respAjenoPut.StatusCode);

        // HU-02.2 Escenario 7: evaluadora del comité no puede publicar la convocatoria
        var respEvaluadoraPublicar = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/ciclos/{ciclo.Id}/publicar",
            "EVALUADOR",
            programas: [programaIngenieria]));
        Assert.Equal(HttpStatusCode.Forbidden, respEvaluadoraPublicar.StatusCode);

        // Verificar que el ciclo sigue sin publicar y con cupo intacto (20)
        var respVerificar = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/ciclos/{ciclo.Id}",
            "COORDINADOR",
            programas: [programaIngenieria]));
        Assert.Equal(HttpStatusCode.OK, respVerificar.StatusCode);
        var verificado = (await respVerificar.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;
        Assert.False(verificado.Publicado);
        Assert.Equal(20, verificado.CupoNuevos);
    }

    [Fact]
    public async Task HU02_1_E3_Y_HU02_2_E1_E2_E3_Publicacion_Consulta_Publica_Y_Outbox_CicloPublicadoV1()
    {
        var reloj = new RelojPruebaFijo(new DateTimeOffset(2026, 9, 25, 16, 0, 0, TimeSpan.Zero));
        var programaIngenieria = Guid.NewGuid();
        var programaSalud = Guid.NewGuid();
        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaIngenieria)
            .ConPrograma(programaSalud);

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo);
        using var client = factory.CreateClient();

        // HU-02.2 Escenario 3: sin convocatorias publicadas devuelve lista vacía + mensaje literal
        var respVacio = await client.SendAsync(CrearSolicitud(HttpMethod.Get, "/api/v1/ciclos", "POSTULANTE"));
        Assert.Equal(HttpStatusCode.OK, respVacio.StatusCode);
        var listaVacia = (await respVacio.Content.ReadFromJsonAsync<ListaCiclosDto>(JsonOptions))!;
        Assert.Empty(listaVacia.Ciclos);
        Assert.Equal("No hay convocatorias publicadas en este momento.", listaVacia.Mensaje);

        // HU-02.1 Escenario 3 y HU-02.2 Escenario 2: crear ciclo de Becas Salud sin publicar -> invisible para postulantes
        var respSalud = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaSalud],
            body: new CrearCicloRequest(
                programaSalud,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                12)));
        var cicloSalud = (await respSalud.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;

        var respPostulanteSinPub = await client.SendAsync(CrearSolicitud(HttpMethod.Get, "/api/v1/ciclos", "POSTULANTE"));
        var listaSinPub = (await respPostulanteSinPub.Content.ReadFromJsonAsync<ListaCiclosDto>(JsonOptions))!;
        Assert.Empty(listaSinPub.Ciclos);
        Assert.Equal("No hay convocatorias publicadas en este momento.", listaSinPub.Mensaje);

        var respDetalleOculto = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, $"/api/v1/ciclos/{cicloSalud.Id}", "POSTULANTE"));
        Assert.Equal(HttpStatusCode.NotFound, respDetalleOculto.StatusCode);

        // HU-02.2 Escenario 1: crear y publicar ciclo de Becas Ingeniería con cuerpo opcional compatible con openapi.yaml
        var respIng = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20,
                [new CriterioElegibilidadDto(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")],
                [new DocumentoRequeridoDto("Identificación", true)])));
        var cicloIng = (await respIng.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;

        var correlationId = Guid.NewGuid();
        var reqPublicar = CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/ciclos/{cicloIng.Id}/publicar",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new PublicarCicloRequest(reloj.AhoraUtc));
        reqPublicar.Headers.Add("X-Correlation-Id", correlationId.ToString());

        var respPublicar = await client.SendAsync(reqPublicar);
        Assert.Equal(HttpStatusCode.OK, respPublicar.StatusCode);
        var publicado = (await respPublicar.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;
        Assert.True(publicado.Publicado);
        Assert.Equal(reloj.AhoraUtc, publicado.FechaPublicacionUtc);
        Assert.Equal(1, publicado.Version);

        // Consultar como postulante: ve Becas Ingeniería pero no Becas Salud
        var respConvocatorias = await client.SendAsync(CrearSolicitud(HttpMethod.Get, "/api/v1/ciclos", "POSTULANTE"));
        var convocatorias = (await respConvocatorias.Content.ReadFromJsonAsync<ListaCiclosDto>(JsonOptions))!;
        Assert.Null(convocatorias.Mensaje);
        var unica = Assert.Single(convocatorias.Ciclos);
        Assert.Equal(cicloIng.Id, unica.Id);
        Assert.Equal(20, unica.CupoNuevos);
        Assert.Single(unica.Criterios);
        Assert.Single(unica.Documentos);

        // Verificar evento CicloPublicadoV1 en outbox_messages
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var outbox = await db.OutboxMessages.SingleAsync();
        Assert.Equal(PublicarCicloHandler.NombreEventoIntegracion, outbox.EventType);
        Assert.Equal(1, outbox.SchemaVersion);
        Assert.Equal(correlationId, outbox.CorrelationId);

        var payload = JsonSerializer.Deserialize<CicloPublicadoV1>(outbox.PayloadJson, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(cicloIng.Id, payload.CicloId);
        Assert.Equal(programaIngenieria, payload.ProgramaId);
        Assert.Equal("2026-2", payload.CodigoPeriodo);
        Assert.Equal(20, payload.CupoNuevos);
        Assert.Equal(new DateOnly(2026, 10, 1), payload.Apertura);
        Assert.Equal(new DateOnly(2026, 10, 31), payload.Cierre);
    }

    [Fact]
    public async Task HU02_2_E4_E5_E6_E9_E10_E11_E12_E13_Y_C16_Evaluacion_Ventana_UTC4_Y_Universidades()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 9, 20, 16, 0, 0, TimeSpan.Zero)); // 20 sep 2026 12:00 UTC-4
        var programaIngenieria = Guid.NewGuid();
        var universidadA = Guid.NewGuid();
        var universidadB = Guid.NewGuid();
        var universidadSinFecha = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaIngenieria)
            .ConInicioInscripciones(universidadA, "2026-2", new DateOnly(2026, 10, 10))
            .ConInicioInscripciones(universidadB, "2026-2", new DateOnly(2026, 10, 25));

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo);
        using var client = factory.CreateClient();

        var respCrear = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20)));
        var ciclo = (await respCrear.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, $"/api/v1/ciclos/{ciclo.Id}/publicar", "COORDINADOR", [programaIngenieria]))).StatusCode);

        // HU-02.2 Escenario 5: antes de la apertura (20 sep 2026 UTC-4)
        var vAntes = await ConsultarVentanaAsync(client, ciclo.Id);
        Assert.False(vAntes.AdmitePostulaciones);
        Assert.Equal("VENTANA_NO_ABIERTA", vAntes.CodigoEstado);
        Assert.Equal("Esta convocatoria abre el 1 de octubre de 2026. Aún no puedes postular.", vAntes.Mensaje);

        // HU-02.2 Escenario 4, 12, 13 y C16: 15 oct 2026 12:00 UTC-4 (16:00 UTC)
        reloj.EstablecerUtc(new DateTimeOffset(2026, 10, 15, 16, 0, 0, TimeSpan.Zero));

        // Escenario 4: dentro de la ventana común
        var vComun = await ConsultarVentanaAsync(client, ciclo.Id);
        Assert.True(vComun.AdmitePostulaciones);
        Assert.Equal("ABIERTA", vComun.CodigoEstado);

        // Escenario 12: Universidad A inició inscripciones el 10 oct 2026 -> rechazada
        var vUnivA = await ConsultarVentanaAsync(client, ciclo.Id, universidadA);
        Assert.False(vUnivA.AdmitePostulaciones);
        Assert.Equal("UNIVERSIDAD_INSCRIPCIONES_INICIADAS", vUnivA.CodigoEstado);
        Assert.True(vUnivA.InscripcionesUniversidadIniciadas);
        Assert.Equal(new DateOnly(2026, 10, 10), vUnivA.InicioInscripcionesUniversidad);

        // Escenario 13: Universidad B inicia inscripciones el 25 oct 2026 -> admitida
        var vUnivB = await ConsultarVentanaAsync(client, ciclo.Id, universidadB);
        Assert.True(vUnivB.AdmitePostulaciones);
        Assert.Equal("ABIERTA", vUnivB.CodigoEstado);
        Assert.False(vUnivB.InscripcionesUniversidadIniciadas);
        Assert.Equal(new DateOnly(2026, 10, 25), vUnivB.InicioInscripcionesUniversidad);

        // C16: Universidad sin fecha registrada -> inscripcionesIniciadas=false, aplica ventana común
        var vSinFecha = await ConsultarVentanaAsync(client, ciclo.Id, universidadSinFecha);
        Assert.True(vSinFecha.AdmitePostulaciones);
        Assert.Equal("ABIERTA", vSinFecha.CodigoEstado);
        Assert.False(vSinFecha.InscripcionesUniversidadIniciadas);
        Assert.Null(vSinFecha.InicioInscripcionesUniversidad);

        // HU-02.2 Escenario 10: 31 oct 2026 23:45 UTC-4 (= 1 nov 2026 03:45 UTC) -> aceptada (R20)
        reloj.EstablecerUtc(new DateTimeOffset(2026, 11, 1, 3, 45, 0, TimeSpan.Zero));
        var vUltimoMinuto = await ConsultarVentanaAsync(client, ciclo.Id, universidadSinFecha);
        Assert.True(vUltimoMinuto.AdmitePostulaciones);
        Assert.Equal("ABIERTA", vUltimoMinuto.CodigoEstado);

        // HU-02.2 Escenario 11: 1 nov 2026 00:10 UTC-4 (= 1 nov 2026 04:10 UTC) -> rechazada
        reloj.EstablecerUtc(new DateTimeOffset(2026, 11, 1, 4, 10, 0, TimeSpan.Zero));
        var vMedianoche = await ConsultarVentanaAsync(client, ciclo.Id);
        Assert.False(vMedianoche.AdmitePostulaciones);
        Assert.Equal("VENTANA_CERRADA", vMedianoche.CodigoEstado);
        Assert.Equal("Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones.", vMedianoche.Mensaje);

        // HU-02.2 Escenario 9: reloj del cliente (20 oct 2026) no determina la ventana cuando el servidor está en 2 nov 2026 UTC-4
        reloj.EstablecerUtc(new DateTimeOffset(2026, 11, 2, 16, 0, 0, TimeSpan.Zero));
        using var reqRelojCliente = CrearSolicitud(HttpMethod.Get, $"/api/v1/ciclos/{ciclo.Id}/ventana", "POSTULANTE");
        reqRelojCliente.Headers.TryAddWithoutValidation("X-Client-Date", "2026-10-20T12:00:00-04:00");
        var respRelojCliente = await client.SendAsync(reqRelojCliente);
        Assert.Equal(HttpStatusCode.OK, respRelojCliente.StatusCode);
        var vRelojCliente = (await respRelojCliente.Content.ReadFromJsonAsync<VentanaCicloDto>(JsonOptions))!;
        Assert.False(vRelojCliente.AdmitePostulaciones);
        Assert.Equal("VENTANA_CERRADA", vRelojCliente.CodigoEstado);

        // HU-02.2 Escenario 6: 5 nov 2026 UTC-4 -> rechazada con mensaje literal
        reloj.EstablecerUtc(new DateTimeOffset(2026, 11, 5, 16, 0, 0, TimeSpan.Zero));
        var vDespues = await ConsultarVentanaAsync(client, ciclo.Id);
        Assert.False(vDespues.AdmitePostulaciones);
        Assert.Equal("VENTANA_CERRADA", vDespues.CodigoEstado);
        Assert.Equal("Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones.", vDespues.Mensaje);
    }

    [Fact]
    public async Task Ventana_Exige_Autenticacion_Y_Oculta_Borrador_Con_404_Sin_Consultar_S2()
    {
        var programaIngenieria = Guid.NewGuid();
        var programaArtes = Guid.NewGuid();
        var universidadA = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaIngenieria)
            .ConInicioInscripciones(universidadA, "2026-2", new DateOnly(2026, 10, 10));

        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: catalogo);
        using var client = factory.CreateClient();

        // Crear ciclo en borrador (sin publicar)
        var respCrear = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20)));
        Assert.Equal(HttpStatusCode.Created, respCrear.StatusCode);
        var borrador = (await respCrear.Content.ReadFromJsonAsync<CicloPostulacionDto>(JsonOptions))!;

        var ruta = $"/api/v1/ciclos/{borrador.Id}/ventana?universidadId={universidadA}";

        // Sin actor autenticado -> 401 Unauthorized sin consultar S2
        var respSinAuth = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.Unauthorized, respSinAuth.StatusCode);

        // Postulante sobre borrador -> 404 NotFound (CICLO_NO_ENCONTRADO) sin consultar S2
        var respPostulante = await client.SendAsync(CrearSolicitud(HttpMethod.Get, ruta, "POSTULANTE"));
        Assert.Equal(HttpStatusCode.NotFound, respPostulante.StatusCode);
        Assert.Contains("CICLO_NO_ENCONTRADO", await respPostulante.Content.ReadAsStringAsync());

        // Coordinador de otro programa sobre borrador -> 404 NotFound (CICLO_NO_ENCONTRADO) sin consultar S2
        var respAjeno = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, ruta, "COORDINADOR", programas: [programaArtes]));
        Assert.Equal(HttpStatusCode.NotFound, respAjeno.StatusCode);
        Assert.Contains("CICLO_NO_ENCONTRADO", await respAjeno.Content.ReadAsStringAsync());

        // Coordinador asignado al programa sí puede consultar su borrador (200 con CICLO_NO_PUBLICADO) sin consultar S2
        var respPropio = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, ruta, "COORDINADOR", programas: [programaIngenieria]));
        Assert.Equal(HttpStatusCode.OK, respPropio.StatusCode);
        var ventanaBorrador = (await respPropio.Content.ReadFromJsonAsync<VentanaCicloDto>(JsonOptions))!;
        Assert.False(ventanaBorrador.AdmitePostulaciones);
        Assert.Equal("CICLO_NO_PUBLICADO", ventanaBorrador.CodigoEstado);

        Assert.Equal(0, catalogo.ConsultasInicioInscripciones);
    }

    [Fact]
    public async Task Concurrencia_Optimista_ADR25_Rechaza_Actualizacion_Obsoleta_Y_S2_No_Disponible_Devuelve_503()
    {
        var programaIngenieria = Guid.NewGuid();
        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaIngenieria);

        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: catalogo);
        using var client = factory.CreateClient();

        // 1. Verificar fail-closed 503 cuando S2 no está disponible (ADR-26)
        catalogo.SimularCaida = true;
        var resp503 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/ciclos",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new CrearCicloRequest(
                programaIngenieria,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20)));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp503.StatusCode);
        Assert.Contains(ConsultorCatalogoS2Http.CodigoServicioNoDisponible, await resp503.Content.ReadAsStringAsync());
        catalogo.SimularCaida = false;

        // 2. Verificar concurrencia optimista (ADR-25): dos lectores cargan la misma versión y el segundo falla con DbUpdateConcurrencyException
        var cicloId = Guid.NewGuid();
        using (var scopeSeed = factory.Services.CreateScope())
        {
            var dbSeed = scopeSeed.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var ciclo = CicloPostulacion.Crear(
                programaIngenieria,
                new CodigoPeriodo("2026-2"),
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20,
                id: cicloId);
            dbSeed.CiclosPostulacion.Add(ciclo);
            await dbSeed.SaveChangesAsync();
        }

        using var scope1 = factory.Services.CreateScope();
        using var scope2 = factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var db2 = scope2.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();

        var copia1 = await db1.CiclosPostulacion.SingleAsync(c => c.Id == cicloId);
        var copia2 = await db2.CiclosPostulacion.SingleAsync(c => c.Id == cicloId);

        copia1.ActualizarConfiguracion(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), 25);
        await db1.SaveChangesAsync();

        copia2.ActualizarConfiguracion(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), 30);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());

        // 3. Verificar que DbUpdateConcurrencyException en el pipeline HTTP se traduce a 409 Conflict (application/problem+json)
        await using var factoryConflicto = new PostulacionEvaluacionApiFactory(
            catalogo: catalogo,
            configurarServiciosExtra: services =>
            {
                services.RemoveAll<ICicloPostulacionRepository>();
                services.AddScoped<ICicloPostulacionRepository>(
                    _ => new RepositorioConConflictoConcurrenciaStub(programaIngenieria));
            });
        using var clientConflicto = factoryConflicto.CreateClient();

        var resp409 = await clientConflicto.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/ciclos/{cicloId}",
            "COORDINADOR",
            programas: [programaIngenieria],
            body: new ActualizarCicloRequest(CupoNuevos: 30)));
        Assert.Equal(HttpStatusCode.Conflict, resp409.StatusCode);
        Assert.Equal("application/problem+json", resp409.Content.Headers.ContentType?.MediaType);
        Assert.Contains("CONCURRENCIA_CONFLICTO", await resp409.Content.ReadAsStringAsync());
    }

    private static async Task<VentanaCicloDto> ConsultarVentanaAsync(
        HttpClient client,
        Guid cicloId,
        Guid? universidadId = null)
    {
        var ruta = universidadId.HasValue
            ? $"/api/v1/ciclos/{cicloId}/ventana?universidadId={universidadId.Value}"
            : $"/api/v1/ciclos/{cicloId}/ventana";

        var resp = await client.SendAsync(CrearSolicitud(HttpMethod.Get, ruta, "POSTULANTE"));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var dto = await resp.Content.ReadFromJsonAsync<VentanaCicloDto>(JsonOptions);
        Assert.NotNull(dto);
        return dto;
    }

    private static HttpRequestMessage CrearSolicitud(
        HttpMethod metodo,
        string ruta,
        string rol,
        IReadOnlyCollection<Guid>? programas = null,
        object? body = null)
    {
        var req = new HttpRequestMessage(metodo, ruta);
        req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
        req.Headers.Add("X-Actor-Rol", rol);
        if (programas is { Count: > 0 })
        {
            req.Headers.Add("X-Actor-Programas", string.Join(",", programas));
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body, options: JsonOptions);
        }

        return req;
    }

    private sealed class RelojPruebaFijo : IRelojNegocio
    {
        public RelojPruebaFijo(DateTimeOffset ahoraUtc) => AhoraUtc = ahoraUtc;

        public DateTimeOffset AhoraUtc { get; }
        public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class RelojPruebaMutable : IRelojNegocio
    {
        public RelojPruebaMutable(DateTimeOffset ahoraUtc) => AhoraUtc = ahoraUtc;

        public DateTimeOffset AhoraUtc { get; private set; }
        public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);

        public void EstablecerUtc(DateTimeOffset ahoraUtc) => AhoraUtc = ahoraUtc;
    }

    private sealed class CatalogoS2Stub : IConsultorCatalogoS2
    {
        private readonly HashSet<string> _periodos = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Guid> _programas = [];
        private readonly Dictionary<(Guid UniversidadId, string Periodo), DateOnly> _inicios = new();

        public bool SimularCaida { get; set; }
        public int ConsultasInicioInscripciones { get; private set; }

        public CatalogoS2Stub ConPeriodo(string codigoPeriodo)
        {
            _periodos.Add(codigoPeriodo);
            return this;
        }

        public int? DuracionPeriodos { get; init; }

        public CatalogoS2Stub ConPrograma(Guid programaId)
        {
            _programas.Add(programaId);
            return this;
        }

        public CatalogoS2Stub ConInicioInscripciones(Guid universidadId, string codigoPeriodo, DateOnly fechaInicio)
        {
            _inicios[(universidadId, codigoPeriodo)] = fechaInicio;
            return this;
        }

        public Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default)
        {
            VerificarDisponibilidad();
            return Task.FromResult(_periodos.Contains(codigoPeriodo));
        }

        public Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default)
        {
            VerificarDisponibilidad();
            return Task.FromResult(_programas.Contains(programaId));
        }

        public Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default)
        {
            ConsultasInicioInscripciones++;
            VerificarDisponibilidad();
            return Task.FromResult(
                _inicios.TryGetValue((universidadId, codigoPeriodo), out var fecha)
                    ? (DateOnly?)fecha
                    : null);
        }

        public Task<ResumenProgramaS2?> ObtenerProgramaAsync(Guid programaId, CancellationToken ct = default)
        {
            VerificarDisponibilidad();
            if (!_programas.Contains(programaId))
            {
                return Task.FromResult<ResumenProgramaS2?>(null);
            }

            return Task.FromResult<ResumenProgramaS2?>(new ResumenProgramaS2(
                programaId,
                "Programa de prueba",
                Domain.Servicios.AlcancePrograma.Parcial,
                PermiteAcumulacion: false,
                MontoPeriodo: 1000m,
                Moneda: "USD") { DuracionPeriodos = this.DuracionPeriodos });
        }

        public Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default)
        {
            VerificarDisponibilidad();
            return Task.FromResult<ResumenUniversidadS2?>(new ResumenUniversidadS2(
                universidadId,
                "Universidad Aliada",
                Activa: true,
                CarrerasHabilitadas: ["Ingeniería Civil", "Ingeniería Informática"],
                CostoMatriculaVigente: 2500m,
                MonedaMatricula: "USD"));
        }

        private void VerificarDisponibilidad()
        {
            if (SimularCaida)
            {
                throw new ExcepcionDeDominio(
                    "El servicio de catálogo (S2) no está disponible en este momento.",
                    ConsultorCatalogoS2Http.CodigoServicioNoDisponible);
            }
        }
    }

    private sealed class RepositorioConConflictoConcurrenciaStub : ICicloPostulacionRepository
    {
        private readonly Guid _programaId;

        public RepositorioConConflictoConcurrenciaStub(Guid programaId) => _programaId = programaId;

        public Task<CicloPostulacion?> ObtenerPorIdAsync(Guid cicloId, CancellationToken ct = default)
        {
            var ciclo = CicloPostulacion.Crear(
                _programaId,
                new CodigoPeriodo("2026-2"),
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20,
                id: cicloId);
            return Task.FromResult<CicloPostulacion?>(ciclo);
        }

        public Task<IReadOnlyList<CicloPostulacion>> ListarAsync(
            Guid? programaId = null,
            string? codigoPeriodo = null,
            bool soloPublicados = false,
            IReadOnlyCollection<Guid>? programasPermitidos = null,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CicloPostulacion>>([]);

        public Task AgregarAsync(CicloPostulacion ciclo, CancellationToken ct = default) => Task.CompletedTask;

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default) =>
            throw new DbUpdateConcurrencyException("Conflicto simulado de concurrencia optimista (ADR-25).");
    }

    private sealed class PostulacionEvaluacionApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _conexion;
        private readonly IRelojNegocio? _relojPersonalizado;
        private readonly IConsultorCatalogoS2 _catalogo;
        private readonly Action<IServiceCollection>? _configurarServiciosExtra;

        public PostulacionEvaluacionApiFactory(
            IRelojNegocio? relojPersonalizado = null,
            IConsultorCatalogoS2? catalogo = null,
            Action<IServiceCollection>? configurarServiciosExtra = null)
        {
            SQLitePCL.Batteries_V2.Init();
            _conexion = new SqliteConnection("DataSource=:memory:");
            _conexion.Open();
            _relojPersonalizado = relojPersonalizado;
            _catalogo = catalogo ?? new CatalogoS2Stub();
            _configurarServiciosExtra = configurarServiciosExtra;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<PostulacionEvaluacionDbContext>>();
                services.AddDbContext<PostulacionEvaluacionDbContext>((sp, options) =>
                {
                    options.AddInterceptors(
                        sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>(),
                        sp.GetRequiredService<AppendOnlyAuditoriaAccesoDenegadoInterceptor>());
                    options.UseSqlite(_conexion);
                });

                services.RemoveAll<IConsultorCatalogoS2>();
                services.AddSingleton(_catalogo);

                if (_relojPersonalizado is not null)
                {
                    services.RemoveAll<IRelojNegocio>();
                    services.AddSingleton(_relojPersonalizado);
                }

                _configurarServiciosExtra?.Invoke(services);

                var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
                db.Database.EnsureCreated();
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                _conexion.Dispose();
            }
        }
    }
}
