using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.CodigosEstudiante;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.LotesReportes;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>
/// Recepción de reportes por API (RF-24, HU-24.3). En estas pruebas la Universidad del Norte tiene la vía API; Lucía es
/// su becaria y Pedro lo es de la Universidad del Sur.
/// </summary>
public sealed class LotesReportesHandlersTests
{
    private const string CodigoLucia = "N-1001";
    private static readonly Guid EmisorNorte = Guid.NewGuid();

    private readonly ReferenciasEnMemoria _referencias = new();
    private readonly RepositoriosEnMemoria _repositorios;
    private readonly LotesEnMemoria _lotes = new();
    private readonly CodigosEnMemoria _codigos = new();
    private readonly UnidadTrabajoEnMemoria _unidad = new();
    private readonly RelojFijo _reloj = new(Escenario.Caracas(2027, 2, 15, 10));

    public LotesReportesHandlersTests()
    {
        _repositorios = new RepositoriosEnMemoria(_referencias);
        _referencias.Universidades[Escenario.UniversidadNorte] = new(Escenario.UniversidadNorte, "Universidad del Norte", "API");
        _codigos.Asignar(Escenario.UniversidadNorte, Escenario.UsuarioLucia, CodigoLucia);
    }

    private static EmisorUniversidad Norte() => new(EmisorNorte, Escenario.UniversidadNorte);

    private static DatosFilaLote Completo(string codigo = CodigoLucia, string matricula = "Inscrito") =>
        new(codigo, 16.5m, 6, 0, matricula);

    private Task<LoteAceptadoDto> Recibir(
        IReadOnlyList<DatosFilaLote>? reportes = null,
        Guid? loteId = null,
        EmisorUniversidad? emisor = null,
        string? periodo = "2026-2",
        int maximo = 1000) =>
        new RecibirLoteReportesHandler(_referencias, _lotes, _unidad, new OpcionesLotes(maximo), _reloj).Handle(
            new RecibirLoteReportesCommand(
                emisor ?? Norte(), Escenario.UniversidadNorte, loteId ?? Guid.NewGuid(), periodo, reportes ?? [Completo()]),
            CancellationToken.None);

    private Task Procesar(Guid loteId, ClasificadorEstadoMatricula? clasificador = null) =>
        new ProcesarLoteReportesHandler(
            _lotes, _codigos, _referencias, _referencias, _repositorios, _repositorios, _unidad,
            clasificador ?? new ClasificadorEstadoMatricula())
            .Handle(new ProcesarLoteReportesCommand(Escenario.UniversidadNorte, loteId), CancellationToken.None);

    private Task<ResultadoLoteDto> Resultado(Guid loteId) =>
        new ConsultarResultadoLoteHandler(_lotes).Handle(
            new ConsultarResultadoLoteQuery(Norte(), Escenario.UniversidadNorte, loteId), CancellationToken.None);

    private async Task<ResultadoLoteDto> EnviarYProcesar(params DatosFilaLote[] reportes)
    {
        var aceptado = await Recibir(reportes);
        await Procesar(aceptado.LoteId);
        return await Resultado(aceptado.LoteId);
    }

