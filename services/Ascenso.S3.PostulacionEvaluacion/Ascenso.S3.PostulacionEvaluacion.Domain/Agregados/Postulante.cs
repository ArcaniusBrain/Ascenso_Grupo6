using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Agregado raíz Postulante (DDD v3.3 §9b, HU-01.1, R1, R22, ADR-25, ADR-30).
/// Mantiene Id == UsuarioId, guardado parcial por secciones, cálculo de completitud por sección
/// y emisión de una CopiaPerfil inmutable al momento de postular.
/// </summary>
public sealed class Postulante : RaizDeAgregado<Guid>
{
    private PerfilAcademico _perfilAcademico = PerfilAcademico.Vacio;

    public Cedula Cedula { get; private set; } = null!;
    public Contacto Contacto { get; private set; } = null!;
    public Guid? UniversidadId { get; private set; }
    public CondicionMatricula? Condicion { get; private set; }
    public PerfilAcademico PerfilAcademico
    {
        get => _perfilAcademico ?? PerfilAcademico.Vacio;
        private set => _perfilAcademico = value ?? PerfilAcademico.Vacio;
    }
    public DatosSocioeconomicos DatosSocioeconomicos { get; private set; } = DatosSocioeconomicos.Vacio;
    public DateTimeOffset CreadoEnUtc { get; private set; }
    public DateTimeOffset ActualizadoEnUtc { get; private set; }

    public bool SeccionPersonalAcademicaCompleta =>
        UniversidadId.HasValue &&
        UniversidadId.Value != Guid.Empty &&
        Condicion.HasValue &&
        PerfilAcademico.EstaCompleto;

    public bool SeccionSocioeconomicaCompleta => DatosSocioeconomicos.EstaCompleto;

    public bool SeccionesCompletas =>
        SeccionPersonalAcademicaCompleta &&
        SeccionSocioeconomicaCompleta;

    private Postulante()
    {
    }

    private Postulante(
        Guid usuarioId,
        Cedula cedula,
        Contacto contacto,
        DateTimeOffset creadoEnUtc)
        : base(usuarioId)
    {
        Cedula = cedula;
        Contacto = contacto;
        PerfilAcademico = PerfilAcademico.Vacio;
        DatosSocioeconomicos = DatosSocioeconomicos.Vacio;
        CreadoEnUtc = creadoEnUtc;
        ActualizadoEnUtc = creadoEnUtc;
    }

    /// <summary>
    /// Crea un postulante en S3 a partir del registro de usuario proveniente de S1 (ADR-30, Id == UsuarioId).
    /// </summary>
    public static Postulante CrearDesdeRegistro(
        Guid usuarioId,
        Cedula cedula,
        Contacto contacto,
        DateTimeOffset creadoEnUtc)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador del usuario postulante es obligatorio.",
                "POSTULANTE_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(cedula);
        ArgumentNullException.ThrowIfNull(contacto);

