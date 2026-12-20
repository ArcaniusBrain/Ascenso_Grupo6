using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.ReportesAcademicos;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Registro y consulta de reportes académicos (HU-24.1, HU-24.2) con dobles en memoria.</summary>
public sealed class ReportesAcademicosHandlersTests
{
    private readonly ReferenciasEnMemoria _referencias = new();
    private readonly RepositoriosEnMemoria _repos;
    private readonly UnidadTrabajoEnMemoria _unidad = new();
    private readonly RelojFijo _reloj = new(Escenario.Caracas(2027, 2, 15, 10));

    public ReportesAcademicosHandlersTests()
    {
        _repos = new RepositoriosEnMemoria(_referencias);
        _repos.Plazos.Add(PlazoReporte.Registrar(Guid.NewGuid(), Escenario.BecasIngenieria, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 20)));
    }

    private RegistrarReporteAcademicoHandler Handler() =>
        new(_referencias, _referencias, _referencias, _repos, _repos, _unidad, new ClasificadorEstadoMatricula(), _reloj);

    private static RegistrarReporteAcademicoCommand Comando(
        ActorActual actor,
        ReferenciaBeca beca,
        string periodo = "2026-2",
        string? estadoMatricula = "Inscrito",
        int? reprobadas = 0) =>
        new(actor, beca.BecaId, periodo, 16.5m, 6, reprobadas, estadoMatricula);

    [Fact]
    public async Task HU24_1_E1_EntregaCompletaATiempo_RegistraDecisionYEventoSinAlerta()
    {
        var dto = await Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro), CancellationToken.None);

        Assert.False(dto.Tardio);
        Assert.Equal("BECARIO", dto.Origen);
        Assert.Equal("2026-2", dto.CodigoPeriodo);

        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.REPORTE_ACADEMICO, decision.Tipo);
        Assert.Equal(Escenario.BecasIngenieria, decision.ProgramaId);
        Assert.Equal(Escenario.UsuarioPedro, decision.PropietarioUsuarioId);

        var evento = Assert.Single(_unidad.Eventos);
        Assert.Equal("ReporteAcademicoRegistrado.v1", evento.EventType);
        var payload = Assert.IsType<ReporteAcademicoRegistradoV1>(evento.Payload);
        Assert.Equal("BECARIO", payload.OrigenReporte);
        Assert.False(payload.Tardio);
        Assert.Equal("Inscrito", payload.EstadoMatriculaOriginal);
        Assert.Equal("INSCRITO", payload.EstadoMatriculaClasificado);
        Assert.Equal(16.5m, payload.Promedio);

        Assert.Single(_repos.Reportes);
    }

    [Fact]
    public async Task HU24_1_E2_FaltaElEstadoDeMatricula_NoRegistraNada()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro, estadoMatricula: null), CancellationToken.None));

        Assert.Equal(MensajesSeguimiento.DatosIncompletos, ex.Message);
        Assert.Empty(_repos.Reportes);
        Assert.Empty(_unidad.Decisiones);
    }

    [Fact]
    public async Task HU24_1_E3_EntregaTardia_SeRegistraYElCoordinadorVeLaAlerta()
    {
        _reloj.Ahora = Escenario.Caracas(2027, 2, 25, 9);

        var dto = await Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro), CancellationToken.None);

        Assert.True(dto.Tardio);
        Assert.True(Assert.IsType<ReporteAcademicoRegistradoV1>(Assert.Single(_unidad.Eventos).Payload).Tardio);

        var alertas = await new ListarAlertasEntregaTardiaHandler(_repos, _referencias).Handle(
            new ListarAlertasEntregaTardiaQuery(Escenario.CoordinadorIngenieria(), null, null),
            CancellationToken.None);

        var alerta = Assert.Single(alertas);
        Assert.Equal("Reporte académico de Pedro Gómez entregado tarde (2026-2)", alerta.Mensaje);
    }

    [Fact]
    public async Task HU24_1_E4_BecaDeOtraPersona_NoSePuedeEntregarNiAparece()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaLucia), CancellationToken.None));
        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);

        var propias = await new ListarMisBecasHandler(_referencias).Handle(new ListarMisBecasQuery(Escenario.Pedro()), CancellationToken.None);
        var unica = Assert.Single(propias);
        Assert.Equal(Escenario.BecaPedro.BecaId, unica.BecaId);
    }

    [Fact]
    public async Task HU24_1_E6_PeriodoNoRegistrado_NoSeOfreceNiSeAcepta()
    {
        var periodos = await new ListarPeriodosHandler(_referencias).Handle(new ListarPeriodosQuery(Escenario.Pedro()), CancellationToken.None);
        Assert.DoesNotContain("2027-1", periodos);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro, periodo: "2027-1"), CancellationToken.None));
        Assert.Equal("PERIODO_NO_REGISTRADO", ex.Codigo);
    }

    [Fact]
    public async Task HU24_2_E1_RegistroDesdeLaUniversidad_QuedaConOrigenUniversidadDelNorte()
    {
        var dto = await Handler().Handle(Comando(Escenario.EnlaceNorte(), Escenario.BecaLucia), CancellationToken.None);

        Assert.Equal("ENLACE_UNIVERSIDAD", dto.Origen);

        var reportes = await new ListarReportesBecaHandler(_referencias, _repos, _referencias).Handle(
            new ListarReportesBecaQuery(Escenario.Lucia(), Escenario.BecaLucia.BecaId),
            CancellationToken.None);
        var reporte = Assert.Single(reportes);
        Assert.Equal("Universidad del Norte", reporte.OrigenDescripcion);
        Assert.Equal(Escenario.EnlaceNorteA, reporte.AutorId);
        Assert.Equal("ENLACE_UNIVERSIDAD",
            Assert.IsType<ReporteAcademicoRegistradoV1>(Assert.Single(_unidad.Eventos).Payload).OrigenReporte);
    }

    [Fact]
    public async Task HU24_2_E3_BecarioDeOtraUniversidad_NoApareceNiSeRegistra()
    {
        var lista = await new ListarBecariosUniversidadHandler(_referencias, _referencias, new CodigosEnMemoria()).Handle(
            new ListarBecariosUniversidadQuery(Escenario.EnlaceNorte()),
            CancellationToken.None);
        Assert.DoesNotContain(lista, b => b.BecaId == Escenario.BecaPedro.BecaId);
        Assert.Contains(lista, b => b.BecaId == Escenario.BecaLucia.BecaId && b.NombreBecario == "Lucía Pérez");

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Handler().Handle(Comando(Escenario.EnlaceNorte(), Escenario.BecaPedro), CancellationToken.None));
        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public async Task HU24_2_E4_RegistroTardioDesdeLaUniversidad_GeneraAlerta()
    {
        _reloj.Ahora = Escenario.Caracas(2027, 2, 22, 10);

        var dto = await Handler().Handle(Comando(Escenario.EnlaceNorte(), Escenario.BecaLucia), CancellationToken.None);

        Assert.True(dto.Tardio);
        var alertas = await new ListarAlertasEntregaTardiaHandler(_repos, _referencias).Handle(
            new ListarAlertasEntregaTardiaQuery(Escenario.CoordinadorIngenieria(), Escenario.BecasIngenieria, "2026-2"),
            CancellationToken.None);
        Assert.Equal("Reporte académico de Lucía Pérez entregado tarde (2026-2)", Assert.Single(alertas).Mensaje);
    }

    [Fact]
    public async Task HU24_2_E6_DatosIncompletosDesdeLaUniversidad_NoSeRegistra()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Handler().Handle(Comando(Escenario.EnlaceNorte(), Escenario.BecaLucia, reprobadas: null), CancellationToken.None));

        Assert.Equal(MensajesSeguimiento.DatosIncompletos, ex.Message);
        Assert.Empty(_repos.Reportes);
    }

    [Fact]
    public async Task Design9_DosEntregasDeLaMismaBecaYPeriodo_Coexisten()
    {
        await Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro), CancellationToken.None);
        await Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro), CancellationToken.None);

        Assert.Equal(2, _repos.Reportes.Count);
        Assert.Equal(2, _unidad.Decisiones.Count);
    }

    [Fact]
    public async Task EnlaceDeUniversidadNoRegistrada_SeBloquea()
    {
        _referencias.Universidades.Remove(Escenario.UniversidadNorte);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Handler().Handle(Comando(Escenario.EnlaceNorte(), Escenario.BecaLucia), CancellationToken.None));

        Assert.Equal("UNIVERSIDAD_NO_REGISTRADA", ex.Codigo);
    }

    [Fact]
    public async Task ReportesDeUnaBeca_SoloLosVenSuDuenoSuEnlaceYSuCoordinador()
    {
        await Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro), CancellationToken.None);
        var handler = new ListarReportesBecaHandler(_referencias, _repos, _referencias);

        var propios = await handler.Handle(new ListarReportesBecaQuery(Escenario.Pedro(), Escenario.BecaPedro.BecaId), CancellationToken.None);
        Assert.Equal("Becario", Assert.Single(propios).OrigenDescripcion);

        await handler.Handle(new ListarReportesBecaQuery(Escenario.EnlaceDelSur(), Escenario.BecaPedro.BecaId), CancellationToken.None);
        await handler.Handle(new ListarReportesBecaQuery(Escenario.CoordinadorIngenieria(), Escenario.BecaPedro.BecaId), CancellationToken.None);

        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ListarReportesBecaQuery(Escenario.Lucia(), Escenario.BecaPedro.BecaId), CancellationToken.None));
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ListarReportesBecaQuery(Escenario.EnlaceNorte(), Escenario.BecaPedro.BecaId), CancellationToken.None));
    }

    [Fact]
    public async Task Alertas_SoloDeLosProgramasDelCoordinador()
    {
        _reloj.Ahora = Escenario.Caracas(2027, 2, 25, 9);
        await Handler().Handle(Comando(Escenario.Pedro(), Escenario.BecaPedro), CancellationToken.None);

        var otro = new ActorActual(Escenario.Coordinador, "COORDINADOR", [Escenario.BecasArte]);
        var alertas = await new ListarAlertasEntregaTardiaHandler(_repos, _referencias).Handle(
            new ListarAlertasEntregaTardiaQuery(otro, null, null), CancellationToken.None);
        Assert.Empty(alertas);

        await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new ListarAlertasEntregaTardiaHandler(_repos, _referencias).Handle(
            new ListarAlertasEntregaTardiaQuery(otro, Escenario.BecasIngenieria, null), CancellationToken.None));
    }
}
