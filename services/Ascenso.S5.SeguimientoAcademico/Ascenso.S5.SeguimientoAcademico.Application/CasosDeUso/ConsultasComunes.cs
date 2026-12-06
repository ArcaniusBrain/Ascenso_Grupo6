using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso;

internal static class ConsultasComunes
{
    public const string ServicioOrigen = "S5";

    /// <summary>Solo se aceptan periodos académicos registrados (HU-24.1 FA-3, design.md §5).</summary>
    public static async Task ExigirPeriodoRegistradoAsync(
        IConsultaPeriodosRegistrados periodos,
        CodigoPeriodo periodo,
        CancellationToken ct)
    {
        if (!await periodos.EstaRegistradoAsync(periodo.Valor, ct))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.PeriodoNoRegistrado, "PERIODO_NO_REGISTRADO");
        }
    }

    public static Guid ResolverCorrelationId(Guid? correlationId) =>
        correlationId is { } valor && valor != Guid.Empty ? valor : Guid.NewGuid();
}
