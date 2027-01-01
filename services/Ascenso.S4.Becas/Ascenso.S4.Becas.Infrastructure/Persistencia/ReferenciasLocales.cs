using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Proyección local mínima de personas en el schema s4 (sin datos socioeconómicos, HU-18.1).
/// </summary>
public sealed class ReferenciaPersona
{
    public Guid PersonaId { get; private set; }
    public string Cedula { get; private set; } = string.Empty;
    public string NombreCompleto { get; private set; } = string.Empty;

    private ReferenciaPersona()
    {
    }

    public ReferenciaPersona(Guid personaId, string cedula, string nombreCompleto)
    {
        PersonaId = personaId;
        Cedula = cedula;
        NombreCompleto = nombreCompleto;
    }
}

/// <summary>
/// Proyección local mínima de programas en el schema s4 (sin leer schema s2).
/// Incluye bandera de compromiso y condiciones de permanencia para validar RF-15 y RF-16/17.
/// </summary>
public sealed class ReferenciaPrograma
{
    public Guid ProgramaId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public Alcance Alcance { get; private set; }
    public ModalidadPago? Modalidad { get; private set; }
    public decimal? MontoPorPeriodo { get; private set; }
    public decimal? PresupuestoAprobado { get; private set; }
    public decimal DesembolsadoBase { get; private set; }
    public bool ExigeCompromiso { get; private set; }
    public bool TieneCondicionesPermanencia { get; private set; } = true;
    public string? PromedioMinimo { get; private set; }
    public int? HorasServicio { get; private set; }
    public string? ReportesExigidos { get; private set; }
    public string? CondicionesCompromiso { get; private set; }

    private ReferenciaPrograma()
    {
    }

    public ReferenciaPrograma(
        Guid programaId,
        string nombre,
        Alcance alcance,
        ModalidadPago? modalidad = ModalidadPago.PorPeriodo,
        bool exigeCompromiso = false,
        bool tieneCondicionesPermanencia = true,
        string? promedioMinimo = null,
        int? horasServicio = null,
        string? reportesExigidos = null,
        string? condicionesCompromiso = null,
        decimal? montoPorPeriodo = null,
        decimal? presupuestoAprobado = null,
        decimal desembolsadoBase = 0m)
    {
        ProgramaId = programaId;
        Nombre = nombre;
        Alcance = alcance;
        Modalidad = modalidad;
        MontoPorPeriodo = montoPorPeriodo;
        PresupuestoAprobado = presupuestoAprobado;
        DesembolsadoBase = desembolsadoBase;
        ExigeCompromiso = exigeCompromiso;
        TieneCondicionesPermanencia = tieneCondicionesPermanencia;
        PromedioMinimo = promedioMinimo;
        HorasServicio = horasServicio;
        ReportesExigidos = reportesExigidos;
        CondicionesCompromiso = string.IsNullOrWhiteSpace(condicionesCompromiso)
            ? null
            : condicionesCompromiso.Trim();
    }

    public void ActualizarDesdeCatalogo(
        string nombre,
        Alcance alcance,
        ModalidadPago? modalidad,
        decimal? montoPorPeriodo)
    {
        if (!string.IsNullOrWhiteSpace(nombre))
        {
            Nombre = nombre.Trim();
        }

        Alcance = alcance;
        if (modalidad.HasValue)
        {
            Modalidad = modalidad;
        }

        if (montoPorPeriodo.HasValue && montoPorPeriodo.Value > 0m)
        {
            MontoPorPeriodo = montoPorPeriodo.Value;
        }
    }

    public void ActualizarCompromiso(bool exigeCompromiso, string? condicionesCompromiso)
    {
        ExigeCompromiso = exigeCompromiso;
        CondicionesCompromiso = string.IsNullOrWhiteSpace(condicionesCompromiso)
            ? null
            : condicionesCompromiso.Trim();
    }