    private void FijarPlazo20Feb() => _repositorios.Plazos.Add(
        PlazoReporte.Registrar(Guid.NewGuid(), Escenario.BecasIngenieria, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 20)));

    // ── Recepción ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Recibir_AceptaElEnvioSinProcesarloYPublicaElEventoInterno()
    {
        var loteId = Guid.NewGuid();

        var aceptado = await Recibir(loteId: loteId);

        Assert.Equal(new LoteAceptadoDto(loteId, "ACEPTADO", 1), aceptado);
        Assert.Empty(_repositorios.Reportes);
        var evento = Assert.Single(_unidad.Eventos);
        Assert.Equal("LoteAcademicoRecibido.v1", evento.EventType);
        Assert.Equal(new LoteAcademicoRecibidoV1(Escenario.UniversidadNorte, loteId, _reloj.AhoraUtc), evento.Payload);
    }

    [Theory]
    [InlineData("MANUAL")]
    [InlineData(null)]
    public async Task HU24_3_E2_ConvenioSinLaViaApiODesconocido_RechazaElEnvioCompleto(string? via)
    {
        if (via is null)
        {
            _referencias.Universidades.Remove(Escenario.UniversidadNorte);
        }
        else
        {
            _referencias.Universidades[Escenario.UniversidadNorte] = new(Escenario.UniversidadNorte, "Universidad del Norte", via);
        }

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Recibir());

        Assert.Equal("El convenio con esta universidad no incluye intercambio de datos académicos.", ex.Message);
        Assert.Empty(_lotes.Lotes);
        Assert.Empty(_unidad.Eventos);
    }

    [Fact]
    public async Task UniversidadQueEnviaEnNombreDeOtra_SeRechaza()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(
            () => Recibir(emisor: new EmisorUniversidad(Guid.NewGuid(), Escenario.UniversidadSur)));

        Assert.Equal("UNIVERSIDAD_NO_AUTORIZADA", ex.Codigo);
        Assert.Empty(_lotes.Lotes);
    }

    [Fact]
    public async Task MismoEnvioRepetido_DevuelveLaMismaAceptacionSinGuardarOtro()
    {
        var loteId = Guid.NewGuid();
        var primero = await Recibir(loteId: loteId);

        var segundo = await Recibir(loteId: loteId);

        Assert.Equal(primero, segundo);
        Assert.Single(_lotes.Lotes);
        Assert.Single(_unidad.Eventos);
    }

    [Fact]
    public async Task MismoIdentificadorConOtroContenido_SeRechazaYConservaElPrimero()
    {
        var loteId = Guid.NewGuid();
        await Recibir(loteId: loteId);

        var ex = await Assert.ThrowsAsync<ExcepcionLoteDuplicado>(() => Recibir([Completo("N-9999")], loteId));

        Assert.Equal("LOTE_REUTILIZADO", ex.Codigo);
        Assert.Equal(CodigoLucia, Assert.Single(Assert.Single(_lotes.Lotes).Filas).CodigoEstudiante);
    }

    [Fact]
    public async Task EnvioSinReportesSinPeriodoODemasiadoGrande_SeRechaza()
    {
        Assert.Equal("LOTE_INVALIDO", (await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Recibir([]))).Codigo);
        Assert.Equal("LOTE_INVALIDO", (await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Recibir(periodo: " "))).Codigo);
        Assert.Equal("LOTE_INVALIDO", (await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Recibir(loteId: Guid.Empty))).Codigo);
        Assert.Equal(
            "LOTE_DEMASIADO_GRANDE",
            (await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Recibir([Completo(), Completo("N-2")], maximo: 1))).Codigo);
        Assert.Empty(_lotes.Lotes);
    }

    // ── Proceso ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU24_3_E1_RegistraElReporteConOrigenLaUniversidadPorIntegracion()
    {
        var resultado = await EnviarYProcesar(Completo());

        Assert.Equal(("PROCESADO", 1, 1, 0), (resultado.Estado, resultado.Recibidos, resultado.Registrados, resultado.Rechazados));
        Assert.Equal(new ResultadoFilaDto(1, CodigoLucia, "REGISTRADO", null, false, true), Assert.Single(resultado.Resultados));
        var reporte = Assert.Single(_repositorios.Reportes);
        Assert.Equal(Escenario.BecaLucia.BecaId, reporte.BecaId);
        Assert.Equal(OrigenReporte.API_UNIVERSIDAD, reporte.Origen);
        Assert.Equal(Escenario.UniversidadNorte, reporte.UniversidadOrigenId);
        Assert.Equal(EmisorNorte, reporte.AutorId);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal("API_UNIVERSIDAD", decision.Actor.Rol);
        Assert.Equal(Escenario.UsuarioLucia, decision.PropietarioUsuarioId);
        var evento = Assert.IsType<ReporteAcademicoRegistradoV1>(
            Assert.Single(_unidad.Eventos, e => e.EventType == "ReporteAcademicoRegistrado.v1").Payload);
        Assert.Equal("API_UNIVERSIDAD", evento.OrigenReporte);
    }

    [Fact]
    public async Task HU24_3_E1_LaListaDeReportesIndicaLaUniversidadYLaIntegracion()
    {
        await EnviarYProcesar(Completo());

        var lista = await new ListarReportesBecaHandler(_referencias, _repositorios, _referencias).Handle(
            new ListarReportesBecaQuery(Escenario.Lucia(), Escenario.BecaLucia.BecaId), CancellationToken.None);

        Assert.Equal("Universidad del Norte (integración)", Assert.Single(lista).OrigenDescripcion);
    }

    [Fact]
    public async Task BecariaConDosBecasEnLaUniversidad_RegistraElReporteEnCadaUna()
    {
        var segunda = Escenario.BecaLucia with { BecaId = Guid.NewGuid(), ProgramaId = Escenario.BecasArte };
        _referencias.Becas.Add(segunda);

        var resultado = await EnviarYProcesar(Completo());

        Assert.Equal(1, resultado.Registrados);
        Assert.Equal(
            new[] { Escenario.BecaLucia.BecaId, segunda.BecaId }.Order(),
            _repositorios.Reportes.Select(r => r.BecaId).Order());
    }

    [Fact]
    public async Task HU24_3_E3_BecarioDeOtraUniversidadYCodigoDesconocido_DanElMismoMotivo()
    {
        _codigos.Asignar(Escenario.UniversidadSur, Escenario.UsuarioPedro, "S-2002");

        var resultado = await EnviarYProcesar(Completo("S-2002"), Completo("NO-EXISTE"));

        Assert.Equal(2, resultado.Rechazados);
        Assert.All(resultado.Resultados, f => Assert.Equal(
            "El código de estudiante no corresponde a un becario de esta universidad.", f.Motivo));
        Assert.Empty(_repositorios.Reportes);
    }

    [Fact]
    public async Task HU24_3_E4_UnReporteIncompletoNoImpideRegistrarLosDemas()
    {
        var ana = new ReferenciaBeca(
            Guid.NewGuid(), Escenario.BecasIngenieria, Escenario.UniversidadNorte, Guid.NewGuid(), Guid.NewGuid(), "2026-2");
        _referencias.Becas.Add(ana);
        _codigos.Asignar(Escenario.UniversidadNorte, ana.PostulanteId, "N-1002");

        var resultado = await EnviarYProcesar(
            new DatosFilaLote("N-1002", 15m, 5, null, "Inscrito"),
            Completo());

        Assert.Equal((1, 1), (resultado.Registrados, resultado.Rechazados));
        Assert.Equal("Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.", resultado.Resultados[0].Motivo);
        Assert.Equal(Escenario.BecaLucia.BecaId, Assert.Single(_repositorios.Reportes).BecaId);
    }

    [Fact]
    public async Task FilaSinCodigoOConDatosInvalidos_SeRechazaConSuMotivo()
    {
        var resultado = await EnviarYProcesar(
            new DatosFilaLote(null, 15m, 5, 0, "Inscrito"),
            new DatosFilaLote(CodigoLucia, 15m, -1, 0, "Inscrito"),
            new DatosFilaLote(CodigoLucia, 15m, 5, 0, new string('x', 201)));

        Assert.Equal(
            [
                "Indica el código de estudiante.",
                "Las materias aprobadas y reprobadas no pueden ser negativas.",
                "El estado de matrícula no puede superar los 200 caracteres."
            ],
            resultado.Resultados.Select(f => f.Motivo));
        Assert.Empty(_repositorios.Reportes);
    }

    [Fact]
    public async Task HU24_3_E5_RecepcionTardia_SeRegistraConLaMarca()
    {
        FijarPlazo20Feb();
        _reloj.Ahora = Escenario.Caracas(2027, 2, 22, 9);

        var resultado = await EnviarYProcesar(Completo());

        Assert.True(Assert.Single(resultado.Resultados).Tardio);
        Assert.True(Assert.Single(_repositorios.Reportes).Tardio);
    }

    [Fact]
    public async Task RecibidoATiempoYProcesadoDespuesDelCierre_NoEsTardio()
    {
        FijarPlazo20Feb();
        _reloj.Ahora = Escenario.Caracas(2027, 2, 20, 23, 59);
        var aceptado = await Recibir();

        _reloj.Ahora = Escenario.Caracas(2027, 2, 21, 3);
        await Procesar(aceptado.LoteId);

        var reporte = Assert.Single(_repositorios.Reportes);
        Assert.False(reporte.Tardio);
        Assert.Equal(Escenario.Caracas(2027, 2, 20, 23, 59), reporte.EntregadoUtc);
    }

    [Fact]
    public async Task HU24_3_E6_PeriodoNoRegistrado_RechazaElReporte()
    {
        var aceptado = await Recibir(periodo: "2027-1");
        await Procesar(aceptado.LoteId);

        Assert.Equal(
            "El periodo académico no está registrado.",
            Assert.Single((await Resultado(aceptado.LoteId)).Resultados).Motivo);
        Assert.Empty(_repositorios.Reportes);
    }

    [Fact]
    public async Task HU24_3_E7_OtroEnvioDelMismoPeriodo_ConservaElReporteRegistrado()
    {
        await EnviarYProcesar(Completo());
        var original = Assert.Single(_repositorios.Reportes);
        _reloj.Ahora = Escenario.Caracas(2027, 2, 18, 10);

        var resultado = await EnviarYProcesar(new DatosFilaLote(CodigoLucia, 19m, 7, 0, "Inscrito"));

        Assert.Equal(
            "La universidad ya envió por API el reporte de este becario para ese periodo.",
            Assert.Single(resultado.Resultados).Motivo);
        Assert.Same(original, Assert.Single(_repositorios.Reportes));
        Assert.Equal(Escenario.Caracas(2027, 2, 15, 10), original.EntregadoUtc);
        Assert.Equal(16.5m, original.Promedio.Valor);
    }

    [Fact]
    public async Task ReportePrevioDelBecario_NoImpideRegistrarElDeLaApi()
    {
        _repositorios.Reportes.Add(ReporteAcademico.Registrar(
            Guid.NewGuid(), Escenario.BecaLucia.BecaId, new CodigoPeriodo("2026-2"), 14m, 5, 1, "Inscrito",
            OrigenReporte.BECARIO, null, Escenario.UsuarioLucia, null, _reloj.AhoraUtc, new ClasificadorEstadoMatricula()));

        Assert.Equal(1, (await EnviarYProcesar(Completo())).Registrados);

        Assert.Equal(2, _repositorios.Reportes.Count);
    }

    [Fact]
    public async Task ProcesoInterrumpidoEntreLasDosBecas_ContinuaSinDuplicarNiRechazar()
    {
        _referencias.Becas.Add(Escenario.BecaLucia with { BecaId = Guid.NewGuid() });
        var aceptado = await Recibir();
        _unidad.FallarEnDecision = 2;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Procesar(aceptado.LoteId));
        // El fallo deshace la segunda transacción completa.
        _repositorios.Reportes.RemoveAt(1);
        _lotes.DeshacerCierre(aceptado.LoteId, 1);

        await Procesar(aceptado.LoteId);

        var resultado = await Resultado(aceptado.LoteId);
        Assert.Equal("PROCESADO", resultado.Estado);
        Assert.Equal("REGISTRADO", Assert.Single(resultado.Resultados).Resultado);
        Assert.Equal(2, _repositorios.Reportes.Count);
        Assert.Equal(2, _repositorios.Reportes.Select(r => r.BecaId).Distinct().Count());
    }

    [Fact]
    public async Task LoteYaProcesado_NoSeRepite()
    {
        var aceptado = await Recibir();
        await Procesar(aceptado.LoteId);

        await Procesar(aceptado.LoteId);

        Assert.Single(_repositorios.Reportes);
    }

    [Fact]
    public async Task LoteDeMasDeUnaPagina_SeProcesaCompleto()
    {
        var total = ProcesarLoteReportesHandler.TamanoPagina * 2 + 1;

        var resultado = await EnviarYProcesar(Enumerable.Range(1, total).Select(i => Completo($"X-{i}")).ToArray());

        Assert.Equal(total, resultado.Rechazados);
        Assert.Equal(Enumerable.Range(1, total), resultado.Resultados.Select(f => f.Fila));
    }

    [Fact]
    public async Task EstadoDeMatriculaNoReconocido_SeRegistraYAlertaAlCoordinadorYAlEnlace()
    {
        var resultado = await EnviarYProcesar(Completo(matricula: "En trámite especial"));

        Assert.False(Assert.Single(resultado.Resultados).EstadoMatriculaReconocido);
        Assert.Equal("En trámite especial", Assert.Single(_repositorios.Reportes).Matricula.TextoOriginal);
        Assert.DoesNotContain(_unidad.Eventos, e => e.EventType == "IncumplimientoDetectado.v1");

        var handler = new ListarAlertasMatriculaHandler(_repositorios, _referencias);
        foreach (var actor in new[] { Escenario.CoordinadorIngenieria(), Escenario.EnlaceNorte() })
        {
            var alerta = Assert.Single(await handler.Handle(new ListarAlertasMatriculaQuery(actor, null), CancellationToken.None));
            Assert.Equal(
                "Estado de matrícula no reconocido en el reporte de Lucía Pérez (2026-2): \"En trámite especial\"",
                alerta.Mensaje);
        }

        var otroCoordinador = new ActorActual(Guid.NewGuid(), "COORDINADOR", [Escenario.BecasArte]);
        Assert.Empty(await handler.Handle(new ListarAlertasMatriculaQuery(otroCoordinador, null), CancellationToken.None));
        Assert.Empty(await handler.Handle(new ListarAlertasMatriculaQuery(Escenario.EnlaceDelSur(), null), CancellationToken.None));
        await Assert.ThrowsAsync<ExcepcionDeDominio>(
            () => handler.Handle(new ListarAlertasMatriculaQuery(Escenario.Lucia(), null), CancellationToken.None));
    }

    // ── Matrícula no reconocida por programa (mostrar-reportes-academicos D9) ──

    private static readonly ReferenciaBeca BecaArteLucia = Escenario.BecaLucia with
    {
        BecaId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000003"),
        ProgramaId = Escenario.BecasArte
    };

    private static readonly ReferenciaBeca BecaArtePedro = Escenario.BecaPedro with
    {
        BecaId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000004"),
        ProgramaId = Escenario.BecasArte
    };

    /// <summary>Reportes por API con matrícula no reconocida: Lucía en Ingeniería y Arte (Norte) y Pedro en Arte (Sur).</summary>
    private void SembrarMatriculasNoReconocidas()
    {
        _referencias.Becas.Add(BecaArteLucia);
        _referencias.Becas.Add(BecaArtePedro);
        foreach (var (becaId, universidad) in new[]
                 {
                     (Escenario.BecaLucia.BecaId, Escenario.UniversidadNorte),
                     (BecaArteLucia.BecaId, Escenario.UniversidadNorte),
                     (BecaArtePedro.BecaId, Escenario.UniversidadSur)
                 })
        {
            _repositorios.Reportes.Add(ReporteAcademico.Registrar(
                Guid.NewGuid(), becaId, new CodigoPeriodo("2026-2"), 15m, 5, 0, "En trámite especial",
                OrigenReporte.API_UNIVERSIDAD, universidad, Guid.NewGuid(), null, _reloj.AhoraUtc,
                new ClasificadorEstadoMatricula()));
        }
    }

    [Fact]
    public async Task HU24_3_ElCoordinadorFiltraPorPrograma()
    {
        SembrarMatriculasNoReconocidas();
        var laura = new ActorActual(Escenario.Coordinador, "COORDINADOR", [Escenario.BecasIngenieria, Escenario.BecasArte]);
        var handler = new ListarAlertasMatriculaHandler(_repositorios, _referencias);

        var todas = await handler.Handle(new ListarAlertasMatriculaQuery(laura, null), CancellationToken.None);
        var deIngenieria = await handler.Handle(
            new ListarAlertasMatriculaQuery(laura, "2026-2", Escenario.BecasIngenieria), CancellationToken.None);

        Assert.Equal(3, todas.Count);
        var alerta = Assert.Single(deIngenieria);
        Assert.Equal(Escenario.BecasIngenieria, alerta.ProgramaId);
        Assert.Equal(Escenario.BecaLucia.BecaId, alerta.BecaId);
        Assert.Equal("En trámite especial", alerta.EstadoMatricula);
    }

    [Fact]
    public async Task HU24_3_UnCoordinadorFiltraPorUnProgramaQueNoCoordina()
    {
        SembrarMatriculasNoReconocidas();
        var handler = new ListarAlertasMatriculaHandler(_repositorios, _referencias);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ListarAlertasMatriculaQuery(Escenario.CoordinadorIngenieria(), null, Escenario.BecasArte),
            CancellationToken.None));

        Assert.Equal("PROGRAMA_NO_ASIGNADO", ex.Codigo);
    }

    [Fact]
    public async Task HU24_3_ElEnlaceVeSoloLasDeSuUniversidad()
    {
        SembrarMatriculasNoReconocidas();
        var handler = new ListarAlertasMatriculaHandler(_repositorios, _referencias);

        var delNorte = await handler.Handle(new ListarAlertasMatriculaQuery(Escenario.EnlaceNorte(), null), CancellationToken.None);
        var delNorteEnArte = await handler.Handle(
            new ListarAlertasMatriculaQuery(Escenario.EnlaceNorte(), null, Escenario.BecasArte), CancellationToken.None);

        Assert.Equal(
            [Escenario.BecaLucia.BecaId, BecaArteLucia.BecaId],
            delNorte.Select(a => a.BecaId).Order());
        Assert.Equal(BecaArteLucia.BecaId, Assert.Single(delNorteEnArte).BecaId);
    }

    [Fact]
    public async Task ResultadoDeUnLoteInexistenteODeOtraUniversidad_NoSeMuestra()
    {
        var aceptado = await Recibir();
        var handler = new ConsultarResultadoLoteHandler(_lotes);

        var ajeno = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ConsultarResultadoLoteQuery(
                new EmisorUniversidad(Guid.NewGuid(), Escenario.UniversidadSur), Escenario.UniversidadSur, aceptado.LoteId),
            CancellationToken.None));

        Assert.Equal("LOTE_NO_ENCONTRADO", ajeno.Codigo);
    }

    // ── Código de estudiante ─────────────────────────────────────────────────

    private Task<CodigoEstudianteDto> AsignarCodigo(ActorActual actor, Guid becaId, string? codigo) =>
        new AsignarCodigoEstudianteHandler(_referencias, _codigos, _unidad, _reloj).Handle(
            new AsignarCodigoEstudianteCommand(actor, becaId, codigo), CancellationToken.None);

    [Fact]
    public async Task EnlaceCorrigeElCodigo_YLosReportesNuevosSeReconocenConEl()
    {
        var asignado = await AsignarCodigo(Escenario.EnlaceNorte(), Escenario.BecaLucia.BecaId, "  n-7777 ");

        Assert.Equal("n-7777", asignado.CodigoEstudiante);
        var resultado = await EnviarYProcesar(Completo("N-7777"), Completo(CodigoLucia));
        Assert.Equal(["REGISTRADO", "RECHAZADO"], resultado.Resultados.Select(f => f.Resultado));

        var lista = await new ListarBecariosUniversidadHandler(_referencias, _referencias, _codigos).Handle(
            new ListarBecariosUniversidadQuery(Escenario.EnlaceNorte()), CancellationToken.None);
        Assert.Equal("n-7777", Assert.Single(lista).CodigoEstudiante);
    }

    [Fact]
    public async Task CodigoYaUsadoPorOtraPersona_NoSeAsigna()
    {
        var ana = new ReferenciaBeca(
            Guid.NewGuid(), Escenario.BecasIngenieria, Escenario.UniversidadNorte, Guid.NewGuid(), Guid.NewGuid(), "2026-2");
        _referencias.Becas.Add(ana);

        var ex = await Assert.ThrowsAsync<ExcepcionCodigoEnUso>(
            () => AsignarCodigo(Escenario.EnlaceNorte(), ana.BecaId, CodigoLucia.ToLowerInvariant()));

        Assert.Equal("CODIGO_ESTUDIANTE_EN_USO", ex.Codigo);
        Assert.Equal(Escenario.UsuarioLucia, await _codigos.ObtenerPersonaAsync(Escenario.UniversidadNorte, CodigoLucia));
    }

    [Fact]
    public async Task SoloElEnlaceDeLaUniversidadAsignaElCodigo()
    {
        var ajeno = await Assert.ThrowsAsync<ExcepcionDeDominio>(
            () => AsignarCodigo(Escenario.EnlaceNorte(), Escenario.BecaPedro.BecaId, "S-1"));
        var coordinador = await Assert.ThrowsAsync<ExcepcionDeDominio>(
            () => AsignarCodigo(Escenario.CoordinadorIngenieria(), Escenario.BecaLucia.BecaId, "N-1"));
        var vacio = await Assert.ThrowsAsync<ExcepcionDeDominio>(
            () => AsignarCodigo(Escenario.EnlaceNorte(), Escenario.BecaLucia.BecaId, "  "));

        Assert.Equal("BECA_NO_ENCONTRADA", ajeno.Codigo);
        Assert.Equal("ROL_NO_PERMITIDO", coordinador.Codigo);
        Assert.Equal("CODIGO_ESTUDIANTE_OBLIGATORIO", vacio.Codigo);
    }
}

