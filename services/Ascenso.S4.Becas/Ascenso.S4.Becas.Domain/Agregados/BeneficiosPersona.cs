using Ascenso.S4.Becas.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Beneficio registrado para una persona a efectos de la regla simultánea de no doble beneficio (DDD_v3.3 §11a, C2).
/// </summary>
public sealed class BeneficioVigente : Entidad<Guid>
{
    public Guid BecaId { get; private set; }
    public Guid OfertaId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public Alcance Alcance { get; private set; }
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public Dinero MontoPeriodo { get; private set; } = null!;
    public bool CuentaComoActiva { get; private set; }

    private BeneficioVigente()
    {
    }

    public BeneficioVigente(
        Guid id,
        Guid becaId,
        Guid ofertaId,
        Guid programaId,
        Alcance alcance,
        CodigoPeriodo periodo,
        Dinero montoPeriodo,
        bool cuentaComoActiva)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del beneficio vigente es obligatorio.", "BENEFICIO_ID_INVALIDO");
        }

        if (becaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la beca es obligatorio.", "BECA_ID_INVALIDO");
        }

        if (ofertaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la oferta es obligatorio.", "OFERTA_ID_INVALIDO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del programa es obligatorio.", "PROGRAMA_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(montoPeriodo);

        BecaId = becaId;
        OfertaId = ofertaId;
        ProgramaId = programaId;
        Alcance = alcance;
        Periodo = periodo;
        MontoPeriodo = montoPeriodo;
        CuentaComoActiva = cuentaComoActiva;
    }

    internal void MarcarActiva(bool cuentaComoActiva) => CuentaComoActiva = cuentaComoActiva;
}

/// <summary>
/// Agregado raíz BeneficiosPersona (DDD_v3.3 §11a, lámina 31, D-3, C2, S6).
/// Protege simultáneamente: no dos becas activas de programas distintos marcados como completos,
/// y suma por periodo menor o igual al costo de matrícula vigente.
/// </summary>
public sealed class BeneficiosPersona : RaizDeAgregado<Guid>
{
    private readonly List<BeneficioVigente> _beneficios = [];

    public Guid PostulanteId { get; private set; }
    public IReadOnlyCollection<BeneficioVigente> Beneficios => _beneficios.AsReadOnly();

    private BeneficiosPersona()
    {
    }

    public BeneficiosPersona(Guid id, Guid postulanteId, IEnumerable<BeneficioVigente>? beneficios = null)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de beneficios de persona es obligatorio.", "BENEFICIOS_PERSONA_ID_INVALIDO");
        }

        if (postulanteId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del postulante es obligatorio.", "POSTULANTE_ID_INVALIDO");
        }

        PostulanteId = postulanteId;

        if (beneficios is not null)
        {
            _beneficios.AddRange(beneficios);
        }
    }

    /// <summary>
    /// Valida simultáneamente ambas condiciones de C2 y registra el nuevo beneficio si cumple (HU-16.1).
    /// Las becas con <see cref="BeneficioVigente.CuentaComoActiva"/> en falso (Inactiva, Revocada, Concluida) no cuentan.
    /// </summary>
    public void RegistrarAceptacion(BeneficioVigente nuevo, Dinero topeMatricula)
    {
        ArgumentNullException.ThrowIfNull(nuevo);
        ArgumentNullException.ThrowIfNull(topeMatricula);

        if (_beneficios.Any(b => b.OfertaId == nuevo.OfertaId))
        {
            throw new ExcepcionDeDominio(MensajesOferta.OfertaYaAceptada, "OFERTA_YA_ACEPTADA");
        }

        var activos = _beneficios.Where(b => b.CuentaComoActiva).ToList();

        // Regla 1 (C2): no se permiten dos becas activas simultáneas de programas distintos marcados como "completo".
        if (nuevo.Alcance == Alcance.Completo &&
            activos.Any(b => b.Alcance == Alcance.Completo && b.ProgramaId != nuevo.ProgramaId))
        {
            throw new ExcepcionDeDominio(
                MensajesOferta.DobleBeneficioProgramaCompleto,
                "DOBLE_BENEFICIO_PROGRAMA_COMPLETO");
        }

        // Regla 2 (C2): la suma de las becas activas en el mismo periodo no puede superar el costo de matrícula vigente.
        var sumaPeriodo = activos
            .Where(b => b.Periodo == nuevo.Periodo)
            .Select(b => b.MontoPeriodo)
            .Aggregate(nuevo.MontoPeriodo, (total, monto) => total.Sumar(monto));

        if (!string.Equals(sumaPeriodo.Moneda, topeMatricula.Moneda, StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(
                "La moneda de la beca no coincide con el costo de matrícula vigente.",
                "MONEDA_INCOMPATIBLE");
        }

        if (sumaPeriodo.Cantidad > topeMatricula.Cantidad)
        {
            throw new ExcepcionDeDominio(
                MensajesOferta.DobleBeneficioTopeMatricula,
                "DOBLE_BENEFICIO_TOPE_MATRICULA");
        }

        _beneficios.Add(nuevo);
        IncrementarVersion();
    }

    /// <summary>
    /// Actualiza si una beca existente sigue contando como activa (para integrarse con Revocar, Inactivar y Concluir).
    /// </summary>
    public void ActualizarEstado(Guid becaId, bool cuentaComoActiva)
    {
        var beneficio = _beneficios.FirstOrDefault(b => b.BecaId == becaId);
        if (beneficio is null || beneficio.CuentaComoActiva == cuentaComoActiva)
        {
            return;
        }

        beneficio.MarcarActiva(cuentaComoActiva);
        IncrementarVersion();
    }

    /// <summary>
    /// Refleja el nuevo estado de una de las becas de la persona en la regla de no doble beneficio (DDD_v3.3, tabla de
    /// eventos de dominio: <c>BecaRevocada</c> → <c>BeneficiosPersona</c>). Qué estados cuentan como activos lo decide
    /// <see cref="PoliticaEstadoBeca"/> (S6). Si la beca no figura o el valor no cambia, no hace nada.
    /// </summary>
    public void ReflejarEstadoBeca(Guid becaId, EstadoBeca nuevoEstado) =>
        ActualizarEstado(becaId, PoliticaEstadoBeca.CuentaComoActiva(nuevoEstado));
}
