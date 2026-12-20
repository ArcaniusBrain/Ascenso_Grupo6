using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.EvaluacionesCumplimiento;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Lo que el becario ve del resultado de su evaluación y de la consecuencia aplicada (RF-25, HU-25.2).</summary>
public sealed class MisEvaluacionesPermanenciaHandlerTests
{
    private readonly ReferenciasEnMemoria _referencias = new();
    private readonly EvaluacionesEnMemoria _evaluaciones;

    public MisEvaluacionesPermanenciaHandlerTests()
    {
        _evaluaciones = new EvaluacionesEnMemoria(_referencias, new RepositoriosEnMemoria(_referencias));
    }

    private ListarMisEvaluacionesPermanenciaHandler Handler() => new(_referencias, _evaluaciones);

    private EvaluacionCumplimiento AgregarEvaluacion(
        Guid becaId,
        bool cumple,
        Consecuencia? consecuencia = null,
        string siguientePaso = "Presentar plan de recuperación académica")
    {
        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(), becaId, new CodigoPeriodo("2026-2"), cumple ? 16m : 12m, 6, 0, "Inscrito",
            OrigenReporte.BECARIO, null, Guid.NewGuid(), null, Escenario.Caracas(2027, 2, 15, 10),
            new ClasificadorEstadoMatricula());
        var evaluacion = EvaluacionCumplimiento.Evaluar(
            Guid.NewGuid(), reporte, Escenario.BecasIngenieria, CondicionesPermanenciaPrograma.Crear(14m, false, null, []),
            [new MarcaCondicion("Promedio mínimo 14", cumple)], Escenario.Coordinador, Escenario.Caracas(2027, 3, 1, 9));

        if (consecuencia is { } tipo)
        {
            evaluacion.RegistrarConsecuencia(tipo, siguientePaso, Escenario.Caracas(2027, 3, 2, 9));
        }

        _evaluaciones.Evaluaciones.Add(evaluacion);
        return evaluacion;
    }

    [Fact]
    public async Task HU25_2_E4_CondicionIncumplidaPeriodoConsecuenciaYSiguientePaso_SinJustificacion()
    {
        AgregarEvaluacion(Escenario.BecaLucia.BecaId, cumple: false, Consecuencia.SUSPENSION);

        var resultado = await Handler().Handle(
            new ListarMisEvaluacionesPermanenciaQuery(Escenario.Lucia(), Escenario.BecaLucia.BecaId), CancellationToken.None);

        var item = Assert.Single(resultado);
        Assert.Equal("NO_CUMPLE", item.Resultado);
        Assert.Equal(["Promedio mínimo 14"], item.CondicionesIncumplidas);
        Assert.Equal("2026-2", item.CodigoPeriodo);
        Assert.Equal("SUSPENSION", item.Consecuencia);
        Assert.Equal("Presentar plan de recuperación académica", item.SiguientePaso);
        Assert.Null(item.Mensaje);
        Assert.DoesNotContain(
            typeof(EvaluacionPermanenciaBecarioDto).GetProperties(),
            p => p.Name.Contains("Justificacion", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task HU25_2_E5_BecarioQueCumple_VeQueCumpleYNingunIncumplimiento()
    {
        AgregarEvaluacion(Escenario.BecaPedro.BecaId, cumple: true);

        var resultado = await Handler().Handle(
            new ListarMisEvaluacionesPermanenciaQuery(Escenario.Pedro(), Escenario.BecaPedro.BecaId), CancellationToken.None);

        var item = Assert.Single(resultado);
        Assert.Equal("CUMPLE", item.Resultado);
        Assert.Empty(item.CondicionesIncumplidas);
        Assert.Null(item.Consecuencia);
        Assert.Equal("Cumples las condiciones de permanencia del periodo 2026-2.", item.Mensaje);
    }

    [Fact]
    public async Task HU25_2_E5_BecarioQueCumple_VeCadaCondicionCumplida()
    {
        AgregarEvaluacion(Escenario.BecaPedro.BecaId, cumple: true);

        var resultado = await Handler().Handle(
            new ListarMisEvaluacionesPermanenciaQuery(Escenario.Pedro(), Escenario.BecaPedro.BecaId), CancellationToken.None);

        var item = Assert.Single(resultado);
        var condicion = Assert.Single(item.Resultados);
        Assert.Equal(new ResultadoCondicionDto("Promedio mínimo 14", true), condicion);
    }

    [Fact]
    public async Task HU25_2_E4_CondicionIncumplida_VeResultadoPorCondicion()
    {
        AgregarEvaluacion(Escenario.BecaLucia.BecaId, cumple: false, Consecuencia.SUSPENSION);

        var resultado = await Handler().Handle(
            new ListarMisEvaluacionesPermanenciaQuery(Escenario.Lucia(), Escenario.BecaLucia.BecaId), CancellationToken.None);

        var item = Assert.Single(resultado);
        Assert.Equal([new ResultadoCondicionDto("Promedio mínimo 14", false)], item.Resultados);
        // El resultado por condición tampoco expone la justificación interna (Anexo B HU-25.2 #2).
        Assert.Equal(
            ["Condicion", "Cumple"],
            typeof(ResultadoCondicionDto).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray());
    }

    [Fact]
    public async Task HU25_2_E6_PedroNoVeLaBecaDeLucia()
    {
        AgregarEvaluacion(Escenario.BecaLucia.BecaId, cumple: false, Consecuencia.SUSPENSION);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Handler().Handle(
            new ListarMisEvaluacionesPermanenciaQuery(Escenario.Pedro(), Escenario.BecaLucia.BecaId), CancellationToken.None));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public async Task HU25_2_E6_ElCoordinadorTampocoUsaLaVistaDelBecario()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Handler().Handle(
            new ListarMisEvaluacionesPermanenciaQuery(Escenario.CoordinadorIngenieria(), Escenario.BecaLucia.BecaId),
            CancellationToken.None));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public async Task HU25_2_E9_BecaRevocada_IndicaQueNoPuedeReactivarseYQueDebePostularDeNuevo()
    {
        AgregarEvaluacion(Escenario.BecaLucia.BecaId, cumple: false, Consecuencia.REVOCACION, "Postular de nuevo en el próximo ciclo");

        var resultado = await Handler().Handle(
            new ListarMisEvaluacionesPermanenciaQuery(Escenario.Lucia(), Escenario.BecaLucia.BecaId), CancellationToken.None);

        var item = Assert.Single(resultado);
        Assert.Equal("REVOCACION", item.Consecuencia);
        Assert.Equal("Tu beca no puede reactivarse. Para continuar, debes postular de nuevo.", item.Mensaje);
    }
}
