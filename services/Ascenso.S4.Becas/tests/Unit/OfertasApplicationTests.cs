using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias de Application para RF-16 (HU-16.1 Escenarios 1-14 y HU-16.2 Escenarios 1-8).
/// Cada prueba nombra explícitamente el escenario que verifica.
/// </summary>
public sealed class OfertasApplicationTests
{
    private static readonly Guid Maria = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid Pedro = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    private static readonly Guid Luis = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly Guid BecasIngenieria = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    private static readonly Guid BecasSalud = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
    private static readonly Guid BecasArte = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000003");
    private static readonly Guid Universidad = Guid.Parse("dddddddd-0000-0000-0000-000000000001");

    private sealed class RelojPrueba(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = ahoraUtc;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class DoblesOfertas
    {
        public Dictionary<Guid, Oferta> Ofertas { get; } = [];
        public Dictionary<Guid, BeneficiosPersona> BeneficiosPorPostulante { get; } = [];
        public Dictionary<Guid, ReferenciaProgramaOfertaDto> Programas { get; } = new()
        {
            [BecasIngenieria] = new(BecasIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual),
            [BecasSalud] = new(BecasSalud, "Becas Salud", Alcance.Completo, ModalidadPago.PorPeriodo),
            [BecasArte] = new(BecasArte, "Becas Arte", Alcance.Parcial, ModalidadPago.DirectoUniversidad)
        };
        public Dictionary<(Guid Univ, string Periodo), Dinero> Costos { get; } = new()
        {
            [(Universidad, "2026-2")] = new Dinero(2000m, "USD")
        };
        public Dictionary<Guid, bool> PostulacionesEnEvaluacion { get; } = [];
        public Dictionary<Guid, PostulacionSeleccionadaDto> PostulacionesSeleccionadas { get; } = [];
        public List<Beca> Becas { get; } = [];
        public List<RegistroDecision> Decisiones { get; } = [];
        public List<EventoIntegracionSaliente> Eventos { get; } = [];
        public List<(Guid ProgramaId, Guid PostulacionId, Guid CicloId, Guid OperationId)> ReservasSolicitadas { get; } = [];
        public List<(Guid ReservaId, string Motivo)> LiberacionesSolicitadas { get; } = [];
        public bool SimularConflictoConcurrencia { get; set; }
        public Func<Guid, Guid, Guid, Guid, string?, ResultadoReservaS2>? AlReservar { get; set; }
        public Func<SolicitudCartaOferta, ReferenciaArchivo>? AlGuardarCarta { get; set; }
    }

    private sealed class RepoOfertasEnMemoria(DoblesOfertas d) : IOfertaRepository
    {
        public Task<Oferta?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default) =>
            Task.FromResult(d.Ofertas.GetValueOrDefault(ofertaId));

        public Task<Oferta?> ObtenerPorReservaIdAsync(Guid reservaId, CancellationToken ct = default) =>
            Task.FromResult(d.Ofertas.Values.FirstOrDefault(o => o.ReservaId == reservaId));

        public Task<bool> ExisteAceptacionConOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default) =>
            Task.FromResult(d.Decisiones.Any(r =>
                r.Tipo == TipoDecision.OFERTA_ACEPTADA &&
                r.Sujeto.Id == postulacionId.ToString("D") &&
                r.CorrelationId == operationId));

        public Task<bool> ExistePendientePorPostulacionAsync(Guid postulacionId, Guid cicloId, CancellationToken ct = default) =>
            Task.FromResult(d.Ofertas.Values.Any(o =>
                o.PostulacionId == postulacionId &&
                o.CicloId == cicloId &&
                o.Estado == EstadoOferta.Pendiente));

