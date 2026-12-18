using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Handlers de aprobación, rechazo y consulta de solicitudes de renovación (RF-26, HU-26.2).</summary>
public sealed class ResolucionRenovacionHandlersTests
{
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");

    private readonly RelojFijo _reloj = new(FabricaBecasPrueba.EnCaracas(2026, 12, 20, 10));
    private readonly CumplimientoEnMemoria _cumplimiento = new();
    private readonly LiberacionesS2 _s2 = new();
    private readonly UnidadTrabajoEnMemoria _unidad = new();

    [Fact]
    public async Task HU26_2_E1_Aprobar_RegistraLaDecisionYPublicaSinLlamarAS2()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud(excede: true);
        _cumplimiento.Resultados[beca.Id] = new(Guid.NewGuid(), ResultadoCumplimiento.Cumple, "2026-2", _reloj.AhoraUtc);

        var dto = await Aprobar(beca).Handle(Comando(beca, solicitud, "Cumple condiciones y hay fondos"), default);

        Assert.Equal("APROBADA", dto.EstadoSolicitud);
        Assert.Equal("Renovada", dto.EstadoBeca);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.RENOVACION_APROBADA, decision.Tipo);
        Assert.Equal("Activa", decision.EstadoAnterior);
        Assert.Equal("Renovada", decision.EstadoNuevo);
        Assert.Equal("Cumple condiciones y hay fondos", decision.Justificacion.Texto);
        var payload = Assert.IsType<RenovacionAprobadaV1>(Assert.Single(_unidad.Eventos).Payload);
        Assert.Equal(solicitud.ReservaId, payload.ReservaId);
        Assert.Equal(1200m, payload.Monto);
        Assert.Empty(_s2.Liberaciones);
    }

    [Fact]
    public async Task AprobacionDentroDeLaDuracionOriginal_EventoSinReserva()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud(excede: false);
        _cumplimiento.Resultados[beca.Id] = new(Guid.NewGuid(), ResultadoCumplimiento.Cumple, "2026-2", _reloj.AhoraUtc);

        await Aprobar(beca).Handle(Comando(beca, solicitud, "Cumple"), default);

        var payload = Assert.IsType<RenovacionAprobadaV1>(Assert.Single(_unidad.Eventos).Payload);
        Assert.Null(payload.ReservaId);
        Assert.False(payload.ExcedeDuracionOriginal);
    }

    [Fact]
    public async Task HU26_2_E2_SinEvaluacionFavorable_NoRegistraNada()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        _cumplimiento.Resultados[beca.Id] = new(Guid.NewGuid(), ResultadoCumplimiento.NoCumple, "2026-2", _reloj.AhoraUtc);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Aprobar(beca).Handle(Comando(beca, solicitud, "Intento"), default));

        Assert.Equal("El becario no tiene una evaluación de cumplimiento favorable.", ex.Message);
        Assert.Empty(_unidad.Decisiones);
    }

    [Fact]
    public async Task HU26_2_E9_CoordinadorDeOtroPrograma_NoAprobaNiRechaza()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        var carla = new ActorActual(Guid.NewGuid(), "COORDINADOR", [Guid.NewGuid()]);

        var aprobar = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Aprobar(beca).Handle(new AprobarRenovacionCommand(carla, beca.Id, solicitud.Id, "Cumple", Guid.NewGuid()), default));
        var rechazar = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            Rechazar(beca).Handle(new RechazarRenovacionCommand(carla, beca.Id, solicitud.Id, "No", Guid.NewGuid()), default));

        Assert.Equal("ACCESO_DENEGADO_BECA", aprobar.Codigo);
        Assert.Equal("ACCESO_DENEGADO_BECA", rechazar.Codigo);
        Assert.True(solicitud.EstaPendiente);
    }

    [Fact]
    public async Task HU26_2_E13_Rechazar_LiberaLaReservaEnS2()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud(excede: true);

        var dto = await Rechazar(beca).Handle(ComandoRechazo(beca, solicitud, "El becario concluye su carrera en 2026-2"), default);

        Assert.Equal("RECHAZADA", dto.EstadoSolicitud);
        Assert.Equal("Activa", dto.EstadoBeca);
        Assert.Equal(TipoDecision.RENOVACION_RECHAZADA, Assert.Single(_unidad.Decisiones).Tipo);
        Assert.IsType<RenovacionRechazadaV1>(Assert.Single(_unidad.Eventos).Payload);
        var liberacion = Assert.Single(_s2.Liberaciones);
        Assert.Equal((solicitud.ReservaId!.Value, "RECHAZO"), (liberacion.ReservaId, liberacion.Motivo));
        Assert.Equal(RechazarRenovacionHandler.OperacionLiberacion(solicitud.Id), liberacion.OperationId);
    }

    [Fact]
    public async Task RechazoDentroDeLaDuracionOriginal_NoLlamaAS2()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud(excede: false);

        await Rechazar(beca).Handle(ComandoRechazo(beca, solicitud, "No se renueva"), default);

        Assert.Empty(_s2.Liberaciones);
        Assert.Single(_unidad.Decisiones);
    }

    [Fact]
    public async Task RechazoConS2Caido_QuedaFirmeConElEventoEnElOutbox()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud(excede: true);
        _s2.Fallar = true;

        var dto = await Rechazar(beca).Handle(ComandoRechazo(beca, solicitud, "No se renueva"), default);

        Assert.Equal("RECHAZADA", dto.EstadoSolicitud);
        Assert.Single(_unidad.Eventos);
    }

    [Fact]
    public async Task ReintentoDelRechazoConElMismoOperationId_NoDuplicaLaDecisionYRepiteLaLiberacion()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud(excede: true);
        var comando = ComandoRechazo(beca, solicitud, "No se renueva");

        await Rechazar(beca).Handle(comando, default);
        var segundo = await Rechazar(beca).Handle(comando, default);

        Assert.Equal("RECHAZADA", segundo.EstadoSolicitud);
        Assert.Single(_unidad.Decisiones);
        Assert.Equal(2, _s2.Liberaciones.Count);
        Assert.All(_s2.Liberaciones, l => Assert.Equal(RechazarRenovacionHandler.OperacionLiberacion(solicitud.Id), l.OperationId));
    }

    [Fact]
    public async Task RevisionDeLaSolicitud_MuestraLaUltimaEvaluacion()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        _cumplimiento.Resultados[beca.Id] = new(Guid.NewGuid(), ResultadoCumplimiento.Cumple, "2026-2", _reloj.AhoraUtc);

        var detalle = await new ConsultarSolicitudRenovacionHandler(new BecaRepositoryEnMemoria(beca), _cumplimiento)
            .Handle(new ConsultarSolicitudRenovacionQuery(CoordinadorIngenieria(), beca.Id, solicitud.Id), default);

        Assert.Equal("PENDIENTE", detalle.Solicitud.Estado);
        Assert.Equal("CUMPLE", detalle.UltimaEvaluacion!.Resultado);
        Assert.Equal("2026-2", detalle.UltimaEvaluacion.CodigoPeriodo);
    }

    [Fact]
    public async Task HU26_2_E9_OtroCoordinador_NoVeLaSolicitud()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        var carla = new ActorActual(Guid.NewGuid(), "COORDINADOR", [Guid.NewGuid()]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new ConsultarSolicitudRenovacionHandler(new BecaRepositoryEnMemoria(beca), _cumplimiento)
                .Handle(new ConsultarSolicitudRenovacionQuery(carla, beca.Id, solicitud.Id), default));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public async Task ListaDeSolicitudes_SoloDeLosProgramasAsignados()
    {
        var consulta = new SolicitudesEnMemoria();
        var handler = new ListarSolicitudesRenovacionHandler(consulta);

        await handler.Handle(new ListarSolicitudesRenovacionQuery(CoordinadorIngenieria(), null, null), default);
        var ajeno = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ListarSolicitudesRenovacionQuery(CoordinadorIngenieria(), Guid.NewGuid(), null), default));

        Assert.Equal([FabricaBecasPrueba.ProgramaIngenieria], consulta.ProgramasConsultados);
        Assert.Equal(EstadoSolicitudRenovacion.Pendiente, consulta.EstadoConsultado);
        Assert.Equal("PROGRAMA_NO_ASIGNADO", ajeno.Codigo);
    }

    private AprobarRenovacionHandler Aprobar(Beca beca) =>
        new(new BecaRepositoryEnMemoria(beca), _cumplimiento, _unidad, _reloj);

    private RechazarRenovacionHandler Rechazar(Beca beca) =>
        new(new BecaRepositoryEnMemoria(beca), _cumplimiento, _s2, _unidad, _reloj);

    private static ActorActual CoordinadorIngenieria() => new(Coordinador, "COORDINADOR", [FabricaBecasPrueba.ProgramaIngenieria]);

    private static AprobarRenovacionCommand Comando(Beca beca, SolicitudRenovacion solicitud, string justificacion) =>
        new(CoordinadorIngenieria(), beca.Id, solicitud.Id, justificacion, Guid.NewGuid());

    private static RechazarRenovacionCommand ComandoRechazo(Beca beca, SolicitudRenovacion solicitud, string justificacion) =>
        new(CoordinadorIngenieria(), beca.Id, solicitud.Id, justificacion, Guid.NewGuid());

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; } = ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class CumplimientoEnMemoria : IConsultaCumplimientoBeca
    {
        public Dictionary<Guid, CumplimientoBecaDto> Resultados { get; } = [];

        public Task<CumplimientoBecaDto?> ObtenerUltimaAsync(Guid becaId, CancellationToken ct = default) =>
            Task.FromResult(Resultados.GetValueOrDefault(becaId));
    }

    private sealed class SolicitudesEnMemoria : IConsultaSolicitudesRenovacion
    {
        public IReadOnlyCollection<Guid> ProgramasConsultados { get; private set; } = [];
        public EstadoSolicitudRenovacion? EstadoConsultado { get; private set; }

        public Task<IReadOnlyList<SolicitudRenovacionResumenDto>> ListarAsync(
            IReadOnlyCollection<Guid> programaIds, EstadoSolicitudRenovacion? estado, CancellationToken ct = default)
        {
            ProgramasConsultados = programaIds;
            EstadoConsultado = estado;
            return Task.FromResult<IReadOnlyList<SolicitudRenovacionResumenDto>>([]);
        }
    }

    private sealed class LiberacionesS2 : IClienteReservasS2
    {
        public List<(Guid ReservaId, Guid OperationId, string Motivo)> Liberaciones { get; } = [];
        public bool Fallar { get; set; }

        public Task<ResultadoReservaS2> LiberarReservaAsync(Guid reservaId, Guid operationId, string motivo, CancellationToken ct = default)
        {
            if (Fallar)
            {
                throw new ExcepcionDeDominio("S2 no disponible", "RESERVA_S2_NO_DISPONIBLE");
            }

            Liberaciones.Add((reservaId, operationId, motivo));
            return Task.FromResult(new ResultadoReservaS2(reservaId, "LIBERADA", 0m, 1, "USD"));
        }

        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId, Guid postulacionId, Guid cicloId, Guid operationId, string? codigoPeriodo, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId, Guid becaId, string codigoPeriodo, decimal monto, string moneda, Guid operationId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
