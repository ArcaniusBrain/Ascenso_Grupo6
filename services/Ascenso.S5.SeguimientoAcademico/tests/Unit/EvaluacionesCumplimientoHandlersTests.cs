using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.EvaluacionesCumplimiento;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Pendientes, consulta y registro de la evaluación de cumplimiento (RF-25, HU-25.1) con dobles en memoria.</summary>
public sealed class EvaluacionesCumplimientoHandlersTests
{
    private static readonly Guid BecasSalud = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");
    private static readonly Guid UsuarioCarla = Guid.Parse("cccccccc-0000-0000-0000-0000000000c2");

    private readonly ReferenciasEnMemoria _referencias = new();
    private readonly RepositoriosEnMemoria _repos;
    private readonly EvaluacionesEnMemoria _evaluaciones;
    private readonly UnidadTrabajoEnMemoria _unidad = new();
    private readonly RelojFijo _reloj = new(Escenario.Caracas(2027, 3, 1, 9));

    public EvaluacionesCumplimientoHandlersTests()
    {
        _repos = new RepositoriosEnMemoria(_referencias);
        _evaluaciones = new EvaluacionesEnMemoria(_referencias, _repos);
    }

    private static ActorActual Carla() => new(UsuarioCarla, "COORDINADOR", [BecasSalud]);

