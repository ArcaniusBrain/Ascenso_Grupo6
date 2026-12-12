using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias de aplicación para los 13 escenarios de HU-19.1, reglas adicionales y autorización (RF-19).
/// </summary>
public sealed class CalendarioDesembolsosHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 9, 15, 10, 0, 0, TimeSpan.FromHours(-4));
    private static readonly Guid ProgramaArte = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid ProgramaIngenieria = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid ProgramaSinConfig = Guid.Parse("cccccccc-3333-3333-3333-333333333333");
    private static readonly Guid UniversidadUcab = Guid.Parse("dddddddd-4444-4444-4444-444444444444");
    private static readonly Guid LuisId = Guid.Parse("11111111-aaaa-aaaa-aaaa-111111111111");
    private static readonly Guid MariaId = Guid.Parse("22222222-bbbb-bbbb-bbbb-222222222222");
    private static readonly Guid AdminFinanzasId = Guid.Parse("99999999-ffff-ffff-ffff-999999999999");

    private sealed class ConsultaReferenciasCalendarioEnMemoria : IConsultaReferenciasCalendario
    {
        private readonly Dictionary<Guid, ReferenciasCalendarioDto> _porPrograma = new()
        {
            [ProgramaArte] = new("Becas Arte", 1800m, ModalidadPago.Mensual, "Luis Pérez", "UCAB"),
            [ProgramaIngenieria] = new("Becas Ingeniería", 1200m, ModalidadPago.DirectoUniversidad, "María Gómez", "UCAB"),
            [ProgramaSinConfig] = new("Becas Nuevas", null, null, "María Gómez", "UCAB")
        };

        public Task<ReferenciasCalendarioDto?> ObtenerAsync(
            Guid programaId,
            Guid postulanteId,
            Guid? universidadId,
            CancellationToken ct = default) =>
            Task.FromResult(_porPrograma.GetValueOrDefault(programaId));
    }

    private static Beca CrearBeca(
        Guid postulanteId,
        Guid programaId,
        EstadoBeca estado = EstadoBeca.Activa,
        ModalidadPago modalidad = ModalidadPago.Mensual,
        decimal montoAprobado = 1800m,
        string periodo = "2026-2",
        IEnumerable<Desembolso>? desembolsos = null) =>
        new(
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            modalidad,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo(periodo), new Dinero(montoAprobado, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab,
            desembolsos: desembolsos);

    private static DefinirCalendarioDesembolsosHandler CrearDefinirHandler(
        Beca beca,
        UnidadTrabajoEnMemoria? uow = null) =>
        new(
            new BecaRepositoryEnMemoria(beca),
            new ConsultaReferenciasCalendarioEnMemoria(),
            uow ?? new UnidadTrabajoEnMemoria(),
            new RelojFijo(Ahora));

    private static ConsultarCalendarioDesembolsosHandler CrearConsultarHandler(
        Beca beca,
        Dictionary<Guid, string>? cedulas = null) =>
        new(
            new BecaRepositoryEnMemoria(beca),
            new ReferenciaPersonasEnMemoria(cedulas ?? new Dictionary<Guid, string> { [LuisId] = "V-20111222", [MariaId] = "V-20333444" }),
            new ConsultaReferenciasCalendarioEnMemoria());

    [Fact]
    public async Task HU19_1_E1_CalendarioMensualConMontoDelPeriodo()
    {
        var beca = CrearBeca(LuisId, ProgramaArte, EstadoBeca.Activa, ModalidadPago.Mensual, 1800m);
        var handler = CrearDefinirHandler(beca);
        var cuotas = Enumerable.Range(1, 6)
            .Select(i => new EntradaDesembolsoDto(new DateOnly(2026, 6 + i, 5), 300m))
            .ToArray();

        var dto = await handler.Handle(
            new DefinirCalendarioDesembolsosCommand(
                new ActorActual(AdminFinanzasId, "FINANZAS"),
                beca.Id,
                "2026-2",
                VersionEsperada: 0,
                cuotas),
            CancellationToken.None);

        Assert.Equal(6, dto.Desembolsos.Count);
        Assert.All(dto.Desembolsos, d =>
        {
            Assert.Equal(300m, d.Monto);
            Assert.Equal("Becario", d.Destinatario);
            Assert.Equal("Luis Pérez", d.DestinatarioNombre);
            Assert.Equal("Programado", d.Estado);
        });
        Assert.Equal(1800m, Assert.Single(dto.Tramos).TotalProgramado);
        Assert.Equal(1, dto.Version);
    }

    [Fact]
    public async Task HU19_1_E2_PagoDirectoALaUniversidadIgualALoAprobado()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Activa, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearDefinirHandler(beca);

        var dto = await handler.Handle(
            new DefinirCalendarioDesembolsosCommand(
                new ActorActual(AdminFinanzasId, "FINANZAS"),
                beca.Id,
                "2026-2",
                VersionEsperada: 0,
                [new EntradaDesembolsoDto(new DateOnly(2026, 9, 25), 1200m)]),
            CancellationToken.None);

        var desembolso = Assert.Single(dto.Desembolsos);
        Assert.Equal(1200m, desembolso.Monto);
        Assert.Equal("Universidad", desembolso.Destinatario);
        Assert.Equal("UCAB", desembolso.DestinatarioNombre);
    }

    [Fact]
    public async Task HU19_1_E3_BecaTodaviaOtorgada_NoPermiteDefinirCalendario()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Otorgada, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 9, 25), 1200m)]),
                CancellationToken.None));

        Assert.Equal("BECA_NO_ACTIVA", ex.Codigo);
        Assert.Equal("La beca de este becario aún no está Activa.", ex.Message);
    }

    [Fact]
    public async Task HU19_1_E4_BecarioVeSuPropioCalendario()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var beca = CrearBeca(
            LuisId,
            ProgramaArte,
            EstadoBeca.Activa,
            ModalidadPago.Mensual,
            1800m,
            desembolsos: [new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 10, 5), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario)]);
        var handler = CrearConsultarHandler(beca);

        var dto = await handler.Handle(
            new ConsultarCalendarioDesembolsosQuery(new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222"), beca.Id),
            CancellationToken.None);

        Assert.Equal(beca.Id, dto.BecaId);
        Assert.False(dto.PuedeEditar);
        var cuota = Assert.Single(dto.Desembolsos);
        Assert.Equal(new DateOnly(2026, 10, 5), cuota.FechaPrevista);
        Assert.Equal(300m, cuota.Monto);
    }

    [Fact]
    public async Task HU19_1_E5_SuperaLoAprobado_RechazaYNoGuarda()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Activa, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 9, 25), 1500m)]),
                CancellationToken.None));

        Assert.Equal("CALENDARIO_SUPERA_APROBADO", ex.Codigo);
        Assert.Equal("El total programado para 2026-2 (1.500) supera lo aprobado en la oferta (1.200).", ex.Message);
        Assert.Empty(beca.Desembolsos);
    }

    [Fact]
    public async Task HU19_1_E6_EdicionQueSuperaLoAprobado_ConservaCalendarioAnterior()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var beca = CrearBeca(
            MariaId,
            ProgramaIngenieria,
            EstadoBeca.Activa,
            ModalidadPago.DirectoUniversidad,
            1200m,
            desembolsos: [new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 25), new Dinero(1200m, "USD"), DestinatarioDesembolso.Universidad)]);
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [
                        new EntradaDesembolsoDto(new DateOnly(2026, 9, 25), 1200m),
                        new EntradaDesembolsoDto(new DateOnly(2026, 10, 25), 100m)
                    ]),
                CancellationToken.None));

        Assert.Equal("CALENDARIO_SUPERA_APROBADO", ex.Codigo);
        Assert.Single(beca.Desembolsos);
        Assert.Equal(1200m, beca.Desembolsos.Sum(d => d.Monto.Cantidad));
    }

    [Fact]
    public async Task HU19_1_E7_BecaSuspendidaNoPermiteEditarElCalendario()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Suspendida, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 1), 600m)]),
                CancellationToken.None));

        Assert.Equal("BECA_SUSPENDIDA", ex.Codigo);
        Assert.Equal("La beca está suspendida. Sus desembolsos están en pausa.", ex.Message);
    }

    [Fact]
    public async Task HU19_1_E8_BecaRevocadaNoPermiteEditarElCalendario()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Revocada, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 1), 600m)]),
                CancellationToken.None));

        Assert.Equal("BECA_REVOCADA", ex.Codigo);
        Assert.Contains("revocada", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HU19_1_E9_BecarioNoVeCalendarioDeOtroBecario()
    {
        var becaMaria = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Activa, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearConsultarHandler(becaMaria);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new ConsultarCalendarioDesembolsosQuery(new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222"), becaMaria.Id),
                CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", ex.Codigo);
    }

    [Fact]
    public async Task HU19_1_E10_ProgramaSinMontoNiModalidadDefinidos_BloqueaDefinicionYMarcaConsultaNoEditable()
    {
        var beca = CrearBeca(MariaId, ProgramaSinConfig, EstadoBeca.Activa, ModalidadPago.PorPeriodo, 1200m);
        var consultarHandler = CrearConsultarHandler(beca);

        var consulta = await consultarHandler.Handle(
            new ConsultarCalendarioDesembolsosQuery(new ActorActual(AdminFinanzasId, "FINANZAS"), beca.Id),
            CancellationToken.None);

        Assert.False(consulta.ProgramaConfigurado);
        Assert.False(consulta.PuedeEditar);
        Assert.Equal("El programa no tiene monto ni modalidad de pago definidos.", consulta.MotivoNoEditable);

        var definirHandler = CrearDefinirHandler(beca);
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            definirHandler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 1), 600m)]),
                CancellationToken.None));

        Assert.Equal("PROGRAMA_SIN_MONTO_NI_MODALIDAD", ex.Codigo);
        Assert.Equal("El programa no tiene monto ni modalidad de pago definidos.", ex.Message);
    }

    [Fact]
    public async Task HU19_1_E11_BecaConcluidaNoPermiteEditarElCalendario()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Concluida, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 1), 600m)]),
                CancellationToken.None));

        Assert.Equal("BECA_CONCLUIDA", ex.Codigo);
        Assert.Contains("concluida", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HU19_1_E12_EdicionSimultaneaDelMismoCalendario_RechazaPorVersionOConcurrencia()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Activa, ModalidadPago.DirectoUniversidad, 1200m);
        var handler = CrearDefinirHandler(beca);

        // Primera edición con versión 0 tiene éxito y sube la versión a 1.
        var primera = await handler.Handle(
            new DefinirCalendarioDesembolsosCommand(
                new ActorActual(AdminFinanzasId, "FINANZAS"),
                beca.Id,
                "2026-2",
                VersionEsperada: 0,
                [new EntradaDesembolsoDto(new DateOnly(2026, 9, 25), 1200m)]),
            CancellationToken.None);
        Assert.Equal(1, primera.Version);

        // Segunda edición concurrente con versión desactualizada (0) falla antes de sobrescribir.
        var exVersion = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(Guid.NewGuid(), "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    VersionEsperada: 0,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 10), 1200m)]),
                CancellationToken.None));
        Assert.Equal("CONCURRENCIA_CALENDARIO", exVersion.Codigo);

        // Conflicto en la unidad de trabajo también se traduce a CONCURRENCIA_CALENDARIO.
        var uowConflicto = new UnidadTrabajoEnMemoria { SimularConflicto = true };
        var handlerConflictoUow = CrearDefinirHandler(beca, uowConflicto);
        var exUow = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handlerConflictoUow.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    VersionEsperada: 1,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 10), 1200m)]),
                CancellationToken.None));
        Assert.Equal("CONCURRENCIA_CALENDARIO", exUow.Codigo);
    }

    [Fact]
    public async Task HU19_1_E13_BecaInactivaNoRecibeCalendarioDelPeriodoSiguiente()
    {
        var beca = CrearBeca(MariaId, ProgramaIngenieria, EstadoBeca.Inactiva, ModalidadPago.DirectoUniversidad, 1200m, "2027-1");
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2027-1",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2027, 2, 1), 1200m)]),
                CancellationToken.None));

        Assert.Equal("BECA_INACTIVA", ex.Codigo);
        Assert.Contains("inactiva", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public async Task MontoMenorOIgualACero_EsRechazado(decimal montoInvalido)
    {
        var beca = CrearBeca(LuisId, ProgramaArte, EstadoBeca.Activa, ModalidadPago.Mensual, 1800m);
        var handler = CrearDefinirHandler(beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS"),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 1), montoInvalido)]),
                CancellationToken.None));

        Assert.Equal("DESEMBOLSO_MONTO_INVALIDO", ex.Codigo);
    }

    [Fact]
    public async Task ConservacionDeDesembolsosEjecutados_MantienePagadoYConIncidenciaAlEditar()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var pagado = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 5), new Dinero(600m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Pagado);
        var programadoPrevio = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 10, 5), new Dinero(1200m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Programado);
        var beca = CrearBeca(LuisId, ProgramaArte, EstadoBeca.Activa, ModalidadPago.Mensual, 1800m, desembolsos: [pagado, programadoPrevio]);
        var handler = CrearDefinirHandler(beca);

        var dto = await handler.Handle(
            new DefinirCalendarioDesembolsosCommand(
                new ActorActual(AdminFinanzasId, "FINANZAS"),
                beca.Id,
                "2026-2",
                VersionEsperada: 0,
                [
                    new EntradaDesembolsoDto(new DateOnly(2026, 10, 5), 600m),
                    new EntradaDesembolsoDto(new DateOnly(2026, 11, 5), 600m)
                ]),
            CancellationToken.None);

        Assert.Equal(3, dto.Desembolsos.Count);
        Assert.Contains(dto.Desembolsos, d => d.Id == pagado.Id && d.Estado == "Pagado" && d.Monto == 600m);
        Assert.Equal(2, dto.Desembolsos.Count(d => d.Estado == "Programado"));
        Assert.Equal(1800m, Assert.Single(dto.Tramos).TotalProgramado);
    }

    [Fact]
    public async Task AlcanceFinanzasGlobalYPorProgramasAsignados_YBloqueoARolesSinPermiso()
    {
        var beca = CrearBeca(LuisId, ProgramaArte, EstadoBeca.Activa, ModalidadPago.Mensual, 1800m);
        var definirHandler = CrearDefinirHandler(beca);

        // Finanzas sin ProgramasAsignados -> alcance global permitido.
        var okGlobal = await definirHandler.Handle(
            new DefinirCalendarioDesembolsosCommand(
                new ActorActual(AdminFinanzasId, "FINANZAS", ProgramasAsignados: null),
                beca.Id,
                "2026-2",
                null,
                [new EntradaDesembolsoDto(new DateOnly(2026, 10, 5), 1800m)]),
            CancellationToken.None);
        Assert.Single(okGlobal.Desembolsos);

        // Finanzas con ProgramasAsignados que NO incluye el programa -> 403.
        var exFueraAlcance = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            definirHandler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(AdminFinanzasId, "FINANZAS", ProgramasAsignados: [ProgramaIngenieria]),
                    beca.Id,
                    "2026-2",
                    null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 10, 5), 1800m)]),
                CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exFueraAlcance.Codigo);

        // Roles COORDINADOR, BECARIO y EVALUADOR no pueden editar.
        foreach (var rol in new[] { "COORDINADOR", "BECARIO", "EVALUADOR" })
        {
            var exRol = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
                definirHandler.Handle(
                    new DefinirCalendarioDesembolsosCommand(
                        new ActorActual(Guid.NewGuid(), rol, ProgramasAsignados: [ProgramaArte]),
                        beca.Id,
                        "2026-2",
                        null,
                        [new EntradaDesembolsoDto(new DateOnly(2026, 10, 5), 1800m)]),
                    CancellationToken.None));
            Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exRol.Codigo);
        }
    }
}