    public void ActualizarCondicionesPermanencia(
        decimal promedioMinimo,
        int? horasServicio,
        IReadOnlyList<string> reportesExigidos)
    {
        TieneCondicionesPermanencia = true;
        PromedioMinimo = promedioMinimo.ToString(System.Globalization.CultureInfo.InvariantCulture);
        HorasServicio = horasServicio;
        ReportesExigidos = reportesExigidos.Count == 0 ? null : string.Join(", ", reportesExigidos);
    }

    public void SumarAporteAprobado(decimal monto)
    {
        if (monto <= 0m)
        {
            return;
        }

        PresupuestoAprobado = (PresupuestoAprobado ?? 0m) + monto;
    }
}

/// <summary>
/// Proyección local mínima de universidades aliadas en el schema s4 (RF-19, HU-19.1 Escenario 2).
/// </summary>
public sealed class ReferenciaUniversidad
{
    public Guid UniversidadId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;

    private ReferenciaUniversidad()
    {
    }

    public ReferenciaUniversidad(Guid universidadId, string nombre)
    {
        UniversidadId = universidadId;
        Nombre = nombre;
    }

    public void ActualizarNombre(string nombre)
    {
        if (!string.IsNullOrWhiteSpace(nombre))
        {
            Nombre = nombre.Trim();
        }
    }
}

/// <summary>
/// Proyección local del costo de matrícula vigente por universidad y periodo en s4_becas
/// (alimentada por CostoMatriculaVigente.v1 desde S2, HU-14.2 / C2).
/// </summary>
public sealed class ReferenciaCostoMatricula
{
    public Guid UniversidadId { get; private set; }
    public string CodigoPeriodo { get; private set; } = string.Empty;
    public decimal MontoCantidad { get; private set; }
    public string Moneda { get; private set; } = "USD";
    public int VersionRegistro { get; private set; }
    public DateTimeOffset ActualizadoUtc { get; private set; }

    private ReferenciaCostoMatricula()
    {
    }

    public ReferenciaCostoMatricula(
        Guid universidadId,
        string codigoPeriodo,
        decimal montoCantidad,
        string moneda,
        DateTimeOffset actualizadoUtc,
        int versionRegistro = 0)
    {
        UniversidadId = universidadId;
        CodigoPeriodo = codigoPeriodo;
        MontoCantidad = montoCantidad;
        Moneda = moneda;
        ActualizadoUtc = actualizadoUtc;
        VersionRegistro = versionRegistro;
    }

    /// <summary>
    /// Actualiza el costo vigente si la versión es mayor o, con la misma versión, si la fecha es posterior.
    /// Devuelve <c>false</c> cuando el evento es más viejo o igual (se ignora).
    /// </summary>
    public bool Actualizar(decimal montoCantidad, string moneda, int versionRegistro, DateTimeOffset vigenteDesdeUtc)
    {
        if (versionRegistro < VersionRegistro ||
            (versionRegistro == VersionRegistro && vigenteDesdeUtc <= ActualizadoUtc))
        {
            return false;
        }

        MontoCantidad = montoCantidad;
        Moneda = string.IsNullOrWhiteSpace(moneda) ? "USD" : moneda.Trim().ToUpperInvariant();
        VersionRegistro = versionRegistro;
        ActualizadoUtc = vigenteDesdeUtc;
        return true;
    }
}

/// <summary>
/// Proyección local en s4_becas de postulaciones seleccionadas recibidas desde S3 (<c>PostulacionSeleccionada.v1</c>, RF-15).
/// Mientras S3 sincroniza eventos hacia S4, puede sembrarse para pruebas e integración.
/// </summary>
public sealed class ReferenciaPostulacionSeleccionada
{
    public Guid PostulacionId { get; private set; }
    public Guid PostulanteId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public Guid UniversidadId { get; private set; }
    public Guid CicloId { get; private set; }
    public string CodigoPeriodo { get; private set; } = string.Empty;
    public string OrigenSeleccion { get; private set; } = "Ranking";
    public string EstadoPostulacion { get; private set; } = "EnEvaluacion";
    public DateTimeOffset ActualizadoUtc { get; private set; }

    private ReferenciaPostulacionSeleccionada()
    {
    }

