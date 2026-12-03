using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>Resultado de una operación confirmada sobre la beca (OperacionConfirmada en contracts/openapi.yaml).</summary>
public sealed record OperacionBecaConfirmada(Guid Id, string Estado, Guid CorrelationId, int Version);

public sealed record AccionBecaDto(string Accion, bool Disponible, string? MotivoNoDisponible);

public sealed record AccionesBecaDto(Guid BecaId, string Estado, IReadOnlyList<AccionBecaDto> Acciones);

public sealed record SuspensionVigenteDto(
    Guid BecaId,
    Guid SuspensionId,
    string Tipo,
    string Motivo,
    string AccionRequerida,
    DateOnly? FechaRevision,
    bool Indefinida,
    DateTimeOffset InicioUtc);

internal static class GestionBecaComun
{
    public const string ServicioOrigen = "S4";
    public const string MensajeBecaNoEncontrada = "La beca no existe.";

    public static async Task<Beca> CargarBecaAsync(IBecaRepository repositorio, Guid becaId, CancellationToken ct) =>
        await repositorio.ObtenerPorIdAsync(becaId, ct)
        ?? throw new ExcepcionDeDominio(MensajeBecaNoEncontrada, "BECA_NO_ENCONTRADA");

    public static Guid ResolverCorrelationId(Guid? correlationId) =>
        correlationId is { } valor && valor != Guid.Empty ? valor : Guid.NewGuid();

    public static string NombreTipo(TipoSuspension tipo) => tipo switch
    {
        TipoSuspension.Pausa => "PAUSA",
        _ => "SUSPENSION"
    };
}