    private ReporteAcademico AgregarReporte(ReferenciaBeca beca, decimal promedio, OrigenReporte origen = OrigenReporte.BECARIO)
    {
        var universidad = origen == OrigenReporte.BECARIO ? (Guid?)null : beca.UniversidadId;
        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(), beca.BecaId, new CodigoPeriodo("2026-2"), promedio, 6, 0, "Inscrito",
            origen, universidad, beca.PropietarioUsuarioId, null, Escenario.Caracas(2027, 2, 15, 10), new ClasificadorEstadoMatricula());
        _repos.Reportes.Add(reporte);
        return reporte;
    }

    private ListarPendientesEvaluacionHandler Pendientes() => new(_evaluaciones, _referencias);

    private ConsultarReporteParaEvaluarHandler Consulta() =>
        new(_repos, _referencias, _evaluaciones, _evaluaciones, _referencias);

    private RegistrarEvaluacionCumplimientoHandler Registro() =>
        new(_repos, _referencias, _evaluaciones, _evaluaciones, _unidad, _reloj);

    private static RegistrarEvaluacionCumplimientoCommand Evaluar(ActorActual actor, ReporteAcademico reporte, bool? cumple) =>
        new(actor, reporte.Id, [new MarcaCondicion("Promedio mínimo 14", cumple)]);

    [Fact]
    public async Task HU25_1_E6_SinReportesPendientes_MuestraElMensaje()
    {
        var resultado = await Pendientes().Handle(
            new ListarPendientesEvaluacionQuery(Escenario.CoordinadorIngenieria(), Escenario.BecasIngenieria, null),
            CancellationToken.None);

        Assert.Empty(resultado.Items);
        Assert.Equal("No hay reportes académicos pendientes de evaluar.", resultado.Mensaje);
    }

    [Fact]
    public async Task HU25_1_E10_EvaluacionesPendientesDeUnProgramaAjeno_NoSeMuestran()
    {
        AgregarReporte(Escenario.BecaLucia, 12m);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Pendientes().Handle(
            new ListarPendientesEvaluacionQuery(Carla(), Escenario.BecasIngenieria, null),
            CancellationToken.None));
        Assert.Equal("PROGRAMA_NO_ASIGNADO", ex.Codigo);

        // Sin filtro, Carla solo ve sus propios programas: ningún reporte de Becas Ingeniería.
        var propios = await Pendientes().Handle(new ListarPendientesEvaluacionQuery(Carla(), null, null), CancellationToken.None);
        Assert.Empty(propios.Items);
    }

    [Fact]
    public async Task HU25_1_E11_ReporteRecibidoPorApi_ApareceEnPendientesYSeEvaluaIgual()
    {
        var reporteApi = AgregarReporte(Escenario.BecaLucia, 12m, OrigenReporte.API_UNIVERSIDAD);

        var pendientes = await Pendientes().Handle(
            new ListarPendientesEvaluacionQuery(Escenario.CoordinadorIngenieria(), null, "2026-2"),
            CancellationToken.None);

        var item = Assert.Single(pendientes.Items);
        Assert.Equal(reporteApi.Id, item.ReporteId);
        Assert.Equal("API_UNIVERSIDAD", item.Origen);
        Assert.Equal("Lucía Pérez", item.NombreBecario);
        Assert.Null(pendientes.Mensaje);

        var dto = await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporteApi, false), CancellationToken.None);
        Assert.Equal("NO_CUMPLE", dto.Resultado);
    }

    [Fact]
    public async Task HU25_1_ElReporteEvaluadoSaleDeLaListaDePendientes()
    {
        var reporte = AgregarReporte(Escenario.BecaPedro, 16.5m);
        await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, true), CancellationToken.None);

        var pendientes = await Pendientes().Handle(
            new ListarPendientesEvaluacionQuery(Escenario.CoordinadorIngenieria(), null, null),
            CancellationToken.None);

        Assert.Empty(pendientes.Items);
    }

    [Fact]
    public async Task HU25_1_ReporteJuntoALasCondicionesDelPrograma()
    {
        var reporte = AgregarReporte(Escenario.BecaPedro, 16.5m);

        var dto = await Consulta().Handle(
            new ConsultarReporteParaEvaluarQuery(Escenario.CoordinadorIngenieria(), reporte.Id),
            CancellationToken.None);

        Assert.Equal(16.5m, dto.Reporte.Promedio);
        Assert.Equal(["Promedio mínimo 14"], dto.Condiciones);
        Assert.Null(dto.MensajeSinCondiciones);
        Assert.Null(dto.Evaluacion);
    }

    [Fact]
    public async Task HU25_1_ProgramaSinCondicionesConocidas_ElDetalleLoIndica()
    {
        _evaluaciones.Condiciones.Clear();
        var reporte = AgregarReporte(Escenario.BecaPedro, 16.5m);

        var dto = await Consulta().Handle(
            new ConsultarReporteParaEvaluarQuery(Escenario.CoordinadorIngenieria(), reporte.Id),
            CancellationToken.None);

        Assert.Empty(dto.Condiciones);
        Assert.Equal("Este programa no tiene condiciones de permanencia definidas.", dto.MensajeSinCondiciones);
    }

    [Fact]
    public async Task HU25_1_E10_CoordinadorAjeno_NoVeElReporteNiLasCondiciones()
    {
        var reporte = AgregarReporte(Escenario.BecaLucia, 12m);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Consulta().Handle(
            new ConsultarReporteParaEvaluarQuery(Carla(), reporte.Id),
            CancellationToken.None));

        Assert.Equal("REPORTE_NO_ENCONTRADO", ex.Codigo);
    }

    [Fact]
    public async Task HU25_1_E3_BecarioQueCumple_SinIncumplimientoDetectadoEnElOutbox()
    {
        var reporte = AgregarReporte(Escenario.BecaPedro, 16.5m);

        var dto = await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, true), CancellationToken.None);

        Assert.Equal("CUMPLE", dto.Resultado);
        Assert.Empty(dto.CondicionesIncumplidas);
        // Sin IncumplimientoDetectado.v1; solo CumplimientoEvaluado.v1 con "CUMPLE" (RF-26, HU-26.2).
        var evaluado = Assert.Single(_unidad.Eventos);
        Assert.Equal("CumplimientoEvaluado.v1", evaluado.EventType);
        var payloadEvaluado = Assert.IsType<CumplimientoEvaluadoV1>(evaluado.Payload);
        Assert.Equal("CUMPLE", payloadEvaluado.Resultado);
        Assert.Equal(dto.EvaluacionId, payloadEvaluado.EvaluacionCumplimientoId);
        Assert.Equal(Escenario.BecaPedro.BecaId, payloadEvaluado.BecaId);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.CUMPLIMIENTO_EVALUADO, decision.Tipo);
        Assert.Single(_evaluaciones.Evaluaciones);
    }

    [Fact]
    public async Task HU25_1_E4_BecarioQueNoCumple_PublicaIncumplimientoDetectado()
    {
        var reporte = AgregarReporte(Escenario.BecaLucia, 12m);

        var dto = await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, false), CancellationToken.None);

        Assert.Equal("NO_CUMPLE", dto.Resultado);
        Assert.Equal(2, _unidad.Eventos.Count);
        var evaluado = Assert.IsType<CumplimientoEvaluadoV1>(Assert.Single(_unidad.Eventos, e => e.EventType == "CumplimientoEvaluado.v1").Payload);
        Assert.Equal("NO_CUMPLE", evaluado.Resultado);
        var evento = Assert.Single(_unidad.Eventos, e => e.EventType == "IncumplimientoDetectado.v1");
        Assert.Equal(1, evento.SchemaVersion);
        var payload = Assert.IsType<IncumplimientoDetectadoV1>(evento.Payload);
        Assert.Equal(dto.EvaluacionId, payload.EvaluacionCumplimientoId);
        Assert.Equal(reporte.Id, payload.ReporteId);
        Assert.Equal(Escenario.BecaLucia.BecaId, payload.BecaId);
        Assert.Equal("2026-2", payload.CodigoPeriodo);
        Assert.Equal(["Promedio mínimo 14"], payload.CondicionesIncumplidas);
    }

    [Fact]
    public async Task HU25_1_ElIncumplimientoNoCambiaElEstadoDeLaBeca()
    {
        var reporte = AgregarReporte(Escenario.BecaLucia, 12m);

        await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, false), CancellationToken.None);

        // S5 no decide sobre la beca: solo publica el incumplimiento, nunca un evento de cambio de estado de S4.
        Assert.All(_unidad.Eventos, e => Assert.Contains(e.EventType, new[] { "IncumplimientoDetectado.v1", "CumplimientoEvaluado.v1" }));
        Assert.DoesNotContain(_unidad.Decisiones, d => d.EstadoNuevo is not null);
    }

    [Fact]
    public async Task HU25_1_E5_EvaluacionIncompleta_NoSeRegistraNada()
    {
        _evaluaciones.Condiciones[Escenario.BecasIngenieria] =
            CondicionesPermanenciaPrograma.Crear(14m, false, null, ["Entrega del reporte académico"]);
        var reporte = AgregarReporte(Escenario.BecaLucia, 12m);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, false), CancellationToken.None));

        Assert.Equal("Indica si se cumple cada condición de permanencia.", ex.Message);
        Assert.Empty(_evaluaciones.Evaluaciones);
        Assert.Empty(_unidad.Decisiones);
    }

    [Fact]
    public async Task HU25_1_E8_SegundaEvaluacionDelMismoReporte_SeRechaza()
    {
        var reporte = AgregarReporte(Escenario.BecaPedro, 16.5m);
        await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, true), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ExcepcionEvaluacionDuplicada>(() =>
            Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, false), CancellationToken.None));

        Assert.Equal("EVALUACION_YA_REGISTRADA", ex.Codigo);
        var unica = Assert.Single(_evaluaciones.Evaluaciones);
        Assert.Equal(ResultadoGlobal.CUMPLE, unica.Resultado);
        Assert.Single(_unidad.Decisiones);
    }

    [Fact]
    public async Task HU25_1_E8_CarreraEntreComprobacionYEscritura_SeRechazaElSegundoIntento()
    {
        var reporte = AgregarReporte(Escenario.BecaPedro, 16.5m);
        await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, true), CancellationToken.None);
        _evaluaciones.SimularCarreraEnExiste = true;

        await Assert.ThrowsAsync<ExcepcionEvaluacionDuplicada>(() =>
            Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, false), CancellationToken.None));

        Assert.Single(_evaluaciones.Evaluaciones);
    }

    [Fact]
    public async Task HU25_1_EvaluarUnReporteDeUnProgramaAjeno_NoSeRegistraNiSeRevela()
    {
        var reporte = AgregarReporte(Escenario.BecaLucia, 12m);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Registro().Handle(Evaluar(Carla(), reporte, false), CancellationToken.None));

        Assert.Equal("REPORTE_NO_ENCONTRADO", ex.Codigo);
        Assert.Empty(_evaluaciones.Evaluaciones);
        Assert.Empty(_unidad.Decisiones);

        // Un becario tampoco puede evaluar, aunque sea el dueño de la beca.
        var exBecario = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Registro().Handle(Evaluar(Escenario.Lucia(), reporte, true), CancellationToken.None));
        Assert.Equal("REPORTE_NO_ENCONTRADO", exBecario.Codigo);
    }

    [Fact]
    public async Task HU25_1_EvaluacionRegistradaConAutorYFecha_EnElRegistroDeDecisiones()
    {
        var reporte = AgregarReporte(Escenario.BecaLucia, 12m);

        await Registro().Handle(Evaluar(Escenario.CoordinadorIngenieria(), reporte, false), CancellationToken.None);

        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.CUMPLIMIENTO_EVALUADO, decision.Tipo);
        Assert.Equal(Escenario.Coordinador, decision.Actor.UsuarioId);
        Assert.Equal(_reloj.AhoraUtc, decision.OcurridoEnUtc);
        Assert.Equal(Escenario.BecasIngenieria, decision.ProgramaId);
        Assert.Equal(Escenario.UsuarioLucia, decision.PropietarioUsuarioId);

        using var datos = JsonDocument.Parse(decision.DatosJson!);
        Assert.Equal("NO_CUMPLE", datos.RootElement.GetProperty("resultado").GetString());
        Assert.Equal("Promedio mínimo 14", datos.RootElement.GetProperty("condicionesIncumplidas")[0].GetString());
        Assert.Equal("2026-2", datos.RootElement.GetProperty("codigoPeriodo").GetString());
        Assert.False(datos.RootElement.TryGetProperty("promedio", out _));
    }
}
