using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulantes;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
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

public sealed class PostulacionesApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CrearJsonOptions();

    private static JsonSerializerOptions CrearJsonOptions()
    {
        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        opts.Converters.Add(new JsonStringEnumConverter());
        return opts;
    }

    [Fact]
    public async Task HU01_1_ADR30_Perfil_Por_Secciones_202_Guardado_Parcial_Universidad_No_Aliada_Y_Cedula_Duplicada()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 5, 16, 0, 0, TimeSpan.Zero));
        var universidadAliada = Guid.NewGuid();
        var universidadNoAliada = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConUniversidad(universidadAliada, "Universidad A", costoMatricula: 2500m);

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo);
        using var client = factory.CreateClient();

        var postulanteId = Guid.NewGuid();
        var otroPostulanteId = Guid.NewGuid();

        // ADR-30: si UsuarioRegistradoV1 aún no fue proyectado, GET mi-perfil responde 202 Accepted
        var resp202 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulanteId));
        Assert.Equal(HttpStatusCode.Accepted, resp202.StatusCode);
        var perfilPendiente = (await resp202.Content.ReadFromJsonAsync<PerfilPostulanteDto>(JsonOptions))!;
        Assert.Equal("COMPLETANDO_REGISTRO", perfilPendiente.EstadoRegistro);
        Assert.Equal(postulanteId, perfilPendiente.UsuarioId);

        // Sembrar postulantes proyectados desde S1
        await SembrarPostulanteAsync(factory, postulanteId, "V-12345678", "maria@ucab.edu.ve", "+584141112233", reloj.AhoraUtc);
        await SembrarPostulanteAsync(factory, otroPostulanteId, "V-87654321", "otro@ucab.edu.ve", "+584149998877", reloj.AhoraUtc);

        // HU-01.1 E3/E13: guardado parcial sin carrera conserva datos y reporta faltante literal
        var respParcial = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulanteId,
            body: new ActualizarMiPerfilRequest(
                UniversidadId: universidadAliada,
                Condicion: CondicionMatricula.Matriculado,
                PeriodoActual: "2026-2")));
        Assert.Equal(HttpStatusCode.OK, respParcial.StatusCode);
        var perfilParcial = (await respParcial.Content.ReadFromJsonAsync<PerfilPostulanteDto>(JsonOptions))!;
        Assert.Equal("ACTIVO", perfilParcial.EstadoRegistro);
        Assert.False(perfilParcial.SeccionPersonalAcademicaCompleta);
        Assert.Equal("Falta completar: carrera.", perfilParcial.MensajeFaltantesPersonalAcademica);

        // HU-01.1 E4: universidad no aliada rechazada con mensaje literal
        var respNoAliada = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulanteId,
            body: new ActualizarMiPerfilRequest(UniversidadId: universidadNoAliada)));
        Assert.Equal(HttpStatusCode.BadRequest, respNoAliada.StatusCode);
        Assert.Contains(
            "Solo pueden postular estudiantes matriculados o admitidos en una universidad aliada.",
            await respNoAliada.Content.ReadAsStringAsync());

        // HU-01.1 E14: cédula duplicada rechazada con 409 Conflict y mensaje literal
        var respDuplicada = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulanteId,
            body: new ActualizarMiPerfilRequest(Cedula: "V-87654321")));
        Assert.Equal(HttpStatusCode.Conflict, respDuplicada.StatusCode);
        var bodyDuplicada = await respDuplicada.Content.ReadAsStringAsync();
        Assert.Contains("CEDULA_DUPLICADA", bodyDuplicada);
        Assert.Contains("Ya existe una cuenta registrada con esta cédula.", bodyDuplicada);

        // HU-01.1 E1: completar ambas secciones
        var respCompleto = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulanteId,
            body: new ActualizarMiPerfilRequest(
                Carrera: "Ingeniería Civil",
                IngresoFamiliar: 400m,
                MonedaIngreso: "USD",
                ComposicionFamiliar: 4)));
        Assert.Equal(HttpStatusCode.OK, respCompleto.StatusCode);
        var perfilCompleto = (await respCompleto.Content.ReadFromJsonAsync<PerfilPostulanteDto>(JsonOptions))!;
        Assert.True(perfilCompleto.SeccionPersonalAcademicaCompleta);
        Assert.True(perfilCompleto.SeccionSocioeconomicaCompleta);
        Assert.True(perfilCompleto.SeccionesCompletas);
        Assert.Equal(400m, perfilCompleto.IngresoFamiliar);
        Assert.Equal(4, perfilCompleto.ComposicionFamiliar);

        // Verificar GET posterior devuelve 200 OK con el perfil guardado
        var respGet = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulanteId));
        Assert.Equal(HttpStatusCode.OK, respGet.StatusCode);
        var perfilLeido = (await respGet.Content.ReadFromJsonAsync<PerfilPostulanteDto>(JsonOptions))!;
        Assert.True(perfilLeido.SeccionesCompletas);
        Assert.Equal("Ingeniería Civil", perfilLeido.Carrera);
    }

    [Fact]
    public async Task HU01_1_Crear_Postulacion_Con_CopiaPerfil_Inmutable_RegistroDecision_Y_Outbox()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 10, 16, 0, 0, TimeSpan.Zero));
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaId, AlcancePrograma.Parcial, permiteAcumulacion: false, montoPeriodo: 800m)
            .ConUniversidad(universidadId, "Universidad A", costoMatricula: 2500m);

        var beneficios = new BeneficiosPersonaS4Stub();

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo, beneficios);
        using var client = factory.CreateClient();

        await SembrarPostulanteCompletoAsync(factory, postulanteId, "V-20111222", universidadId, 400m, 4, reloj.AhoraUtc);
        var cicloId = await SembrarCicloPublicadoAsync(
            factory,
            programaId,
            "2026-2",
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            reloj.AhoraUtc,
            [new DocumentoRequerido("Cédula de identidad", true), new DocumentoRequerido("Constancia de notas", true)]);

        var correlationId = Guid.NewGuid();
        var reqPostular = CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/postulaciones",
            "POSTULANTE",
            usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloId));
        reqPostular.Headers.Add("X-Correlation-Id", correlationId.ToString());

        var respCrear = await client.SendAsync(reqPostular);
        Assert.Equal(HttpStatusCode.Created, respCrear.StatusCode);

        var creada = (await respCrear.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;
        Assert.Equal(EstadoPostulacion.Recibida, creada.Estado);
        Assert.Equal(cicloId, creada.CicloId);
        Assert.Equal(programaId, creada.ProgramaId);
        Assert.Equal(correlationId, creada.CorrelationId);
        Assert.Equal(2, creada.Documentos.Count);
        Assert.All(creada.Documentos, d => Assert.Equal(EstadoDocumentoCargado.Faltante, d.Estado));
        Assert.NotNull(creada.CopiaPerfil.DatosSocioeconomicos);
        Assert.Equal(400m, creada.CopiaPerfil.DatosSocioeconomicos!.IngresoFamiliar);

        // HU-01.1 E17 / R22: actualizar perfil vivo a 500 NO altera la CopiaPerfil congelada
        var respEditar = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulanteId,
            body: new ActualizarMiPerfilRequest(IngresoFamiliar: 500m)));
        Assert.Equal(HttpStatusCode.OK, respEditar.StatusCode);
        var perfilActualizado = (await respEditar.Content.ReadFromJsonAsync<PerfilPostulanteDto>(JsonOptions))!;
        Assert.Equal(500m, perfilActualizado.IngresoFamiliar);

        var respDetalle = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/postulaciones/{creada.Id}",
            "POSTULANTE",
            usuarioId: postulanteId));
        Assert.Equal(HttpStatusCode.OK, respDetalle.StatusCode);
        var detalle = (await respDetalle.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;
        Assert.Equal(400m, detalle.CopiaPerfil.DatosSocioeconomicos!.IngresoFamiliar);

        // GET /api/v1/postulaciones devuelve la lista del postulante
        var respLista = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get,
            "/api/v1/postulaciones",
            "POSTULANTE",
            usuarioId: postulanteId));
        Assert.Equal(HttpStatusCode.OK, respLista.StatusCode);
        var lista = (await respLista.Content.ReadFromJsonAsync<List<PostulacionDto>>(JsonOptions))!;
        Assert.Single(lista, p => p.Id == creada.Id);

        // Verificar persistencia atómica de RegistroDecision (POSTULACION_RECIBIDA) + Outbox (DecisionRegistradaV1)
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();

        var decision = await db.Set<RegistroDecision>()
            .SingleAsync(d => d.Sujeto.Id == creada.Id.ToString() && d.Tipo == TipoDecision.POSTULACION_RECIBIDA);
        Assert.Equal(correlationId, decision.CorrelationId);
        Assert.Equal(programaId, decision.ProgramaId);
        Assert.Equal(postulanteId, decision.PropietarioUsuarioId);
        Assert.Equal("Recibida", decision.EstadoNuevo);

        var outbox = await db.OutboxMessages
            .SingleAsync(o => o.CorrelationId == correlationId && o.EventType == nameof(DecisionRegistradaV1));
        Assert.Equal(1, outbox.SchemaVersion);
    }

    [Fact]
    public async Task RF34_Crear_Postulacion_Publica_PostulacionRecibida_Con_Universidad_Y_Carrera_De_La_Copia_Sin_Datos_Sensibles()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 10, 16, 0, 0, TimeSpan.Zero));
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaId, AlcancePrograma.Parcial, permiteAcumulacion: false, montoPeriodo: 800m)
            .ConUniversidad(universidadId, "Universidad A", costoMatricula: 2500m);

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo, new BeneficiosPersonaS4Stub());
        using var client = factory.CreateClient();

        await SembrarPostulanteCompletoAsync(factory, postulanteId, "V-20333444", universidadId, 400m, 4, reloj.AhoraUtc);
        var cicloId = await SembrarCicloPublicadoAsync(
            factory,
            programaId,
            "2026-2",
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            reloj.AhoraUtc,
            [new DocumentoRequerido("Cédula de identidad", true)]);

        var correlationId = Guid.NewGuid();
        var req = CrearSolicitud(HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId, body: new CrearPostulacionRequest(cicloId));
        req.Headers.Add("X-Correlation-Id", correlationId.ToString());
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var creada = (await resp.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var mensaje = await db.OutboxMessages
            .SingleAsync(o => o.CorrelationId == correlationId && o.EventType == CrearPostulacionHandler.NombreEventoIntegracion);
        var payload = JsonSerializer.Deserialize<PostulacionRecibidaV1>(mensaje.PayloadJson, JsonOptions)!;

        Assert.Equal(creada.Id, payload.PostulacionId);
        Assert.Equal(postulanteId, payload.PostulanteId);
        Assert.Equal(programaId, payload.ProgramaId);
        Assert.Equal(cicloId, payload.CicloId);
        Assert.Equal("2026-2", payload.CodigoPeriodo);
        Assert.Equal(universidadId, payload.UniversidadId);
        Assert.Equal("Ingeniería Civil", payload.Carrera);
        Assert.DoesNotContain("ingresoFamiliar", mensaje.PayloadJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("composicionFamiliar", mensaje.PayloadJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("V-20333444", mensaje.PayloadJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HU01_2_Doble_Beneficio_Tres_Capas_Acumulacion_Permitida_Y_503_Fail_Closed()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 12, 16, 0, 0, TimeSpan.Zero));
        var universidadId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        var progNoAcumulable = Guid.NewGuid();
        var progCompleto = Guid.NewGuid();
        var progParcial1000 = Guid.NewGuid();
        var progParcial400 = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConUniversidad(universidadId, "Universidad A", costoMatricula: 2500m)
            .ConPrograma(progNoAcumulable, AlcancePrograma.Parcial, permiteAcumulacion: false, montoPeriodo: 600m)
            .ConPrograma(progCompleto, AlcancePrograma.Completo, permiteAcumulacion: true, montoPeriodo: 2000m)
            .ConPrograma(progParcial1000, AlcancePrograma.Parcial, permiteAcumulacion: true, montoPeriodo: 1000m)
            .ConPrograma(progParcial400, AlcancePrograma.Parcial, permiteAcumulacion: true, montoPeriodo: 400m);

        var beneficios = new BeneficiosPersonaS4Stub();

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo, beneficios);
        using var client = factory.CreateClient();

        await SembrarPostulanteCompletoAsync(factory, postulanteId, "V-22334455", universidadId, 350m, 3, reloj.AhoraUtc);

        var cicloNoAcum = await SembrarCicloPublicadoAsync(factory, progNoAcumulable, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);
        var cicloCompleto = await SembrarCicloPublicadoAsync(factory, progCompleto, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);
        var cicloParcial1000 = await SembrarCicloPublicadoAsync(factory, progParcial1000, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);
        var cicloParcial400 = await SembrarCicloPublicadoAsync(factory, progParcial400, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);

        // Capa 1: beca activa en 2026-2 y programa no permite acumulación -> 409 + mensaje literal
        beneficios.EstablecerRespuesta(new ResultadoBeneficiosPersonaS4(
            TieneBecaActiva: true,
            ConsultadoEnUtc: reloj.AhoraUtc,
            Beneficios:
            [
                new BeneficioVigenteS4(Guid.NewGuid(), null, Guid.NewGuid(), "2026-2", "PARCIAL", 1000m, "USD", "ACTIVA")
            ]));

        var respCapa1 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloNoAcum)));
        Assert.Equal(HttpStatusCode.Conflict, respCapa1.StatusCode);
        var bodyCapa1 = await respCapa1.Content.ReadAsStringAsync();
        Assert.Contains("DOBLE_BENEFICIO_NO_ACUMULABLE", bodyCapa1);
        Assert.Contains("Ya tienes una beca activa en el periodo 2026-2. Este programa no permite acumular becas.", bodyCapa1);

        // Capa 2: beca activa de programa completo + programa destino completo -> 409
        beneficios.EstablecerRespuesta(new ResultadoBeneficiosPersonaS4(
            TieneBecaActiva: true,
            ConsultadoEnUtc: reloj.AhoraUtc,
            Beneficios:
            [
                new BeneficioVigenteS4(Guid.NewGuid(), null, Guid.NewGuid(), "2026-2", "COMPLETO", 1500m, "USD", "ACTIVA")
            ]));

        var respCapa2 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloCompleto)));
        Assert.Equal(HttpStatusCode.Conflict, respCapa2.StatusCode);
        Assert.Contains("DOBLE_BENEFICIO_PROGRAMA_COMPLETO", await respCapa2.Content.ReadAsStringAsync());

        // Capa 3: beca activa parcial 2000 + destino parcial 1000 > costo matrícula 2500 -> 409
        beneficios.EstablecerRespuesta(new ResultadoBeneficiosPersonaS4(
            TieneBecaActiva: true,
            ConsultadoEnUtc: reloj.AhoraUtc,
            Beneficios:
            [
                new BeneficioVigenteS4(Guid.NewGuid(), null, Guid.NewGuid(), "2026-2", "PARCIAL", 2000m, "USD", "ACTIVA")
            ]));

        var respCapa3 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloParcial1000)));
        Assert.Equal(HttpStatusCode.Conflict, respCapa3.StatusCode);
        Assert.Contains("DOBLE_BENEFICIO_TOPE_MATRICULA", await respCapa3.Content.ReadAsStringAsync());

        // Acumulación permitida: 2000 + 400 <= 2500 -> 201 Created
        var respPermitida = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloParcial400)));
        Assert.Equal(HttpStatusCode.Created, respPermitida.StatusCode);

        // Fail closed (R39): indisponibilidad de S4 -> 503 ServiceUnavailable y no crea postulación pendiente
        beneficios.SimularCaida = true;
        var resp503 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloParcial1000)));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp503.StatusCode);
        Assert.Contains(ConsultaBeneficiosPersonaHttp.CodigoServicioNoDisponible, await resp503.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        Assert.Equal(1, await db.Postulaciones.CountAsync());
    }

    [Fact]
    public async Task HU01_1_E5_E8_E9_Autorizacion_Socioeconomica_Aislamiento_Horizontal_Y_Auditoria_Accesos_Denegados()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 12, 16, 0, 0, TimeSpan.Zero));
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var postulanteTitularId = Guid.NewGuid();
        var otroPostulanteId = Guid.NewGuid();
        var evaluadorAsignadoId = Guid.NewGuid();
        var evaluadorNoAsignadoId = Guid.NewGuid();
        var adminFinancieroId = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaId, AlcancePrograma.Parcial, false, 700m)
            .ConUniversidad(universidadId, "Universidad A", 2500m);

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo, new BeneficiosPersonaS4Stub());
        using var client = factory.CreateClient();

        await SembrarPostulanteCompletoAsync(factory, postulanteTitularId, "V-30111222", universidadId, 450m, 5, reloj.AhoraUtc);
        var cicloId = await SembrarCicloPublicadoAsync(factory, programaId, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);

        var respCrear = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteTitularId,
            body: new CrearPostulacionRequest(cicloId)));
        Assert.Equal(HttpStatusCode.Created, respCrear.StatusCode);
        var postulacion = (await respCrear.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;

        // Asignar evaluador a la postulación
        using (var scopeSeed = factory.Services.CreateScope())
        {
            var dbSeed = scopeSeed.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var entidad = await dbSeed.Postulaciones
                .Include(p => p.EvaluadoresAsignados)
                .SingleAsync(p => p.Id == postulacion.Id);
            entidad.AsignarEvaluador(evaluadorAsignadoId);
            await dbSeed.SaveChangesAsync();
        }

        // HU-01.1 E5: evaluador asignado SÍ ve datos socioeconómicos
        var respEvalAsignado = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, $"/api/v1/postulaciones/{postulacion.Id}", "EVALUADOR", usuarioId: evaluadorAsignadoId));
        Assert.Equal(HttpStatusCode.OK, respEvalAsignado.StatusCode);
        var dtoAsignado = (await respEvalAsignado.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;
        Assert.NotNull(dtoAsignado.CopiaPerfil.DatosSocioeconomicos);
        Assert.Equal(450m, dtoAsignado.CopiaPerfil.DatosSocioeconomicos!.IngresoFamiliar);

        // HU-01.1 E5: administrador financiero NO ve datos socioeconómicos
        var respAdminFin = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, $"/api/v1/postulaciones/{postulacion.Id}", "ADMIN_FINANCIERO", usuarioId: adminFinancieroId));
        Assert.Equal(HttpStatusCode.OK, respAdminFin.StatusCode);
        var dtoAdminFin = (await respAdminFin.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;
        Assert.Null(dtoAdminFin.CopiaPerfil.DatosSocioeconomicos);

        // HU-01.1 E9: evaluador NO asignado no ve datos socioeconómicos y persiste en auditoria_accesos_denegados
        var corrNoAsignado = Guid.NewGuid();
        var reqEvalNoAsignado = CrearSolicitud(
            HttpMethod.Get, $"/api/v1/postulaciones/{postulacion.Id}", "EVALUADOR", usuarioId: evaluadorNoAsignadoId);
        reqEvalNoAsignado.Headers.Add("X-Correlation-Id", corrNoAsignado.ToString());
        var respEvalNoAsignado = await client.SendAsync(reqEvalNoAsignado);
        Assert.Equal(HttpStatusCode.OK, respEvalNoAsignado.StatusCode);
        var dtoNoAsignado = (await respEvalNoAsignado.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;
        Assert.Null(dtoNoAsignado.CopiaPerfil.DatosSocioeconomicos);

        // HU-01.1 E8: aislamiento horizontal entre postulantes -> 403 Forbidden + auditoría
        var respOtroPostulante = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, $"/api/v1/postulaciones/{postulacion.Id}", "POSTULANTE", usuarioId: otroPostulanteId));
        Assert.Equal(HttpStatusCode.Forbidden, respOtroPostulante.StatusCode);
        Assert.Contains("ACCESO_DENEGADO_POSTULACION", await respOtroPostulante.Content.ReadAsStringAsync());

        // Verificar registros persistidos en auditoria_accesos_denegados
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var auditorias = await db.AuditoriaAccesosDenegados
            .Where(a => a.RecursoId == postulacion.Id)
            .ToListAsync();

        Assert.Contains(auditorias, a =>
            a.ActorUsuarioId == evaluadorNoAsignadoId &&
            a.Accion == "CONSULTAR_DATOS_SOCIOECONOMICOS" &&
            a.CorrelationId == corrNoAsignado);
        Assert.Contains(auditorias, a =>
            a.ActorUsuarioId == otroPostulanteId &&
            a.Accion == "CONSULTAR_DETALLE");
    }

    [Fact]
    public async Task HU05_1_Retiro_Voluntario_Cancelacion_Aislamiento_Bloqueo_EnEvaluacion_Y_Consulta_Retiros()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 14, 16, 0, 0, TimeSpan.Zero));
        var programaId = Guid.NewGuid();
        var otroProgramaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var otroPostulanteId = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaId, AlcancePrograma.Parcial, false, 700m)
            .ConUniversidad(universidadId, "Universidad A", 2500m);

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo, new BeneficiosPersonaS4Stub());
        using var client = factory.CreateClient();

        await SembrarPostulanteCompletoAsync(factory, postulanteId, "V-25111222", universidadId, 380m, 4, reloj.AhoraUtc);
        var cicloId = await SembrarCicloPublicadoAsync(factory, programaId, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);

        // HU-05.1 E6: ciclo sin retiros informa mensaje literal
        var respSinRetiros = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, $"/api/v1/ciclos/{cicloId}/retiros", "COORDINADOR", programas: [programaId]));
        Assert.Equal(HttpStatusCode.OK, respSinRetiros.StatusCode);
        var listaVacia = (await respSinRetiros.Content.ReadFromJsonAsync<ListaRetirosCicloDto>(JsonOptions))!;
        Assert.Empty(listaVacia.Retiros);
        Assert.Equal("No hay postulaciones retiradas en este ciclo.", listaVacia.Mensaje);

        // Coordinador de otro programa -> 403 Forbidden
        var respCoordAjeno = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, $"/api/v1/ciclos/{cicloId}/retiros", "COORDINADOR", programas: [otroProgramaId]));
        Assert.Equal(HttpStatusCode.Forbidden, respCoordAjeno.StatusCode);

        // Crear postulación #1 (para retiro)
        var post1 = (await (await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloId)))).Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;

        // H-3: no se permiten dos postulaciones activas del mismo postulante al mismo ciclo -> 409 Conflict
        var respDuplicada = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloId)));
        Assert.Equal(HttpStatusCode.Conflict, respDuplicada.StatusCode);
        Assert.Contains("POSTULACION_DUPLICADA_CICLO", await respDuplicada.Content.ReadAsStringAsync());

        // HU-05.1 E3: cancelar confirmación mantiene el estado intacto
        var respCancelado = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, $"/api/v1/postulaciones/{post1.Id}/retirar", "POSTULANTE", usuarioId: postulanteId,
            body: new RetirarPostulacionRequest(Confirmado: false)));
        Assert.Equal(HttpStatusCode.OK, respCancelado.StatusCode);
        var dtoCancelado = (await respCancelado.Content.ReadFromJsonAsync<RetiroPostulacionResultadoDto>(JsonOptions))!;
        Assert.False(dtoCancelado.RetiroEjecutado);
        Assert.Equal(EstadoPostulacion.Recibida, dtoCancelado.Estado);

        // HU-05.1 E7: otro postulante intenta retirar -> 403 Forbidden + auditoría
        var respAjeno = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, $"/api/v1/postulaciones/{post1.Id}/retirar", "POSTULANTE", usuarioId: otroPostulanteId,
            body: new RetirarPostulacionRequest(Confirmado: true)));
        Assert.Equal(HttpStatusCode.Forbidden, respAjeno.StatusCode);
        Assert.Contains("ACCESO_DENEGADO_RETIRO", await respAjeno.Content.ReadAsStringAsync());

        // HU-05.1 E1: retiro confirmado -> 200 OK + RegistroDecision (RETIRO) + Outbox
        var fechaRetiro = new DateTimeOffset(2026, 10, 15, 18, 30, 0, TimeSpan.Zero);
        reloj.EstablecerUtc(fechaRetiro);
        var corrRetiro = Guid.NewGuid();
        var reqRetirar = CrearSolicitud(
            HttpMethod.Post, $"/api/v1/postulaciones/{post1.Id}/retirar", "POSTULANTE", usuarioId: postulanteId,
            body: new RetirarPostulacionRequest(Confirmado: true, Justificacion: "Cambio de planes académicos"));
        reqRetirar.Headers.Add("X-Correlation-Id", corrRetiro.ToString());

        var respRetiro = await client.SendAsync(reqRetirar);
        Assert.Equal(HttpStatusCode.OK, respRetiro.StatusCode);
        var dtoRetiro = (await respRetiro.Content.ReadFromJsonAsync<RetiroPostulacionResultadoDto>(JsonOptions))!;
        Assert.True(dtoRetiro.RetiroEjecutado);
        Assert.Equal(EstadoPostulacion.Retirada, dtoRetiro.Estado);
        Assert.Equal(MotivoRetiro.Voluntario, dtoRetiro.MotivoRetiro);
        Assert.Equal(fechaRetiro, dtoRetiro.FechaRetiroUtc);
        Assert.Equal(corrRetiro, dtoRetiro.CorrelationId);

        // Verificar RegistroDecision (RETIRO) + Outbox
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var decision = await db.Set<RegistroDecision>()
                .SingleAsync(d => d.Sujeto.Id == post1.Id.ToString() && d.Tipo == TipoDecision.RETIRO);
            Assert.Equal(corrRetiro, decision.CorrelationId);
            Assert.Equal("Recibida", decision.EstadoAnterior);
            Assert.Equal("Retirada", decision.EstadoNuevo);

            Assert.True(await db.OutboxMessages.AnyAsync(o => o.CorrelationId == corrRetiro && o.EventType == nameof(DecisionRegistradaV1)));
        }

        // Tras retirar post1, se permite crear una nueva postulación al mismo ciclo (para pasar a EnEvaluacion)
        var respPost2 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, "/api/v1/postulaciones", "POSTULANTE", usuarioId: postulanteId,
            body: new CrearPostulacionRequest(cicloId)));
        Assert.Equal(HttpStatusCode.Created, respPost2.StatusCode);
        var post2 = (await respPost2.Content.ReadFromJsonAsync<PostulacionDto>(JsonOptions))!;

        // HU-05.1 E2: bloqueo en estado EnEvaluacion con 409 Conflict y mensaje literal
        using (var scopeEval = factory.Services.CreateScope())
        {
            var dbEval = scopeEval.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var entidad2 = await dbEval.Postulaciones.SingleAsync(p => p.Id == post2.Id);
            entidad2.MarcarEnVerificacion();
            entidad2.MarcarEnEvaluacion();
            await dbEval.SaveChangesAsync();
        }

        var respEnEval = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post, $"/api/v1/postulaciones/{post2.Id}/retirar", "POSTULANTE", usuarioId: postulanteId,
            body: new RetirarPostulacionRequest(Confirmado: true)));
        Assert.Equal(HttpStatusCode.Conflict, respEnEval.StatusCode);
        var bodyEnEval = await respEnEval.Content.ReadAsStringAsync();
        Assert.Contains("RETIRO_NO_PERMITIDO", bodyEnEval);
        Assert.Contains("Tu postulación ya está en evaluación. No se puede retirar.", bodyEnEval);

        // HU-05.1 E4 y E5: coordinador consulta retiros en periodo vigente y en un periodo posterior (2027-1)
        reloj.EstablecerUtc(new DateTimeOffset(2027, 3, 1, 16, 0, 0, TimeSpan.Zero));
        var respRetiros = await client.SendAsync(CrearSolicitud(
            HttpMethod.Get, $"/api/v1/ciclos/{cicloId}/retiros", "COORDINADOR", programas: [programaId]));
        Assert.Equal(HttpStatusCode.OK, respRetiros.StatusCode);
        var listaRetiros = (await respRetiros.Content.ReadFromJsonAsync<ListaRetirosCicloDto>(JsonOptions))!;
        Assert.Null(listaRetiros.Mensaje);
        var item = Assert.Single(listaRetiros.Retiros);
        Assert.Equal(post1.Id, item.Id);
        Assert.Equal(EstadoPostulacion.Retirada, item.Estado);
        Assert.Equal(MotivoRetiro.Voluntario, item.MotivoRetiro);
        Assert.Equal(fechaRetiro, item.FechaRetiroUtc);
    }

    [Fact]
    public async Task HU05_1_E8_Concurrencia_Optimista_Entre_Retiro_Y_Paso_A_EnEvaluacion_Devuelve_409_Conflict()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 14, 16, 0, 0, TimeSpan.Zero));
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        var catalogo = new CatalogoS2Stub()
            .ConPeriodo("2026-2")
            .ConPrograma(programaId, AlcancePrograma.Parcial, false, 700m)
            .ConUniversidad(universidadId, "Universidad A", 2500m);

        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo, new BeneficiosPersonaS4Stub());

        await SembrarPostulanteCompletoAsync(factory, postulanteId, "V-28111222", universidadId, 380m, 4, reloj.AhoraUtc);
        var cicloId = await SembrarCicloPublicadoAsync(factory, programaId, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);

        Guid postulacionId;
        using (var scopeSeed = factory.Services.CreateScope())
        {
            var dbSeed = scopeSeed.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var postulante = await dbSeed.Postulantes.SingleAsync(p => p.Id == postulanteId);
            var ciclo = await dbSeed.CiclosPostulacion.SingleAsync(c => c.Id == cicloId);
            var postulacion = Postulacion.Crear(postulante, ciclo, reloj.AhoraUtc);
            postulacion.MarcarEnVerificacion();
            dbSeed.Postulaciones.Add(postulacion);
            await dbSeed.SaveChangesAsync();
            postulacionId = postulacion.Id;
        }

        // 1. Nivel persistencia (ADR-25): dos lectores cargan la misma versión en EnVerificacion;
        // uno transiciona a EnEvaluacion y el retiro concurrente falla con DbUpdateConcurrencyException.
        using (var scopeEval = factory.Services.CreateScope())
        using (var scopeRetiro = factory.Services.CreateScope())
        {
            var dbEval = scopeEval.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var dbRetiro = scopeRetiro.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();

            var copiaEval = await dbEval.Postulaciones.SingleAsync(p => p.Id == postulacionId);
            var copiaRetiro = await dbRetiro.Postulaciones.SingleAsync(p => p.Id == postulacionId);

            copiaEval.MarcarEnEvaluacion();
            await dbEval.SaveChangesAsync();

            copiaRetiro.RetirarVoluntariamente(postulanteId, "Retiro concurrente", reloj.AhoraUtc);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbRetiro.SaveChangesAsync());
        }

        // Verificar que la postulación quedó en un único estado consistente (EnEvaluacion)
        using (var scopeVerify = factory.Services.CreateScope())
        {
            var dbVerify = scopeVerify.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var final = await dbVerify.Postulaciones.SingleAsync(p => p.Id == postulacionId);
            Assert.Equal(EstadoPostulacion.EnEvaluacion, final.Estado);
            Assert.Null(final.FechaRetiroUtc);
        }

        // 2. Nivel HTTP: DbUpdateConcurrencyException en POST /retirar se traduce a 409 Conflict (RFC 9457)
        await using var factoryConflicto = new PostulacionEvaluacionApiFactory(
            reloj,
            catalogo,
            new BeneficiosPersonaS4Stub(),
            configurarServiciosExtra: services =>
            {
                services.RemoveAll<IUnidadAtomicaPostulacionEvaluacion>();
                services.AddScoped<IUnidadAtomicaPostulacionEvaluacion, UnidadAtomicaConConflictoStub>();
            });

        await SembrarPostulanteCompletoAsync(factoryConflicto, postulanteId, "V-28111222", universidadId, 380m, 4, reloj.AhoraUtc);
        var cicloConflictoId = await SembrarCicloPublicadoAsync(factoryConflicto, programaId, "2026-2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), reloj.AhoraUtc);

        Guid postConflictoId;
        using (var scopeSeed2 = factoryConflicto.Services.CreateScope())
        {
            var dbSeed2 = scopeSeed2.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var postulante = await dbSeed2.Postulantes.SingleAsync(p => p.Id == postulanteId);
            var ciclo = await dbSeed2.CiclosPostulacion.SingleAsync(c => c.Id == cicloConflictoId);
            var postulacion = Postulacion.Crear(postulante, ciclo, reloj.AhoraUtc);
            postulacion.MarcarEnVerificacion();
            dbSeed2.Postulaciones.Add(postulacion);
            await dbSeed2.SaveChangesAsync();
            postConflictoId = postulacion.Id;
        }

        using var clientConflicto = factoryConflicto.CreateClient();
        var resp409 = await clientConflicto.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            $"/api/v1/postulaciones/{postConflictoId}/retirar",
            "POSTULANTE",
            usuarioId: postulanteId,
            body: new RetirarPostulacionRequest(Confirmado: true)));
        Assert.Equal(HttpStatusCode.Conflict, resp409.StatusCode);
        Assert.Equal("application/problem+json", resp409.Content.Headers.ContentType?.MediaType);
        Assert.Contains("CONCURRENCIA_CONFLICTO", await resp409.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HU01_1_Colision_Concurrente_Indice_Unico_Cedula_Devuelve_409_CEDULA_DUPLICADA()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 15, 16, 0, 0, TimeSpan.Zero));
        var catalogo = new CatalogoS2Stub().ConPeriodo("2026-2");

        await using var factory = new PostulacionEvaluacionApiFactory(
            reloj,
            catalogo,
            configurarServiciosExtra: services =>
            {
                services.RemoveAll<IPostulanteRepository>();
                services.AddScoped<IPostulanteRepository>(sp =>
                    new PostulanteRepositorySinPrecheckCedula(
                        new PostulanteRepository(sp.GetRequiredService<PostulacionEvaluacionDbContext>())));
            });

        var postulante1Id = Guid.NewGuid();
        var postulante2Id = Guid.NewGuid();
        await SembrarPostulanteAsync(factory, postulante1Id, "V-31111222", "uno@ucab.edu.ve", "+584141110001", reloj.AhoraUtc);
        await SembrarPostulanteAsync(factory, postulante2Id, "V-32222333", "dos@ucab.edu.ve", "+584141110002", reloj.AhoraUtc);

        // 1. Nivel repositorio: colisión directa contra ux_postulantes_cedula_normalizada -> ExcepcionDeDominio(CEDULA_DUPLICADA)
        using (var scope = factory.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IPostulanteRepository>();
            var postulante2 = (await repo.ObtenerPorIdAsync(postulante2Id))!;
            postulante2.ActualizarSeccionPersonalAcademica(reloj.AhoraUtc, cedula: new Cedula("V-31111222"));

            var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => repo.GuardarCambiosAsync());
            Assert.Equal("CEDULA_DUPLICADA", ex.Codigo);
            Assert.Equal("Ya existe una cuenta registrada con esta cédula.", ex.Message);
        }

        // 2. Nivel HTTP: carrera concurrente donde el pre-check no ve la colisión -> 409 Conflict + CEDULA_DUPLICADA
        using var client = factory.CreateClient();
        var resp409 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            "/api/v1/postulantes/mi-perfil",
            "POSTULANTE",
            usuarioId: postulante2Id,
            body: new ActualizarMiPerfilRequest(Cedula: "V-31111222")));

        Assert.Equal(HttpStatusCode.Conflict, resp409.StatusCode);
        Assert.Equal("application/problem+json", resp409.Content.Headers.ContentType?.MediaType);
        var body = await resp409.Content.ReadAsStringAsync();
        Assert.Contains("CEDULA_DUPLICADA", body);
        Assert.Contains("Ya existe una cuenta registrada con esta cédula.", body);
    }

    [Fact]
    public async Task AuditoriaAccesoDenegado_Es_AppendOnly_Bloquea_Modificacion_Y_Eliminacion_En_Interceptor()
    {
        var reloj = new RelojPruebaMutable(new DateTimeOffset(2026, 10, 15, 16, 0, 0, TimeSpan.Zero));
        await using var factory = new PostulacionEvaluacionApiFactory(reloj, new CatalogoS2Stub());

        var auditoriaId = Guid.Empty;
        using (var scopeSeed = factory.Services.CreateScope())
        {
            var dbSeed = scopeSeed.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var registro = AuditoriaAccesoDenegado.Crear(
                actorUsuarioId: Guid.NewGuid(),
                actorRol: "POSTULANTE",
                recursoTipo: "POSTULACION",
                recursoId: Guid.NewGuid(),
                accion: "CONSULTAR_DETALLE",
                motivo: "Intento horizontal bloqueado",
                correlationId: Guid.NewGuid(),
                ocurridoEnUtc: reloj.AhoraUtc);
            dbSeed.AuditoriaAccesosDenegados.Add(registro);
            await dbSeed.SaveChangesAsync();
            auditoriaId = registro.Id;
        }

        // Intentar modificar -> InvalidOperationException (async y sync)
        using (var scopeMod = factory.Services.CreateScope())
        {
            var dbMod = scopeMod.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var entidad = await dbMod.AuditoriaAccesosDenegados.SingleAsync(a => a.Id == auditoriaId);
            dbMod.Entry(entidad).Property(a => a.Motivo).CurrentValue = "Motivo alterado";

            await Assert.ThrowsAsync<InvalidOperationException>(() => dbMod.SaveChangesAsync());
            Assert.Throws<InvalidOperationException>(() => dbMod.SaveChanges());
        }

        // Intentar eliminar -> InvalidOperationException (async y sync)
        using (var scopeDel = factory.Services.CreateScope())
        {
            var dbDel = scopeDel.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var entidad = await dbDel.AuditoriaAccesosDenegados.SingleAsync(a => a.Id == auditoriaId);
            dbDel.AuditoriaAccesosDenegados.Remove(entidad);

            await Assert.ThrowsAsync<InvalidOperationException>(() => dbDel.SaveChangesAsync());
            Assert.Throws<InvalidOperationException>(() => dbDel.SaveChanges());
        }

        // Verificar que la fila original sigue intacta
        using (var scopeVerif = factory.Services.CreateScope())
        {
            var dbVerif = scopeVerif.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            var intacta = await dbVerif.AuditoriaAccesosDenegados.SingleAsync(a => a.Id == auditoriaId);
            Assert.Equal("Intento horizontal bloqueado", intacta.Motivo);
        }
    }

    private static async Task SembrarPostulanteAsync(
        PostulacionEvaluacionApiFactory factory,
        Guid usuarioId,
        string cedula,
        string correo,
        string telefono,
        DateTimeOffset ahoraUtc)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var postulante = Postulante.CrearDesdeRegistro(
            usuarioId,
            new Cedula(cedula),
            new Contacto(correo, telefono),
            ahoraUtc);
        db.Postulantes.Add(postulante);
        await db.SaveChangesAsync();
    }

    private static async Task SembrarPostulanteCompletoAsync(
        PostulacionEvaluacionApiFactory factory,
        Guid usuarioId,
        string cedula,
        Guid universidadId,
        decimal ingresoFamiliar,
        int composicionFamiliar,
        DateTimeOffset ahoraUtc)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var postulante = Postulante.CrearDesdeRegistro(
            usuarioId,
            new Cedula(cedula),
            new Contacto($"{usuarioId:N}@ucab.edu.ve", "+584140001122"),
            ahoraUtc);
        postulante.ActualizarSeccionPersonalAcademica(
            ahoraUtc,
            universidadId: universidadId,
            condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            ahoraUtc,
            ingresoFamiliar: ingresoFamiliar,
            monedaIngreso: "USD",
            composicionFamiliar: composicionFamiliar);
        db.Postulantes.Add(postulante);
        await db.SaveChangesAsync();
    }

    private static async Task<Guid> SembrarCicloPublicadoAsync(
        PostulacionEvaluacionApiFactory factory,
        Guid programaId,
        string codigoPeriodo,
        DateOnly apertura,
        DateOnly cierre,
        DateTimeOffset ahoraUtc,
        IEnumerable<DocumentoRequerido>? documentos = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var ciclo = CicloPostulacion.Crear(
            programaId,
            new CodigoPeriodo(codigoPeriodo),
            apertura,
            cierre,
            cupoNuevos: 20,
            documentos: documentos);
        ciclo.Publicar(ahoraUtc);
        db.CiclosPostulacion.Add(ciclo);
        await db.SaveChangesAsync();
        return ciclo.Id;
    }

    private static HttpRequestMessage CrearSolicitud(
        HttpMethod metodo,
        string ruta,
        string rol,
        Guid? usuarioId = null,
        IReadOnlyCollection<Guid>? programas = null,
        object? body = null)
    {
        var req = new HttpRequestMessage(metodo, ruta);
        req.Headers.Add("X-Actor-Usuario-Id", (usuarioId ?? Guid.NewGuid()).ToString());
        req.Headers.Add("X-Actor-Rol", rol);
        if (programas is { Count: > 0 })
        {
            req.Headers.Add("X-Actor-Programas", string.Join(",", programas));
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body, options: JsonOptions);
        }

        CiclosPostulacionApiTests.FirmarExpediente(req);
        return req;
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
        private readonly Dictionary<Guid, ResumenProgramaS2> _programas = new();
        private readonly Dictionary<Guid, ResumenUniversidadS2> _universidades = new();

        public CatalogoS2Stub ConPeriodo(string codigoPeriodo)
        {
            _periodos.Add(codigoPeriodo);
            return this;
        }

        public CatalogoS2Stub ConPrograma(
            Guid programaId,
            AlcancePrograma alcance,
            bool permiteAcumulacion,
            decimal montoPeriodo,
            string moneda = "USD")
        {
            _programas[programaId] = new ResumenProgramaS2(
                programaId,
                $"Programa {programaId:N}",
                alcance,
                permiteAcumulacion,
                montoPeriodo,
                moneda,
                Activo: true);
            return this;
        }

        public CatalogoS2Stub ConUniversidad(
            Guid universidadId,
            string nombre,
            decimal? costoMatricula = null,
            DateOnly? inicioInscripciones = null)
        {
            _universidades[universidadId] = new ResumenUniversidadS2(
                universidadId,
                nombre,
                Activa: true,
                CarrerasHabilitadas: ["Ingeniería Civil", "Ingeniería Informática"],
                CostoMatriculaVigente: costoMatricula,
                MonedaMatricula: "USD",
                InicioInscripciones: inicioInscripciones);
            return this;
        }

        public Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult(_periodos.Contains(codigoPeriodo));

        public Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(_programas.ContainsKey(programaId));

        public Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default) =>
            Task.FromResult(_universidades.TryGetValue(universidadId, out var u) ? u.InicioInscripciones : null);

        public Task<ResumenProgramaS2?> ObtenerProgramaAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(_programas.TryGetValue(programaId, out var p) ? p : null);

        public Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default) =>
            Task.FromResult(_universidades.TryGetValue(universidadId, out var u) ? u : null);
    }

    private sealed class BeneficiosPersonaS4Stub : IConsultaBeneficiosPersona
    {
        private ResultadoBeneficiosPersonaS4 _respuesta = new(
            TieneBecaActiva: false,
            ConsultadoEnUtc: DateTimeOffset.UtcNow,
            Beneficios: []);

        public bool SimularCaida { get; set; }

        public void EstablecerRespuesta(ResultadoBeneficiosPersonaS4 respuesta) => _respuesta = respuesta;

        public Task<ResultadoBeneficiosPersonaS4> ConsultarBeneficiosVigentesAsync(
            Guid postulanteId,
            string codigoPeriodo,
            CancellationToken ct = default)
        {
            if (SimularCaida)
            {
                throw new ExcepcionDeDominio(
                    "El servicio de becas (S4) no está disponible en este momento.",
                    ConsultaBeneficiosPersonaHttp.CodigoServicioNoDisponible);
            }

            return Task.FromResult(_respuesta);
        }
    }

    private sealed class UnidadAtomicaConConflictoStub : IUnidadAtomicaPostulacionEvaluacion
    {
        public Task<RegistroDecision> ConfirmarConDecisionAsync(
            Func<CancellationToken, Task<RegistroDecision>> accionMutacion,
            CancellationToken ct = default) =>
            throw new DbUpdateConcurrencyException("Conflicto simulado de concurrencia optimista entre retiro e inicio de evaluación (HU-05.1 E8).");
    }

    private sealed class PostulanteRepositorySinPrecheckCedula(PostulanteRepository interno) : IPostulanteRepository
    {
        public Task<Postulante?> ObtenerPorIdAsync(Guid postulanteId, CancellationToken ct = default) =>
            interno.ObtenerPorIdAsync(postulanteId, ct);

        public Task<Postulante?> ObtenerPorCedulaAsync(string cedulaNormalizada, CancellationToken ct = default) =>
            interno.ObtenerPorCedulaAsync(cedulaNormalizada, ct);

        public Task<bool> ExisteCedulaAsync(
            string cedulaNormalizada,
            Guid? excluirPostulanteId = null,
            CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task AgregarAsync(Postulante postulante, CancellationToken ct = default) =>
            interno.AgregarAsync(postulante, ct);

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default) =>
            interno.GuardarCambiosAsync(ct);
    }

    private sealed class PostulacionEvaluacionApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _conexion;
        private readonly IRelojNegocio _reloj;
        private readonly IConsultorCatalogoS2 _catalogo;
        private readonly IConsultaBeneficiosPersona _beneficios;
        private readonly Action<IServiceCollection>? _configurarServiciosExtra;

        public PostulacionEvaluacionApiFactory(
            IRelojNegocio reloj,
            IConsultorCatalogoS2 catalogo,
            IConsultaBeneficiosPersona? beneficios = null,
            Action<IServiceCollection>? configurarServiciosExtra = null)
        {
            SQLitePCL.Batteries_V2.Init();
            _conexion = new SqliteConnection("DataSource=:memory:");
            _conexion.Open();
            _reloj = reloj;
            _catalogo = catalogo;
            _beneficios = beneficios ?? new BeneficiosPersonaS4Stub();
            _configurarServiciosExtra = configurarServiciosExtra;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SesionToken:SigningKey", CiclosPostulacionApiTests.JwtKey);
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

                services.RemoveAll<IConsultaBeneficiosPersona>();
                services.AddSingleton(_beneficios);

                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton(_reloj);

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
