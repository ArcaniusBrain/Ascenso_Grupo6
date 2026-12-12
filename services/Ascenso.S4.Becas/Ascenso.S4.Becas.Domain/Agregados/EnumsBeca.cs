namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Estados del ciclo de vida de la beca (DDD_v3.3 §11b, §15.2).
/// </summary>
public enum EstadoBeca
{
    Otorgada,
    Activa,
    Suspendida,
    Renovada,
    Inactiva,
    Concluida,
    Revocada
}

/// <summary>
/// Marca del programa para la regla de no doble beneficio (C2, HU-18.1).
/// </summary>
public enum Alcance
{
    Completo,
    Parcial
}

/// <summary>
/// Modalidad de pago heredada del programa (DDD_v3.3 §11b).
/// </summary>
public enum ModalidadPago
{
    Mensual,
    PorPeriodo,
    DirectoUniversidad
}

/// <summary>
/// Origen de un tramo aprobado de la beca (DDD_v3.3 §11b).
/// </summary>
public enum OrigenTramo
{
    Oferta,
    Renovacion
}

/// <summary>
/// Destinatario de un desembolso del calendario (DDD_v3.3 §11b, RF-19).
/// </summary>
public enum DestinatarioDesembolso
{
    Becario,
    Universidad
}

/// <summary>
/// Estados del desembolso programado dentro del agregado Beca (DDD_v3.3 §15.4, DDD-09).
/// </summary>
public enum EstadoDesembolso
{
    Programado,
    Aplazado,
    Pagado,
    ConIncidencia,
    Cancelado
}

/// <summary>
/// Estados de ejecución de un pago individual asociado a un desembolso (DDD_v3.3 §11b, §15.5, RF-20).
/// </summary>
public enum EstadoPago
{
    Registrado,
    Confirmado,
    Fallido,
    Devuelto
}

/// <summary>
/// Tipo de incidencia reportada sobre un desembolso ya confirmado (HU-20.2).
/// </summary>
public enum TipoIncidenciaPago
{
    Fallido,
    Devuelto
}
