using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.LineaTiempo;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using static Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LineaTiempo.DecisionesLineaTiempoPrueba;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LineaTiempo;

/// <summary>
/// Escenarios de HU-28.1 de punta a punta: DecisionRegistradaV1 → proyector → MongoDB → rutas de S6.
/// </summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class LineaTiempoBecaApiTests(MongoLecturaFixture mongo)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly DateTimeOffset Base = new(2026, 9, 1, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Escenario_Linea_De_Tiempo_Con_Varios_Eventos()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var ingenieria = Guid.NewGuid();
        var pedro = Guid.NewGuid();
        var beca = Guid.NewGuid();

        await app.ProyectarAsync(
            DeBeca(TipoDecision.RENOVACION_APROBADA, beca, ingenieria, pedro, Base.AddDays(180)),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, ingenieria, pedro, Base.AddDays(30), new { monto = 300m, moneda = "USD" }),
            Otorgamiento(beca, ingenieria, pedro, Base),
            DeBeca(TipoDecision.SUSPENSION, beca, ingenieria, null, Base.AddDays(100), estadoNuevo: "Suspendida"),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, ingenieria, pedro, Base.AddDays(60), new { monto = 300m, moneda = "USD" }),
            DeBeca(TipoDecision.REPORTE_ACADEMICO, beca, ingenieria, pedro, Base.AddDays(90), new { codigoPeriodo = "2026-2" }, servicio: "S5"),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, ingenieria, pedro, Base.AddDays(10), new { monto = 300m, moneda = "USD" }));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Coordinador(ingenieria));

        Assert.Equal(7, linea.Total);
        Assert.Equal(7, linea.Eventos.Count);
        Assert.Equal(
            new[] { "OFERTA_ACEPTADA", "PAGO_CONFIRMADO", "PAGO_CONFIRMADO", "PAGO_CONFIRMADO", "REPORTE_ACADEMICO", "SUSPENSION", "RENOVACION_APROBADA" },
            linea.Eventos.Select(e => e.Tipo));
        Assert.Equal(linea.Eventos.OrderBy(e => e.OcurridoEn).Select(e => e.EventoId), linea.Eventos.Select(e => e.EventoId));
        Assert.All(linea.Eventos, e =>
        {
            Assert.Equal(TimeSpan.FromHours(-4), e.OcurridoEn.Offset);
            Assert.False(string.IsNullOrWhiteSpace(e.Etiqueta));
            Assert.NotNull(e.Detalle);
        });
        Assert.Equal("300", linea.Eventos[1].Detalle["monto"]);
    }

    [Fact]
    public async Task Escenario_Beca_Recien_Otorgada()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var ana = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(Otorgamiento(beca, programa, ana, Base));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Coordinador(programa));

        var unico = Assert.Single(linea.Eventos);
        Assert.Equal("Otorgamiento", unico.Etiqueta);
        Assert.Equal("OTORGAMIENTO", unico.Categoria);
    }

    [Fact]
    public async Task Escenario_Detalle_De_Un_Evento_De_Desembolso()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var pago = DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, programa, Guid.NewGuid(), Base.AddDays(5),
            new { desembolsoId = Guid.NewGuid(), pagoId = Guid.NewGuid(), monto = 450.5m, moneda = "USD", destinatario = "BECARIO", fecha = "2026-09-06" },
            justificacion: "Pago confirmado con OTP");
        await app.ProyectarAsync(Otorgamiento(beca, programa, Guid.NewGuid(), Base), pago);

        var respuesta = await ObtenerAsync<EventoLineaTiempoResponse>(
            client, $"/api/v1/lineas-tiempo/becas/{beca}/eventos/{pago.RegistroDecisionId}", Coordinador(programa));

        Assert.Equal(pago.RegistroDecisionId, respuesta.Evento.EventoId);
        Assert.Equal("Desembolso confirmado", respuesta.Evento.Etiqueta);
        Assert.Equal("450.5", respuesta.Evento.Detalle["monto"]);
        Assert.Equal("USD", respuesta.Evento.Detalle["moneda"]);
        Assert.Equal("Pago confirmado con OTP", respuesta.Evento.Justificacion);
        Assert.False(respuesta.Evento.Detalle.ContainsKey("pagoId"));
    }

    [Fact]
    public async Task Escenario_Detalle_De_Un_Evento_De_Reporte_Academico()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var reporte = DeBeca(TipoDecision.REPORTE_ACADEMICO, beca, programa, Guid.NewGuid(), Base.AddDays(90),
            new { reporteId = Guid.NewGuid(), codigoPeriodo = "2026-2", origen = "BECARIO", tardio = false }, servicio: "S5");
        await app.ProyectarAsync(reporte);

        var respuesta = await ObtenerAsync<EventoLineaTiempoResponse>(
            client, $"/api/v1/lineas-tiempo/becas/{beca}/eventos/{reporte.RegistroDecisionId}", Coordinador(programa));

        Assert.Equal("Reporte académico", respuesta.Evento.Etiqueta);
        Assert.Equal("2026-2", respuesta.Evento.Detalle["codigoPeriodo"]);
    }

    [Fact]
    public async Task Escenario_Beca_Que_Quedo_Inactiva()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var ana = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var inactivacion = new DateTimeOffset(2027, 1, 20, 4, 0, 0, TimeSpan.Zero);
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, ana, Base),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, programa, ana, Base.AddDays(10), new { monto = 100m }),
            DeBeca(TipoDecision.INACTIVACION, beca, programa, ana, inactivacion, new { motivo = "Beca no renovada para 2027-1" },
                justificacion: "La beca no se renovó para 2027-1.", estadoNuevo: "Inactiva"));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Coordinador(programa));

        Assert.Equal(3, linea.Eventos.Count);
        var ultimo = linea.Eventos[^1];
        Assert.Equal("INACTIVACION", ultimo.Categoria);
        Assert.Equal("Paso a Inactiva", ultimo.Etiqueta);
        Assert.Equal(inactivacion, ultimo.OcurridoEn);
        Assert.Equal("Beca no renovada para 2027-1", ultimo.Detalle["motivo"]);
    }

    [Fact]
    public async Task Escenario_Pausa_Solicitada_Y_Aprobada()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, titular, Base),
            DeBeca(TipoDecision.PAUSA, beca, programa, titular, Base.AddDays(10), new { fase = "SOLICITADA" }),
            DeBeca(TipoDecision.PAUSA, beca, programa, titular, Base.AddDays(12), new { fase = "APROBADA" }, estadoNuevo: "Suspendida"));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Becario(titular));

        Assert.Equal(new[] { "Otorgamiento", "Pausa solicitada", "Pausa aprobada" }, linea.Eventos.Select(e => e.Etiqueta));
    }

    [Fact]
    public async Task Escenario_Pausa_Rechazada()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, titular, Base),
            DeBeca(TipoDecision.PAUSA, beca, programa, titular, Base.AddDays(10), new { fase = "SOLICITADA" }),
            DeBeca(TipoDecision.PAUSA, beca, programa, titular, Base.AddDays(12), new { fase = "RECHAZADA" }, estadoNuevo: "Activa"));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Becario(titular));

        Assert.Equal(new[] { "Otorgamiento", "Pausa solicitada", "Pausa rechazada" }, linea.Eventos.Select(e => e.Etiqueta));
    }

    [Fact]
    public async Task Escenario_Registro_De_Pausa_Sin_Fase()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, titular, Base),
            DeBeca(TipoDecision.PAUSA, beca, programa, titular, Base.AddDays(10)));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Coordinador(programa));

        Assert.Equal(new[] { "Otorgamiento", "Pausa" }, linea.Eventos.Select(e => e.Etiqueta));
    }

    [Fact]
    public async Task Escenario_Verificacion_No_Favorable()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, titular, Base),
            DeBeca(TipoDecision.PAUSA, beca, programa, titular, Base.AddDays(12), new { fase = "APROBADA" }, estadoNuevo: "Suspendida"),
            DeBeca(TipoDecision.REACTIVACION, beca, programa, titular, Base.AddDays(90), new { resultado = "NO_FAVORABLE" }, estadoNuevo: "Suspendida"));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Becario(titular));

        Assert.Equal(new[] { "Otorgamiento", "Pausa aprobada", "Verificación académica no favorable" }, linea.Eventos.Select(e => e.Etiqueta));
    }

    [Fact]
    public async Task Escenario_Verificacion_Favorable()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, titular, Base),
            DeBeca(TipoDecision.PAUSA, beca, programa, titular, Base.AddDays(12), new { fase = "APROBADA" }, estadoNuevo: "Suspendida"),
            DeBeca(TipoDecision.REACTIVACION, beca, programa, titular, Base.AddDays(90), new { resultado = "FAVORABLE" }, estadoNuevo: "Activa"));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Becario(titular));

        Assert.Equal(new[] { "Otorgamiento", "Pausa aprobada", "Reactivación" }, linea.Eventos.Select(e => e.Etiqueta));
    }

    [Fact]
    public async Task Escenario_Linea_De_Tiempo_Propia()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var pedro = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, pedro, Base),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, programa, pedro, Base.AddDays(10), new { monto = 100m, moneda = "USD", metodo = "TRANSFERENCIA" }),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, programa, pedro, Base.AddDays(40), new { monto = 100m, moneda = "USD" }),
            DeBeca(TipoDecision.SUSPENSION, beca, programa, null, Base.AddDays(50), new { accionRequerida = "Entregar constancia" },
                justificacion: "Bajo rendimiento académico", estadoNuevo: "Suspendida"));

        var linea = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Becario(pedro));

        Assert.Equal(4, linea.Eventos.Count);
        Assert.Equal(linea.Eventos.OrderBy(e => e.OcurridoEn).Select(e => e.EventoId), linea.Eventos.Select(e => e.EventoId));
        Assert.Equal("100", linea.Eventos[1].Detalle["monto"]);
        Assert.False(linea.Eventos[1].Detalle.ContainsKey("metodo"));
        Assert.Equal("Bajo rendimiento académico", linea.Eventos[3].Justificacion);
        Assert.All(linea.Eventos, e => Assert.Null(e.ActorRol));
    }

    [Fact]
    public async Task Escenario_Mismos_Eventos_Que_El_Coordinador()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var pedro = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, pedro, Base),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, programa, pedro, Base.AddDays(10), new { monto = 100m }),
            DeBeca(TipoDecision.SUSPENSION, beca, programa, null, Base.AddDays(20)),
            DeBeca(TipoDecision.REANUDACION, beca, programa, null, Base.AddDays(30), justificacion: "Constancia médica recibida"),
            DeBeca(TipoDecision.REPORTE_ACADEMICO, beca, programa, pedro, Base.AddDays(40), new { codigoPeriodo = "2026-2" }, servicio: "S5"));

        var coordinador = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Coordinador(programa));
        var becario = await ObtenerAsync<LineaTiempoBecaResponse>(client, $"/api/v1/lineas-tiempo/becas/{beca}", Becario(pedro));

        Assert.Equal(5, coordinador.Eventos.Count);
        Assert.Equal(5, becario.Eventos.Count);
        Assert.Equal(coordinador.Eventos.Select(e => (e.EventoId, e.OcurridoEn, e.Tipo)), becario.Eventos.Select(e => (e.EventoId, e.OcurridoEn, e.Tipo)));
        Assert.Equal("Constancia médica recibida", coordinador.Eventos[3].Justificacion);
        Assert.Null(becario.Eventos[3].Justificacion);
    }

    [Fact]
    public async Task Escenario_Beca_De_Otra_Persona()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var pedro = Guid.NewGuid();
        var lucia = Guid.NewGuid();
        var becaLucia = Guid.NewGuid();
        var evento = Otorgamiento(becaLucia, programa, lucia, Base);
        await app.ProyectarAsync(Otorgamiento(Guid.NewGuid(), programa, pedro, Base), evento);

        var linea = await client.SendAsync(Solicitud(HttpMethod.Get, $"/api/v1/lineas-tiempo/becas/{becaLucia}", Becario(pedro)));
        var detalle = await client.SendAsync(Solicitud(HttpMethod.Get, $"/api/v1/lineas-tiempo/becas/{becaLucia}/eventos/{evento.RegistroDecisionId}", Becario(pedro)));
        var inexistente = await client.SendAsync(Solicitud(HttpMethod.Get, $"/api/v1/lineas-tiempo/becas/{Guid.NewGuid()}", Becario(pedro)));

        Assert.Equal(HttpStatusCode.NotFound, linea.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, detalle.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        // El mismo mensaje para la beca ajena y la inexistente: no se revela si existe.
        Assert.Equal(await MensajeAsync(linea), await MensajeAsync(inexistente));
    }

    [Fact]
    public async Task Escenario_Becario_Con_Mas_De_Una_Beca()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var pedro = Guid.NewGuid();
        var ingenieria = Guid.NewGuid();
        var salud = Guid.NewGuid();
        var becaIngenieria = Guid.NewGuid();
        var becaSalud = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(becaIngenieria, ingenieria, pedro, Base),
            Otorgamiento(becaSalud, salud, pedro, Base.AddDays(1)),
            Otorgamiento(Guid.NewGuid(), salud, Guid.NewGuid(), Base));

        var lista = await ObtenerAsync<BecasConsultablesResponse>(client, "/api/v1/lineas-tiempo/becas", Becario(pedro));

        Assert.Equal(2, lista.Total);
        Assert.Equal(new[] { becaIngenieria, becaSalud }, lista.Items.Select(i => i.BecaId));
        Assert.Equal(new Guid?[] { ingenieria, salud }, lista.Items.Select(i => i.ProgramaId));
    }

    [Fact]
    public async Task Escenario_Coordinador_De_Un_Programa_Ajeno()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var ingenieria = Guid.NewGuid();
        var salud = Guid.NewGuid();
        var becaPedro = Guid.NewGuid();
        var becaSalud = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(becaPedro, ingenieria, Guid.NewGuid(), Base),
            Otorgamiento(becaSalud, salud, Guid.NewGuid(), Base));

        var carla = Coordinador(salud);
        var linea = await client.SendAsync(Solicitud(HttpMethod.Get, $"/api/v1/lineas-tiempo/becas/{becaPedro}", carla));
        var lista = await ObtenerAsync<BecasConsultablesResponse>(client, "/api/v1/lineas-tiempo/becas", carla);

        Assert.Equal(HttpStatusCode.NotFound, linea.StatusCode);
        Assert.DoesNotContain(lista.Items, i => i.BecaId == becaPedro);
        Assert.Contains(lista.Items, i => i.BecaId == becaSalud);
    }

    [Fact]
    public async Task Escenario_Eventos_No_Editables()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var suspension = DeBeca(TipoDecision.SUSPENSION, beca, programa, Guid.NewGuid(), Base, justificacion: "Motivo original");
        await app.ProyectarAsync(suspension);
        var ruta = $"/api/v1/lineas-tiempo/becas/{beca}/eventos/{suspension.RegistroDecisionId}";

        foreach (var metodo in new[] { HttpMethod.Put, HttpMethod.Patch, HttpMethod.Post, HttpMethod.Delete })
        {
            var respuesta = await client.SendAsync(Solicitud(metodo, ruta, Coordinador(programa), new { justificacion = "editada" }));
            Assert.Equal(HttpStatusCode.MethodNotAllowed, respuesta.StatusCode);
        }
    }

    [Fact]
    public async Task Escenario_Intento_De_Modificar_Un_Evento_Por_Otra_Via()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var suspension = DeBeca(TipoDecision.SUSPENSION, beca, programa, titular, Base, justificacion: "Motivo original");
        await app.ProyectarAsync(suspension);

        foreach (var (metodo, ruta) in new[]
                 {
                     (HttpMethod.Delete, $"/api/v1/lineas-tiempo/becas/{beca}"),
                     (HttpMethod.Put, $"/api/v1/lineas-tiempo/becas/{beca}"),
                     (HttpMethod.Post, "/api/v1/lineas-tiempo/becas"),
                     (HttpMethod.Delete, $"/api/v1/lineas-tiempo/becas/{beca}/eventos/{suspension.RegistroDecisionId}")
                 })
        {
            foreach (var actor in new[] { Becario(titular), Coordinador(programa), new Actor(Guid.NewGuid(), "DIRECCION", null) })
            {
                var respuesta = await client.SendAsync(Solicitud(metodo, ruta, actor, new { justificacion = "editada" }));
                Assert.Equal(HttpStatusCode.MethodNotAllowed, respuesta.StatusCode);
            }
        }

        // Un mensaje repetido del mismo registro tampoco cambia el evento ya proyectado.
        await app.ProyectarAsync(suspension);
        var evento = await ObtenerAsync<EventoLineaTiempoResponse>(
            client, $"/api/v1/lineas-tiempo/becas/{beca}/eventos/{suspension.RegistroDecisionId}", Coordinador(programa));
        Assert.Equal("Motivo original", evento.Evento.Justificacion);
    }

    [Fact]
    public async Task Errores_401_403_Y_400_De_La_Linea_De_Tiempo()
    {
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();

        var sinActor = await client.GetAsync("/api/v1/lineas-tiempo/becas");
        var direccion = await client.SendAsync(Solicitud(HttpMethod.Get, "/api/v1/lineas-tiempo/becas", new Actor(Guid.NewGuid(), "DIRECCION", null)));
        var finanzas = await client.SendAsync(Solicitud(HttpMethod.Get, "/api/v1/lineas-tiempo/becas", new Actor(Guid.NewGuid(), "FINANZAS", null)));
        var pagina = await client.SendAsync(Solicitud(HttpMethod.Get, "/api/v1/lineas-tiempo/becas?tamanoPagina=500", Becario(Guid.NewGuid())));

        Assert.Equal(HttpStatusCode.Unauthorized, sinActor.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, direccion.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, finanzas.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, pagina.StatusCode);
    }

    [Fact]
    public async Task Orden_Desc_Devuelve_Primero_El_Mas_Reciente_Y_Un_Orden_Invalido_Da_400()
    {
        // mostrar-linea-tiempo D3: la sección de «Mi beca» pide orden=desc&tamanoPagina=4.
        await using var app = new LineaTiempoApiFactory(mongo.ConnectionString);
        using var client = app.CreateClient();
        var programa = Guid.NewGuid();
        var pedro = Guid.NewGuid();
        var beca = Guid.NewGuid();
        await app.ProyectarAsync(
            Otorgamiento(beca, programa, pedro, Base),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, programa, pedro, Base.AddDays(10), new { monto = 500m, moneda = "USD" }),
            DeBeca(TipoDecision.REPORTE_ACADEMICO, beca, programa, pedro, Base.AddDays(20), new { codigoPeriodo = "2026-2" }, servicio: "S5"),
            DeBeca(TipoDecision.SUSPENSION, beca, programa, null, Base.AddDays(30), estadoNuevo: "Suspendida"),
            DeBeca(TipoDecision.PAGO_CONFIRMADO, beca, programa, pedro, Base.AddDays(40), new { monto = 500m, moneda = "USD" }));

        var desc = await ObtenerAsync<LineaTiempoBecaResponse>(
            client, $"/api/v1/lineas-tiempo/becas/{beca}?orden=desc&tamanoPagina=4", Becario(pedro));
        var invalido = await client.SendAsync(Solicitud(HttpMethod.Get, $"/api/v1/lineas-tiempo/becas/{beca}?orden=x", Becario(pedro)));

        Assert.Equal(5, desc.Total);
        Assert.Equal(
            new[] { "PAGO_CONFIRMADO", "SUSPENSION", "REPORTE_ACADEMICO", "PAGO_CONFIRMADO" },
            desc.Eventos.Select(e => e.Tipo));
        Assert.Equal(desc.Eventos.OrderByDescending(e => e.OcurridoEn).Select(e => e.EventoId), desc.Eventos.Select(e => e.EventoId));
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Equal("El orden debe ser asc o desc.", await MensajeAsync(invalido));
    }

    [Fact]
    public async Task Sin_MongoDB_Configurado_La_Linea_De_Tiempo_Responde_503_Y_S6_Arranca()
    {
        await using var app = new LineaTiempoApiFactory(connectionStringMongo: null);
        using var client = app.CreateClient();

        var salud = await client.GetAsync("/health");
        var linea = await client.SendAsync(Solicitud(HttpMethod.Get, "/api/v1/lineas-tiempo/becas", Becario(Guid.NewGuid())));

        Assert.Equal(HttpStatusCode.OK, salud.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, linea.StatusCode);
        // Mensaje genérico, el mismo para todas las proyecciones de lectura de S6 (RF-28 y RF-34).
        Assert.Equal("La información no está disponible en este momento. Intenta más tarde.", await MensajeAsync(linea));
    }

    private sealed record Actor(Guid UsuarioId, string Rol, Guid[]? Programas);

    private static Actor Becario(Guid usuario) => new(usuario, "BECARIO", null);

    private static Actor Coordinador(Guid programa) => new(Guid.NewGuid(), "COORDINADOR", [programa]);

    private static HttpRequestMessage Solicitud(HttpMethod metodo, string ruta, Actor actor, object? cuerpo = null)
    {
        var req = new HttpRequestMessage(metodo, ruta);
        req.Headers.Add("X-Actor-Usuario-Id", actor.UsuarioId.ToString());
        req.Headers.Add("X-Actor-Rol", actor.Rol);
        if (actor.Programas is { Length: > 0 })
        {
            req.Headers.Add("X-Actor-Programas", string.Join(",", actor.Programas));
        }

        if (cuerpo is not null)
        {
            req.Content = JsonContent.Create(cuerpo);
        }

        return req;
    }

    private static async Task<T> ObtenerAsync<T>(HttpClient client, string ruta, Actor actor)
    {
        var respuesta = await client.SendAsync(Solicitud(HttpMethod.Get, ruta, actor));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    private static async Task<string?> MensajeAsync(HttpResponseMessage respuesta)
    {
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("detail").GetString();
    }

    /// <summary>
    /// S6 con MongoDB de Testcontainers (base aislada por prueba), SQLite para el DbContext de RF-33 y reloj fijo.
    /// </summary>
    private sealed class LineaTiempoApiFactory : WebApplicationFactory<Program>
    {
        private readonly string? _mongo;
        private readonly string _baseMongo = $"lt_api_{Guid.NewGuid():N}";
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_lt_{Guid.NewGuid():N}.db");

        public LineaTiempoApiFactory(string? connectionStringMongo)
        {
            SQLitePCL.Batteries_V2.Init();
            _mongo = connectionStringMongo;
        }

        public async Task ProyectarAsync(params Mensaje[] mensajes)
        {
            using var scope = Services.CreateScope();
            var proyector = scope.ServiceProvider.GetRequiredService<ProyectorLineaTiempoBeca>();
            foreach (var mensaje in mensajes)
            {
                await proyector.ProcesarAsync(mensaje);
            }
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            if (_mongo is not null)
            {
                builder.UseSetting("LecturaMongo:ConnectionString", _mongo);
                builder.UseSetting("LecturaMongo:Database", _baseMongo);
            }

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ComunicacionesDbContext>>();
                services.RemoveAll<ComunicacionesDbContext>();
                services.AddDbContext<ComunicacionesDbContext>(options => options.UseSqlite($"Data Source={_dbPath}"));

                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(new RelojFijo(Base.AddDays(400)));
            });
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            SqliteConnection.ClearAllPools();
            try
            {
                if (File.Exists(_dbPath))
                {
                    File.Delete(_dbPath);
                }
            }
            catch (IOException)
            {
                // Archivo temporal; si sigue bloqueado lo limpia el sistema.
            }
        }
    }
}
