using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Puerto de unidad de trabajo atómica en S3 que coordina Agregado + RegistroDecision + Outbox (ADR-12, D-6).
/// Infrastructure lo implementa delegando en UnidadAtomicaDecisiones.ConfirmarAsync(...).
/// </summary>
public interface IUnidadAtomicaPostulacionEvaluacion
{
    Task<RegistroDecision> ConfirmarConDecisionAsync(
        Func<CancellationToken, Task<RegistroDecision>> ejecutarOperacion,
        CancellationToken ct = default);
}
