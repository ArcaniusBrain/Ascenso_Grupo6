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
