using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed partial class CiclosPostulacionApiTests
{
    private static readonly Guid Rosa = Guid.NewGuid(), Marta = Guid.NewGuid();
    private const string Evaluaciones = "/api/v1/evaluaciones";

    private static HttpRequestMessage Peticion(HttpMethod method, string ruta, Guid usuario,
        Guid programa, string rol, object? datos = null)
    {
        var req = new HttpRequestMessage(method, ruta);
        req.Headers.Authorization = new("Bearer", Token(usuario, rol, programa));
        if (datos is not null) req.Content = JsonContent.Create(datos);
        return req;
    }

    private static HttpRequestMessage Asignar(Postulacion p, Guid[] ids, bool excepcion = false, int? version = null)
    {
        var req = Peticion(HttpMethod.Put, $"{Evaluaciones}/programas/{p.ProgramaId}/asignaciones/{p.Id}",
            Carlos, p.ProgramaId, "COORDINADOR");
        var body = JsonSerializer.Serialize(new { evaluadores = ids, autorizarExcepcion = excepcion, version = version ?? p.Version });
        req.Content = new StringContent(body, Encoding.UTF8, "application/json");
        var prueba = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new
        {
            usuarioId = Carlos, programaId = p.ProgramaId, autor = "Carlos",
            evaluadores = new Dictionary<Guid, string> { [Ana] = "Ana", [Luis] = "Luis", [Rosa] = "Rosa", [Marta] = "Marta" },
            instante = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), metodo = "PUT",
            contenido = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)))
        }));
        req.Headers.Add("X-Comite-Identidad", prueba);
        req.Headers.Add("X-Comite-Firma", Convert.ToHexStringLower(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(JwtKey), Encoding.UTF8.GetBytes("directorio:" + prueba))));
        return req;
    }

    private static HttpRequestMessage Declarar(Postulacion p, Guid usuario, string rol = "EVALUADOR") =>
        Peticion(HttpMethod.Post, $"{Evaluaciones}/postulaciones/{p.Id}/conflicto", usuario, p.ProgramaId, rol);

    private static async Task<Postulacion> SembrarCaso(IServiceProvider servicios, bool elegible = true, bool conRosa = true)
    {
        using var scope = servicios.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var fecha = DateTimeOffset.UtcNow;
        var programa = Guid.NewGuid();
        var persona = Postulante.CrearDesdeRegistro(Guid.NewGuid(), new Cedula("V-12345678"),
            new Contacto("maria@example.org", "+584121234567"), fecha);
        persona.ActualizarSeccionPersonalAcademica(fecha, universidadId: Guid.NewGuid(), condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería", periodoActual: new CodigoPeriodo("2026-2"));
        persona.ActualizarSeccionSocioeconomica(fecha, 400m, "USD", 3);
        var ciclo = CicloPostulacion.Crear(programa, new CodigoPeriodo("2026-2"), new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31), 20, documentos: [new DocumentoRequerido("Notas", true)]);
        var p = Postulacion.Crear(persona, ciclo, fecha);
        p.MarcarEnVerificacion();
        if (elegible) p.MarcarEnEvaluacion(); else p.MarcarNoElegible();
        var miembros = new List<MiembroComite> { new(Ana, "Ana", true), new(Luis, "Luis", false) };
        if (conRosa) miembros.Add(new(Rosa, "Rosa", false));
        db.AddRange(persona, ciclo, p, Comite.Conformar(programa, Carlos, "Carlos", fecha, miembros));
        await db.SaveChangesAsync();
        return p;
    }

    private static async Task<CasoEvaluacionDto[]> Bandeja(HttpClient c, Postulacion p, Guid? evaluador = null) =>
        (await (await c.SendAsync(Peticion(HttpMethod.Get, $"{Evaluaciones}/casos?cicloId={p.CicloId}",
            evaluador ?? Carlos, p.ProgramaId, evaluador.HasValue ? "COMITE" : "COORDINADOR")))
            .Content.ReadFromJsonAsync<CasoEvaluacionDto[]>())!;

    [Fact]
    public async Task HU06_2_E1_E5_E6_E10_E11_HU39_1_E1_E3_E4_E6_E9_ConflictoYReemplazo()
    {
        await using var factory = new PostulacionEvaluacionApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        var p = await SembrarCaso(host.Services);
        var alta = await client.SendAsync(Asignar(p, [Ana, Luis]));
        Assert.True(alta.IsSuccessStatusCode, await alta.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Asignar(p, [Luis, Ana]))).StatusCode);
        Assert.Single(await Bandeja(client, p, Luis));
        var detalle = $"/api/v1/postulaciones/{p.Id}";
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Peticion(HttpMethod.Get, detalle + "/documentos", Luis, p.ProgramaId, "COMITE"))).StatusCode);
        var resp = await client.SendAsync(Declarar(p, Luis));
        Assert.True(resp.IsSuccessStatusCode, await resp.Content.ReadAsStringAsync());
        var declaracion = (await resp.Content.ReadFromJsonAsync<DeclaracionDto>())!;
        Assert.Equal(p.PostulanteId, declaracion.PostulanteId);
        Assert.Equal(Luis, declaracion.UsuarioId);
        Assert.NotEqual(default, declaracion.DeclaradoEnUtc);
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(Declarar(p, Luis))).StatusCode);
        Assert.Empty(await Bandeja(client, p, Luis));
        foreach (var url in new[] { detalle, detalle + "/documentos", $"{detalle}/documentos/{p.Documentos.First().Id}/descarga" })
        {
            var req = Peticion(HttpMethod.Get, url, Luis, p.ProgramaId, "EVALUADOR");
            req.Headers.Add("X-Actor-Usuario-Id", Ana.ToString());
            req.Headers.Add("X-Actor-Rol", "COORDINADOR");
            var rechazo = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Forbidden, rechazo.StatusCode);
        }
        var listado = await client.SendAsync(Peticion(HttpMethod.Get, "/api/v1/postulaciones", Luis, p.ProgramaId, "EVALUADOR"));
        Assert.Equal("[]", await listado.Content.ReadAsStringAsync());
        var caso = Assert.Single(await Bandeja(client, p));
        Assert.Contains("Pendiente de reasignación", caso.Aviso);
        Assert.Equal(Ana, Assert.Single(caso.Evaluadores, e => e.Vigente).UsuarioId);
        var bloqueo = await client.SendAsync(Asignar(p, [Ana, Luis], version: caso.Version));
        Assert.Contains("EVALUADOR_CON_CONFLICTO", await bloqueo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(Asignar(p, [Ana, Rosa]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Asignar(p, [Ana, Rosa], version: caso.Version))).StatusCode);
        var final = Assert.Single(await Bandeja(client, p));
        Assert.Null(final.Aviso);
        Assert.Equal(2, final.Evaluadores.Count(e => e.Vigente));
        Assert.Equal(final.Historial.Single(a => a.UsuarioId == Luis).Id, final.Historial.Single(a => a.UsuarioId == Rosa).ReemplazaId);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        Assert.Equal(1, await db.Conflictos.CountAsync());
        Assert.Equal(4, await db.Set<RegistroDecision>().CountAsync());
        const string hito = "AsignacionEvaluadorActualizada.v1";
        Assert.Equal(4, await db.OutboxMessages.CountAsync(x => x.EventType != hito));
        var cambios = (await db.OutboxMessages.Where(x => x.EventType == hito).ToListAsync())
            .Select(x => JsonSerializer.Deserialize<Ascenso.Contracts.Eventos.AsignacionEvaluadorActualizadaV1>(
                x.PayloadJson, JsonSerializerOptions.Web)!).ToArray();
        Assert.Equal(3, cambios.Select(x => x.AsignacionId).Distinct().Count());
        Assert.DoesNotContain(cambios, x => x.EvaluadorId == Marta);
        Assert.Contains(cambios, x => x.EvaluadorId == Luis && !x.Vigente);
        var sustituta = Assert.Single(cambios, x => x.EvaluadorId == Rosa);
        Assert.True(sustituta.Vigente);
        Assert.Equal(final.Historial.Single(x => x.UsuarioId == Luis).Id, sustituta.ReemplazaId);
        var procesador = scope.ServiceProvider.GetRequiredService<Ascenso.S3.PostulacionEvaluacion.Infrastructure.Mensajeria.ProcesadorEventosIntegracionS3>();
        async Task<bool> Validar(Guid evaluador, Guid asignacion)
        {
            var solicitud = new Ascenso.Contracts.Eventos.VerificarAvisoComiteV1(Guid.NewGuid(), Guid.NewGuid(),
                p.ProgramaId, p.CicloId, evaluador, asignacion, null, 0);
            var evento = Guid.NewGuid();
            var json = JsonSerializer.Serialize(solicitud, JsonSerializerOptions.Web);
            await procesador.ProcesarEventoAsync(evento, "VerificarAvisoComite.v1", json);
            await procesador.ProcesarEventoAsync(evento, "VerificarAvisoComite.v1", json);
            var respuesta = await db.OutboxMessages.SingleAsync(m => m.CausationId == evento);
            return JsonSerializer.Deserialize<Ascenso.Contracts.Eventos.VigenciaAvisoComiteV1>(
                respuesta.PayloadJson, JsonSerializerOptions.Web)!.Vigente;
        }
        Assert.True(await Validar(Rosa, sustituta.AsignacionId));
        Assert.False(await Validar(Luis, sustituta.ReemplazaId!.Value));
        Assert.False(await Validar(Ana, sustituta.AsignacionId));
        await db.Set<Comite>().ExecuteDeleteAsync();
        Assert.False(await Validar(Rosa, sustituta.AsignacionId));
    }

    [Fact]
    public async Task HU06_2_E2_E3_E4_E8_HU39_1_E7_E10_ExcepcionYComiteAgotado()
    {
        await using var factory = new PostulacionEvaluacionApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        var p = await SembrarCaso(host.Services, conRosa: false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Evaluaciones + "/casos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Declarar(p, Marta, "FINANZAS"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Declarar(p, Marta))).StatusCode);
        var intento = Asignar(p, [Ana], true);
        intento.Headers.Authorization = new("Bearer", Token(Ana, "COMITE", p.ProgramaId));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(intento)).StatusCode);
        Assert.Contains("MINIMO_EVALUADORES", await (await client.SendAsync(Asignar(p, [Ana]))).Content.ReadAsStringAsync());
        Assert.Contains("FUERA_COMITE", await (await client.SendAsync(Asignar(p, [Ana, Marta]))).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Asignar(p, [Ana], true))).StatusCode);
        var caso = Assert.Single(await Bandeja(client, p));
        Assert.True(caso.Excepcion);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        Assert.Equal(Carlos, (await db.Postulaciones.SingleAsync()).ExcepcionAutorizadaPor);
        Assert.Equal(TipoDecision.EXCEPCION_UN_EVALUADOR, (await db.Set<RegistroDecision>().SingleAsync()).Tipo);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Asignar(p, [Ana, Luis], version: caso.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Declarar(p, Ana))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Declarar(p, Luis))).StatusCode);
        Assert.Contains("No quedan evaluadores", Assert.Single(await Bandeja(client, p)).Aviso);
    }

    [Fact]
    public async Task HU39_1_E8_DeclaracionPreviaBloqueaOtroCicloSinAsignacionAnterior()
    {
        await using var factory = new PostulacionEvaluacionApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        var p = await SembrarCaso(host.Services);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Declarar(p, Luis))).StatusCode);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var ciclo = CicloPostulacion.Crear(p.ProgramaId, new CodigoPeriodo("2027-1"),
            new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), 20);
        var nueva = Postulacion.Crear(await db.Postulantes.SingleAsync(), ciclo, DateTimeOffset.UtcNow);
        nueva.MarcarEnVerificacion();
        nueva.MarcarEnEvaluacion();
        db.AddRange(ciclo, nueva);
        await db.SaveChangesAsync();
        var respuesta = await client.SendAsync(Asignar(nueva, [Ana, Luis]));
        Assert.Contains("EVALUADOR_CON_CONFLICTO", await respuesta.Content.ReadAsStringAsync());
        var detalle = await client.SendAsync(Peticion(HttpMethod.Get, $"/api/v1/postulaciones/{nueva.Id}", Luis, p.ProgramaId, "COMITE"));
        Assert.Equal(HttpStatusCode.Forbidden, detalle.StatusCode);
        Assert.Empty(await db.Set<AsignacionEvaluador>().ToListAsync());
    }

    [Fact]
    public async Task HU06_2_E7_E9_HU39_1_E2_E5_CoordinadorNoPuedeAnular()
    {
        await using var factory = new PostulacionEvaluacionApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        var p = await SembrarCaso(host.Services, false);
        Assert.DoesNotContain(await Bandeja(client, p), x => x.EnEvaluacion);
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(Asignar(p, [Ana, Luis]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Declarar(p, Carlos, "COORDINADOR"))).StatusCode);
        var anular = Peticion(HttpMethod.Post, $"/api/v1/postulaciones/{p.Id}/anular-no-elegible",
            Carlos, p.ProgramaId, "COORDINADOR", new { justificacion = "Corrección" });
        var rechazo = await client.SendAsync(anular);
        Assert.Equal(HttpStatusCode.Forbidden, rechazo.StatusCode);
        Assert.Contains("ACCESO_DENEGADO_CONFLICTO", await rechazo.Content.ReadAsStringAsync());
    }
}
