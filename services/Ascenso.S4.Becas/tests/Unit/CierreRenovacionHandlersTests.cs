using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Proceso de cierre de ventanas, excepción y lista de becas sin solicitud (RF-26, HU-26.2, R38).</summary>
public sealed class CierreRenovacionHandlersTests
{
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");

    private readonly RelojMovil _reloj = new(FabricaBecasPrueba.EnCaracas(2026, 12, 15, 23, 59));
    private readonly UnidadTrabajoEnMemoria _unidad = new();
    private readonly VentanaRenovacion _ventana = VentanaRenovacionTests.Ventana();
    private readonly List<Beca> _becas = [];

    [Fact]
    public async Task AntesDeTerminarElDiaDeCierre_NoSeInactivaNada()
    {
        var ana = Agregar(FabricaBecasPrueba.Crear());

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(0, resultado.Inactivadas);
        Assert.Equal(EstadoBeca.Activa, ana.Estado);
        Assert.Null(_ventana.CierreCompletadoUtc);
    }

    [Fact]
    public async Task HU26_2_E4_TrasElCierre_InactivaConDecisionYEvento_YCompletaLaVentana()
    {
        var ana = Agregar(FabricaBecasPrueba.Crear());
        _reloj.AhoraUtc = FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 0);

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(1, resultado.Inactivadas);
        Assert.Equal(1, resultado.VentanasCompletadas);
        Assert.Equal(EstadoBeca.Inactiva, ana.Estado);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.INACTIVACION, decision.Tipo);
        Assert.Equal("No solicitó la renovación dentro de la ventana", decision.Justificacion.Texto);
        Assert.Equal("Activa", decision.EstadoAnterior);
        Assert.Equal("Inactiva", decision.EstadoNuevo);
        var payload = Assert.IsType<BecaInactivadaV1>(Assert.Single(_unidad.Eventos).Payload);
        Assert.Equal(ana.Id, payload.BecaId);
        // Motivo es un código del vocabulario acordado (como PAUSA_VENCIDA de RF-27), no texto libre.
        Assert.Equal("NO_RENOVADA", payload.Motivo);
        // RF-34: el reporte institucional de S6 ubica la inactivación con el periodo de la ventana.
        Assert.Equal(_ventana.Periodo.Valor, payload.CodigoPeriodo);
        Assert.NotNull(_ventana.CierreCompletadoUtc);
    }

    [Fact]
    public async Task SegundaCorrida_NoPublicaNadaNuevo()
    {
        Agregar(FabricaBecasPrueba.Crear());
        _reloj.AhoraUtc = FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 0);

        await Job().EjecutarAsync();
        var segunda = await Job().EjecutarAsync();

        Assert.Equal(0, segunda.Inactivadas);
        Assert.Single(_unidad.Decisiones);
        Assert.Single(_unidad.Eventos);
    }

    [Fact]
    public async Task ConSolicitudPendiente_LaVentanaNoSeCompleta_YTrasRechazarlaLaSiguienteCorridaInactiva()
    {
        var (lucia, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        Agregar(lucia);
        _reloj.AhoraUtc = FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 0);

        var primera = await Job().EjecutarAsync();
        Assert.Equal(0, primera.Inactivadas);
        Assert.Null(_ventana.CierreCompletadoUtc);
        Assert.Equal(EstadoBeca.Activa, lucia.Estado);

        lucia.RechazarRenovacion(solicitud.Id, "No se renueva", Coordinador, Guid.NewGuid(), _reloj.AhoraUtc);
        lucia.LimpiarEventos();
        _reloj.AhoraUtc = _reloj.AhoraUtc.AddMinutes(5);

        var segunda = await Job().EjecutarAsync();

        Assert.Equal(1, segunda.Inactivadas);
        Assert.Equal(EstadoBeca.Inactiva, lucia.Estado);
        Assert.Equal("Renovación rechazada para 2027-1", Assert.Single(_unidad.Decisiones).Justificacion.Texto);
        Assert.NotNull(_ventana.CierreCompletadoUtc);
    }

    [Fact]
    public async Task ConflictoDeVersion_SeOmiteYLaVentanaNoSeCompleta()
    {
        Agregar(FabricaBecasPrueba.Crear());
        _reloj.AhoraUtc = FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 0);
        _unidad.SimularConflicto = true;

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(1, resultado.Omitidas);
        Assert.Null(_ventana.CierreCompletadoUtc);
    }

    [Fact]
    public async Task HU26_2_E5_ExcepcionRegistrada_ConDecisionYSinEvento()
    {
        var ana = Agregar(FabricaBecasPrueba.Crear());

        var dto = await Excepcion().Handle(
            new RegistrarExcepcionRenovacionCommand(CoordinadorIngenieria(), ana.Id, "2027-1", "El programa exceptúa la pasantía", Guid.NewGuid()),
            default);

        Assert.Equal("Activa", dto.EstadoBeca);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.EXCEPCION_RENOVACION, decision.Tipo);
        Assert.Equal("El programa exceptúa la pasantía", decision.Justificacion.Texto);
        Assert.Empty(_unidad.Eventos);
    }

    [Fact]
    public async Task HU26_2_E12_ExcepcionSinJustificacion()
    {
        var ana = Agregar(FabricaBecasPrueba.Crear());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Excepcion().Handle(
            new RegistrarExcepcionRenovacionCommand(CoordinadorIngenieria(), ana.Id, "2027-1", " ", Guid.NewGuid()), default));

        Assert.Equal("Justifica la excepción.", ex.Message);
        Assert.Empty(_unidad.Decisiones);
    }

    [Fact]
    public async Task HU26_2_E6_SinCasosPendientes()
    {
        var dto = await Lista().Handle(new ListarBecasSinSolicitudQuery(CoordinadorIngenieria(), _ventana.Id), default);

        Assert.Empty(dto.Items);
        Assert.Equal("Todas las becas activas del programa solicitaron la renovación.", dto.Mensaje);
    }

    [Fact]
    public async Task HU26_2_E14_CoordinadorDeOtroPrograma_NoVeNiExceptua()
    {
        var ana = Agregar(FabricaBecasPrueba.Crear());
        var carla = new ActorActual(Guid.NewGuid(), "COORDINADOR", [Guid.NewGuid()]);

        var lista = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Lista().Handle(new ListarBecasSinSolicitudQuery(carla, _ventana.Id), default));
        var excepcion = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Excepcion().Handle(
            new RegistrarExcepcionRenovacionCommand(carla, ana.Id, "2027-1", "Excepción", Guid.NewGuid()), default));

        Assert.Equal("PROGRAMA_NO_ASIGNADO", lista.Codigo);
        Assert.Equal("ACCESO_DENEGADO_BECA", excepcion.Codigo);
        Assert.Empty(ana.ExcepcionesRenovacion);
    }

    // ── Apoyo ────────────────────────────────────────────────────────────────

    private Beca Agregar(Beca beca)
    {
        _becas.Add(beca);
        return beca;
    }

    private ProcesarCierreVentanasRenovacionJob Job()
    {
        var repo = new BecaRepositoryEnMemoria([.. _becas]);
        return new ProcesarCierreVentanasRenovacionJob(new ConsultasEnMemoria(_becas, _ventana), new VentanaUnica(_ventana), repo, _unidad, _reloj);
    }

    private RegistrarExcepcionRenovacionHandler Excepcion()
    {
        var repo = new BecaRepositoryEnMemoria([.. _becas]) { Unidad = _unidad };
        return new RegistrarExcepcionRenovacionHandler(repo, new VentanaUnica(_ventana), _unidad, _reloj);
    }

    private ListarBecasSinSolicitudHandler Lista() =>
        new(new VentanaUnica(_ventana), new ConsultasEnMemoria(_becas, _ventana), _reloj);

    private static ActorActual CoordinadorIngenieria() => new(Coordinador, "COORDINADOR", [FabricaBecasPrueba.ProgramaIngenieria]);

    private sealed class RelojMovil(DateTimeOffset inicial) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = inicial;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class VentanaUnica(VentanaRenovacion ventana) : IVentanaRenovacionRepository
    {
        public Task<VentanaRenovacion?> ObtenerPorIdAsync(Guid ventanaId, CancellationToken ct = default) =>
            Task.FromResult<VentanaRenovacion?>(ventana.Id == ventanaId ? ventana : null);

        public Task<VentanaRenovacion?> ObtenerPorProgramaYPeriodoAsync(Guid programaId, CodigoPeriodo periodo, CancellationToken ct = default) =>
            Task.FromResult<VentanaRenovacion?>(ventana.ProgramaId == programaId && ventana.Periodo == periodo ? ventana : null);

        public Task<VentanaRenovacion?> ObtenerVigenteDelProgramaAsync(Guid programaId, DateTimeOffset ahoraUtc, CancellationToken ct = default) =>
            Task.FromResult<VentanaRenovacion?>(ventana);

        public Task GuardarNuevaAsync(VentanaRenovacion nueva, CancellationToken ct = default) => Task.CompletedTask;
    }

    /// <summary>Consultas del cierre sobre las becas en memoria, con los mismos filtros que la versión SQL.</summary>
    private sealed class ConsultasEnMemoria(List<Beca> becas, VentanaRenovacion ventana) : IConsultaCierreRenovacion
    {
        public Task<IReadOnlyList<Guid>> ListarVentanasPorCompletarAsync(DateTimeOffset ahoraUtc, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(ventana.EstaCerrada(ahoraUtc) && ventana.CierreCompletadoUtc is null ? [ventana.Id] : []);

        public Task<IReadOnlyList<Guid>> ListarIdsCandidatasInactivacionAsync(
            Guid programaId, string codigoPeriodo, Guid? despuesDe, int tamano, CancellationToken ct = default)
        {
            var periodo = new CodigoPeriodo(codigoPeriodo);
            return Task.FromResult<IReadOnlyList<Guid>>(becas
                .Where(b => b.ProgramaId == programaId && b.Estado == EstadoBeca.Activa)
                .Where(b => !b.Tramos.Any(t => t.Periodo == periodo))
                .Where(b => !b.ExcepcionesRenovacion.Any(e => e.Periodo == periodo))
                .Where(b => !b.SolicitudesRenovacion.Any(s => s.Periodo == periodo && s.Estado != EstadoSolicitudRenovacion.Rechazada))
                .Select(b => b.Id)
                .Order()
                .Where(id => despuesDe is null || id.CompareTo(despuesDe.Value) > 0)
                .Take(tamano)
                .ToList());
        }

        public Task<bool> ExisteSolicitudPendienteAsync(Guid programaId, string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult(becas.Any(b => b.ProgramaId == programaId &&
                                           b.SolicitudesRenovacion.Any(s => s.Periodo.Valor == codigoPeriodo && s.EstaPendiente)));

        public Task<IReadOnlyList<BecaSinSolicitudDto>> ListarBecasSinSolicitudAsync(Guid programaId, string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<BecaSinSolicitudDto>>(becas
                .Where(b => b.ProgramaId == programaId && b.Estado is EstadoBeca.Activa or EstadoBeca.Inactiva)
                .Where(b => !b.SolicitudesRenovacion.Any(s => s.Periodo.Valor == codigoPeriodo))
                .Select(b => new BecaSinSolicitudDto(b.Id, "Becario", b.Estado.ToString(), b.ExcepcionesRenovacion.Any()))
                .ToList());
    }
}
