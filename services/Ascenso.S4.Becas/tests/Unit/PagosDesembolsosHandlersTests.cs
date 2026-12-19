using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias de aplicación cubriendo todos los escenarios de HU-20.1 (14 escenarios) y HU-20.2 (9 escenarios).
/// </summary>
public sealed class PagosDesembolsosHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 10, 1, 10, 0, 0, TimeSpan.FromHours(-4));
    private static readonly Guid ProgramaArte = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid ProgramaIngenieria = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid UniversidadUcab = Guid.Parse("dddddddd-4444-4444-4444-444444444444");
    private static readonly Guid LuisId = Guid.Parse("11111111-aaaa-aaaa-aaaa-111111111111");
    private static readonly Guid MariaId = Guid.Parse("22222222-bbbb-bbbb-bbbb-222222222222");
    private static readonly Guid PedroId = Guid.Parse("33333333-cccc-cccc-cccc-333333333333");
    private static readonly Guid RosaId = Guid.Parse("44444444-dddd-dddd-dddd-444444444444");
    private static readonly Guid JuanId = Guid.Parse("55555555-eeee-eeee-eeee-555555555555");
    private static readonly Guid AnaId = Guid.Parse("66666666-ffff-ffff-ffff-666666666666");
    private static readonly Guid FinanzasId = Guid.Parse("99999999-ffff-ffff-ffff-999999999999");

    private sealed class PresupuestoProgramaEnMemoria(
        Dictionary<Guid, EstadoPresupuestoProgramaDto>? estados = null) : IConsultaPresupuestoProgramaDesembolso
    {
        private readonly Dictionary<Guid, EstadoPresupuestoProgramaDto> _estados = estados ?? [];

        public Task<EstadoPresupuestoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(_estados.GetValueOrDefault(programaId));
    }

    private sealed class ConsultaReferenciasEnMemoria : IConsultaReferenciasCalendario
    {
        public Task<ReferenciasCalendarioDto?> ObtenerAsync(
            Guid programaId,
            Guid postulanteId,
            Guid? universidadId,
            CancellationToken ct = default)
        {
            var nombreBecario = postulanteId == LuisId ? "Luis Pérez" : "María Gómez";
            return Task.FromResult<ReferenciasCalendarioDto?>(
                new("Becas Programa", 1200m, ModalidadPago.Mensual, nombreBecario, "UCAB"));
        }
    }

    private static ActorActual ActorFinanzas(string nombre = "Laura Finanzas", IReadOnlyCollection<Guid>? programas = null) =>
        new(FinanzasId, "FINANZAS", programas, Nombre: nombre);

    private static (Beca Beca, Desembolso Desembolso) CrearBeca(
        Guid postulanteId,
        Guid programaId,
        EstadoBeca estado = EstadoBeca.Activa,
        ModalidadPago modalidad = ModalidadPago.Mensual,
        DestinatarioDesembolso destinatario = DestinatarioDesembolso.Becario,
        decimal montoAprobado = 1200m,
        decimal montoDesembolso = 300m,
        string periodo = "2026-2",
        bool exigeCompromiso = false,
        Compromiso? compromiso = null,
        EstadoDesembolso estadoDesembolso = EstadoDesembolso.Programado,
        IEnumerable<Pago>? pagosPrevios = null,
        IEnumerable<Desembolso>? desembolsosExtra = null)
    {
        var d1 = new Desembolso(
            Guid.NewGuid(),
            new CodigoPeriodo(periodo),
            new DateOnly(2026, 10, 1),
            new Dinero(montoDesembolso, "USD"),
            destinatario,
            estadoDesembolso,
            pagosPrevios);

        var todos = new List<Desembolso> { d1 };
        if (desembolsosExtra is not null)
        {
            todos.AddRange(desembolsosExtra);
        }

        var beca = new Beca(
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            modalidad,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo(periodo), new Dinero(montoAprobado, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab,
            exigeCompromiso: exigeCompromiso,
            compromiso: compromiso,
            desembolsos: todos);

        return (beca, d1);
    }

    [Fact]
    public async Task HU20_1_E1_PagoDirectoAlBecarioQuedaRegistradoPendienteDeConfirmar()
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte, montoAprobado: 1800m, montoDesembolso: 300m);
        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca) { Unidad = uow };
        var handler = new RegistrarPagoHandler(repo, uow, new RelojFijo(Ahora));

        var resp = await handler.Handle(
            new RegistrarPagoCommand(
                ActorFinanzas(),
                beca.Id,
                desembolso.Id,
                new DateOnly(2026, 10, 1),
                300m,
                "USD",
                "transferencia bancaria",
                "becario"),
            CancellationToken.None);

        Assert.Equal("Registrado", resp.Estado);
        Assert.Equal("Becario", resp.Destinatario);
        Assert.Equal(300m, resp.Monto);
        Assert.Equal(EstadoDesembolso.Programado, desembolso.Estado);
        var decision = Assert.Single(uow.Decisiones);
        Assert.Equal(TipoDecision.PAGO_REGISTRADO, decision.Tipo);
        Assert.Empty(uow.Eventos);
    }

    [Fact]
    public async Task HU20_1_E2_PagoUniversidadConfirmadoConCodigoValido()
    {
        var (beca, desembolso) = CrearBeca(
            MariaId,
            ProgramaIngenieria,
            modalidad: ModalidadPago.DirectoUniversidad,
            destinatario: DestinatarioDesembolso.Universidad,
            montoAprobado: 1200m,
            montoDesembolso: 1200m);

        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca) { Unidad = uow };
        var registrar = new RegistrarPagoHandler(repo, uow, new RelojFijo(Ahora));
        var reg = await registrar.Handle(
            new RegistrarPagoCommand(
                ActorFinanzas(),
                beca.Id,
                desembolso.Id,
                new DateOnly(2026, 10, 1),
                1200m,
                "USD",
                "transferencia bancaria",
                "universidad"),
            CancellationToken.None);

        var otp = new ValidadorOtpFalso();
        var presupuesto = new PresupuestoProgramaEnMemoria(
            new Dictionary<Guid, EstadoPresupuestoProgramaDto>
            {
                [ProgramaIngenieria] = new(50000m, 10000m, "USD")
            });
        var confirmar = new ConfirmarPagoHandler(repo, presupuesto, otp, uow, new RelojFijo(Ahora.AddMinutes(2)));

        var resp = await confirmar.Handle(
            new ConfirmarPagoCommand(
                ActorFinanzas(),
                beca.Id,
                desembolso.Id,
                reg.PagoId,
                Guid.NewGuid(),
                "123456",
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("CONFIRMADO", resp.Estado);
        Assert.Equal(EstadoDesembolso.Pagado, desembolso.Estado);
        Assert.Equal(1200m, beca.TotalDesembolsado);
        var llamadaOtp = Assert.Single(otp.Llamadas);
        Assert.Equal(TipoOperacionSensible.CONFIRMAR_PAGO, llamadaOtp.Operacion);
        Assert.Equal(desembolso.Id, llamadaOtp.RecursoId);

        var evento = Assert.Single(uow.Eventos);
        Assert.Equal("PagoConfirmado.v1", evento.EventType);
        var payload = Assert.IsType<PagoConfirmadoV1>(evento.Payload);
        Assert.Equal("Universidad", payload.Destinatario);
        // RF-34: periodo del desembolso para el reporte institucional (HU-34.1).
        Assert.Equal(desembolso.Periodo.Valor, payload.CodigoPeriodo);
    }

    [Fact]
    public async Task HU20_1_E3_SuperaLoAprobadoEnOfertaParaElPeriodo()
    {
        var pagoPrevio = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 9, 15), new Dinero(1200m, "USD"),
            "transferencia", DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora.AddDays(-5),
            EstadoPago.Confirmado, FinanzasId, "Laura", Ahora.AddDays(-5));
        var desembolsoPrevio = new Desembolso(
            Guid.NewGuid(), new CodigoPeriodo("2026-2"), new DateOnly(2026, 9, 15),
            new Dinero(1200m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Pagado, [pagoPrevio]);

        var (beca, desembolso2) = CrearBeca(
            MariaId, ProgramaArte, montoAprobado: 1200m, montoDesembolso: 100m, desembolsosExtra: [desembolsoPrevio]);
        var uow = new UnidadTrabajoEnMemoria();
        var handler = new RegistrarPagoHandler(new BecaRepositoryEnMemoria(beca), uow, new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new RegistrarPagoCommand(
                    ActorFinanzas(), beca.Id, desembolso2.Id, new DateOnly(2026, 10, 1), 100m, "USD", "transferencia", "becario"),
                CancellationToken.None));

        Assert.Equal("PAGO_SUPERA_APROBADO", ex.Codigo);
        Assert.Equal("Este desembolso supera lo aprobado en la oferta para 2026-2 (1.200).", ex.Message);
    }

    [Fact]
    public async Task HU20_1_E4_Y_E12_CodigoReutilizadoOExpiradoEsRechazadoConMensajeLiteral()
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte);
        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca);
        var pago = await new RegistrarPagoHandler(repo, uow, new RelojFijo(Ahora)).Handle(
            new RegistrarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"),
            CancellationToken.None);

        var otpInvalido = new ValidadorOtpFalso { Respuesta = ValidadorOtpFalso.Resultado.Invalido };
        var confirmar = new ConfirmarPagoHandler(repo, new PresupuestoProgramaEnMemoria(), otpInvalido, uow, new RelojFijo(Ahora.AddMinutes(16)));

        // E4 (código 482913 ya usado) y E12 (16 minutos desde su envío)
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmar.Handle(
                new ConfirmarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, pago.PagoId, Guid.NewGuid(), "482913", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal(ErroresOtp.CodigoInvalido, ex.Codigo);
        Assert.Equal("El código no es válido. No se confirmó el desembolso.", ex.Message);
        Assert.Equal(EstadoDesembolso.Programado, desembolso.Estado);
    }

    [Fact]
    public async Task HU20_1_E5_ExcedePresupuestoAprobadoDelProgramaAntesDeConsumirOtp()
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte, montoAprobado: 1000m, montoDesembolso: 800m);
        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca);
        var pago = await new RegistrarPagoHandler(repo, uow, new RelojFijo(Ahora)).Handle(
            new RegistrarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, new DateOnly(2026, 10, 1), 800m, "USD", "transferencia", "becario"),
            CancellationToken.None);

        var otp = new ValidadorOtpFalso();
        var presupuesto = new PresupuestoProgramaEnMemoria(
            new Dictionary<Guid, EstadoPresupuestoProgramaDto>
            {
                [ProgramaArte] = new(50000m, 49500m, "USD")
            });
        var confirmar = new ConfirmarPagoHandler(repo, presupuesto, otp, uow, new RelojFijo(Ahora.AddMinutes(1)));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmar.Handle(
                new ConfirmarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, pago.PagoId, Guid.NewGuid(), "999999", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal("EXCEDE_PRESUPUESTO_PROGRAMA", ex.Codigo);
        Assert.Equal("El desembolso excede el presupuesto aprobado del programa.", ex.Message);
        Assert.Empty(otp.Llamadas);
    }

    [Fact]
    public async Task HU20_1_E6_RevocacionConcurrenteImpideConfirmarElDesembolso()
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte);
        var pago = beca.RegistrarPago(
            desembolso.Id, new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora);

        var becaActualizadaRevocada = new Beca(
            beca.Id, beca.PostulanteId, beca.ProgramaId, beca.OfertaId, EstadoBeca.Revocada,
            beca.Alcance, beca.Modalidad, beca.Tramos);
        // Al primer Get está Activa; simulamos conflicto de versión cuando otro actor revocó primero.
        var uow = new UnidadTrabajoEnMemoria { SimularConflicto = true };
        var confirmar = new ConfirmarPagoHandler(
            new RepoQueCambiaEnSegundaLectura(beca, becaActualizadaRevocada),
            new PresupuestoProgramaEnMemoria(),
            new ValidadorOtpFalso(),
            uow,
            new RelojFijo(Ahora.AddMinutes(1)));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmar.Handle(
                new ConfirmarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, pago.Id, Guid.NewGuid(), "111222", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal("BECA_REVOCADA", ex.Codigo);
        Assert.Equal("La beca fue revocada. No se puede confirmar el desembolso.", ex.Message);
    }

    [Fact]
    public async Task HU20_1_E7_ConfirmacionDobleSimultaneaSoloPermiteUnGanador()
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte);
        var pago = beca.RegistrarPago(
            desembolso.Id, new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora);

        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca) { Unidad = uow };
        var confirmar = new ConfirmarPagoHandler(repo, new PresupuestoProgramaEnMemoria(), new ValidadorOtpFalso(), uow, new RelojFijo(Ahora.AddMinutes(1)));

        var primero = await confirmar.Handle(
            new ConfirmarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, pago.Id, Guid.NewGuid(), "111222", Guid.NewGuid()),
            CancellationToken.None);
        Assert.Equal("CONFIRMADO", primero.Estado);

        var exSegundo = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmar.Handle(
                new ConfirmarPagoCommand(ActorFinanzas("Segundo Admin"), beca.Id, desembolso.Id, pago.Id, Guid.NewGuid(), "333444", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal("DESEMBOLSO_YA_CONFIRMADO", exSegundo.Codigo);
        Assert.Equal("Este desembolso ya fue confirmado.", exSegundo.Message);
        Assert.Single(uow.Eventos);
    }

    [Fact]
    public async Task HU20_1_E8_CompromisoExigidoNoFirmadoImpideRegistrar()
    {
        var (beca, desembolso) = CrearBeca(
            MariaId, ProgramaIngenieria, estado: EstadoBeca.Otorgada, exigeCompromiso: true, compromiso: null);
        var handler = new RegistrarPagoHandler(new BecaRepositoryEnMemoria(beca), new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new RegistrarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"),
                CancellationToken.None));

        Assert.Equal("COMPROMISO_PENDIENTE", ex.Codigo);
        Assert.Equal("El becario no ha firmado el compromiso que exige el programa.", ex.Message);
    }

    [Fact]
    public async Task HU20_1_E9_Y_Autorizacion_UnBecarioNoVeLosDesembolsosDeOtroYFinanzasExigeAlcance()
    {
        var (becaMaria, desembolsoMaria) = CrearBeca(MariaId, ProgramaIngenieria);
        var personas = new ReferenciaPersonasEnMemoria(new Dictionary<Guid, string>
        {
            [LuisId] = "V-20111222",
            [MariaId] = "V-20333444"
        });
        var consultar = new ConsultarCalendarioDesembolsosHandler(
            new BecaRepositoryEnMemoria(becaMaria),
            personas,
            new ConsultaReferenciasEnMemoria());

        var luis = new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222");
        var exBecarioAjeno = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            consultar.Handle(new ConsultarCalendarioDesembolsosQuery(luis, becaMaria.Id), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exBecarioAjeno.Codigo);

        var registrar = new RegistrarPagoHandler(new BecaRepositoryEnMemoria(becaMaria), new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));
        var finanzasOtroPrograma = ActorFinanzas("Finanzas Limitado", [ProgramaArte]);
        var exFinanzasSinAlcance = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            registrar.Handle(
                new RegistrarPagoCommand(finanzasOtroPrograma, becaMaria.Id, desembolsoMaria.Id, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"),
                CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exFinanzasSinAlcance.Codigo);
    }

    [Fact]
    public async Task HU20_1_E10_FaltaMetodoDelDesembolsoMuestraLiteral()
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte);
        var handler = new RegistrarPagoHandler(new BecaRepositoryEnMemoria(beca), new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new RegistrarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, new DateOnly(2026, 10, 1), 300m, "USD", "", "becario"),
                CancellationToken.None));

        Assert.Equal("METODO_DESEMBOLSO_OBLIGATORIO", ex.Codigo);
        Assert.Equal("Indica el método del desembolso.", ex.Message);
    }

    [Fact]
    public async Task HU20_1_E11_Y_E14_BecaSuspendidaOBecaInactivaImpidenConfirmar()
    {
        var (becaPedro, desPedro) = CrearBeca(PedroId, ProgramaArte, estado: EstadoBeca.Suspendida);
        var pagoPedro = new Pago(Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia", DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora);
        var (becaPedroConPago, dPedro2) = CrearBeca(PedroId, ProgramaArte, estado: EstadoBeca.Suspendida, pagosPrevios: [pagoPedro]);

        var confirmarPedro = new ConfirmarPagoHandler(
            new BecaRepositoryEnMemoria(becaPedroConPago),
            new PresupuestoProgramaEnMemoria(),
            new ValidadorOtpFalso(),
            new UnidadTrabajoEnMemoria(),
            new RelojFijo(Ahora));

        var exSusp = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmarPedro.Handle(
                new ConfirmarPagoCommand(ActorFinanzas(), becaPedroConPago.Id, dPedro2.Id, pagoPedro.Id, Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("BECA_SUSPENDIDA", exSusp.Codigo);
        Assert.Equal("La beca está suspendida. Sus desembolsos están en pausa.", exSusp.Message);

        var pagoRosa = new Pago(Guid.NewGuid(), new DateOnly(2027, 2, 1), new Dinero(300m, "USD"), "transferencia", DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora);
        var (becaRosa, dRosa) = CrearBeca(RosaId, ProgramaArte, estado: EstadoBeca.Inactiva, periodo: "2027-1", pagosPrevios: [pagoRosa]);
        var confirmarRosa = new ConfirmarPagoHandler(
            new BecaRepositoryEnMemoria(becaRosa),
            new PresupuestoProgramaEnMemoria(),
            new ValidadorOtpFalso(),
            new UnidadTrabajoEnMemoria(),
            new RelojFijo(Ahora));

        var exInac = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmarRosa.Handle(
                new ConfirmarPagoCommand(ActorFinanzas(), becaRosa.Id, dRosa.Id, pagoRosa.Id, Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("BECA_INACTIVA", exInac.Codigo);
    }

    [Fact]
    public async Task HU20_1_E13_TercerIntentoFallidoBloqueaPorUnaHora()
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte);
        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca);
        var pago = await new RegistrarPagoHandler(repo, uow, new RelojFijo(Ahora)).Handle(
            new RegistrarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"),
            CancellationToken.None);

        var otpBloqueado = new ValidadorOtpFalso { Respuesta = ValidadorOtpFalso.Resultado.Bloqueado };
        var confirmar = new ConfirmarPagoHandler(repo, new PresupuestoProgramaEnMemoria(), otpBloqueado, uow, new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmar.Handle(
                new ConfirmarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, pago.PagoId, Guid.NewGuid(), "000000", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal(ErroresOtp.CodigoBloqueado, ex.Codigo);
        Assert.Contains("1 hora", ex.Message);
        Assert.Equal(EstadoDesembolso.Programado, desembolso.Estado);
    }

    [Fact]
    public async Task HU20_1_ReglaDestinatario_DebeCoincidirConModalidadDelCalendario()
    {
        var (beca, desembolso) = CrearBeca(
            MariaId,
            ProgramaIngenieria,
            modalidad: ModalidadPago.DirectoUniversidad,
            destinatario: DestinatarioDesembolso.Universidad);
        var handler = new RegistrarPagoHandler(new BecaRepositoryEnMemoria(beca), new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new RegistrarPagoCommand(ActorFinanzas(), beca.Id, desembolso.Id, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"),
                CancellationToken.None));

        Assert.Equal("DESTINATARIO_NO_COINCIDE_MODALIDAD", ex.Codigo);
    }

    [Fact]
    public async Task HU20_2_E1_E4_Y_E7_MarcarIncidenciaConTipoObligatorioYSinDobleMarca()
    {
        var pagoConfirmado = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura Finanzas", Ahora,
            EstadoPago.Confirmado, FinanzasId, "Laura Finanzas", Ahora);
        var (beca, desembolso) = CrearBeca(
            LuisId, ProgramaArte, estadoDesembolso: EstadoDesembolso.Pagado, pagosPrevios: [pagoConfirmado]);
        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca) { Unidad = uow };
        var marcar = new MarcarIncidenciaDesembolsoHandler(repo, uow, new RelojFijo(Ahora.AddDays(1)));

        // E7: sin indicar tipo
        var exTipo = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            marcar.Handle(new MarcarIncidenciaDesembolsoCommand(ActorFinanzas("Laura Finanzas"), desembolso.Id, null, Guid.NewGuid()), CancellationToken.None));
        Assert.Equal("TIPO_INCIDENCIA_OBLIGATORIO", exTipo.Codigo);
        Assert.Equal("Indica si el desembolso fue fallido o devuelto.", exTipo.Message);

        // E1: marcar como fallido
        var resp = await marcar.Handle(
            new MarcarIncidenciaDesembolsoCommand(ActorFinanzas("Laura Finanzas"), desembolso.Id, "FALLIDO", Guid.NewGuid()),
            CancellationToken.None);
        Assert.Equal("FALLIDO", resp.Estado);
        Assert.Equal("Laura Finanzas", resp.AutorNombre);
        Assert.Equal(EstadoDesembolso.ConIncidencia, desembolso.Estado);
        Assert.Equal(0m, beca.TotalDesembolsado);
        Assert.Contains(uow.Eventos, e => e.EventType == "PagoFallido.v1");

        // E4: doble marca rechaza y conserva autor original
        var exDoble = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            marcar.Handle(
                new MarcarIncidenciaDesembolsoCommand(ActorFinanzas("Otro Admin"), desembolso.Id, "DEVUELTO", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("DESEMBOLSO_YA_MARCADO_INCIDENCIA", exDoble.Codigo);
        Assert.Equal("Este desembolso ya está marcado como fallido o devuelto.", exDoble.Message);
        Assert.Equal("Laura Finanzas", pagoConfirmado.IncidenciaRegistradaPorNombre);
        Assert.Equal(Ahora.AddDays(1), pagoConfirmado.IncidenciaRegistradaEnUtc);
    }

    [Fact]
    public async Task HU20_2_E2_E3_Y_E9_ResolverDesembolsoConNuevoPagoDescripcionYValidacionOtp()
    {
        var pagoFallido = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura Finanzas", Ahora,
            EstadoPago.Fallido, FinanzasId, "Laura Finanzas", Ahora,
            TipoIncidenciaPago.Fallido, FinanzasId, "Laura Finanzas", Ahora.AddDays(1));
        var (beca, desembolso) = CrearBeca(
            LuisId, ProgramaArte, estadoDesembolso: EstadoDesembolso.ConIncidencia, pagosPrevios: [pagoFallido]);

        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca) { Unidad = uow };

        // E3: sin descripción
        var resolverOtpOk = new ResolverDesembolsoHandler(
            repo, new PresupuestoProgramaEnMemoria(), new ValidadorOtpFalso(), uow, new RelojFijo(Ahora.AddDays(2)));
        var exDesc = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            resolverOtpOk.Handle(
                new ResolverDesembolsoCommand(
                    ActorFinanzas("Carlos Finanzas"), desembolso.Id, "", new DateOnly(2026, 10, 3), 300m, "USD",
                    "transferencia", "becario", Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("DESCRIPCION_RESOLUCION_OBLIGATORIA", exDesc.Codigo);
        Assert.Equal("Describe cómo se resolvió el desembolso.", exDesc.Message);

        // E9: código inválido al confirmar la resolución mantiene la marca de incidencia
        var otpInvalido = new ValidadorOtpFalso { Respuesta = ValidadorOtpFalso.Resultado.Invalido };
        var resolverOtpMal = new ResolverDesembolsoHandler(
            repo, new PresupuestoProgramaEnMemoria(), otpInvalido, uow, new RelojFijo(Ahora.AddDays(2)));
        var exOtp = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            resolverOtpMal.Handle(
                new ResolverDesembolsoCommand(
                    ActorFinanzas("Carlos Finanzas"), desembolso.Id, "Se corrigió la cuenta y se transfirió de nuevo",
                    new DateOnly(2026, 10, 3), 300m, "USD", "transferencia", "becario", Guid.NewGuid(), "000000", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("El código no es válido. No se confirmó el desembolso.", exOtp.Message);
        Assert.Equal(EstadoDesembolso.ConIncidencia, desembolso.Estado);

        // E2: resolución confirmada con código válido
        var resp = await resolverOtpOk.Handle(
            new ResolverDesembolsoCommand(
                ActorFinanzas("Carlos Finanzas"), desembolso.Id, "Se corrigió la cuenta y se transfirió de nuevo",
                new DateOnly(2026, 10, 3), 300m, "USD", "transferencia bancaria", "becario", Guid.NewGuid(), "654321", Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("PAGADO", resp.Estado);
        Assert.Equal("Se corrigió la cuenta y se transfirió de nuevo", resp.DescripcionResolucion);
        Assert.Equal("Carlos Finanzas", resp.AutorNombre);
        Assert.Equal(EstadoDesembolso.Pagado, desembolso.Estado);
        Assert.Equal(300m, beca.TotalDesembolsado);
        Assert.Contains(uow.Eventos, e => e.EventType == "PagoConfirmado.v1");
        // RF-34: el pago nuevo lleva el periodo del desembolso (HU-34.1).
        var resuelto = Assert.IsType<PagoConfirmadoV1>(uow.Eventos.Last(e => e.EventType == "PagoConfirmado.v1").Payload);
        Assert.Equal(desembolso.Periodo.Valor, resuelto.CodigoPeriodo);
    }

    [Fact]
    public async Task HU20_2_E5_ResolucionQueSuperaLoAprobadoEnLaOfertaEsRechazada()
    {
        var pagoSano = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 9, 15), new Dinero(900m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora.AddDays(-10),
            EstadoPago.Confirmado, FinanzasId, "Laura", Ahora.AddDays(-10));
        var d1 = new Desembolso(
            Guid.NewGuid(), new CodigoPeriodo("2026-2"), new DateOnly(2026, 9, 15),
            new Dinero(900m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Pagado, [pagoSano]);

        var pagoFallido = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora,
            EstadoPago.Fallido, FinanzasId, "Laura", Ahora, TipoIncidenciaPago.Fallido, FinanzasId, "Laura", Ahora);

        var (beca, d2) = CrearBeca(
            MariaId, ProgramaArte, montoAprobado: 1200m, montoDesembolso: 300m,
            estadoDesembolso: EstadoDesembolso.ConIncidencia, pagosPrevios: [pagoFallido], desembolsosExtra: [d1]);

        var otp = new ValidadorOtpFalso();
        var resolver = new ResolverDesembolsoHandler(
            new BecaRepositoryEnMemoria(beca), new PresupuestoProgramaEnMemoria(), otp, new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));

        // Intentar resolver con 400 cuando ya hay 900 confirmados y tope 1200 -> 1300 > 1200.
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            resolver.Handle(
                new ResolverDesembolsoCommand(
                    ActorFinanzas(), d2.Id, "Nuevo pago ajustado", new DateOnly(2026, 10, 5), 400m, "USD",
                    "transferencia", "becario", Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal("PAGO_SUPERA_APROBADO", ex.Codigo);
        Assert.Equal("Este desembolso supera lo aprobado en la oferta para 2026-2 (1.200).", ex.Message);
        Assert.Empty(otp.Llamadas);
    }

    [Theory]
    [InlineData(EstadoBeca.Revocada, "BECA_REVOCADA", "La beca fue revocada. No se puede confirmar el desembolso.")]
    [InlineData(EstadoBeca.Concluida, "BECA_CONCLUIDA", "La beca está concluida. No recibe más desembolsos.")]
    public async Task HU20_2_E6_Y_E8_BecaRevocadaOConcluidaImpidenResolver(
        EstadoBeca estado,
        string codigoEsperado,
        string mensajeEsperado)
    {
        var pagoDevuelto = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora,
            EstadoPago.Devuelto, FinanzasId, "Laura", Ahora,
            TipoIncidenciaPago.Devuelto, FinanzasId, "Laura", Ahora.AddDays(1));
        var (beca, desembolso) = CrearBeca(
            estado == EstadoBeca.Revocada ? JuanId : AnaId,
            ProgramaArte,
            estado: estado,
            estadoDesembolso: EstadoDesembolso.ConIncidencia,
            pagosPrevios: [pagoDevuelto]);

        var otp = new ValidadorOtpFalso();
        var resolver = new ResolverDesembolsoHandler(
            new BecaRepositoryEnMemoria(beca), new PresupuestoProgramaEnMemoria(), otp, new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            resolver.Handle(
                new ResolverDesembolsoCommand(
                    ActorFinanzas(), desembolso.Id, "Reintento de transferencia", new DateOnly(2026, 10, 5), 300m, "USD",
                    "transferencia", "becario", Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal(codigoEsperado, ex.Codigo);
        Assert.Equal(mensajeEsperado, ex.Message);
        Assert.Empty(otp.Llamadas);
    }

    [Fact]
    public async Task HU20_2_MarcarComoDevuelto_EmitePagoDevueltoV1YDecisionPagoDevuelto()
    {
        var pagoConfirmado = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura Finanzas", Ahora,
            EstadoPago.Confirmado, FinanzasId, "Laura Finanzas", Ahora);
        var (beca, desembolso) = CrearBeca(
            LuisId, ProgramaArte, estadoDesembolso: EstadoDesembolso.Pagado, pagosPrevios: [pagoConfirmado]);
        var uow = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca) { Unidad = uow };
        var marcar = new MarcarIncidenciaDesembolsoHandler(repo, uow, new RelojFijo(Ahora.AddDays(1)));

        var resp = await marcar.Handle(
            new MarcarIncidenciaDesembolsoCommand(ActorFinanzas("Laura Finanzas"), desembolso.Id, "DEVUELTO", Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("DEVUELTO", resp.Estado);
        Assert.Equal(EstadoPago.Devuelto, pagoConfirmado.Estado);
        Assert.Equal(EstadoDesembolso.ConIncidencia, desembolso.Estado);
        Assert.Equal(0m, beca.TotalDesembolsado);

        var decision = Assert.Single(uow.Decisiones);
        Assert.Equal(TipoDecision.PAGO_DEVUELTO, decision.Tipo);
        var evento = Assert.Single(uow.Eventos);
        Assert.Equal("PagoDevuelto.v1", evento.EventType);
        var payload = Assert.IsType<PagoDevueltoV1>(evento.Payload);
        Assert.Equal(pagoConfirmado.Id, payload.PagoId);
        Assert.Equal(desembolso.Periodo.Valor, payload.CodigoPeriodo);
    }

    [Theory]
    [InlineData("COORDINADOR")]
    [InlineData("BECARIO")]
    public async Task HU20_1_RolNoFinancieroNoPuedeRegistrarNiConfirmarPagos(string rol)
    {
        var (beca, desembolso) = CrearBeca(LuisId, ProgramaArte);
        var pago = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura Finanzas", Ahora);
        var (becaConPago, desembolsoConPago) = CrearBeca(LuisId, ProgramaArte, pagosPrevios: [pago]);

        var actor = new ActorActual(Guid.NewGuid(), rol, [ProgramaArte], Cedula: "V-20111222");
        var registrar = new RegistrarPagoHandler(new BecaRepositoryEnMemoria(beca), new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));
        var exReg = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            registrar.Handle(
                new RegistrarPagoCommand(actor, beca.Id, desembolso.Id, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"),
                CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exReg.Codigo);

        var otp = new ValidadorOtpFalso();
        var confirmar = new ConfirmarPagoHandler(
            new BecaRepositoryEnMemoria(becaConPago),
            new PresupuestoProgramaEnMemoria(),
            otp,
            new UnidadTrabajoEnMemoria(),
            new RelojFijo(Ahora));
        var exConf = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmar.Handle(
                new ConfirmarPagoCommand(actor, becaConPago.Id, desembolsoConPago.Id, pago.Id, Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exConf.Codigo);
        Assert.Empty(otp.Llamadas);
    }

    [Theory]
    [InlineData(EstadoBeca.Suspendida, "BECA_SUSPENDIDA", "La beca está suspendida. Sus desembolsos están en pausa.")]
    [InlineData(EstadoBeca.Inactiva, "BECA_INACTIVA", "La beca está inactiva y no recibe dinero en ese periodo.")]
    public async Task HU20_2_BecaSuspendidaOInactivaImpidenResolverSinConsumirOtp(
        EstadoBeca estado,
        string codigoEsperado,
        string mensajeEsperado)
    {
        var pagoFallido = new Pago(
            Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), "transferencia",
            DestinatarioDesembolso.Becario, FinanzasId, "Laura", Ahora,
            EstadoPago.Fallido, FinanzasId, "Laura", Ahora,
            TipoIncidenciaPago.Fallido, FinanzasId, "Laura", Ahora.AddDays(1));
        var (beca, desembolso) = CrearBeca(
            estado == EstadoBeca.Suspendida ? PedroId : RosaId,
            ProgramaArte,
            estado: estado,
            estadoDesembolso: EstadoDesembolso.ConIncidencia,
            pagosPrevios: [pagoFallido]);

        var otp = new ValidadorOtpFalso();
        var resolver = new ResolverDesembolsoHandler(
            new BecaRepositoryEnMemoria(beca), new PresupuestoProgramaEnMemoria(), otp, new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            resolver.Handle(
                new ResolverDesembolsoCommand(
                    ActorFinanzas(), desembolso.Id, "Reintento de transferencia", new DateOnly(2026, 10, 5), 300m, "USD",
                    "transferencia", "becario", Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal(codigoEsperado, ex.Codigo);
        Assert.Equal(mensajeEsperado, ex.Message);
        Assert.Empty(otp.Llamadas);
    }

    private sealed class RepoQueCambiaEnSegundaLectura(Beca primera, Beca segunda) : IBecaRepository
    {
        private int _lecturas;

        public Task<Beca?> ObtenerPorIdAsync(Guid becaId, CancellationToken ct = default)
        {
            _lecturas++;
            return Task.FromResult<Beca?>(_lecturas == 1 ? primera : segunda);
        }

        public Task<Beca?> ObtenerPorDesembolsoIdAsync(Guid desembolsoId, CancellationToken ct = default) =>
            Task.FromResult<Beca?>(null);

        public Task<Beca?> ObtenerPorReservaRenovacionAsync(Guid reservaId, CancellationToken ct = default) =>
            Task.FromResult<Beca?>(null);

        public Task<IReadOnlyList<Guid>> ListarIdsConRevisionAlcanzadaAsync(DateOnly hoyCaracas, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<bool> ExisteRevocacionConOperacionAsync(Guid becaId, Guid operationId, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<bool> ExisteDecisionConOperacionAsync(TipoDecision tipo, TipoSujeto tipoSujeto, Guid sujetoId, Guid operationId, CancellationToken ct = default) =>
            Task.FromResult(false);
    }
}
