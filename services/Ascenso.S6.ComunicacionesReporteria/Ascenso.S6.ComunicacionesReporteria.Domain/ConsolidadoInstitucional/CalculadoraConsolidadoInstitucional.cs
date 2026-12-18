namespace Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

/// <summary>Monto agregado de una moneda (sin conversión entre monedas, design D6).</summary>
public sealed record MontoPorMoneda(string Moneda, decimal Monto);

/// <summary>Cifras del reporte consolidado institucional para un criterio de desglose (HU-34.1).</summary>
public sealed record ResultadoConsolidado(
    CriterioDesglose Criterio,
    int TotalPostulantes,
    int BecariosActivos,
    IReadOnlyList<MontoPorMoneda>? PresupuestoGestionado,
    IReadOnlyList<MontoPorMoneda>? PresupuestoDesembolsado,
    string? MensajeSinDatos,
    string? MotivoSinDesgloseMonetario);

public static class MensajesConsolidado
{
    public const string ReportePreparando = "El reporte se está preparando.";
    public const string SinDesgloseMonetario = "El presupuesto se asigna por programa y no se desglosa por universidad ni por carrera.";

    public static string PeriodoInexistente(string codigo) => $"El periodo {codigo} no existe en el calendario académico.";

    public static string SinDatosCarrera(string carrera) => $"No hay datos para la carrera {carrera}.";

    public static string SinDatosPeriodo(string codigo) => $"No hay datos para el periodo {codigo}.";

    public const string SinDatosUniversidad = "No hay datos para la universidad seleccionada.";
}

/// <summary>
/// Servicio de dominio puro que calcula el consolidado institucional a partir de los hechos proyectados
/// (HU-34.1, design D4–D7). No lee bases de datos: recibe los hechos y la política de conteo.
/// </summary>
public static class CalculadoraConsolidadoInstitucional
{
    /// <summary>Moneda de los presupuestos cuando no hay montos (la de <c>PresupuestoPrograma</c> en S2).</summary>
    public const string MonedaPorDefecto = "USD";

    public static ResultadoConsolidado Calcular(
        DatosConsolidado datos,
        CriterioDesglose criterio,
        PoliticaConteoConsolidado politica)
    {
        var postulacionesPorId = datos.Postulaciones
            .GroupBy(p => p.PostulacionId)
            .ToDictionary(g => g.Key, g => g.First());

        var periodoActual = CodigoPeriodoComparable.TryCrear(datos.PeriodoActual, out var actual) ? actual : null;

        return criterio.Tipo switch
        {
            TipoDesglose.PERIODO => CalcularPorPeriodo(datos, criterio, politica, CodigoPeriodoComparable.Crear(criterio.Valor!)),
            TipoDesglose.UNIVERSIDAD => CalcularPorUniversidad(datos, criterio, politica, postulacionesPorId, periodoActual, Guid.Parse(criterio.Valor!)),
            TipoDesglose.CARRERA => CalcularPorCarrera(datos, criterio, politica, postulacionesPorId, periodoActual),
            _ => CalcularVistaGeneral(datos, criterio, politica, periodoActual)
        };
    }

    private static ResultadoConsolidado CalcularVistaGeneral(
        DatosConsolidado datos,
        CriterioDesglose criterio,
        PoliticaConteoConsolidado politica,
        CodigoPeriodoComparable? periodoActual)
    {
        return new ResultadoConsolidado(
            criterio,
            ContarPostulantes(datos.Postulaciones, politica),
            ContarBecariosActivos(datos.Becas, b => EstadoVigente(b, periodoActual), politica),
            SumarPorMoneda(datos.Aportes.Select(a => (a.Moneda, a.Monto))),
            SumarPorMoneda(datos.Pagos.Where(p => p.CuentaComoDesembolsado).Select(p => (p.Moneda, p.Monto))),
            MensajeSinDatos: null,
            MotivoSinDesgloseMonetario: null);
    }

    private static ResultadoConsolidado CalcularPorPeriodo(
        DatosConsolidado datos,
        CriterioDesglose criterio,
        PoliticaConteoConsolidado politica,
        CodigoPeriodoComparable periodo)
    {
        var postulaciones = datos.Postulaciones.Where(p => MismoPeriodo(p.CodigoPeriodo, periodo)).ToList();
        var aportes = datos.Aportes.Where(a => MismoPeriodo(a.CodigoPeriodo, periodo)).ToList();
        var pagos = datos.Pagos.Where(p => MismoPeriodo(p.CodigoPeriodo, periodo)).ToList();
        var becasConEstado = datos.Becas.Where(b => b.EstadoEn(periodo) is not null).ToList();

        var hayDatos = postulaciones.Count > 0 || aportes.Count > 0 || pagos.Count > 0 || becasConEstado.Count > 0;

        return new ResultadoConsolidado(
            criterio,
            ContarPostulantes(postulaciones, politica),
            ContarBecariosActivos(becasConEstado, b => b.EstadoEn(periodo), politica),
            SumarPorMoneda(aportes.Select(a => (a.Moneda, a.Monto))),
            SumarPorMoneda(pagos.Where(p => p.CuentaComoDesembolsado).Select(p => (p.Moneda, p.Monto))),
            hayDatos ? null : MensajesConsolidado.SinDatosPeriodo(periodo.Valor),
            MotivoSinDesgloseMonetario: null);
    }

