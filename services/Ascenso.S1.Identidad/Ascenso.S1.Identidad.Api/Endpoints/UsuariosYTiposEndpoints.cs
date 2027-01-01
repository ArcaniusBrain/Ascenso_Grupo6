using Ascenso.SharedKernel.Seguridad;
using Ascenso.S1.Identidad.Application.CasosDeUso.TiposUsuario;
using Ascenso.S1.Identidad.Application.CasosDeUso.Usuarios;
using MediatR;

namespace Ascenso.S1.Identidad.Api.Endpoints;

/// <summary>Endpoints de tipos de usuario, permisos y usuarios internos (RF-37 · HU-37.1).</summary>
internal static class UsuariosYTiposEndpoints
{
    public static IEndpointRouteBuilder MapUsuariosYTiposEndpoints(this IEndpointRouteBuilder app)
    {
        var tipos = app.MapGroup("/api/v1/tipos-usuario");

        tipos.MapGet("", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListarTiposUsuarioQuery(), ct)));

        tipos.MapPost("", (HttpContext http, CrearTipoUsuarioRequest body, IMediator mediator, CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
            {
                var creado = await mediator.Send(
                    new CrearTipoUsuarioCommand(
                        actorId,
                        body.Nombre,
                        body.Permisos,
                        body.AccesoFinancieroODecision,
                        body.EsEnlaceUniversidad),
                    ct);

                return Results.Created($"/api/v1/tipos-usuario/{creado.Id}", creado);
            }));

        tipos.MapPut("/{tipoUsuarioId:guid}/permisos", (
            Guid tipoUsuarioId,
            HttpContext http,
            ActualizarPermisosRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
                Results.Ok(await mediator.Send(
                    new ActualizarPermisosTipoUsuarioCommand(actorId, tipoUsuarioId, body.Permisos, body.AccesoFinancieroODecision),
                    ct))));

        tipos.MapDelete("/{tipoUsuarioId:guid}", (
            Guid tipoUsuarioId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
            {
                await mediator.Send(new EliminarTipoUsuarioCommand(actorId, tipoUsuarioId), ct);
                return Results.NoContent();
            }));

        var usuarios = app.MapGroup("/api/v1/usuarios");

        usuarios.MapGet("/evaluadores/{programaId:guid}", async Task<IResult> (
            Guid programaId, HttpContext http, IConfiguration config, IMediator mediator, CancellationToken ct) =>
        {
            var sesion = http.User.Verificada();
            if (sesion is null) return Results.Unauthorized();
            if (!sesion.Puede("COORDINADOR", "programas.gestionar") || !sesion.HasClaim(SesionS1.Programas, programaId.ToString()))
                return Results.StatusCode(403);
            var clave = config["ASCENSO_COMITE_BFF_KEY"];
            if (clave is not { Length: >= 32 }) return Results.Problem(statusCode: 503);
            var actor = sesion.FindFirst("sub")!.Value;
            var instante = http.Request.Headers["X-Comite-Instante"].ToString();
            var ahora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!Guid.TryParse(actor, out var id) || !long.TryParse(instante, out var fecha)
                || fecha < ahora - 60 || fecha > ahora + 5) return Results.Unauthorized();
            var firma = System.Security.Cryptography.HMACSHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(clave),
                System.Text.Encoding.UTF8.GetBytes($"directorio:{id}:{programaId}:{instante}"));
            if (!System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(Convert.ToHexStringLower(firma)),
                System.Text.Encoding.ASCII.GetBytes(http.Request.Headers["X-Comite-Firma"].ToString())))
                return Results.Unauthorized();

            http.Response.Headers.CacheControl = "no-store";
            var resultado = await mediator.Send(new DirectorioComiteQuery(id, programaId), ct);
            if (resultado is null)
                return Results.Problem(statusCode: 403, detail: "No tienes permiso para gestionar este programa.");
            var metodo = http.Request.Headers["X-Comite-Metodo"].ToString();
            if (metodo.Length == 0) return Results.Ok(resultado);
            var datos = Convert.ToBase64String(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                usuarioId = id, programaId, autor = resultado.Autor,
                evaluadores = resultado.Evaluadores.ToDictionary(e => e.UsuarioId, e => e.Nombre),
                instante = ahora, metodo, contenido = http.Request.Headers["X-Comite-Contenido"].ToString()
            }));
            var sello = System.Security.Cryptography.HMACSHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(config["SesionToken:SigningKey"]!),
                System.Text.Encoding.UTF8.GetBytes("directorio:" + datos));
            return Results.Ok(new { identidad = datos, firma = Convert.ToHexStringLower(sello) });
        });

        usuarios.MapGet("", (HttpContext http, IMediator mediator, CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
                Results.Ok(await mediator.Send(new ListarUsuariosQuery(actorId), ct))));

        usuarios.MapPost("", (HttpContext http, CrearUsuarioInternoRequest body, IMediator mediator, CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
            {
                var creado = await mediator.Send(
                    new CrearUsuarioInternoCommand(
                        actorId,
                        body.Cedula,
                        body.NombreCompleto,
                        body.Correo,
                        body.Telefono,
                        body.TipoUsuarioIds,
                        body.CanalPreferido,
                        body.ProgramasAsignados,
                        body.UniversidadId,
                        body.EsEvaluadorExterno,
                        body.ContrasenaTemporal),
                    ct);

                return Results.Created($"/api/v1/usuarios/{creado.Id}", creado);
            }));

        usuarios.MapPut("/{usuarioId:guid}/roles", (
            Guid usuarioId,
            HttpContext http,
            CambiarRolesRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
                Results.Ok(await mediator.Send(
                    new CambiarRolesUsuarioCommand(actorId, usuarioId, body.TipoUsuarioIds),
                    ct))));

        // HU-37.1: Dirección fija o reemplaza los programas asignados a un coordinador (S1 no valida contra S2, ADR-02)
        usuarios.MapPut("/{usuarioId:guid}/programas", (
            Guid usuarioId,
            HttpContext http,
            AsignarProgramasRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
                Results.Ok(await mediator.Send(
                    new AsignarProgramasUsuarioCommand(actorId, usuarioId, body.ProgramaIds),
                    ct))));

        return app;
    }
}