/// <summary>Reglas del dominio que agrega HU-24.3.</summary>
public sealed class RecepcionDominioTests
{
    [Fact]
    public void Reporte_PorApi_ExigeLaUniversidadDeOrigen()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => ReporteAcademico.Registrar(
            Guid.NewGuid(), Guid.NewGuid(), new CodigoPeriodo("2026-2"), 15m, 5, 0, "Inscrito",
            OrigenReporte.API_UNIVERSIDAD, null, Guid.NewGuid(), null, DateTimeOffset.UtcNow, new ClasificadorEstadoMatricula()));

        Assert.Equal("UNIVERSIDAD_ORIGEN_OBLIGATORIA", ex.Codigo);
    }

    [Fact]
    public void Clasificador_UsaLosSinonimosSoloDeSuUniversidad()
    {
        var clasificador = new ClasificadorEstadoMatricula(new Dictionary<Guid, IReadOnlyDictionary<string, EstadoMatricula>>
        {
            [Escenario.UniversidadNorte] = new Dictionary<string, EstadoMatricula>
            {
                ["Cursando Semestre"] = EstadoMatricula.INSCRITO,
                ["baja"] = EstadoMatricula.CONGELADO
            }
        });

        Assert.Equal(EstadoMatricula.INSCRITO, clasificador.Clasificar("CURSANDO  SEMESTRE", Escenario.UniversidadNorte).Clasificacion);
        Assert.Equal(EstadoMatricula.CONGELADO, clasificador.Clasificar("Baja", Escenario.UniversidadNorte).Clasificacion);
        Assert.Equal(EstadoMatricula.INSCRITO, clasificador.Clasificar("Matriculado", Escenario.UniversidadNorte).Clasificacion);
        Assert.Equal(EstadoMatricula.NO_RECONOCIDO, clasificador.Clasificar("Cursando semestre", Escenario.UniversidadSur).Clasificacion);
        Assert.Equal(EstadoMatricula.RETIRADO, clasificador.Clasificar("Baja").Clasificacion);
    }

    [Fact]
    public void CodigoEstudiante_IgnoraEspaciosYMayusculasYLimitaLaLongitud()
    {
        Assert.Equal("AB-12", new CodigoEstudiante(" ab-12 ").Normalizado);
        Assert.Equal("ab-12", new CodigoEstudiante(" ab-12 ").Valor);
        Assert.Throws<ExcepcionDeDominio>(() => new CodigoEstudiante(null));
        Assert.Throws<ExcepcionDeDominio>(() => new CodigoEstudiante(new string('1', CodigoEstudiante.LongitudMaxima + 1)));
    }

    [Fact]
    public void Fila_YaResuelta_NoCambiaDeResultado()
    {
        var lote = LoteReportes.Recibir(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new CodigoPeriodo("2026-2"),
            [new DatosFilaLote("1", 10m, 1, 1, "Inscrito")], DateTimeOffset.UtcNow);
        var fila = Assert.Single(lote.Filas);
        fila.CerrarSinNuevos("Primero");

        Assert.Throws<ExcepcionDeDominio>(() => fila.CerrarSinNuevos("Segundo"));
        Assert.Equal("Primero", fila.Motivo);
    }
}
