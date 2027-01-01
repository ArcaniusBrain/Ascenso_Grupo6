using Microsoft.AspNetCore.Authentication;
using Ascenso.SharedKernel.Seguridad;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Api.Endpoints;

internal sealed record SolicitudComite(MiembroSolicitud?[]? Miembros);
internal sealed record IdentidadComite(Guid UsuarioId, Guid ProgramaId, string Autor,
    Dictionary<Guid, string> Evaluadores, long Instante, string Metodo, string Contenido);

internal sealed class DirectorioComite : IDirectorioComite
{
    public string Autor { get; private set; } = "";
    private Dictionary<Guid, string> _evaluadores = [];
    public string? NombreEvaluador(Guid usuarioId) => _evaluadores.GetValueOrDefault(usuarioId);

    // Solo S1 emite esta evidencia. El BFF la reenvía sin disponer de la clave de sesión.
    public async Task<bool> VerificarAsync(HttpContext http, ActorActual actor, Guid programaId, string clave)
    {
        var datos = http.Request.Headers["X-Comite-Identidad"].ToString();
        var firma = http.Request.Headers["X-Comite-Firma"].ToString();
        var esperada = HMACSHA256.HashData(Encoding.UTF8.GetBytes(clave), Encoding.UTF8.GetBytes("directorio:" + datos));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(firma),
            Encoding.ASCII.GetBytes(Convert.ToHexStringLower(esperada)))) return false;

        var identidad = JsonSerializer.Deserialize<IdentidadComite>(Convert.FromBase64String(datos), JsonSerializerOptions.Web);
        var ahora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (identidad is null || identidad.UsuarioId != actor.UsuarioId || identidad.ProgramaId != programaId
            || identidad.Metodo != http.Request.Method || identidad.Instante < ahora - 60 || identidad.Instante > ahora + 5)
            return false;

        http.Request.EnableBuffering();
        var hash = await SHA256.HashDataAsync(http.Request.Body, http.RequestAborted);
        http.Request.Body.Position = 0;
        if (identidad.Contenido != Convert.ToHexStringLower(hash)) return false;
        Autor = identidad.Autor;
        _evaluadores = identidad.Evaluadores;
        return true;
    }
}

internal static class ComitesEndpoints
{
    internal static async Task<ActorActual?> ActorAsync(HttpContext http, bool expediente = false)
    {
        var sesion = (await http.AuthenticateAsync(SesionS1.Esquema)).Principal?.Verificada(exigirMfa: !expediente);
        if (sesion is null) return null;
        var id = Guid.Parse(sesion.FindFirst("sub")!.Value);
        if (expediente && !sesion.HasClaim("amr", "mfa"))
            return sesion.FindAll("roles").Any(r => r.Value.Equals("POSTULANTE", StringComparison.OrdinalIgnoreCase))
                ? new ActorActual(id, "POSTULANTE") : null;
        var rol = sesion.Puede("COORDINADOR", "programas.gestionar") ? "COORDINADOR"
            : sesion.Puede("EVALUADOR", "evaluaciones.puntuar") || sesion.Puede("COMITE", "evaluaciones.puntuar")
                ? "EVALUADOR" : "";
        if (expediente && rol.Length == 0)
            rol = sesion.FindAll("roles").Select(r => r.Value.ToUpperInvariant())
                .FirstOrDefault(r => r is "POSTULANTE" or "ADMIN_FINANCIERO" or "SISTEMA") ?? "";
        var programas = sesion.FindAll(SesionS1.Programas).Select(c => Guid.Parse(c.Value)).ToArray();
        http.Request.Headers["X-Actor-Usuario-Id"] = id.ToString();
        http.Request.Headers["X-Actor-Rol"] = rol;
        http.Request.Headers["X-Actor-Programas"] = string.Join(",", programas);
        return new ActorActual(id, rol, programas.Length == 0 ? null : programas);
    }

    public static void MapComites(this WebApplication app,
        Func<HttpContext, Guid> correlacion)
    {
        const string ruta = "/api/v1/evaluaciones/programas/{programaId:guid}/comite";
        app.MapMethods(ruta, ["GET", "POST"], async Task<IResult> (Guid programaId, HttpContext http,
            IMediator mediator, IDirectorioComite directorio, CancellationToken ct) =>
        {
            var actor = await ActorAsync(http);
            if (actor is null) return Results.Unauthorized();
            var clave = app.Configuration["SesionToken:SigningKey"];
            if (clave is not { Length: >= 32 })
                return Results.Problem(statusCode: 503, detail: "La validación del comité no está configurada.");
            if (directorio is not DirectorioComite evidencia ||
                !await evidencia.VerificarAsync(http, actor, programaId, clave))
                return Results.Unauthorized();

            http.Response.Headers.CacheControl = "no-store";
            if (HttpMethods.IsGet(http.Request.Method))
            {
                var actual = await mediator.Send(new ObtenerComiteQuery(actor, programaId), ct);
                return actual is null ? Results.NoContent() : Results.Ok(actual);
            }

            if (!http.Request.HasJsonContentType()) return Results.StatusCode(415);
            SolicitudComite? solicitud;
            try { solicitud = await http.Request.ReadFromJsonAsync<SolicitudComite>(ct); }
            catch (JsonException) { return Results.Problem(statusCode: 400, detail: "Solicitud inválida."); }
            var creado = await mediator.Send(new ConformarComiteCommand(actor, programaId,
                solicitud?.Miembros ?? [], correlacion(http)), ct);
            return Results.Created(http.Request.Path.Value!, creado);
        });
    }
}
