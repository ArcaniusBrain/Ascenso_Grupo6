using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias de dominio para Compromiso y Beca.FirmarCompromiso (RF-17, HU-17.2, DDD §11b).
/// </summary>
public sealed class CompromisoBecaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 9, 20, 14, 30, 0, TimeSpan.Zero);

    private static Beca CrearBeca(
        bool exigeCompromiso = true,
        EstadoBeca estado = EstadoBeca.Otorgada,
        Compromiso? compromiso = null)
    {
        var becaId = Guid.NewGuid();
        var tramo = new TramoBeca(
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            OrigenTramo.Oferta);

        return new Beca(
            becaId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            ModalidadPago.PorPeriodo,
            [tramo],
            universidadId: Guid.NewGuid(),
            exigeCompromiso: exigeCompromiso,
            compromiso: compromiso);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Compromiso_CondicionesVacias_RechazaConErrorDeDominio(string condiciones)
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => new Compromiso(condiciones, Ahora));

        Assert.Equal("COMPROMISO_CONDICIONES_NO_DEFINIDAS", ex.Codigo);
        Assert.Equal(MensajesBeca.CompromisoCondicionesNoDefinidas, ex.Message);
    }

    [Fact]
    public void Compromiso_CondicionesValidas_RecortaEspaciosYConservaFecha()
    {
        var compromiso = new Compromiso("  Asistir a mentorías y mantener dedicación exclusiva.  ", Ahora);

        Assert.Equal("Asistir a mentorías y mantener dedicación exclusiva.", compromiso.Condiciones);
        Assert.Equal(Ahora, compromiso.FirmadoEnUtc);
    }

    [Fact]
    public void Compromiso_CondicionesSuperan4000Caracteres_RechazaConErrorDeDominio()
    {
        var textoExcedido = new string('a', Compromiso.LongitudMaximaCondiciones + 1);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => new Compromiso(textoExcedido, Ahora));

        Assert.Equal("COMPROMISO_CONDICIONES_EXCEDIDAS", ex.Codigo);
    }

    [Fact]
    public void ConstructorBeca_CompromisoNoNuloCuandoNoExigeCompromiso_RechazaConErrorDeDominio()
    {
        var compromiso = new Compromiso("Condiciones", Ahora);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            CrearBeca(exigeCompromiso: false, estado: EstadoBeca.Activa, compromiso: compromiso));

        Assert.Equal("PROGRAMA_NO_EXIGE_COMPROMISO", ex.Codigo);
        Assert.Equal(MensajesBeca.ProgramaNoExigeCompromiso, ex.Message);
    }

    [Fact]
    public void FirmarCompromiso_BecaOtorgadaQueExigeCompromiso_ActivaBecaIncrementaVersionYRegistraEventos()
    {
        var beca = CrearBeca(exigeCompromiso: true, estado: EstadoBeca.Otorgada);
        Assert.True(beca.CompromisoPendiente);

        beca.FirmarCompromiso("Acepto el reglamento de becas y el servicio comunitario.", Ahora);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.False(beca.CompromisoPendiente);
        Assert.Equal(1, beca.Version);
        Assert.NotNull(beca.Compromiso);
        Assert.Equal("Acepto el reglamento de becas y el servicio comunitario.", beca.Compromiso!.Condiciones);
        Assert.Equal(Ahora, beca.Compromiso.FirmadoEnUtc);

        Assert.Collection(
            beca.EventosPendientes,
            e =>
            {
                var firmado = Assert.IsType<CompromisoFirmado>(e);
                Assert.Equal(beca.Id, firmado.BecaId);
                Assert.Equal(Ahora, firmado.Fecha);
            },
            e =>
            {
                var activada = Assert.IsType<BecaActivada>(e);
                Assert.Equal(beca.Id, activada.BecaId);
                Assert.Equal(beca.PostulanteId, activada.PostulanteId);
                Assert.Equal(beca.ProgramaId, activada.ProgramaId);
                Assert.Equal("2026-2", activada.CodigoPeriodo);
                Assert.Equal(Ahora, activada.Fecha);
            });
    }

    [Fact]
    public void FirmarCompromiso_ProgramaNoExigeCompromiso_FallaSinMutarEstado()
    {
        var beca = CrearBeca(exigeCompromiso: false, estado: EstadoBeca.Activa);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.FirmarCompromiso("Texto irrelevante", Ahora));

        Assert.Equal("PROGRAMA_NO_EXIGE_COMPROMISO", ex.Codigo);
        Assert.Equal(MensajesBeca.ProgramaNoExigeCompromiso, ex.Message);
        Assert.Null(beca.Compromiso);
        Assert.Equal(0, beca.Version);
    }

    [Fact]
    public void FirmarCompromiso_DobleFirma_FallaConCompromisoYaFirmado()
    {
        var beca = CrearBeca(exigeCompromiso: true, estado: EstadoBeca.Otorgada);
        beca.FirmarCompromiso("Condiciones iniciales", Ahora);
        beca.LimpiarEventos();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.FirmarCompromiso("Condiciones iniciales", Ahora.AddMinutes(5)));

        Assert.Equal("COMPROMISO_YA_FIRMADO", ex.Codigo);
        Assert.Equal(MensajesBeca.CompromisoYaFirmado, ex.Message);
        Assert.Equal(1, beca.Version);
        Assert.Empty(beca.EventosPendientes);
    }

    [Theory]
    [InlineData(EstadoBeca.Revocada)]
    [InlineData(EstadoBeca.Suspendida)]
    [InlineData(EstadoBeca.Concluida)]
    public void FirmarCompromiso_BecaNoOtorgada_RechazaConEstadoActual(EstadoBeca estado)
    {
        var beca = CrearBeca(exigeCompromiso: true, estado: estado, compromiso: null);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.FirmarCompromiso("Condiciones", Ahora));

        Assert.Equal("COMPROMISO_BECA_NO_OTORGADA", ex.Codigo);
        Assert.Equal(MensajesBeca.CompromisoBecaNoOtorgada(estado), ex.Message);
        Assert.Null(beca.Compromiso);
    }

    [Fact]
    public void ExigirDesembolsosPermitidos_BecaConCompromisoPendiente_BloqueaConCodigoEspecifico()
    {
        var beca = CrearBeca(exigeCompromiso: true, estado: EstadoBeca.Otorgada);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.ExigirDesembolsosPermitidos());

        Assert.Equal("COMPROMISO_PENDIENTE", ex.Codigo);
        Assert.Equal(MensajesBeca.CompromisoPendienteDesembolso, ex.Message);
    }

    [Fact]
    public void ExigirDesembolsosPermitidos_ProgramaSinCompromisoOBecaFirmada_PermiteDesembolsos()
    {
        var sinCompromiso = CrearBeca(exigeCompromiso: false, estado: EstadoBeca.Activa);
        sinCompromiso.ExigirDesembolsosPermitidos();

        var conFirma = CrearBeca(exigeCompromiso: true, estado: EstadoBeca.Otorgada);
        conFirma.FirmarCompromiso("Condiciones vigentes", Ahora);
        conFirma.ExigirDesembolsosPermitidos();
    }

    [Fact]
    public void BecaFactoryDesdeOferta_ConYsinCompromiso_CopiaExigeCompromisoYRespetaS10()
    {
        var ofertaConCompromiso = CrearOferta(exigeCompromiso: true);
        var becaPendiente = BecaFactory.DesdeOferta(Guid.NewGuid(), ofertaConCompromiso, Alcance.Completo, ModalidadPago.PorPeriodo, Ahora);

        Assert.True(becaPendiente.ExigeCompromiso);
        Assert.True(becaPendiente.CompromisoPendiente);
        Assert.Equal(EstadoBeca.Otorgada, becaPendiente.Estado);
        Assert.Empty(becaPendiente.EventosPendientes);

        var ofertaSinCompromiso = CrearOferta(exigeCompromiso: false);
        var becaActiva = BecaFactory.DesdeOferta(Guid.NewGuid(), ofertaSinCompromiso, Alcance.Completo, ModalidadPago.PorPeriodo, Ahora);

        Assert.False(becaActiva.ExigeCompromiso);
        Assert.False(becaActiva.CompromisoPendiente);
        Assert.Equal(EstadoBeca.Activa, becaActiva.Estado);
        Assert.IsType<BecaActivada>(Assert.Single(becaActiva.EventosPendientes));
    }

    private static Oferta CrearOferta(bool exigeCompromiso) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1500m, "USD"),
            4,
            exigeCompromiso,
            new CondicionesPermanencia(14.5m, 15, "Notas"),
            new FechaLimite(new DateOnly(2026, 10, 15)),
            "firebase://ofertas/carta.pdf",
            EstadoOferta.Aceptada);
}
