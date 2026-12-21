using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Número de cuenta bancaria cifrado en reposo y su máscara visible (DDD-13, ADR-18, HU-20.3).
/// </summary>
public sealed record NumeroCuentaCifrado
{
    public string ValorCifrado { get; private set; } = string.Empty;
    public string UltimosDigitos { get; private set; } = string.Empty;

    private NumeroCuentaCifrado()
    {
    }

    public NumeroCuentaCifrado(string? valorCifrado, string? ultimosDigitos)
    {
        if (string.IsNullOrWhiteSpace(valorCifrado))
        {
            throw new ExcepcionDeDominio("El valor cifrado de la cuenta bancaria es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        var digitos = (ultimosDigitos ?? string.Empty).Trim();
        if (digitos.Length != 4)
        {
            throw new ExcepcionDeDominio(
                "Los últimos 4 dígitos de la cuenta bancaria son obligatorios para el enmascarado.",
                "DATOS_PAGO_INVALIDOS");
        }

        ValorCifrado = valorCifrado.Trim();
        UltimosDigitos = digitos;
    }

    public string Enmascarado() => $"****{UltimosDigitos}";
}

/// <summary>
/// Datos de cuenta bancaria y pago móvil del becario (DDD_v3.3 §11a, Anexo B HU-20.3 #2).
/// </summary>
public sealed record CuentaBancaria
{
    public string Titular { get; private set; } = string.Empty;
    public Cedula CedulaTitular { get; private set; } = null!;
    public string Banco { get; private set; } = string.Empty;
    public string TipoCuenta { get; private set; } = string.Empty;
    public NumeroCuentaCifrado Numero { get; private set; } = null!;
    public string? TelefonoPagoMovil { get; private set; }
    public string? BancoPagoMovil { get; private set; }

    private CuentaBancaria()
    {
    }

    public CuentaBancaria(
        string? titular,
        Cedula cedulaTitular,
        string? banco,
        string? tipoCuenta,
        NumeroCuentaCifrado numero,
        string? telefonoPagoMovil = null,
        string? bancoPagoMovil = null)
    {
        if (string.IsNullOrWhiteSpace(titular))
        {
            throw new ExcepcionDeDominio("El titular de la cuenta es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        ArgumentNullException.ThrowIfNull(cedulaTitular);
        ArgumentNullException.ThrowIfNull(numero);

        if (string.IsNullOrWhiteSpace(banco))
        {
            throw new ExcepcionDeDominio("El banco es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        if (string.IsNullOrWhiteSpace(tipoCuenta))
        {
            throw new ExcepcionDeDominio("El tipo de cuenta es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        Titular = titular.Trim();
        CedulaTitular = cedulaTitular;
        Banco = banco.Trim();
        TipoCuenta = tipoCuenta.Trim();
        Numero = numero;
        TelefonoPagoMovil = string.IsNullOrWhiteSpace(telefonoPagoMovil) ? null : telefonoPagoMovil.Trim();
        BancoPagoMovil = string.IsNullOrWhiteSpace(bancoPagoMovil) ? null : bancoPagoMovil.Trim();
    }
}

/// <summary>
/// Entrada inmutable de bitácora de lectura de datos de pago (DDD-12, HU-20.3 Escenario 6).
/// Vive separada de RegistroDecision en s4_becas.
/// </summary>
public sealed class ConsultaDatosPago : Entidad<Guid>
{
    public Guid DatosPagoId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string UsuarioNombre { get; private set; } = string.Empty;
    public string Rol { get; private set; } = string.Empty;
    public string Motivo { get; private set; } = string.Empty;
    public DateTimeOffset ConsultadoEnUtc { get; private set; }

    private ConsultaDatosPago()
    {
    }

    public ConsultaDatosPago(
        Guid id,
        Guid datosPagoId,
        Guid usuarioId,
        string? usuarioNombre,
        string? rol,
        string? motivo,
        DateTimeOffset consultadoEnUtc)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la consulta es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        if (datosPagoId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de DatosPago es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        if (usuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El usuario que consulta es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        DatosPagoId = datosPagoId;
        UsuarioId = usuarioId;
        UsuarioNombre = string.IsNullOrWhiteSpace(usuarioNombre) ? usuarioId.ToString("D") : usuarioNombre.Trim();
        Rol = string.IsNullOrWhiteSpace(rol) ? "DESCONOCIDO" : rol.Trim();
        Motivo = string.IsNullOrWhiteSpace(motivo) ? "Consulta de datos de pago" : motivo.Trim();
        ConsultadoEnUtc = consultadoEnUtc;
    }
}

/// <summary>
/// Raíz de agregado DatosPago por becario (DDD_v3.3 §11a, DDD-12, DDD-13, HU-20.3).
/// </summary>
public sealed class DatosPago : RaizDeAgregado<Guid>
{
    private readonly List<ConsultaDatosPago> _consultas = [];

    public Guid BecarioId { get; private set; }
    public CuentaBancaria Cuenta { get; private set; } = null!;
    public Guid UltimaActualizacionPorUsuarioId { get; private set; }
    public string UltimaActualizacionPorNombre { get; private set; } = string.Empty;
    public DateTimeOffset UltimaActualizacionEnUtc { get; private set; }

    public IReadOnlyCollection<ConsultaDatosPago> Consultas => _consultas.AsReadOnly();

    private DatosPago()
    {
    }

    public DatosPago(
        Guid id,
        Guid becarioId,
        CuentaBancaria cuenta,
        Guid ultimaActualizacionPorUsuarioId,
        string? ultimaActualizacionPorNombre,
        DateTimeOffset ultimaActualizacionEnUtc,
        IEnumerable<ConsultaDatosPago>? consultas = null)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de datos de pago es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        if (becarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del becario es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        if (ultimaActualizacionPorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El usuario autor es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        ArgumentNullException.ThrowIfNull(cuenta);

        BecarioId = becarioId;
        Cuenta = cuenta;
        UltimaActualizacionPorUsuarioId = ultimaActualizacionPorUsuarioId;
        UltimaActualizacionPorNombre = string.IsNullOrWhiteSpace(ultimaActualizacionPorNombre)
            ? ultimaActualizacionPorUsuarioId.ToString("D")
            : ultimaActualizacionPorNombre.Trim();
        UltimaActualizacionEnUtc = ultimaActualizacionEnUtc;

        if (consultas is not null)
        {
            _consultas.AddRange(consultas);
        }
    }

    public static DatosPago Registrar(
        Guid id,
        Guid becarioId,
        CuentaBancaria cuenta,
        Guid usuarioId,
        string? usuarioNombre,
        DateTimeOffset ahoraUtc)
    {
        var datosPago = new DatosPago(id, becarioId, cuenta, usuarioId, usuarioNombre, ahoraUtc);
        datosPago.Registrar(new DatosPagoRegistrados(
            datosPago.Id,
            becarioId,
            cuenta.Numero.UltimosDigitos,
            ahoraUtc));
        return datosPago;
    }

    /// <summary>
    /// Motivo por el que la beca no admite registrar ni modificar datos de pago (HU-20.3 Escenarios 4 y 5), o <c>null</c>
    /// si los admite. Es el mismo texto con el que <see cref="ValidarEstadoBecaParaModificar"/> rechaza el cambio.
    /// </summary>
    public static string? MotivoNoModificable(EstadoBeca estado) => estado switch
    {
        EstadoBeca.Revocada => MensajesBeca.BecaRevocadaNoModificaDatosPago,
        EstadoBeca.Concluida => MensajesBeca.BecaConcluidaNoModificaDatosPago,
        _ => null
    };

    public static void ValidarEstadoBecaParaModificar(EstadoBeca estado)
    {
        if (estado == EstadoBeca.Revocada)
        {
            throw new ExcepcionDeDominio(MensajesBeca.BecaRevocadaNoModificaDatosPago, "BECA_REVOCADA");
        }

        if (estado == EstadoBeca.Concluida)
        {
            throw new ExcepcionDeDominio(MensajesBeca.BecaConcluidaNoModificaDatosPago, "BECA_CONCLUIDA");
        }
    }

    public void Cambiar(
        CuentaBancaria nuevaCuenta,
        Guid usuarioId,
        string? usuarioNombre,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(nuevaCuenta);
        if (usuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El usuario autor es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        Cuenta = nuevaCuenta;
        UltimaActualizacionPorUsuarioId = usuarioId;
        UltimaActualizacionPorNombre = string.IsNullOrWhiteSpace(usuarioNombre)
            ? usuarioId.ToString("D")
            : usuarioNombre.Trim();
        UltimaActualizacionEnUtc = ahoraUtc;
        IncrementarVersion();
        Registrar(new DatosPagoModificados(
            Id,
            BecarioId,
            nuevaCuenta.Numero.UltimosDigitos,
            ahoraUtc));
    }

    public ConsultaDatosPago RegistrarConsulta(
        Guid usuarioId,
        string? usuarioNombre,
        string? rol,
        string? motivo,
        DateTimeOffset ahoraUtc)
    {
        var entrada = new ConsultaDatosPago(
            Guid.NewGuid(),
            Id,
            usuarioId,
            usuarioNombre,
            rol,
            motivo,
            ahoraUtc);

        _consultas.Add(entrada);
        return entrada;
    }
}
