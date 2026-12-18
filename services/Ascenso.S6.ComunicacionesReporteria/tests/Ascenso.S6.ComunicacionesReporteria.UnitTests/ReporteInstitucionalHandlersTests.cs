using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReporteInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

/// <summary>Casos de uso del reporte consolidado institucional con dobles (RF-34, HU-34.1).</summary>
public sealed class ReporteInstitucionalHandlersTests
{
    private static readonly ActorSolicitudComunicaciones Direccion = new(Guid.NewGuid(), "DIRECCION");
    private static readonly ActorSolicitudComunicaciones Coordinadora = new(Guid.NewGuid(), "COORDINADOR", [Guid.NewGuid()]);

    private readonly ProyeccionFalsa _proyeccion = new();
    private readonly RepositorioFalso _repositorio = new();
    private readonly ColaFalsa _cola = new();
    private readonly RelojFijo _reloj = new(new DateTimeOffset(2026, 12, 17, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Escenario10_SolicitarDejaElReporteEnPreparacion_YLoEncolaSinCalcularlo()
    {
        var dto = await Solicitar(Direccion, TipoDesglose.NINGUNO, null);

        Assert.Equal("PREPARANDO", dto.Estado);
        Assert.Equal("El reporte se está preparando.", dto.Mensaje);
        Assert.Null(dto.Cifras);
        Assert.Equal(dto.SolicitudId, Assert.Single(_cola.Encolados));
        Assert.Equal(0, _proyeccion.CargasDeHechos);
    }

    [Fact]
    public async Task Escenario7_CoordinadoraNoAbreElReporteConsolidado()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Solicitar(Coordinadora, TipoDesglose.NINGUNO, null));

        Assert.Equal("ACCESO_DENEGADO_REPORTES", ex.Codigo);
        Assert.Empty(_repositorio.Solicitudes);
        Assert.Empty(_cola.Encolados);
    }

    [Fact]
    public async Task Escenario7_CoordinadoraTampocoConsultaUnReporteYaGenerado()
    {
        var dto = await Solicitar(Direccion, TipoDesglose.NINGUNO, null);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new ObtenerReporteInstitucionalHandler(_repositorio).Handle(new ObtenerReporteInstitucionalQuery(Coordinadora, dto.SolicitudId), default));

