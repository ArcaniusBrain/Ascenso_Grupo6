using System.Reflection;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Eventos;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Reglas del agregado EvaluacionCumplimiento (RF-25, HU-25.1; design.md §1 y §6).</summary>
public sealed class EvaluacionCumplimientoTests
{
    internal static readonly Guid BecaLucia = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000025");
    internal static readonly Guid ProgramaIngenieria = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000025");
    internal static readonly Guid Coordinador = Guid.Parse("cccccccc-0000-0000-0000-000000000025");
    private static readonly DateTimeOffset Ahora = new(2027, 3, 1, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void HU25_1_E3_BecarioQueCumple_QuedaCumpleSinConsecuencia()
    {
        var reporte = Reporte(promedio: 16.5m);

        var evaluacion = Evaluar(reporte, Promedio14(), [new MarcaCondicion("Promedio mínimo 14", true)]);

        Assert.Equal(ResultadoGlobal.CUMPLE, evaluacion.Resultado);
        Assert.Empty(evaluacion.CondicionesIncumplidas);
        Assert.Empty(evaluacion.EventosPendientes);
        Assert.Equal(reporte.Id, evaluacion.ReporteId);
        Assert.Equal(reporte.BecaId, evaluacion.BecaId);
        Assert.Equal(ProgramaIngenieria, evaluacion.ProgramaId);
        Assert.Equal("2026-2", evaluacion.Periodo.Valor);
        Assert.Equal(Coordinador, evaluacion.EvaluadorId);
        Assert.Equal(Ahora, evaluacion.EvaluadoUtc);
        Assert.Equal(0, evaluacion.Version);
    }

    [Fact]
    public void HU25_1_E4_BecarioQueNoCumple_QuedaNoCumpleEIncumplimientoDetectado()
    {
        var reporte = Reporte(promedio: 12m);

        var evaluacion = Evaluar(reporte, Promedio14(), [new MarcaCondicion("Promedio mínimo 14", false)]);

        Assert.Equal(ResultadoGlobal.NO_CUMPLE, evaluacion.Resultado);
        Assert.Equal(["Promedio mínimo 14"], evaluacion.CondicionesIncumplidas);
        var evento = Assert.IsType<IncumplimientoDetectado>(Assert.Single(evaluacion.EventosPendientes));
        Assert.Equal(evaluacion.Id, evento.EvaluacionCumplimientoId);
        Assert.Equal(reporte.Id, evento.ReporteId);
        Assert.Equal(BecaLucia, evento.BecaId);
        Assert.Equal("2026-2", evento.CodigoPeriodo);
        Assert.Equal(["Promedio mínimo 14"], evento.CondicionesIncumplidas);
    }

    [Fact]
    public void HU25_1_E4_VariasCondiciones_UnaNoCumplida_ResultadosEnElOrdenDelPrograma()
    {
        var condiciones = CondicionesPermanenciaPrograma.Crear(14m, true, 40, ["Entrega del reporte académico"]);

        var evaluacion = Evaluar(Reporte(), condiciones,
        [
            new MarcaCondicion("Entrega del reporte académico", true),
            new MarcaCondicion("horas de servicio 40", false),
            new MarcaCondicion("Promedio mínimo 14", true)
        ]);

        Assert.Equal(ResultadoGlobal.NO_CUMPLE, evaluacion.Resultado);
        Assert.Equal(
            ["Promedio mínimo 14", "Horas de servicio 40", "Entrega del reporte académico"],
            evaluacion.Resultados.Select(r => r.Condicion));
        Assert.Equal([1, 2, 3], evaluacion.Resultados.Select(r => r.Orden));
        Assert.Equal(["Horas de servicio 40"], evaluacion.CondicionesIncumplidas);
    }

    [Fact]
    public void HU25_1_E5_EvaluacionIncompleta_NoSeRegistraYMuestraElMensaje()
    {
        var dosCondiciones = CondicionesPermanenciaPrograma.Crear(14m, false, null, ["Entrega del reporte académico"]);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Evaluar(Reporte(), dosCondiciones, [new MarcaCondicion("Promedio mínimo 14", true)]));

        Assert.Equal("Indica si se cumple cada condición de permanencia.", ex.Message);
        Assert.Equal("CONDICION_SIN_MARCAR", ex.Codigo);
    }