    public ReferenciaPostulacionSeleccionada(
        Guid postulacionId,
        Guid postulanteId,
        Guid programaId,
        Guid universidadId,
        Guid cicloId,
        string codigoPeriodo,
        string estadoPostulacion = "EnEvaluacion",
        string origenSeleccion = "Ranking",
        DateTimeOffset? actualizadoUtc = null)
    {
        PostulacionId = postulacionId;
        PostulanteId = postulanteId;
        ProgramaId = programaId;
        UniversidadId = universidadId;
        CicloId = cicloId;
        CodigoPeriodo = codigoPeriodo;
        EstadoPostulacion = estadoPostulacion;
        OrigenSeleccion = origenSeleccion;
        ActualizadoUtc = actualizadoUtc ?? DateTimeOffset.UtcNow;
    }
}

/// <summary>
/// Proyección local en s4_becas de la política de consecuencias vigente por programa, alimentada por
/// <c>PoliticaConsecuenciasConfigurada.v1</c> de S2 (RF-25, HU-25.2 FA-3 y E8; design.md §4). Guarda la foto completa
/// y descarta las más viejas que la proyectada.
/// </summary>
public sealed class ReferenciaPoliticaConsecuencias
{
    public Guid ProgramaId { get; private set; }
    public IReadOnlyList<string> Contempladas { get; private set; } = [];
    public DateTimeOffset ActualizadoEnUtc { get; private set; }

    private ReferenciaPoliticaConsecuencias()
    {
    }

    public ReferenciaPoliticaConsecuencias(Guid programaId, IEnumerable<string> contempladas, DateTimeOffset actualizadoEnUtc)
    {
        ProgramaId = programaId;
        Contempladas = contempladas.ToArray();
        ActualizadoEnUtc = actualizadoEnUtc;
    }

    /// <summary>Reemplaza la foto si es más reciente; devuelve <c>false</c> si es igual o más vieja (se ignora).</summary>
    public bool Actualizar(IEnumerable<string> contempladas, DateTimeOffset actualizadoEnUtc)
    {
        if (actualizadoEnUtc <= ActualizadoEnUtc)
        {
            return false;
        }

        Contempladas = contempladas.ToArray();
        ActualizadoEnUtc = actualizadoEnUtc;
        return true;
    }
}

/// <summary>
/// Proyección local en s4_becas de los casos "No cumple" publicados por S5 con <c>IncumplimientoDetectado.v1</c>
/// (RF-25, HU-25.2; design.md §4). Se inserta una vez y no se reescribe al aplicar la consecuencia: "pendiente" se
/// calcula contra <c>consecuencias_permanencia</c>.
/// </summary>
public sealed class CasoIncumplimientoLocal
{
    public Guid EvaluacionCumplimientoId { get; private set; }
    public Guid ReporteId { get; private set; }
    public Guid BecaId { get; private set; }
    public string CodigoPeriodo { get; private set; } = string.Empty;
    public IReadOnlyList<string> CondicionesIncumplidas { get; private set; } = [];
    public DateTimeOffset DetectadoUtc { get; private set; }

    private CasoIncumplimientoLocal()
    {
    }

    public CasoIncumplimientoLocal(
        Guid evaluacionCumplimientoId,
        Guid reporteId,
        Guid becaId,
        string codigoPeriodo,
        IEnumerable<string> condicionesIncumplidas,
        DateTimeOffset detectadoUtc)
    {
        EvaluacionCumplimientoId = evaluacionCumplimientoId;
        ReporteId = reporteId;
        BecaId = becaId;
        CodigoPeriodo = codigoPeriodo;
        CondicionesIncumplidas = condicionesIncumplidas.ToArray();
        DetectadoUtc = detectadoUtc;
    }
}

/// <summary>
/// Última evaluación de cumplimiento de cada beca, proyectada desde <c>CumplimientoEvaluado.v1</c> de S5 (RF-26,
/// HU-26.2). Se descarta un evento con <c>EvaluadoUtc</c> anterior al guardado (los eventos pueden llegar desordenados).
/// </summary>
public sealed class ReferenciaCumplimientoBeca
{
    public Guid BecaId { get; private set; }
    public Guid EvaluacionCumplimientoId { get; private set; }
    public string CodigoPeriodo { get; private set; } = string.Empty;
    public string Resultado { get; private set; } = string.Empty;
    public DateTimeOffset EvaluadoUtc { get; private set; }