        Assert.Equal("ACCESO_DENEGADO_REPORTES", ex.Codigo);
    }

    [Fact]
    public async Task Escenario8_PeriodoInexistente_SeIndicaSinCrearReporte()
    {
        _proyeccion.Periodos.Add("2026-1");

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Solicitar(Direccion, TipoDesglose.PERIODO, "2028-1"));

        Assert.Equal("PERIODO_INEXISTENTE", ex.Codigo);
        Assert.Equal("El periodo 2028-1 no existe en el calendario académico.", ex.Message);
        Assert.Empty(_repositorio.Solicitudes);
    }

    [Fact]
    public async Task Generar_CalculaYDejaElReporteListoConCifras()
    {
        _proyeccion.Periodos.Add("2026-1");
        _proyeccion.Datos = new DatosConsolidado(
            [new HechoPostulacion(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-1", Guid.NewGuid(), "Medicina", _reloj.AhoraUtc)],
            [], [], [new HechoAporte(Guid.NewGuid(), Guid.NewGuid(), "2026-1", 1_000m, "USD")], "2026-1");
        var dto = await Solicitar(Direccion, TipoDesglose.PERIODO, "2026-1");

        await Generar(dto.SolicitudId);
        var listo = await Obtener(dto.SolicitudId);

        Assert.Equal("LISTO", listo.Estado);
        Assert.Equal(1, listo.Cifras!.TotalPostulantes);
        Assert.Equal(1_000m, Assert.Single(listo.Cifras.PresupuestoGestionado!).Monto);
        Assert.Equal(_reloj.AhoraUtc, listo.Cifras.ActualizadoEnUtc);
        Assert.Null(listo.Mensaje);
    }

    [Fact]
    public async Task Escenario6_GenerarSinDatosParaLaCarrera_DejaElMensaje()
    {
        var dto = await Solicitar(Direccion, TipoDesglose.CARRERA, "Arquitectura");

        await Generar(dto.SolicitudId);
        var listo = await Obtener(dto.SolicitudId);

        Assert.Equal("LISTO", listo.Estado);
        Assert.Equal("No hay datos para la carrera Arquitectura.", listo.Mensaje);
        Assert.Equal("No hay datos para la carrera Arquitectura.", listo.Cifras!.MensajeSinDatos);
    }

    [Fact]
    public async Task Generar_SiFallaLaLectura_DejaElReporteFallido()
    {
        var dto = await Solicitar(Direccion, TipoDesglose.NINGUNO, null);
        _proyeccion.FallarAlCargar = true;

        await Generar(dto.SolicitudId);
        var fallido = await Obtener(dto.SolicitudId);

        Assert.Equal("FALLIDO", fallido.Estado);
        Assert.Equal(GenerarReporteInstitucionalHandler.MensajeFallo, fallido.Mensaje);
        Assert.Null(fallido.Cifras);
    }

    [Fact]
    public async Task Generar_UnaSolicitudYaLista_NoSeRecalcula()
    {
        var dto = await Solicitar(Direccion, TipoDesglose.NINGUNO, null);
        await Generar(dto.SolicitudId);

        await Generar(dto.SolicitudId);

        Assert.Equal(1, _proyeccion.CargasDeHechos);
    }

    [Fact]
    public async Task Obtener_EnPreparacion_DevuelveElMensajeLiteral_YUnaInexistenteNoSeEncuentra()
    {
        var dto = await Solicitar(Direccion, TipoDesglose.NINGUNO, null);

        Assert.Equal("El reporte se está preparando.", (await Obtener(dto.SolicitudId)).Mensaje);
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Obtener(Guid.NewGuid()));
        Assert.Equal("REPORTE_NO_ENCONTRADO", ex.Codigo);
    }

    private Task<ReporteInstitucionalDto> Solicitar(ActorSolicitudComunicaciones actor, TipoDesglose desglose, string? valor) =>
        new SolicitarReporteInstitucionalHandler(_proyeccion, _repositorio, _cola, _reloj)
            .Handle(new SolicitarReporteInstitucionalCommand(actor, desglose, valor), default);

    private Task Generar(Guid solicitudId) =>
        new GenerarReporteInstitucionalHandler(_proyeccion, _repositorio, PoliticaConteoConsolidado.Provisional, _reloj)
            .Handle(new GenerarReporteInstitucionalCommand(solicitudId), default);

    private Task<ReporteInstitucionalDto> Obtener(Guid solicitudId) =>
        new ObtenerReporteInstitucionalHandler(_repositorio)
            .Handle(new ObtenerReporteInstitucionalQuery(Direccion, solicitudId), default);

    private sealed class ProyeccionFalsa : IProyeccionConsolidadoInstitucional
    {
        public HashSet<string> Periodos { get; } = new(StringComparer.OrdinalIgnoreCase);
        public DatosConsolidado Datos { get; set; } = DatosConsolidado.Vacios;
        public bool FallarAlCargar { get; set; }
        public int CargasDeHechos { get; private set; }

        public Task<bool> ExistePeriodoAsync(string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult(Periodos.Contains(codigoPeriodo));

        public Task<DatosConsolidado> CargarHechosAsync(CriterioDesglose criterio, CancellationToken ct = default)
        {
            CargasDeHechos++;
            return FallarAlCargar
                ? throw new InvalidOperationException("Base de lectura no disponible.")
                : Task.FromResult(Datos);
        }
    }

    private sealed class RepositorioFalso : IRepositorioSolicitudesInstitucionales
    {
        public Dictionary<Guid, SolicitudReporteInstitucional> Solicitudes { get; } = [];

        public Task<SolicitudReporteInstitucional?> ObtenerAsync(Guid solicitudId, CancellationToken ct = default) =>
            Task.FromResult(Solicitudes.GetValueOrDefault(solicitudId));

        public Task GuardarAsync(SolicitudReporteInstitucional solicitud, CancellationToken ct = default)
        {
            Solicitudes[solicitud.Id] = solicitud;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Guid>> ListarPreparandoAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(Solicitudes.Values
                .Where(s => s.Estado == EstadoSolicitudInstitucional.PREPARANDO).Select(s => s.Id).ToList());
    }

    private sealed class ColaFalsa : IColaReportesInstitucionales
    {
        public List<Guid> Encolados { get; } = [];

        public ValueTask EncolarAsync(Guid solicitudId, CancellationToken ct = default)
        {
            Encolados.Add(solicitudId);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => ahora.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