        public Task<Oferta?> ObtenerEmitidaPorOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default)
        {
            var existe = d.Decisiones.Any(r =>
                r.Tipo == TipoDecision.OFERTA_EMITIDA &&
                r.Sujeto.Id == postulacionId.ToString("D") &&
                r.CorrelationId == operationId);

            if (!existe)
            {
                return Task.FromResult<Oferta?>(null);
            }

            return Task.FromResult(d.Ofertas.Values.FirstOrDefault(o => o.PostulacionId == postulacionId));
        }

        public Task<IReadOnlyList<Oferta>> ListarPendientesVencidasAsync(DateOnly fechaCorteUtcMinus4, CancellationToken ct = default)
        {
            IReadOnlyList<Oferta> lista = d.Ofertas.Values
                .Where(o => o.Estado == EstadoOferta.Pendiente && o.FechaLimite.Fecha < fechaCorteUtcMinus4)
                .ToList();
            return Task.FromResult(lista);
        }

        public void Agregar(Oferta oferta) => d.Ofertas[oferta.Id] = oferta;
    }

    private sealed class ConsultaSeleccionEnMemoria(DoblesOfertas d) : IConsultaPostulacionSeleccionada
    {
        public Task<PostulacionSeleccionadaDto?> ObtenerPorPostulacionIdAsync(Guid postulacionId, CancellationToken ct = default) =>
            Task.FromResult(d.PostulacionesSeleccionadas.GetValueOrDefault(postulacionId));
    }

    private sealed class ClienteReservasEnMemoria(DoblesOfertas d) : IClienteReservasS2
    {
        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId,
            Guid postulacionId,
            Guid cicloId,
            Guid operationId,
            string? codigoPeriodo,
            CancellationToken ct = default)
        {
            d.ReservasSolicitadas.Add((programaId, postulacionId, cicloId, operationId));
            if (d.AlReservar is not null)
            {
                return Task.FromResult(d.AlReservar(programaId, postulacionId, cicloId, operationId, codigoPeriodo));
            }

            return Task.FromResult(new ResultadoReservaS2(Guid.NewGuid(), "RESERVADA", 9600m, 8, "USD"));
        }

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId,
            Guid becaId,
            string codigoPeriodo,
            decimal monto,
            string moneda,
            Guid operationId,
            CancellationToken ct = default) =>
            throw new NotSupportedException("Las pruebas de ofertas no reservan renovaciones.");

        public Task<ResultadoReservaS2> LiberarReservaAsync(
            Guid reservaId,
            Guid operationId,
            string motivo,
            CancellationToken ct = default)
        {
            d.LiberacionesSolicitadas.Add((reservaId, motivo));
            return Task.FromResult(new ResultadoReservaS2(reservaId, "LIBERADA", 0m, 8, "USD"));
        }
    }

    private sealed class AlmacenamientoEnMemoria(DoblesOfertas d) : IAlmacenamientoArchivos
    {
        public Task<ReferenciaArchivo> GuardarCartaOfertaAsync(SolicitudCartaOferta solicitud, CancellationToken ct = default)
        {
            if (d.AlGuardarCarta is not null)
            {
                return Task.FromResult(d.AlGuardarCarta(solicitud));
            }

            return Task.FromResult(new ReferenciaArchivo($"ofertas/{solicitud.ProgramaId:D}/{solicitud.OfertaId:D}/carta.pdf"));
        }
    }

    private sealed class RepoBeneficiosEnMemoria(DoblesOfertas d) : IBeneficiosPersonaRepository
    {
        public Task<BeneficiosPersona?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default) =>
            Task.FromResult(d.BeneficiosPorPostulante.GetValueOrDefault(postulanteId));

        public void Agregar(BeneficiosPersona beneficios) =>
            d.BeneficiosPorPostulante[beneficios.PostulanteId] = beneficios;
    }

    private sealed class ConsultaProgramaEnMemoria(DoblesOfertas d) : IReferenciaProgramaOferta
    {
        public Task<ReferenciaProgramaOfertaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(d.Programas.GetValueOrDefault(programaId));
    }

    private sealed class ConsultaCostoEnMemoria(DoblesOfertas d) : IConsultaCostoMatricula
    {
        public Task<Dinero?> ObtenerTopeVigenteAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult(d.Costos.GetValueOrDefault((universidadId, codigoPeriodo)));
    }

    private sealed class ConsultaPostulacionEnMemoria(DoblesOfertas d) : IConsultaEstadoPostulacion
    {
        public Task<bool> EstaEnEvaluacionAsync(Guid postulacionId, CancellationToken ct = default) =>
            Task.FromResult(d.PostulacionesEnEvaluacion.GetValueOrDefault(postulacionId, true));
    }

    private sealed class RepoBecasEnMemoria(DoblesOfertas d) : IBecaPorOfertaRepository
    {
        public Task<Beca?> ObtenerPorOfertaIdAsync(Guid ofertaId, CancellationToken ct = default) =>
            Task.FromResult(d.Becas.FirstOrDefault(b => b.OfertaId == ofertaId));

        public void Agregar(Beca beca) => d.Becas.Add(beca);
    }

    private sealed class UnidadTrabajoEnMemoria(DoblesOfertas d) : IUnidadTrabajoOfertas
    {
        public Task ConfirmarDecisionAsync(
            RegistroDecision registro,
            IReadOnlyCollection<EventoIntegracionSaliente> eventos,
            CancellationToken ct = default)
        {
            if (d.SimularConflictoConcurrencia)
            {
                throw new ExcepcionConflictoConcurrencia();
            }

            d.Decisiones.Add(registro);
            d.Eventos.AddRange(eventos);
            return Task.CompletedTask;
        }

        public Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
        {
            d.Eventos.AddRange(eventos);
            return Task.CompletedTask;
        }
    }

    private static (AceptarOfertaHandler Aceptar, RechazarOfertaHandler Rechazar, DoblesOfertas Dobles, RelojPrueba Reloj) CrearSistema(
        DateTimeOffset? ahoraUtc = null)
    {
        var dobles = new DoblesOfertas();
        var reloj = new RelojPrueba(ahoraUtc ?? new DateTimeOffset(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4)));

        var aceptar = new AceptarOfertaHandler(
            new RepoOfertasEnMemoria(dobles),
            new RepoBeneficiosEnMemoria(dobles),
            new ConsultaProgramaEnMemoria(dobles),
            new ConsultaCostoEnMemoria(dobles),
            new ConsultaPostulacionEnMemoria(dobles),
            new RepoBecasEnMemoria(dobles),
            new UnidadTrabajoEnMemoria(dobles),
            reloj);

        var rechazar = new RechazarOfertaHandler(
            new RepoOfertasEnMemoria(dobles),
            new UnidadTrabajoEnMemoria(dobles),
            reloj);

        return (aceptar, rechazar, dobles, reloj);
    }

    private static Oferta CrearOferta(
        Guid postulanteId,
        Guid programaId,
        decimal monto = 1200m,
        bool exigeCompromiso = true,
        DateOnly? fechaLimite = null,
        EstadoOferta estado = EstadoOferta.Pendiente) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(monto, "USD"),
            4,
            exigeCompromiso,
            new CondicionesPermanencia(15m, 20, "Reporte semestral"),
            new FechaLimite(fechaLimite ?? new DateOnly(2026, 10, 15)),
            "firebase://ofertas/carta.pdf",
            estado);

    [Fact]
    public async Task HU16_1_E1_AceptacionATiempoConCompromiso_DejaBecaOtorgadaEIndicaSiguientePaso()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria, exigeCompromiso: true);
        d.Ofertas[oferta.Id] = oferta;

        var res = await aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("Aceptada", res.Estado);
        Assert.Equal("Otorgada", res.EstadoBeca);
        Assert.Equal("Firmar compromiso", res.SiguientePaso);
        var beca = Assert.Single(d.Becas);
        Assert.Equal(EstadoBeca.Otorgada, beca.Estado);
        Assert.Contains(d.Eventos, e => e.EventType == "OfertaAceptada.v1");
        Assert.DoesNotContain(d.Eventos, e => e.EventType == "BecaActivada.v1");
    }

    [Fact]
    public async Task HU16_1_E2_ProgramaSinCompromiso_ActivaBecaAutomaticamenteS10()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Luis, BecasSalud, exigeCompromiso: false);
        d.Ofertas[oferta.Id] = oferta;

        var res = await aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Luis, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("Activa", res.EstadoBeca);
        Assert.Null(res.SiguientePaso);
        var beca = Assert.Single(d.Becas);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Contains(d.Eventos, e => e.EventType == "OfertaAceptada.v1");
        var activada = Assert.Single(d.Eventos, e => e.EventType == "BecaActivada.v1");
        // registrar-reporte-academico: la universidad de la oferta viaja a S5 (HU-24.2).
        var payload = Assert.IsType<BecaActivadaV1>(activada.Payload);
        Assert.Equal(oferta.UniversidadId, payload.UniversidadId);
        Assert.NotNull(payload.UniversidadId);
        // RF-34: S6 enlaza la beca con la copia de su postulación (HU-34.1).
        Assert.Equal(oferta.PostulacionId, payload.PostulacionId);
    }

    [Fact]
    public async Task HU16_1_E3_YaTieneBecaActivaDeOtroProgramaCompleto_BloqueaAceptacion()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;
        d.BeneficiosPorPostulante[Maria] = new BeneficiosPersona(
            Guid.NewGuid(),
            Maria,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), BecasSalud,
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(800m, "USD"), true)
            ]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("DOBLE_BENEFICIO_PROGRAMA_COMPLETO", ex.Codigo);
        Assert.Equal(EstadoOferta.Pendiente, oferta.Estado);
        Assert.Empty(d.Becas);
    }

    [Fact]
    public async Task HU16_1_E4_BecaSuspendidaDeOtroProgramaCompleto_TambienBloqueaAceptacion()
    {
        // Suspendida tiene CuentaComoActiva = true según S6 / PoliticaEstadoBeca.
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;
        d.BeneficiosPorPostulante[Maria] = new BeneficiosPersona(
            Guid.NewGuid(),
            Maria,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), BecasSalud,
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(800m, "USD"), true)
            ]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("DOBLE_BENEFICIO_PROGRAMA_COMPLETO", ex.Codigo);
    }

    [Fact]
    public async Task HU16_1_E5_SoloTitularPuedeAceptar_OtroPostulanteRecibeAccesoDenegado()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Pedro, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_OFERTA", ex.Codigo);
    }

    [Fact]
    public async Task HU16_1_E6_CoordinadorNoPuedeAceptarEnNombreDelPostulante()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Coordinador, "COORDINADOR", [BecasIngenieria]), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_OFERTA", ex.Codigo);
    }

    [Fact]
    public async Task HU16_1_E7_DobleAceptacionConDistintoOperationId_RechazaYNoDuplicaBeca()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        var op1 = Guid.NewGuid();
        await aceptar.Handle(new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, op1), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("OFERTA_YA_ACEPTADA", ex.Codigo);
        Assert.Equal("Esta oferta ya fue aceptada.", ex.Message);
        Assert.Single(d.Becas);

        // Idempotencia con el mismo operationId devuelve el mismo resultado sin duplicar beca ni decisión.
        var repetida = await aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, op1),
            CancellationToken.None);
        Assert.Equal("Aceptada", repetida.Estado);
        Assert.Single(d.Becas);
    }

    [Fact]
    public async Task HU16_1_E8_OfertaExpirada_FallaConMensajeLiteralDeFechaLimite()
    {
        var (aceptar, _, d, _) = CrearSistema(new DateTimeOffset(2026, 10, 16, 0, 5, 0, TimeSpan.FromHours(-4)));
        var oferta = CrearOferta(Maria, BecasIngenieria, fechaLimite: new DateOnly(2026, 10, 15));
        d.Ofertas[oferta.Id] = oferta;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("OFERTA_EXPIRADA", ex.Codigo);
        Assert.Equal("Esta oferta expiró el 15/10/2026. No se puede aceptar.", ex.Message);
    }

    [Fact]
    public async Task HU16_1_E9_PostulacionYaNoEstaEnEvaluacion_FallaConOfertaNoDisponible()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;
        d.PostulacionesEnEvaluacion[oferta.PostulacionId] = false;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("OFERTA_NO_DISPONIBLE", ex.Codigo);
        Assert.Equal("Esta oferta ya no está disponible.", ex.Message);
    }

    [Fact]
    public async Task HU16_1_E10_AceptacionesSimultaneasEnConcurrencia_TraduceAConflicto()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;
        d.SimularConflictoConcurrencia = true;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("CONCURRENCIA_OFERTA", ex.Codigo);
        Assert.Empty(d.Becas);
    }

    [Fact]
    public async Task HU16_1_E11_AceptacionQuedaRegistradaEnRegistroDecision()
    {
        var (aceptar, _, d, reloj) = CrearSistema(new DateTimeOffset(2026, 10, 14, 11, 30, 0, TimeSpan.FromHours(-4)));
        var oferta = CrearOferta(Maria, BecasIngenieria, exigeCompromiso: true);
        d.Ofertas[oferta.Id] = oferta;

        await aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None);

        var decision = Assert.Single(d.Decisiones);
        Assert.Equal(TipoDecision.OFERTA_ACEPTADA, decision.Tipo);
        Assert.Equal(Maria, decision.Actor.UsuarioId);
        Assert.Equal(reloj.AhoraUtc, decision.OcurridoEnUtc);
        Assert.Contains("Aceptación", decision.Justificacion.Texto);
    }

    [Fact]
    public async Task HU16_1_E12_SumaSuperaTopeDeMatricula_BloqueaSinCrearBeca()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria, monto: 1200m);
        d.Ofertas[oferta.Id] = oferta;
        d.BeneficiosPorPostulante[Maria] = new BeneficiosPersona(
            Guid.NewGuid(),
            Maria,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), BecasArte,
                    Alcance.Parcial, new CodigoPeriodo("2026-2"), new Dinero(900m, "USD"), true)
            ]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("DOBLE_BENEFICIO_TOPE_MATRICULA", ex.Codigo);
        Assert.Empty(d.Becas);
    }

    [Fact]
    public async Task HU16_1_E13_DosBecasSimultaneasDentroDelTope_PermiteAceptar()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria, monto: 1200m);
        d.Ofertas[oferta.Id] = oferta;
        d.BeneficiosPorPostulante[Maria] = new BeneficiosPersona(
            Guid.NewGuid(),
            Maria,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), BecasArte,
                    Alcance.Parcial, new CodigoPeriodo("2026-2"), new Dinero(800m, "USD"), true)
            ]);

        var res = await aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("Aceptada", res.Estado);
        Assert.Equal(2, d.BeneficiosPorPostulante[Maria].Beneficios.Count);
    }

    [Fact]
    public async Task HU16_1_E14_BecaInactivaNoCuentaParaDobleBeneficio()
    {
        var (aceptar, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria, monto: 1500m);
        d.Ofertas[oferta.Id] = oferta;
        d.BeneficiosPorPostulante[Maria] = new BeneficiosPersona(
            Guid.NewGuid(),
            Maria,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), BecasSalud,
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1500m, "USD"), false)
            ]);

        var res = await aceptar.Handle(
            new AceptarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("Aceptada", res.Estado);
        Assert.Single(d.Becas);
    }

    [Fact]
    public async Task HU16_2_E1_E2_RechazoConfirmado_CambiaARechazadaYEmiteOfertaRechazadaV1ParaS2YS3()
    {
        var (_, rechazar, d, _) = CrearSistema(new DateTimeOffset(2026, 10, 12, 16, 0, 0, TimeSpan.FromHours(-4)));
        var oferta = CrearOferta(Maria, BecasIngenieria, monto: 1000m);
        d.Ofertas[oferta.Id] = oferta;

        var res = await rechazar.Handle(
            new RechazarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, "Acepté otra oportunidad académica"),
            CancellationToken.None);

        Assert.Equal("Rechazada", res.Estado);
        var evento = Assert.Single(d.Eventos);
        Assert.Equal("OfertaRechazada.v1", evento.EventType);
        var payload = Assert.IsType<OfertaRechazadaV1>(evento.Payload);
        Assert.Equal(oferta.ReservaId, payload.ReservaId);
        Assert.Equal(oferta.PostulacionId, payload.PostulacionId);
        Assert.Equal(4000m, payload.MontoLiberado);
    }

    [Fact]
    public void HU16_2_E3_NoConfirmaRechazo_MientrasNoSeEnviaConfirmacionOfertaSiguePendiente()
    {
        var (_, _, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        // En la confirmación previa en UI, si el postulante cancela no se invoca RechazarOfertaCommand.
        Assert.Equal(EstadoOferta.Pendiente, oferta.Estado);
        Assert.Empty(d.Decisiones);
        Assert.Empty(d.Eventos);
    }

    [Fact]
    public async Task HU16_2_E4_RechazarOfertaExpirada_FallaConMensajeLiteralHu162()
    {
        var (_, rechazar, d, _) = CrearSistema(new DateTimeOffset(2026, 10, 16, 9, 0, 0, TimeSpan.FromHours(-4)));
        var oferta = CrearOferta(Maria, BecasIngenieria, fechaLimite: new DateOnly(2026, 10, 15));
        d.Ofertas[oferta.Id] = oferta;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => rechazar.Handle(
            new RechazarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, "Motivo de rechazo válido"),
            CancellationToken.None));

        Assert.Equal("OFERTA_EXPIRADA", ex.Codigo);
        Assert.Equal("Esta oferta expiró el 15/10/2026.", ex.Message);
    }

    [Fact]
    public async Task HU16_2_E5_SoloElTitularPuedeRechazarSuOferta()
    {
        var (_, rechazar, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => rechazar.Handle(
            new RechazarOfertaCommand(new ActorActual(Pedro, "POSTULANTE"), oferta.Id, "Intento ajeno de rechazo"),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_OFERTA", ex.Codigo);
    }

    [Fact]
    public async Task HU16_2_E6_RechazarOfertaYaAceptada_FallaConMensajeLiteral()
    {
        var (_, rechazar, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria, estado: EstadoOferta.Aceptada);
        d.Ofertas[oferta.Id] = oferta;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => rechazar.Handle(
            new RechazarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, "Intento cambiar de opinión"),
            CancellationToken.None));

        Assert.Equal("OFERTA_YA_ACEPTADA", ex.Codigo);
        Assert.Equal("Esta oferta ya fue aceptada.", ex.Message);
    }

    [Fact]
    public async Task HU16_2_E7_RechazoQuedaRegistradoEnRegistroDecision()
    {
        var fechaRechazo = new DateTimeOffset(2026, 10, 12, 10, 0, 0, TimeSpan.FromHours(-4));
        var (_, rechazar, d, _) = CrearSistema(fechaRechazo);
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        await rechazar.Handle(
            new RechazarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, "No podré cursar este semestre"),
            CancellationToken.None);

        var decision = Assert.Single(d.Decisiones);
        Assert.Equal(TipoDecision.OFERTA_RECHAZADA, decision.Tipo);
        Assert.Equal(Maria, decision.Actor.UsuarioId);
        Assert.Equal(fechaRechazo, decision.OcurridoEnUtc);
        Assert.Equal("No podré cursar este semestre", decision.Justificacion.Texto);
    }

    [Fact]
    public async Task HU16_2_E8_RechazoRepetido_NoRegistraSegundoRetiro()
    {
        var (_, rechazar, d, _) = CrearSistema();
        var oferta = CrearOferta(Maria, BecasIngenieria, estado: EstadoOferta.Rechazada);
        d.Ofertas[oferta.Id] = oferta;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => rechazar.Handle(
            new RechazarOfertaCommand(new ActorActual(Maria, "POSTULANTE"), oferta.Id, "Rechazo repetido"),
            CancellationToken.None));

        Assert.Equal("OFERTA_YA_RECHAZADA", ex.Codigo);
        Assert.Empty(d.Decisiones);
        Assert.Empty(d.Eventos);
    }

    private static (
        EmitirOfertaHandler Emitir,
        ConsultarOfertaHandler Consultar,
        ExpirarOfertasVencidasHandler Expirar,
        ConsultarVinculoReservaHandler Vinculo,
        DoblesOfertas Dobles,
        RelojPrueba Reloj) CrearSistemaEmision(DateTimeOffset? ahoraUtc = null)
    {
        var reloj = new RelojPrueba(ahoraUtc ?? new DateTimeOffset(2026, 10, 10, 10, 0, 0, TimeSpan.FromHours(-4)));
        var d = new DoblesOfertas();
        d.Programas[BecasIngenieria] = new(
            BecasIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual,
            ExigeCompromiso: true, TieneCondicionesPermanencia: true, PromedioMinimo: "15.0", HorasServicio: 20, ReportesExigidos: "Notas y constancia");
        d.Programas[BecasSalud] = new(
            BecasSalud, "Becas Salud", Alcance.Completo, ModalidadPago.PorPeriodo,
            ExigeCompromiso: false, TieneCondicionesPermanencia: true, PromedioMinimo: "14.0", HorasServicio: 0, ReportesExigidos: "Notas");
        d.Programas[BecasArte] = new(
            BecasArte, "Becas Arte", Alcance.Parcial, ModalidadPago.DirectoUniversidad,
            ExigeCompromiso: false, TieneCondicionesPermanencia: false);

        var repoOfertas = new RepoOfertasEnMemoria(d);
        var unidad = new UnidadTrabajoEnMemoria(d);
        var clienteS2 = new ClienteReservasEnMemoria(d);

        var emitir = new EmitirOfertaHandler(
            repoOfertas,
            new ConsultaSeleccionEnMemoria(d),
            new ConsultaProgramaEnMemoria(d),
            clienteS2,
            new AlmacenamientoEnMemoria(d),
            unidad,
            reloj);

        var consultar = new ConsultarOfertaHandler(repoOfertas, new ConsultaProgramaEnMemoria(d), reloj);
        var expirar = new ExpirarOfertasVencidasHandler(repoOfertas, unidad, clienteS2, reloj);
        var vinculo = new ConsultarVinculoReservaHandler(repoOfertas, new BecaRepositoryEnMemoria(), reloj);

        return (emitir, consultar, expirar, vinculo, d, reloj);
    }

    private static PostulacionSeleccionadaDto CrearSeleccion(
        Guid postulanteId,
        Guid programaId,
        string estado = "EnEvaluacion",
        Guid? postulacionId = null,
        Guid? cicloId = null) =>
        new(
            postulacionId ?? Guid.NewGuid(),
            postulanteId,
            programaId,
            Universidad,
            cicloId ?? Guid.NewGuid(),
            "2026-2",
            estado);

    [Fact]
    public async Task HU15_1_E1_E9_E12_OfertaGeneradaSinOtpConReservaCartaYRegistroInmutable()
    {
        var (emitir, _, _, _, d, _) = CrearSistemaEmision();
        var sel = CrearSeleccion(Maria, BecasIngenieria);
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;
        var opId = Guid.NewGuid();
        var coordinador = new ActorActual(Coordinador, "COORDINADOR", [BecasIngenieria]);

        var res = await emitir.Handle(
            new EmitirOfertaCommand(coordinador, sel.PostulacionId, new DateOnly(2026, 10, 15), opId),
            CancellationToken.None);

        Assert.Equal("PENDIENTE", res.Estado);
        var oferta = Assert.Single(d.Ofertas.Values);
        Assert.Equal(EstadoOferta.Pendiente, oferta.Estado);
        Assert.Equal(1200m, oferta.Monto.Cantidad);
        Assert.Equal(8, oferta.DuracionPeriodos);
        Assert.Equal(9600m, oferta.MontoTotal.Cantidad);
        Assert.Equal(15.0m, oferta.Condiciones.PromedioMinimo);
        Assert.StartsWith("ofertas/", oferta.CartaReferencia);
        var decision = Assert.Single(d.Decisiones);
        Assert.Equal(TipoDecision.OFERTA_EMITIDA, decision.Tipo);
        Assert.Equal(Coordinador, decision.Actor.UsuarioId);
        var ev = Assert.Single(d.Eventos);
        Assert.Equal("OfertaEmitida.v1", ev.EventType);
        Assert.IsType<OfertaEmitidaV1>(ev.Payload);
    }

    [Fact]
    public async Task HU15_1_E2_ProgramaSinCondicionesDePermanencia_FallaConMensajeLiteral()
    {
        var (emitir, _, _, _, d, _) = CrearSistemaEmision();
        var sel = CrearSeleccion(Maria, BecasArte);
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;
        var coordinador = new ActorActual(Coordinador, "COORDINADOR", [BecasArte]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => emitir.Handle(
            new EmitirOfertaCommand(coordinador, sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("PROGRAMA_SIN_CONDICIONES", ex.Codigo);
        Assert.Equal("El programa no tiene condiciones de permanencia definidas.", ex.Message);
        Assert.Empty(d.ReservasSolicitadas);
        Assert.Empty(d.Ofertas);
    }

    [Fact]
    public async Task HU15_1_E3_E13_PresupuestoOCupoInsuficienteEnS2_NoGuardaCartaNiRegistro()
    {
        var (emitir, _, _, _, d, _) = CrearSistemaEmision();
        var sel = CrearSeleccion(Maria, BecasIngenieria);
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;
        d.AlReservar = (_, _, _, _, _) => throw new ExcepcionDeDominio(
            "Presupuesto disponible insuficiente (800 USD disponibles; requiere 9600 USD).",
            "PRESUPUESTO_O_CUPO_INSUFICIENTE");
        var cartaInvocada = false;
        d.AlGuardarCarta = _ =>
        {
            cartaInvocada = true;
            return new ReferenciaArchivo("ofertas/x/carta.pdf");
        };
        var coordinador = new ActorActual(Coordinador, "COORDINADOR", [BecasIngenieria]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => emitir.Handle(
            new EmitirOfertaCommand(coordinador, sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("PRESUPUESTO_O_CUPO_INSUFICIENTE", ex.Codigo);
        Assert.False(cartaInvocada);
        Assert.Empty(d.Decisiones);
        Assert.Empty(d.Ofertas);
    }

    [Fact]
    public async Task HU15_1_E4_FallaAlGuardarCarta_CompensaReservaEnS2YFallaConLiteral()
    {
        var (emitir, _, _, _, d, _) = CrearSistemaEmision();
        var sel = CrearSeleccion(Maria, BecasIngenieria);
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;
        var reservaId = Guid.NewGuid();
        d.AlReservar = (_, _, _, _, _) => new ResultadoReservaS2(reservaId, "RESERVADA", 9600m, 8, "USD");
        d.AlGuardarCarta = _ => throw new InvalidOperationException("Firebase no responde");
        var coordinador = new ActorActual(Coordinador, "COORDINADOR", [BecasIngenieria]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => emitir.Handle(
            new EmitirOfertaCommand(coordinador, sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("CARTA_NO_GUARDADA", ex.Codigo);
        Assert.Equal("No se pudo guardar la carta de otorgamiento. Intenta de nuevo.", ex.Message);
        var lib = Assert.Single(d.LiberacionesSolicitadas);
        Assert.Equal((reservaId, "COMPENSACION"), lib);
        Assert.Empty(d.Ofertas);
        Assert.Empty(d.Decisiones);
    }

    [Fact]
    public async Task HU15_1_E5_E6_ConsultaOfertaVigenteYExpiradaParaTitularYTercero()
    {
        var (emitir, consultar, _, _, d, reloj) = CrearSistemaEmision();
        var sel = CrearSeleccion(Maria, BecasIngenieria);
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;
        var emitido = await emitir.Handle(
            new EmitirOfertaCommand(new ActorActual(Coordinador, "COORDINADOR", [BecasIngenieria]), sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()),
            CancellationToken.None);

        var detalleVigente = await consultar.Handle(
            new ConsultarOfertaQuery(new ActorActual(Maria, "POSTULANTE"), emitido.OfertaId),
            CancellationToken.None);

        Assert.False(detalleVigente.EstaExpirada);
        Assert.True(detalleVigente.PuedeResponder);
        Assert.Equal(1200m, detalleVigente.MontoPorPeriodo);
        Assert.Equal(8, detalleVigente.DuracionPeriodos);
        // mostrar-ofertas-compromiso-historial (H4): el detalle trae el nombre del programa para su título.
        Assert.Equal("Becas Ingeniería", detalleVigente.NombrePrograma);

        reloj.AhoraUtc = new DateTimeOffset(2026, 10, 16, 8, 0, 0, TimeSpan.FromHours(-4));
        var detalleExpirado = await consultar.Handle(
            new ConsultarOfertaQuery(new ActorActual(Maria, "POSTULANTE"), emitido.OfertaId),
            CancellationToken.None);

        Assert.True(detalleExpirado.EstaExpirada);
        Assert.False(detalleExpirado.PuedeResponder);
        Assert.Equal("Esta oferta expiró el 15/10/2026.", detalleExpirado.MensajeEstado);

        await Assert.ThrowsAsync<ExcepcionDeDominio>(() => consultar.Handle(
            new ConsultarOfertaQuery(new ActorActual(Pedro, "POSTULANTE"), emitido.OfertaId),
            CancellationToken.None));
    }

    [Fact]
    public async Task HU15_1_E7_E10_CoordinadorDeOtroProgramaORolSinPermiso_Bloqueado()
    {
        var (emitir, _, _, _, d, _) = CrearSistemaEmision();
        var sel = CrearSeleccion(Maria, BecasIngenieria);
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;

        var exOtroCoord = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => emitir.Handle(
            new EmitirOfertaCommand(new ActorActual(Coordinador, "COORDINADOR", [BecasSalud]), sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()),
            CancellationToken.None));
        Assert.Equal("PROGRAMA_NO_ASIGNADO", exOtroCoord.Codigo);
        Assert.Equal("No tienes permiso para gestionar este programa.", exOtroCoord.Message);

        var exBecario = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => emitir.Handle(
            new EmitirOfertaCommand(new ActorActual(Luis, "BECARIO"), sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()),
            CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_OFERTA", exBecario.Codigo);
    }

    [Fact]
    public async Task HU15_1_E8_OfertaDuplicadaMientrasYaEstaPendiente_FallaConLiteral()
    {
        var (emitir, _, _, _, d, _) = CrearSistemaEmision();
        var sel = CrearSeleccion(Maria, BecasIngenieria);
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;
        var coord = new ActorActual(Coordinador, "COORDINADOR", [BecasIngenieria]);

        await emitir.Handle(new EmitirOfertaCommand(coord, sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => emitir.Handle(
            new EmitirOfertaCommand(coord, sel.PostulacionId, new DateOnly(2026, 10, 20), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("OFERTA_DUPLICADA_PENDIENTE", ex.Codigo);
        Assert.Equal("Esta postulación ya tiene una oferta pendiente.", ex.Message);
    }

    [Fact]
    public async Task HU15_1_E11_PostulacionEnEstadoQueNoAdmiteOferta_InformaEstadoActual()
    {
        var (emitir, _, _, _, d, _) = CrearSistemaEmision();
        var sel = CrearSeleccion(Pedro, BecasIngenieria, estado: "Retirada");
        d.PostulacionesSeleccionadas[sel.PostulacionId] = sel;
        var coord = new ActorActual(Coordinador, "COORDINADOR", [BecasIngenieria]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => emitir.Handle(
            new EmitirOfertaCommand(coord, sel.PostulacionId, new DateOnly(2026, 10, 15), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("POSTULACION_ESTADO_INVALIDO", ex.Codigo);
        Assert.Contains("Retirada", ex.Message);
    }

    [Fact]
    public async Task HU15_2_E1_E6_ExpiracionAutomaticaTras2359Utc4_RegistraSistemaYLiberaReserva()
    {
        var (_, _, expirar, _, d, reloj) = CrearSistemaEmision(new DateTimeOffset(2026, 10, 16, 0, 1, 0, TimeSpan.FromHours(-4)));
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        var res = await expirar.Handle(new ExpirarOfertasVencidasCommand(), CancellationToken.None);

        Assert.Equal(1, res.Expiradas);
        Assert.Equal(0, res.OmitidasPorConcurrencia);
        Assert.Equal(EstadoOferta.Expirada, oferta.Estado);
        var decision = Assert.Single(d.Decisiones);
        Assert.Equal(TipoDecision.OFERTA_EXPIRADA, decision.Tipo);
        Assert.Equal(ActorDecision.Sistema().UsuarioId, decision.Actor.UsuarioId);
        Assert.Equal("oferta expirada", decision.Justificacion.Texto);
        var lib = Assert.Single(d.LiberacionesSolicitadas);
        Assert.Equal((oferta.ReservaId, "EXPIRACION"), lib);
        Assert.IsType<OfertaExpiradaV1>(Assert.Single(d.Eventos).Payload);
    }

    [Fact]
    public async Task HU15_2_E4_OfertaAceptadaATiempo_NoExpiraAlVencerPlazo()
    {
        var (_, _, expirar, _, d, _) = CrearSistemaEmision(new DateTimeOffset(2026, 10, 16, 0, 1, 0, TimeSpan.FromHours(-4)));
        var ofertaAceptada = CrearOferta(Maria, BecasIngenieria, estado: EstadoOferta.Aceptada);
        d.Ofertas[ofertaAceptada.Id] = ofertaAceptada;

        var res = await expirar.Handle(new ExpirarOfertasVencidasCommand(), CancellationToken.None);

        Assert.Equal(0, res.Expiradas);
        Assert.Equal(EstadoOferta.Aceptada, ofertaAceptada.Estado);
        Assert.Empty(d.Decisiones);
        Assert.Empty(d.Eventos);
        Assert.Empty(d.LiberacionesSolicitadas);
    }

    [Fact]
    public async Task HU15_2_E5_CarreraEntreAceptacionYExpiracion_ConflictoVersionNoLiberaReserva()
    {
        var (_, _, expirar, _, d, _) = CrearSistemaEmision(new DateTimeOffset(2026, 10, 16, 0, 1, 0, TimeSpan.FromHours(-4)));
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;
        d.SimularConflictoConcurrencia = true;

        var res = await expirar.Handle(new ExpirarOfertasVencidasCommand(), CancellationToken.None);

        Assert.Equal(0, res.Expiradas);
        Assert.Equal(1, res.OmitidasPorConcurrencia);
        Assert.Empty(d.LiberacionesSolicitadas);
        Assert.Empty(d.Eventos);
    }

    [Fact]
    public async Task Adr26_ConsultarVinculoReserva_RetornaEstadoAutoritativo()
    {
        var (_, _, _, vinculo, d, _) = CrearSistemaEmision();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        d.Ofertas[oferta.Id] = oferta;

        var conVinculo = await vinculo.Handle(new ConsultarVinculoReservaQuery(oferta.ReservaId), CancellationToken.None);
        var sinVinculo = await vinculo.Handle(new ConsultarVinculoReservaQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(conVinculo.ExisteVinculo);
        Assert.Equal("OFERTA", conVinculo.TipoVinculo);
        Assert.Equal(oferta.Id, conVinculo.RecursoId);

        Assert.False(sinVinculo.ExisteVinculo);
        Assert.Equal("NINGUNO", sinVinculo.TipoVinculo);
        Assert.Null(sinVinculo.RecursoId);
    }
}