    private ReferenciaCumplimientoBeca()
    {
    }

    public ReferenciaCumplimientoBeca(Guid becaId, Guid evaluacionCumplimientoId, string codigoPeriodo, string resultado, DateTimeOffset evaluadoUtc)
    {
        BecaId = becaId;
        Actualizar(evaluacionCumplimientoId, codigoPeriodo, resultado, evaluadoUtc);
    }

    /// <summary>Reemplaza la evaluación solo si la nueva es posterior a la guardada.</summary>
    public bool Actualizar(Guid evaluacionCumplimientoId, string codigoPeriodo, string resultado, DateTimeOffset evaluadoUtc)
    {
        if (EvaluacionCumplimientoId != Guid.Empty && evaluadoUtc <= EvaluadoUtc)
        {
            return false;
        }

        EvaluacionCumplimientoId = evaluacionCumplimientoId;
        CodigoPeriodo = codigoPeriodo;
        Resultado = resultado;
        EvaluadoUtc = evaluadoUtc;
        return true;
    }
}

/// <summary>
/// Proyección local en s4_becas de la duración máxima de pausa por programa (meses), alimentada por
/// <c>CondicionesPermanenciaConfiguradas.v1</c> de S2 (RF-27, HU-27.1; HU-11.2, C17: 0 = no permite pausas).
/// Tabla propia: <c>referencia_programas</c> exige datos que el evento no trae (design.md §2).
/// </summary>
public sealed class ReferenciaPausaPrograma
{
    public Guid ProgramaId { get; private set; }
    public int DuracionMaxPausaMeses { get; private set; }
    public DateTimeOffset ActualizadoEnUtc { get; private set; }

    private ReferenciaPausaPrograma()
    {
    }

    public ReferenciaPausaPrograma(Guid programaId, int duracionMaxPausaMeses, DateTimeOffset actualizadoEnUtc)
    {
        ProgramaId = programaId;
        DuracionMaxPausaMeses = duracionMaxPausaMeses;
        ActualizadoEnUtc = actualizadoEnUtc;
    }

    /// <summary>Reemplaza la foto si es más reciente; devuelve <c>false</c> si es igual o más vieja (se ignora).</summary>
    public bool Actualizar(int duracionMaxPausaMeses, DateTimeOffset actualizadoEnUtc)
    {
        if (actualizadoEnUtc <= ActualizadoEnUtc)
        {
            return false;
        }

        DuracionMaxPausaMeses = duracionMaxPausaMeses;
        ActualizadoEnUtc = actualizadoEnUtc;
        return true;
    }
}

/// <summary>
/// Inicio de periodo recibido de S2 por <c>PeriodoMarcadoActual.v1</c> (HU-38.2; activar-becas-renovadas-al-iniciar-periodo).
/// Es un registro de trabajo del proceso programado, no un agregado: <c>CompletadoUtc</c> marca que ya no quedan becas
/// Renovada por activar para el periodo y <c>ReemplazadoUtc</c> que otro periodo se marcó después (HU-38.2 E6).
/// </summary>
public sealed class InicioPeriodo
{
    public Guid Id { get; private set; }
    public string CodigoPeriodo { get; private set; } = string.Empty;
    public DateTimeOffset MarcadoEnUtc { get; private set; }
    public DateTimeOffset RecibidoUtc { get; private set; }
    public DateTimeOffset? CompletadoUtc { get; private set; }
    public DateTimeOffset? ReemplazadoUtc { get; private set; }

    private InicioPeriodo()
    {
    }

    public InicioPeriodo(Guid id, string codigoPeriodo, DateTimeOffset marcadoEnUtc, DateTimeOffset recibidoUtc)
    {
        Id = id;
        CodigoPeriodo = codigoPeriodo;
        MarcadoEnUtc = marcadoEnUtc;
        RecibidoUtc = recibidoUtc;
    }
}
