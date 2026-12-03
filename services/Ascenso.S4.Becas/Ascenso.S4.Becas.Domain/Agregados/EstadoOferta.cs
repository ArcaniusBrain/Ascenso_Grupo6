namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>Estados de la oferta formal de beca (DDD_v3.3 §11a, §15.3).</summary>
public enum EstadoOferta
{
    Pendiente,
    Aceptada,
    Rechazada,
    Expirada
}
