using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;

public sealed record ListarCiclosQuery(
    ActorActual? Actor,
    Guid? ProgramaId = null,
    string? CodigoPeriodo = null,
    bool SoloPublicados = false) : IRequest<ListaCiclosDto>;

public sealed class ListarCiclosHandler : IRequestHandler<ListarCiclosQuery, ListaCiclosDto>
{
    public const string MensajeSinConvocatoriasPublicadas = "No hay convocatorias publicadas en este momento.";

    private readonly ICicloPostulacionRepository _cicloRepo;

    public ListarCiclosHandler(ICicloPostulacionRepository cicloRepo)
    {
        _cicloRepo = cicloRepo;
    }

    public async Task<ListaCiclosDto> Handle(ListarCiclosQuery request, CancellationToken cancellationToken)
    {
        var soloPublicadosEfectivo = request.SoloPublicados || !PoliticaAutorizacionCiclos.EsCoordinador(request.Actor);
        IReadOnlyCollection<Guid>? programasPermitidos = null;

        if (!soloPublicadosEfectivo)
        {
            if (request.ProgramaId.HasValue)
            {
                PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(request.Actor, request.ProgramaId.Value);
            }

            programasPermitidos = request.Actor?.ProgramasAsignados;
            if (programasPermitidos is null || programasPermitidos.Count == 0)
            {
                return new ListaCiclosDto([], null);
            }
        }

        var ciclos = await _cicloRepo.ListarAsync(
            request.ProgramaId,
            request.CodigoPeriodo,
            soloPublicadosEfectivo,
            programasPermitidos,
            cancellationToken);

        var dtos = ciclos.Select(CicloPostulacionMapper.ADto).ToArray();
        var mensaje = soloPublicadosEfectivo && dtos.Length == 0
            ? MensajeSinConvocatoriasPublicadas
            : null;

        return new ListaCiclosDto(dtos, mensaje);
    }
}

public sealed record ObtenerCicloQuery(
    ActorActual? Actor,
    Guid CicloId) : IRequest<CicloPostulacionDto>;

public sealed class ObtenerCicloHandler : IRequestHandler<ObtenerCicloQuery, CicloPostulacionDto>
{
    private readonly ICicloPostulacionRepository _cicloRepo;

    public ObtenerCicloHandler(ICicloPostulacionRepository cicloRepo)
    {
        _cicloRepo = cicloRepo;
    }

    public async Task<CicloPostulacionDto> Handle(ObtenerCicloQuery request, CancellationToken cancellationToken)
    {
        var ciclo = await _cicloRepo.ObtenerPorIdAsync(request.CicloId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El ciclo de postulación no existe.",
                "CICLO_NO_ENCONTRADO");

        if (!ciclo.Publicado)
        {
            if (PoliticaAutorizacionCiclos.EsCoordinador(request.Actor))
            {
                PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(request.Actor, ciclo.ProgramaId);
            }
            else
            {
                throw new ExcepcionDeDominio(
                    "El ciclo de postulación no existe.",
                    "CICLO_NO_ENCONTRADO");
            }
        }

        return CicloPostulacionMapper.ADto(ciclo);
    }
}

public sealed record EvaluarVentanaCicloQuery(
    ActorActual? Actor,
    Guid CicloId,
    Guid? UniversidadId = null) : IRequest<VentanaCicloDto>;

public sealed class EvaluarVentanaCicloHandler : IRequestHandler<EvaluarVentanaCicloQuery, VentanaCicloDto>
{
    private readonly ICicloPostulacionRepository _cicloRepo;
    private readonly IConsultorCatalogoS2 _catalogoS2;
    private readonly IRelojNegocio _reloj;

    public EvaluarVentanaCicloHandler(
        ICicloPostulacionRepository cicloRepo,
        IConsultorCatalogoS2 catalogoS2,
        IRelojNegocio reloj)
    {
        _cicloRepo = cicloRepo;
        _catalogoS2 = catalogoS2;
        _reloj = reloj;
    }

    public async Task<VentanaCicloDto> Handle(EvaluarVentanaCicloQuery request, CancellationToken cancellationToken)
    {
        if (request.Actor is null)
        {
            throw new ExcepcionDeDominio(
                "Se requiere un usuario autenticado.",
                "NO_AUTENTICADO");
        }

        var ciclo = await _cicloRepo.ObtenerPorIdAsync(request.CicloId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El ciclo de postulación no existe.",
                "CICLO_NO_ENCONTRADO");

        if (!ciclo.Publicado)
        {
            var esCoordinadorAsignado = PoliticaAutorizacionCiclos.EsCoordinador(request.Actor)
                && request.Actor.ProgramasAsignados is { Count: > 0 }
                && request.Actor.ProgramasAsignados.Contains(ciclo.ProgramaId);

            if (!esCoordinadorAsignado)
            {
                throw new ExcepcionDeDominio(
                    "El ciclo de postulación no existe.",
                    "CICLO_NO_ENCONTRADO");
            }
        }

        DateOnly? inicioInscripciones = null;
        if (ciclo.Publicado && request.UniversidadId.HasValue && request.UniversidadId.Value != Guid.Empty)
        {
            inicioInscripciones = await _catalogoS2.ObtenerInicioInscripcionesUniversidadAsync(
                request.UniversidadId.Value,
                ciclo.CodigoPeriodo.Valor,
                cancellationToken);
        }

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripciones, _reloj);

        return new VentanaCicloDto(
            ciclo.Id,
            resultado.AdmitePostulaciones,
            resultado.CodigoEstado,
            resultado.Mensaje,
            resultado.InscripcionesUniversidadIniciadas,
            ciclo.FechaApertura,
            ciclo.FechaCierre,
            inicioInscripciones);
    }
}