        return new Postulante(usuarioId, cedula, contacto, creadoEnUtc);
    }

    /// <summary>
    /// Actualiza parcialmente la sección personal y académica conservando los datos previos cuando un campo no se envía (HU-01.1).
    /// </summary>
    public void ActualizarSeccionPersonalAcademica(
        DateTimeOffset ahoraUtc,
        Cedula? cedula = null,
        Contacto? contacto = null,
        Guid? universidadId = null,
        CondicionMatricula? condicion = null,
        string? carrera = null,
        CodigoPeriodo? periodoActual = null)
    {
        if (universidadId.HasValue && universidadId.Value == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "La universidad seleccionada no es válida.",
                "UNIVERSIDAD_INVALIDA");
        }

        if (cedula is not null)
        {
            Cedula = cedula;
        }

        if (contacto is not null)
        {
            Contacto = contacto;
        }

        if (universidadId.HasValue)
        {
            UniversidadId = universidadId.Value;
        }

        if (condicion.HasValue)
        {
            Condicion = condicion.Value;
        }

        var nuevaCarrera = carrera is not null ? carrera : PerfilAcademico.Carrera;
        var nuevoPeriodo = periodoActual ?? PerfilAcademico.PeriodoActual;
        PerfilAcademico = new PerfilAcademico(nuevaCarrera, nuevoPeriodo);

        ActualizadoEnUtc = ahoraUtc;
        IncrementarVersion();
    }

    /// <summary>
    /// Actualiza parcialmente la sección socioeconómica conservando los datos previos cuando un campo no se envía (HU-01.1).
    /// </summary>
    public void ActualizarSeccionSocioeconomica(
        DateTimeOffset ahoraUtc,
        decimal? ingresoFamiliar = null,
        string? monedaIngreso = null,
        int? composicionFamiliar = null)
    {
        var nuevoIngreso = ingresoFamiliar ?? DatosSocioeconomicos.IngresoFamiliar;
        var nuevaMoneda = string.IsNullOrWhiteSpace(monedaIngreso)
            ? DatosSocioeconomicos.MonedaIngreso
            : monedaIngreso;
        var nuevaComposicion = composicionFamiliar ?? DatosSocioeconomicos.ComposicionFamiliar;

        DatosSocioeconomicos = new DatosSocioeconomicos(
            nuevoIngreso,
            nuevaMoneda,
            nuevaComposicion);

        ActualizadoEnUtc = ahoraUtc;
        IncrementarVersion();
    }

    public IReadOnlyList<string> ObtenerCamposFaltantesSeccionPersonalAcademica()
    {
        var faltantes = new List<string>();

        if (!UniversidadId.HasValue || UniversidadId.Value == Guid.Empty)
        {
            faltantes.Add("universidad");
        }

        if (!Condicion.HasValue)
        {
            faltantes.Add("condición de matrícula");
        }

        if (string.IsNullOrWhiteSpace(PerfilAcademico.Carrera))
        {
            faltantes.Add("carrera");
        }

        if (PerfilAcademico.PeriodoActual is null)
        {
            faltantes.Add("periodo académico");
        }

        return faltantes;
    }

    public IReadOnlyList<string> ObtenerCamposFaltantesSeccionSocioeconomica()
    {
        var faltantes = new List<string>();

        if (!DatosSocioeconomicos.IngresoFamiliar.HasValue)
        {
            faltantes.Add("ingreso familiar declarado");
        }

        if (!DatosSocioeconomicos.ComposicionFamiliar.HasValue)
        {
            faltantes.Add("composición familiar");
        }

        return faltantes;
    }

    public IReadOnlyList<string> ObtenerCamposFaltantes()
    {
        var faltantes = new List<string>();
        faltantes.AddRange(ObtenerCamposFaltantesSeccionPersonalAcademica());
        faltantes.AddRange(ObtenerCamposFaltantesSeccionSocioeconomica());
        return faltantes;
    }

    public string? ObtenerMensajeFaltantesSeccionPersonalAcademica()
    {
        var faltantes = ObtenerCamposFaltantesSeccionPersonalAcademica();
        return faltantes.Count == 0
            ? null
            : $"Falta completar: {string.Join(", ", faltantes)}.";
    }

    public string? ObtenerMensajeFaltantesSeccionSocioeconomica()
    {
        var faltantes = ObtenerCamposFaltantesSeccionSocioeconomica();
        return faltantes.Count == 0
            ? null
            : $"Falta completar: {string.Join(", ", faltantes)}.";
    }

    public string? ObtenerMensajeFaltantesParaPostular()
    {
        var faltantes = ObtenerCamposFaltantes();
        return faltantes.Count == 0
            ? null
            : $"Completa tu perfil antes de postular. Falta: {string.Join(", ", faltantes)}.";
    }

    /// <summary>
    /// Emite una copia inmutable del perfil completo al momento de postular (R22, HU-01.1).
    /// </summary>
    public CopiaPerfil TomarCopia(DateTimeOffset tomadaEnUtc)
    {
        if (!SeccionesCompletas)
        {
            throw new ExcepcionDeDominio(
                ObtenerMensajeFaltantesParaPostular()!,
                "PERFIL_INCOMPLETO");
        }

        return new CopiaPerfil(
            tomadaEnUtc,
            UniversidadId!.Value,
            Condicion!.Value,
            PerfilAcademico.Carrera!,
            PerfilAcademico.PeriodoActual!,
            DatosSocioeconomicos.IngresoFamiliar!.Value,
            DatosSocioeconomicos.MonedaIngreso,
            DatosSocioeconomicos.ComposicionFamiliar!.Value);
    }
}
