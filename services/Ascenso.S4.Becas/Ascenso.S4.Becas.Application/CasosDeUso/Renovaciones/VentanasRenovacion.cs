using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>Definir la ventana de renovación de un programa para un periodo (HU-26.1 pasos 1–4, E1, E2, E10).</summary>
public sealed record DefinirVentanaRenovacionCommand(
    ActorActual? Actor,
    Guid ProgramaId,
    string? CodigoPeriodo,
    DateOnly Apertura,
    DateOnly Cierre) : IRequest<VentanaRenovacionDto>;

/// <summary>
/// Handler delgado: autoriza al coordinador del programa, devuelve la ventana existente si ya hay una para el
/// programa y el periodo (FA-2) e invoca <see cref="VentanaRenovacion.Definir"/>. Definir la ventana es configuración:
/// no genera RegistroDecision (design.md §1).
/// </summary>
public sealed class DefinirVentanaRenovacionHandler(
    IVentanaRenovacionRepository ventanas,
    IRelojNegocio reloj) : IRequestHandler<DefinirVentanaRenovacionCommand, VentanaRenovacionDto>
{
    public async Task<VentanaRenovacionDto> Handle(DefinirVentanaRenovacionCommand request, CancellationToken cancellationToken)
    {
        RenovacionesComun.ExigirCoordinadorDelPrograma(request.Actor, request.ProgramaId);

        var periodo = new CodigoPeriodo(request.CodigoPeriodo ?? string.Empty);
        var ahoraUtc = reloj.AhoraUtc;

        if (await ventanas.ObtenerPorProgramaYPeriodoAsync(request.ProgramaId, periodo, cancellationToken) is { } existente)
        {
            throw new ExcepcionVentanaYaDefinida(RenovacionesComun.ADto(existente, ahoraUtc));
        }

        var ventana = VentanaRenovacion.Definir(
            Guid.NewGuid(),
            request.ProgramaId,
            periodo,
            request.Apertura,
            request.Cierre,
            request.Actor!.UsuarioId,
            ahoraUtc);

        try
        {
            await ventanas.GuardarNuevaAsync(ventana, cancellationToken);
        }
        catch (ExcepcionDeDominio ex) when (ex.Codigo == "VENTANA_YA_DEFINIDA")
        {
            // Carrera entre la lectura y la escritura: el índice único (programa, periodo) gana (FA-2).
            var ganadora = await ventanas.ObtenerPorProgramaYPeriodoAsync(request.ProgramaId, periodo, cancellationToken);
            if (ganadora is null)
            {
                throw;
            }

            throw new ExcepcionVentanaYaDefinida(RenovacionesComun.ADto(ganadora, ahoraUtc));
        }

        return RenovacionesComun.ADto(ventana, ahoraUtc);
    }
}

/// <summary>Consultar la ventana de un programa y periodo (HU-26.1 FA-2, E10).</summary>
public sealed record ConsultarVentanaRenovacionQuery(
    ActorActual? Actor,
    Guid ProgramaId,
    string? CodigoPeriodo) : IRequest<VentanaRenovacionDto>;

public sealed class ConsultarVentanaRenovacionHandler(
    IVentanaRenovacionRepository ventanas,
    IRelojNegocio reloj) : IRequestHandler<ConsultarVentanaRenovacionQuery, VentanaRenovacionDto>
{
    public const string MensajeSinVentana = "Este programa no tiene una ventana de renovación para ese periodo.";

    public async Task<VentanaRenovacionDto> Handle(ConsultarVentanaRenovacionQuery request, CancellationToken cancellationToken)
    {
        RenovacionesComun.ExigirCoordinadorDelPrograma(request.Actor, request.ProgramaId);

        var periodo = new CodigoPeriodo(request.CodigoPeriodo ?? string.Empty);
        var ventana = await ventanas.ObtenerPorProgramaYPeriodoAsync(request.ProgramaId, periodo, cancellationToken)
            ?? throw new ExcepcionDeDominio(MensajeSinVentana, "VENTANA_RENOVACION_NO_ENCONTRADA");

        return RenovacionesComun.ADto(ventana, reloj.AhoraUtc);
    }
}
