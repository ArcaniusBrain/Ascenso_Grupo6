using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>Define o actualiza los desembolsos programados de un periodo de la beca (RF-19, HU-19.1).</summary>
public sealed record DefinirCalendarioDesembolsosCommand(
    ActorActual? Actor,
    Guid BecaId,
    string CodigoPeriodo,
    int? VersionEsperada,
    IReadOnlyCollection<EntradaDesembolsoDto> Desembolsos) : IRequest<CalendarioDesembolsosDto>;

/// <summary>
/// Handler delgado: exige rol financiero autorizado, valida concurrencia optimista explícita (ADR-25),
/// verifica configuración del programa en proyección local, invoca <see cref="Beca.ProgramarDesembolsos"/>
/// y persiste atómicamente mediante <see cref="IUnidadTrabajoBecas"/>.
/// </summary>
public sealed class DefinirCalendarioDesembolsosHandler(
    IBecaRepository repositorio,
    IConsultaReferenciasCalendario consultaReferencias,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
    : IRequestHandler<DefinirCalendarioDesembolsosCommand, CalendarioDesembolsosDto>
{
    public async Task<CalendarioDesembolsosDto> Handle(
        DefinirCalendarioDesembolsosCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);

        PoliticaAutorizacionCalendarioDesembolsos.ExigirFinanzasParaEditar(request.Actor, beca.ProgramaId);

        if (request.VersionEsperada is { } esperada && beca.Version != esperada)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ConflictoConcurrenciaCalendario, "CONCURRENCIA_CALENDARIO");
        }

        var referencias = await consultaReferencias.ObtenerAsync(
            beca.ProgramaId,
            beca.PostulanteId,
            beca.UniversidadId,
            cancellationToken);

        var programaConfigurado = referencias is
        {
            MontoPorPeriodoPrograma: > 0m,
            ModalidadPrograma: not null
        };

        var codigoPeriodo = new CodigoPeriodo(request.CodigoPeriodo);
        var monedaTramo = beca.Tramos
            .FirstOrDefault(t => t.Periodo == codigoPeriodo)?.MontoAprobado.Moneda ?? "USD";

        var entradas = ConstruirEntradas(request.Desembolsos, monedaTramo);

        beca.ProgramarDesembolsos(
            codigoPeriodo,
            entradas,
            programaConfigurado,
            reloj.AhoraUtc,
            referencias?.ModalidadPrograma);

        try
        {
            await unidadTrabajo.ConfirmarAsync([], cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ConflictoConcurrenciaCalendario, "CONCURRENCIA_CALENDARIO");
        }

        beca.LimpiarEventos();
        return CalendarioDesembolsosMapper.Mapear(beca, referencias, request.Actor);
    }

    private static IReadOnlyCollection<EntradaDesembolsoProgramado> ConstruirEntradas(
        IReadOnlyCollection<EntradaDesembolsoDto>? desembolsos,
        string monedaPorDefecto)
    {
        if (desembolsos is null || desembolsos.Count == 0)
        {
            return [];
        }

        var resultado = new List<EntradaDesembolsoProgramado>(desembolsos.Count);
        foreach (var item in desembolsos)
        {
            if (item.Monto <= 0m)
            {
                throw new ExcepcionDeDominio(MensajesBeca.MontoDesembolsoPositivo, "DESEMBOLSO_MONTO_INVALIDO");
            }

            var moneda = string.IsNullOrWhiteSpace(item.Moneda) ? monedaPorDefecto : item.Moneda.Trim();
            resultado.Add(new EntradaDesembolsoProgramado(item.FechaPrevista, new Dinero(item.Monto, moneda)));
        }

        return resultado;
    }
}
