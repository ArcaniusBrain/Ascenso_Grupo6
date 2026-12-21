using Ascenso.Contracts.Eventos;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;

/// <summary>
/// Política de consecuencias del programa (RF-25, HU-25.1). Sin condiciones de permanencia trae el literal de FA-2 y
/// la ruta de configuración del programa a la que remitir (E9).
/// </summary>
public sealed record PoliticaConsecuenciasDto(
    Guid ProgramaId,
    bool TieneCondicionesPermanencia,
    string? MensajeSinCondiciones,
    string RutaConfiguracionPrograma,
    IReadOnlyList<string> Contempladas,
    string? Descripcion);

/// <summary>Consulta la política de consecuencias; solo el coordinador del programa o Dirección (HU-25.1 E7).</summary>
public sealed record ConsultarPoliticaConsecuenciasQuery(ActorSolicitudCatalogo Actor, Guid ProgramaId)
    : IRequest<PoliticaConsecuenciasDto>;

public sealed class ConsultarPoliticaConsecuenciasHandler(IProgramaRepository programaRepo)
    : IRequestHandler<ConsultarPoliticaConsecuenciasQuery, PoliticaConsecuenciasDto>
{
    public async Task<PoliticaConsecuenciasDto> Handle(ConsultarPoliticaConsecuenciasQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias(request.Actor, request.ProgramaId);

        var programa = await programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        return PoliticaConsecuenciasMapeo.ADto(programa);
    }
}

/// <summary>
/// Registra la política de consecuencias del programa (RF-25, HU-25.1 E1, E2, E9). Handler delgado: autoriza, carga,
/// crea el value object, invoca la raíz y escribe <c>PoliticaConsecuenciasConfigurada.v1</c> en el Outbox en la misma
/// transacción (design.md §4 y §5). Sin RegistroDecision: es configuración del programa, como HU-11.2 y HU-17.1.
/// </summary>
public sealed record ConfigurarPoliticaConsecuenciasCommand(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId,
    IReadOnlyList<string>? Contempladas,
    string? Descripcion,
    Guid? CorrelationId = null) : IRequest<PoliticaConsecuenciasDto>;

public sealed class ConfigurarPoliticaConsecuenciasHandler(
    IProgramaRepository programaRepo,
    IEscritorOutboxCatalogo outbox,
    IUnidadTrabajoCatalogo unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<ConfigurarPoliticaConsecuenciasCommand, PoliticaConsecuenciasDto>
{
    public const string NombreEventoIntegracion = "PoliticaConsecuenciasConfigurada.v1";

    public async Task<PoliticaConsecuenciasDto> Handle(ConfigurarPoliticaConsecuenciasCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias(request.Actor, request.ProgramaId);

        var programa = await programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var politica = PoliticaConsecuencias.Crear(TraducirConsecuencias(request.Contempladas), request.Descripcion);
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty ? corr : Guid.NewGuid();

        programa.ConfigurarPoliticaConsecuencias(politica, ahoraUtc);

        await outbox.RegistrarEventoAsync(
            Guid.NewGuid(),
            NombreEventoIntegracion,
            schemaVersion: 1,
            new PoliticaConsecuenciasConfiguradaV1(
                programa.Id,
                politica.Contempladas.Select(c => c.ToString()).ToList(),
                politica.Descripcion,
                ahoraUtc),
            correlationId: correlationId,
            causationId: correlationId,
            occurredAtUtc: ahoraUtc,
            ct: cancellationToken);

        await unidadTrabajo.GuardarCambiosAsync(cancellationToken);
        programa.LimpiarEventos();

        return PoliticaConsecuenciasMapeo.ADto(programa);
    }

    /// <summary>Traduce los códigos recibidos; uno desconocido se rechaza con un mensaje técnico (design.md §4).</summary>
    private static IReadOnlyList<Consecuencia> TraducirConsecuencias(IReadOnlyList<string>? codigos)
    {
        var resultado = new List<Consecuencia>();
        foreach (var codigo in codigos ?? [])
        {
            var limpio = (codigo ?? string.Empty).Trim();
            if (limpio.Length == 0)
            {
                continue;
            }

            if (!Enum.TryParse<Consecuencia>(limpio, ignoreCase: true, out var consecuencia)
                || !Enum.IsDefined(consecuencia)
                || int.TryParse(limpio, out _))
            {
                throw new ExcepcionDeDominio(
                    $"La consecuencia \"{limpio}\" no existe. Usa LLAMADO_ATENCION, SUSPENSION o REVOCACION.",
                    "CONSECUENCIA_DESCONOCIDA");
            }

            resultado.Add(consecuencia);
        }

        return resultado;
    }
}

internal static class PoliticaConsecuenciasMapeo
{
    public static PoliticaConsecuenciasDto ADto(Programa programa)
    {
        var tieneCondiciones = programa.Condiciones is not null;
        return new PoliticaConsecuenciasDto(
            programa.Id,
            tieneCondiciones,
            tieneCondiciones ? null : Programa.MensajeProgramaSinCondiciones,
            $"/api/v1/programas/{programa.Id}/condiciones",
            programa.PoliticaConsecuencias?.Contempladas.Select(c => c.ToString()).ToList() ?? [],
            programa.PoliticaConsecuencias?.Descripcion);
    }
}
