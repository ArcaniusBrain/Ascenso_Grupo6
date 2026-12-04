using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Agregado raíz Oferta (DDD_v3.3 §11a, §15.3, R20, HU-16.1, HU-16.2).
/// Protege la unicidad de respuesta antes de las 23:59 (UTC-4) del día límite.
/// </summary>
public sealed class Oferta : RaizDeAgregado<Guid>
{
    public Guid PostulacionId { get; private set; }
    public Guid PostulanteId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public Guid UniversidadId { get; private set; }
    public Guid CicloId { get; private set; }
    public Guid ReservaId { get; private set; }
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public Dinero Monto { get; private set; } = null!;
    public int DuracionPeriodos { get; private set; }
    public bool ExigeCompromiso { get; private set; }
    public CondicionesPermanencia Condiciones { get; private set; } = null!;
    public FechaLimite FechaLimite { get; private set; } = null!;
    public string? CartaReferencia { get; private set; }
    public EstadoOferta Estado { get; private set; }

    public Dinero MontoTotal => new(Monto.Cantidad * DuracionPeriodos, Monto.Moneda);

    private Oferta()
    {
    }

    public Oferta(
        Guid id,
        Guid postulacionId,
        Guid postulanteId,
        Guid programaId,
        Guid universidadId,
        Guid cicloId,
        Guid reservaId,
        CodigoPeriodo periodo,
        Dinero monto,
        int duracionPeriodos,
        bool exigeCompromiso,
        CondicionesPermanencia condiciones,
        FechaLimite fechaLimite,
        string? cartaReferencia = null,
        EstadoOferta estado = EstadoOferta.Pendiente)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la oferta es obligatorio.", "OFERTA_ID_INVALIDO");
        }

        if (postulacionId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la postulación es obligatorio.", "POSTULACION_ID_INVALIDO");
        }

        if (postulanteId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del postulante es obligatorio.", "POSTULANTE_ID_INVALIDO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del programa es obligatorio.", "PROGRAMA_ID_INVALIDO");
        }

        if (universidadId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la universidad es obligatorio.", "UNIVERSIDAD_ID_INVALIDO");
        }

        if (cicloId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del ciclo es obligatorio.", "CICLO_ID_INVALIDO");
        }

        if (reservaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la reserva es obligatorio.", "RESERVA_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(monto);
        ArgumentNullException.ThrowIfNull(condiciones);
        ArgumentNullException.ThrowIfNull(fechaLimite);

        if (duracionPeriodos <= 0)
        {
            throw new ExcepcionDeDominio("La duración en periodos debe ser mayor a cero.", "DURACION_PERIODOS_INVALIDA");
        }

        PostulacionId = postulacionId;
        PostulanteId = postulanteId;
        ProgramaId = programaId;
        UniversidadId = universidadId;
        CicloId = cicloId;
        ReservaId = reservaId;
        Periodo = periodo;
        Monto = monto;
        DuracionPeriodos = duracionPeriodos;
        ExigeCompromiso = exigeCompromiso;
        Condiciones = condiciones;
        FechaLimite = fechaLimite;
        CartaReferencia = string.IsNullOrWhiteSpace(cartaReferencia) ? null : cartaReferencia.Trim();
        Estado = estado;
    }

    internal void RegistrarEmision(DateTimeOffset ahoraUtc) =>
        Registrar(new OfertaEmitida(Id, PostulacionId, ahoraUtc));

    public bool EstaExpirada(DateTimeOffset ahoraUtc) =>
        Estado == EstadoOferta.Expirada || (Estado == EstadoOferta.Pendiente && FechaLimite.Vencida(ahoraUtc));

    public void ValidarAceptable(DateTimeOffset ahoraUtc)
    {
        switch (Estado)
        {
            case EstadoOferta.Aceptada:
                throw new ExcepcionDeDominio(MensajesOferta.OfertaYaAceptada, "OFERTA_YA_ACEPTADA");
            case EstadoOferta.Rechazada:
                throw new ExcepcionDeDominio(MensajesOferta.OfertaYaRechazada, "OFERTA_YA_RECHAZADA");
            case EstadoOferta.Expirada:
                throw new ExcepcionDeDominio(MensajesOferta.OfertaExpiradaAceptar(FechaLimite.Fecha), "OFERTA_EXPIRADA");
        }

        if (FechaLimite.Vencida(ahoraUtc))
        {
            throw new ExcepcionDeDominio(MensajesOferta.OfertaExpiradaAceptar(FechaLimite.Fecha), "OFERTA_EXPIRADA");
        }
    }

    /// <summary>Acepta formalmente la oferta antes de las 23:59 (UTC-4) del día límite (HU-16.1).</summary>
    public void Aceptar(DateTimeOffset ahoraUtc)
    {
        ValidarAceptable(ahoraUtc);

        Estado = EstadoOferta.Aceptada;
        IncrementarVersion();

        Registrar(new OfertaAceptada(
            Id,
            PostulacionId,
            Monto.Cantidad,
            MontoTotal.Cantidad,
            Monto.Moneda,
            ahoraUtc));
    }

    /// <summary>Rechaza formalmente una oferta vigente no aceptada previamente (HU-16.2).</summary>
    public void Rechazar(DateTimeOffset ahoraUtc)
    {
        switch (Estado)
        {
            case EstadoOferta.Aceptada:
                throw new ExcepcionDeDominio(MensajesOferta.OfertaYaAceptada, "OFERTA_YA_ACEPTADA");
            case EstadoOferta.Rechazada:
                throw new ExcepcionDeDominio(MensajesOferta.OfertaYaRechazada, "OFERTA_YA_RECHAZADA");
            case EstadoOferta.Expirada:
                throw new ExcepcionDeDominio(MensajesOferta.OfertaExpiradaRechazar(FechaLimite.Fecha), "OFERTA_EXPIRADA");
        }

        if (FechaLimite.Vencida(ahoraUtc))
        {
            throw new ExcepcionDeDominio(MensajesOferta.OfertaExpiradaRechazar(FechaLimite.Fecha), "OFERTA_EXPIRADA");
        }

        Estado = EstadoOferta.Rechazada;
        IncrementarVersion();

        Registrar(new OfertaRechazada(
            Id,
            PostulacionId,
            MontoTotal.Cantidad,
            Monto.Moneda,
            ahoraUtc));
    }

    /// <summary>Marca como expirada una oferta pendiente cuya fecha límite ya venció (HU-15.2).</summary>
    public void Expirar(DateTimeOffset ahoraUtc)
    {
        if (Estado != EstadoOferta.Pendiente)
        {
            throw new ExcepcionDeDominio("Solo una oferta pendiente puede expirar.", "OFERTA_NO_PENDIENTE");
        }

        if (!FechaLimite.Vencida(ahoraUtc))
        {
            throw new ExcepcionDeDominio("La oferta aún se encuentra dentro del plazo vigente.", "OFERTA_VIGENTE");
        }

        Estado = EstadoOferta.Expirada;
        IncrementarVersion();

        Registrar(new OfertaExpirada(
            Id,
            PostulacionId,
            MontoTotal.Cantidad,
            Monto.Moneda,
            ahoraUtc));
    }
}
