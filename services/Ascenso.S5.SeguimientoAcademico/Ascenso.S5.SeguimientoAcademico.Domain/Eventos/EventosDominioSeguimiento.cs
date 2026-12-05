using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Eventos;

/// <summary>Reporte académico registrado (DDD_v3.3 §12). Insumo de la evaluación de permanencia (RF-25).</summary>
public sealed record ReporteAcademicoRegistrado(
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    OrigenReporte Origen,
    bool Tardio,
    DateTimeOffset Fecha) : IEventoDeDominio;