    [Fact]
    public void HU25_1_E5_CondicionConMarcaNula_CuentaComoSinMarcar()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Evaluar(Reporte(), Promedio14(), [new MarcaCondicion("Promedio mínimo 14", null)]));

        Assert.Equal("Indica si se cumple cada condición de permanencia.", ex.Message);
    }

    [Fact]
    public void MarcaDeUnaCondicionQueElProgramaYaNoTiene_SeRechazaPorCondicionesDesactualizadas()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Evaluar(Reporte(), Promedio14(),
            [
                new MarcaCondicion("Promedio mínimo 14", true),
                new MarcaCondicion("Promedio mínimo 15", true)
            ]));

        Assert.Equal("CONDICIONES_DESACTUALIZADAS", ex.Codigo);
        Assert.Equal("Las condiciones de permanencia del programa cambiaron. Vuelve a abrir el reporte.", ex.Message);
    }

    [Fact]
    public void MarcaDuplicada_SeRechaza()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Evaluar(Reporte(), Promedio14(),
            [
                new MarcaCondicion("Promedio mínimo 14", true),
                new MarcaCondicion("PROMEDIO MÍNIMO 14", false)
            ]));

        Assert.Equal("CONDICION_DUPLICADA", ex.Codigo);
    }

    [Fact]
    public void ProgramaSinCondiciones_NoSeEvaluaYMuestraElMensajeDeFa2()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Evaluar(Reporte(), null, [new MarcaCondicion("Promedio mínimo 14", true)]));

        Assert.Equal("Este programa no tiene condiciones de permanencia definidas.", ex.Message);
        Assert.Equal("PROGRAMA_SIN_CONDICIONES", ex.Codigo);
    }

    [Fact]
    public void HU25_1_EvaluacionDeReporteRecibidoPorApi_SeEvaluaIgualQueUnoDelBecario()
    {
        var reporteApi = Reporte(promedio: 12m, origen: OrigenReporte.API_UNIVERSIDAD);

        var evaluacion = Evaluar(reporteApi, Promedio14(), [new MarcaCondicion("Promedio mínimo 14", false)]);

        Assert.Equal(ResultadoGlobal.NO_CUMPLE, evaluacion.Resultado);
        Assert.IsType<IncumplimientoDetectado>(Assert.Single(evaluacion.EventosPendientes));
    }

    [Fact]
    public void EvaluacionCumplimiento_NoExponeSettersPublicosYSoloModificaAlRegistrarLaConsecuencia()
    {
        foreach (var tipo in new[] { typeof(EvaluacionCumplimiento), typeof(ResultadoCondicion) })
        {
            var settersPublicos = tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.SetMethod is { IsPublic: true })
                .Select(p => p.Name)
                .ToArray();
            Assert.Empty(settersPublicos);
        }

        // HU-25.2 agrega el único método de modificación: RegistrarConsecuencia (DDD_v3.3 §12, design.md §7).
        var metodosDeInstancia = typeof(EvaluacionCumplimiento)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(m => m.Name)
            .ToArray();
        Assert.Equal([nameof(EvaluacionCumplimiento.RegistrarConsecuencia)], metodosDeInstancia);
    }

    // ── HU-25.2: RegistrarConsecuencia ─────────────────────────────────────

    [Fact]
    public void HU25_2_RegistrarConsecuencia_SobreNoCumple_GuardaTipoSiguientePasoYFecha()
    {
        var evaluacion = Evaluar(Reporte(), Promedio14(), [new MarcaCondicion("Promedio mínimo 14", false)]);
        var version = evaluacion.Version;

        var registrada = evaluacion.RegistrarConsecuencia(
            Consecuencia.SUSPENSION, " Presentar plan de recuperación académica ", Ahora.AddDays(2));

        Assert.True(registrada);
        Assert.Equal(Consecuencia.SUSPENSION, evaluacion.Consecuencia);
        Assert.Equal("Presentar plan de recuperación académica", evaluacion.SiguientePaso);
        Assert.Equal(Ahora.AddDays(2), evaluacion.ConsecuenciaAplicadaUtc);
        Assert.Equal(version + 1, evaluacion.Version);
    }

    [Fact]
    public void HU25_2_RegistrarConsecuencia_Duplicada_NoCambiaNada()
    {
        var evaluacion = Evaluar(Reporte(), Promedio14(), [new MarcaCondicion("Promedio mínimo 14", false)]);
        evaluacion.RegistrarConsecuencia(Consecuencia.SUSPENSION, "Presentar plan de recuperación académica", Ahora);
        var version = evaluacion.Version;

        var registrada = evaluacion.RegistrarConsecuencia(Consecuencia.REVOCACION, "Otro paso", Ahora.AddDays(1));

        Assert.False(registrada);
        Assert.Equal(Consecuencia.SUSPENSION, evaluacion.Consecuencia);
        Assert.Equal("Presentar plan de recuperación académica", evaluacion.SiguientePaso);
        Assert.Equal(Ahora, evaluacion.ConsecuenciaAplicadaUtc);
        Assert.Equal(version, evaluacion.Version);
    }

    [Fact]
    public void HU25_2_RegistrarConsecuencia_SobreCumple_SeRechaza()
    {
        var evaluacion = Evaluar(Reporte(promedio: 16m), Promedio14(), [new MarcaCondicion("Promedio mínimo 14", true)]);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            evaluacion.RegistrarConsecuencia(Consecuencia.LLAMADO_ATENCION, "Paso", Ahora));

        Assert.Equal("CONSECUENCIA_SIN_INCUMPLIMIENTO", ex.Codigo);
        Assert.Null(evaluacion.Consecuencia);
        Assert.Equal(0, evaluacion.Version);
    }

    [Fact]
    public void HU25_2_RegistrarConsecuencia_SinSiguientePaso_SeRechaza()
    {
        var evaluacion = Evaluar(Reporte(), Promedio14(), [new MarcaCondicion("Promedio mínimo 14", false)]);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            evaluacion.RegistrarConsecuencia(Consecuencia.LLAMADO_ATENCION, " ", Ahora));

        Assert.Equal("Indica el siguiente paso para el becario.", ex.Message);
        Assert.Null(evaluacion.Consecuencia);
    }

    internal static CondicionesPermanenciaPrograma Promedio14() =>
        CondicionesPermanenciaPrograma.Crear(14m, false, null, []);

    internal static ReporteAcademico Reporte(
        decimal promedio = 12m,
        OrigenReporte origen = OrigenReporte.BECARIO,
        Guid? becaId = null)
    {
        var universidad = origen == OrigenReporte.BECARIO ? (Guid?)null : Guid.NewGuid();
        return ReporteAcademico.Registrar(
            Guid.NewGuid(), becaId ?? BecaLucia, new CodigoPeriodo("2026-2"), promedio, 5, 1, "Inscrito",
            origen, universidad, Guid.NewGuid(), null, Ahora.AddDays(-10), new ClasificadorEstadoMatricula());
    }

    private static EvaluacionCumplimiento Evaluar(
        ReporteAcademico reporte,
        CondicionesPermanenciaPrograma? condiciones,
        IReadOnlyCollection<MarcaCondicion> marcas) =>
        EvaluacionCumplimiento.Evaluar(Guid.NewGuid(), reporte, ProgramaIngenieria, condiciones, marcas, Coordinador, Ahora);
}