    private static ResultadoConsolidado CalcularPorUniversidad(
        DatosConsolidado datos,
        CriterioDesglose criterio,
        PoliticaConteoConsolidado politica,
        IReadOnlyDictionary<Guid, HechoPostulacion> postulacionesPorId,
        CodigoPeriodoComparable? periodoActual,
        Guid universidadId)
    {
        var postulaciones = datos.Postulaciones.Where(p => p.UniversidadId == universidadId).ToList();
        var becas = datos.Becas.Where(b => UniversidadDeBeca(b, postulacionesPorId) == universidadId).ToList();
        var hayDatos = postulaciones.Count > 0 || becas.Count > 0;

        return SinDesgloseMonetario(
            criterio,
            ContarPostulantes(postulaciones, politica),
            ContarBecariosActivos(becas, b => EstadoVigente(b, periodoActual), politica),
            hayDatos ? null : MensajesConsolidado.SinDatosUniversidad);
    }

    private static ResultadoConsolidado CalcularPorCarrera(
        DatosConsolidado datos,
        CriterioDesglose criterio,
        PoliticaConteoConsolidado politica,
        IReadOnlyDictionary<Guid, HechoPostulacion> postulacionesPorId,
        CodigoPeriodoComparable? periodoActual)
    {
        var carrera = NormalizadorCarrera.Normalizar(criterio.Valor);
        var postulaciones = datos.Postulaciones.Where(p => p.CarreraNormalizada == carrera).ToList();
        var becas = datos.Becas
            .Where(b => b.PostulacionId is { } id
                && postulacionesPorId.TryGetValue(id, out var postulacion)
                && postulacion.CarreraNormalizada == carrera)
            .ToList();
        var hayDatos = postulaciones.Count > 0 || becas.Count > 0;

        return SinDesgloseMonetario(
            criterio,
            ContarPostulantes(postulaciones, politica),
            ContarBecariosActivos(becas, b => EstadoVigente(b, periodoActual), politica),
            hayDatos ? null : MensajesConsolidado.SinDatosCarrera(criterio.Valor!));
    }

    private static ResultadoConsolidado SinDesgloseMonetario(
        CriterioDesglose criterio,
        int postulantes,
        int becarios,
        string? mensajeSinDatos) =>
        new(criterio, postulantes, becarios, null, null, mensajeSinDatos, MensajesConsolidado.SinDesgloseMonetario);

    /// <summary>Universidad de la beca: la de la copia de su postulación; si no se enlaza, la que trae la beca.</summary>
    private static Guid? UniversidadDeBeca(HechoBeca beca, IReadOnlyDictionary<Guid, HechoPostulacion> postulacionesPorId) =>
        beca.PostulacionId is { } id && postulacionesPorId.TryGetValue(id, out var postulacion)
            ? postulacion.UniversidadId
            : beca.UniversidadIdBeca;

    private static EstadoBecaProyectado? EstadoVigente(HechoBeca beca, CodigoPeriodoComparable? periodoActual) =>
        periodoActual is null ? beca.EstadoMasReciente() : beca.EstadoEn(periodoActual) ?? beca.EstadoMasReciente();

    private static int ContarPostulantes(IEnumerable<HechoPostulacion> postulaciones, PoliticaConteoConsolidado politica) =>
        politica.ContarPostulantesPor == UnidadConteo.Personas
            ? postulaciones.Select(p => p.PostulanteId).Distinct().Count()
            : postulaciones.Select(p => p.PostulacionId).Distinct().Count();

    private static int ContarBecariosActivos(
        IEnumerable<HechoBeca> becas,
        Func<HechoBeca, EstadoBecaProyectado?> estadoDe,
        PoliticaConteoConsolidado politica)
    {
        var activas = becas.Where(b => politica.CuentaComoActivo(estadoDe(b)));
        return politica.ContarBecariosPor == UnidadConteo.Personas
            ? activas.Select(b => b.PostulanteId).Distinct().Count()
            : activas.Select(b => b.BecaId).Distinct().Count();
    }

    private static bool MismoPeriodo(string? codigo, CodigoPeriodoComparable periodo) =>
        CodigoPeriodoComparable.TryCrear(codigo, out var otro) && otro!.Equals(periodo);

    private static IReadOnlyList<MontoPorMoneda> SumarPorMoneda(IEnumerable<(string Moneda, decimal Monto)> montos)
    {
        var sumas = montos
            .GroupBy(m => string.IsNullOrWhiteSpace(m.Moneda) ? MonedaPorDefecto : m.Moneda.Trim().ToUpperInvariant())
            .Select(g => new MontoPorMoneda(g.Key, g.Sum(m => m.Monto)))
            .OrderBy(m => m.Moneda, StringComparer.Ordinal)
            .ToList();

        return sumas.Count == 0 ? [new MontoPorMoneda(MonedaPorDefecto, 0m)] : sumas;
    }
}
