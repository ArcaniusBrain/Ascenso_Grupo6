using Ascenso.S1.Identidad.Application.CasosDeUso.Autenticacion;
using Ascenso.S1.Identidad.Application.CasosDeUso.Otp;
using Ascenso.S1.Identidad.Infrastructure.Seguridad;
using MediatR;

namespace Ascenso.S1.Identidad.Api.Endpoints;

/// <summary>Endpoints de autenticación 2FA (HU-37.2) y OTP vinculado a operación sensible (ADR-10, DDD-10).</summary>
internal static class AuthYOtpEndpoints
{
    public static IEndpointRouteBuilder MapAuthYOtpEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/v1/auth");

        auth.MapPost("/login", async (LoginRequest body, IMediator mediator, CancellationToken ct) =>
        {
            var resultado = await mediator.Send(new IniciarSesionPaso1Command(body.Correo, body.Contrasena), ct);
            return resultado.RequiereSegundoFactor
                ? Results.Accepted(value: resultado)
                : Results.Ok(resultado);
        });

        auth.MapPost("/2fa/verificar", async (Verificar2FaRequest body, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new VerificarSegundoFactorCommand(body.DesafioId, body.Codigo), ct)));

        auth.MapPost("/2fa/reenviar", async (Reenviar2FaRequest body, IMediator mediator, CancellationToken ct) =>
            Results.Accepted(value: await mediator.Send(new ReenviarSegundoFactorCommand(body.UsuarioId), ct)));

        auth.MapPost("/2fa/recuperar", async (Recuperar2FaRequest body, IMediator mediator, CancellationToken ct) =>
            Results.Accepted(value: await mediator.Send(new RecuperarSegundoFactorCommand(body.Correo), ct)));

        app.MapPost("/api/v1/otp/challenges", (
            HttpContext http,
            ChallengeRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            IdentidadHttpHelpers.ConActorAsync(http, async actorId =>
            {
                var desafio = await mediator.Send(
                    new SolicitarDesafioOtpCommand(actorId, body.Operacion, body.ResourceId, body.Canal),
                    ct);

                return Results.Ok(new ChallengeResponse(desafio.ChallengeId, desafio.ExpiraEnUtc));
            }));

        // Frontera privada S4 -> S1 (contracts/openapi-interno.yaml; NUNCA expuesta por YARP)
        app.MapPost("/internal/v1/otp/validar-y-consumir", async (
            HttpContext http,
            OtpInternoCommandRequest body,
            ValidadorScopeInternoOtp validadorInterno,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var authError = IdentidadHttpHelpers.VerificarFronteraPrivadaOtp(http, validadorInterno);
            if (authError is not null)
            {
                return authError;
            }

            var resultado = await mediator.Send(
                new ValidarYConsumirOtpCommand(
                    body.UsuarioId,
                    body.Operacion,
                    body.RecursoId,
                    body.ChallengeId,
                    body.Codigo,
                    body.OperationId),
                ct);

            return Results.Ok(new OtpInternoResponseDto(resultado.Consumido, resultado.ChallengeId));
        });

        return app;
    }
}
