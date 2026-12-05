using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.S4.Becas.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias de dominio para Oferta, BeneficiosPersona, ServicioAceptacionOferta y BecaFactory (RF-16, DDD §11a/§17).
/// </summary>
public sealed class OfertasDominioTests
{
    private static readonly Guid ProgramaIngenieria = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ProgramaSalud = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ProgramaArte = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Universidad = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly DateOnly FechaLimite = new(2026, 10, 15);

    private static Oferta CrearOferta(
        Guid? postulanteId = null,
        Guid? programaId = null,
        decimal monto = 1200m,
        bool exigeCompromiso = true,
        EstadoOferta estado = EstadoOferta.Pendiente) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            postulanteId ?? Guid.NewGuid(),
            programaId ?? ProgramaIngenieria,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(monto, "USD"),
            4,
            exigeCompromiso,
            new CondicionesPermanencia(15.0m, 20, "Notas y constancia"),
            new FechaLimite(FechaLimite),
            "firebase://ofertas/carta-1.pdf",
            estado);

    [Fact]
    public void Oferta_AceptarAntesDe2359Utc4_CambiaAAceptadaIncrementaVersionYRegistraEvento()
    {
        var oferta = CrearOferta();
        var limite2359Caracas = new DateTimeOffset(2026, 10, 15, 23, 59, 0, TimeSpan.FromHours(-4));

        oferta.Aceptar(limite2359Caracas);

        Assert.Equal(EstadoOferta.Aceptada, oferta.Estado);
        Assert.Equal(1, oferta.Version);
        var evento = Assert.IsType<OfertaAceptada>(Assert.Single(oferta.EventosPendientes));
        Assert.Equal(4800m, evento.MontoTotal);
    }

    [Fact]
    public void Oferta_AceptarDespuesDeFechaLimite_FallaConMensajeLiteralHu161()
    {
        var oferta = CrearOferta();
        var diaSiguiente = new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.FromHours(-4));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => oferta.Aceptar(diaSiguiente));

        Assert.Equal("OFERTA_EXPIRADA", ex.Codigo);
        Assert.Equal("Esta oferta expiró el 15/10/2026. No se puede aceptar.", ex.Message);
    }

    [Fact]
    public void Oferta_AceptarYaAceptada_FallaConMensajeLiteral()
    {
        var oferta = CrearOferta(estado: EstadoOferta.Aceptada);
        var ahora = new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.FromHours(-4));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => oferta.Aceptar(ahora));

        Assert.Equal("OFERTA_YA_ACEPTADA", ex.Codigo);
        Assert.Equal("Esta oferta ya fue aceptada.", ex.Message);
    }

    [Fact]
    public void Oferta_RechazarVigente_CambiaARechazadaYRegistraMontoLiberadoTotal()
    {
        var oferta = CrearOferta(monto: 1000m);
        var ahora = new DateTimeOffset(2026, 10, 12, 14, 30, 0, TimeSpan.FromHours(-4));

        oferta.Rechazar(ahora);

        Assert.Equal(EstadoOferta.Rechazada, oferta.Estado);
        Assert.Equal(1, oferta.Version);
        var evento = Assert.IsType<OfertaRechazada>(Assert.Single(oferta.EventosPendientes));
        Assert.Equal(4000m, evento.MontoLiberado);
    }

    [Fact]
    public void Oferta_RechazarExpirada_FallaConMensajeLiteralHu162()
    {
        var oferta = CrearOferta();
        var diaSiguiente = new DateTimeOffset(2026, 10, 16, 8, 0, 0, TimeSpan.FromHours(-4));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => oferta.Rechazar(diaSiguiente));

        Assert.Equal("OFERTA_EXPIRADA", ex.Codigo);
        Assert.Equal("Esta oferta expiró el 15/10/2026.", ex.Message);
    }

    [Fact]
    public void Oferta_RechazarYaAceptada_FallaConMensajeLiteralHu162()
    {
        var oferta = CrearOferta(estado: EstadoOferta.Aceptada);
        var ahora = new DateTimeOffset(2026, 10, 12, 14, 30, 0, TimeSpan.FromHours(-4));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => oferta.Rechazar(ahora));

        Assert.Equal("OFERTA_YA_ACEPTADA", ex.Codigo);
        Assert.Equal("Esta oferta ya fue aceptada.", ex.Message);
    }

    [Fact]
    public void Oferta_ExpirarVencida_CambiaAExpirada()
    {
        var oferta = CrearOferta();
        var diaSiguiente = new DateTimeOffset(2026, 10, 16, 0, 1, 0, TimeSpan.FromHours(-4));

        oferta.Expirar(diaSiguiente);

        Assert.Equal(EstadoOferta.Expirada, oferta.Estado);
        Assert.IsType<OfertaExpirada>(Assert.Single(oferta.EventosPendientes));
    }

    [Fact]
    public void BeneficiosPersona_DosProgramasCompletosDistintosActivos_FallaPorReglaC2()
    {
        var postulanteId = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(),
            postulanteId,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaSalud,
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), true)
            ]);

        var nuevo = new BeneficioVigente(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaIngenieria,
            Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), true);

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => persona.RegistrarAceptacion(nuevo, new Dinero(3000m, "USD")));

        Assert.Equal("DOBLE_BENEFICIO_PROGRAMA_COMPLETO", ex.Codigo);
    }

    [Fact]
    public void BeneficiosPersona_BecaInactivaDeProgramaCompleto_NoBloqueaNuevaAceptacion()
    {
        var postulanteId = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(),
            postulanteId,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaSalud,
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1500m, "USD"), false)
            ]);

        var nuevo = new BeneficioVigente(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaIngenieria,
            Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1500m, "USD"), true);

        persona.RegistrarAceptacion(nuevo, new Dinero(2000m, "USD"));

        Assert.Equal(2, persona.Beneficios.Count);
        Assert.Equal(1, persona.Version);
    }

    [Fact]
    public void BeneficiosPersona_SumaSuperaTopeMatricula_FallaPorReglaC2()
    {
        var persona = new BeneficiosPersona(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaArte,
                    Alcance.Parcial, new CodigoPeriodo("2026-2"), new Dinero(800m, "USD"), true)
            ]);

        var nuevo = new BeneficioVigente(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaIngenieria,
            Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1300m, "USD"), true);

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => persona.RegistrarAceptacion(nuevo, new Dinero(2000m, "USD")));

        Assert.Equal("DOBLE_BENEFICIO_TOPE_MATRICULA", ex.Codigo);
    }

    [Fact]
    public void BeneficiosPersona_SumaIgualAlTopeDentroDeParcialYCompleto_PermiteAceptacion()
    {
        var persona = new BeneficiosPersona(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaArte,
                    Alcance.Parcial, new CodigoPeriodo("2026-2"), new Dinero(800m, "USD"), true)
            ]);

        var nuevo = new BeneficioVigente(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaIngenieria,
            Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), true);

        persona.RegistrarAceptacion(nuevo, new Dinero(2000m, "USD"));

        Assert.Equal(2, persona.Beneficios.Count);
    }

    [Fact]
    public void BeneficiosPersona_ActualizarEstado_DesactivaParaDobleBeneficioEIncrementaVersion()
    {
        var becaId = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [
                new BeneficioVigente(
                    Guid.NewGuid(), becaId, Guid.NewGuid(), ProgramaSalud,
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), true)
            ]);

        persona.ActualizarEstado(becaId, false);

        Assert.False(Assert.Single(persona.Beneficios).CuentaComoActiva);
        Assert.Equal(1, persona.Version);
    }

    [Fact]
    public void ServicioAceptacionOferta_SiFallaC2_NoMutaEstadoDeLaOferta()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = CrearOferta(postulanteId: postulanteId, programaId: ProgramaIngenieria);
        var persona = new BeneficiosPersona(
            Guid.NewGuid(),
            postulanteId,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProgramaSalud,
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), true)
            ]);

        var servicio = new ServicioAceptacionOferta();

        Assert.Throws<ExcepcionDeDominio>(() => servicio.Aceptar(
            oferta,
            persona,
            Alcance.Completo,
            new Dinero(3000m, "USD"),
            new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.FromHours(-4)),
            Guid.NewGuid()));

        Assert.Equal(EstadoOferta.Pendiente, oferta.Estado);
        Assert.Equal(0, oferta.Version);
    }

    [Fact]
    public void BecaFactory_DesdeOfertaConCompromiso_DejaEnOtorgadaYPrimerTramo()
    {
        var oferta = CrearOferta(exigeCompromiso: true);
        var ahora = new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.FromHours(-4));
        oferta.Aceptar(ahora);

        var beca = BecaFactory.DesdeOferta(Guid.NewGuid(), oferta, Alcance.Completo, ModalidadPago.Mensual, ahora);

        Assert.Equal(EstadoBeca.Otorgada, beca.Estado);
        Assert.Equal(0, beca.Version);
        Assert.Empty(beca.EventosPendientes);
        var tramo = Assert.Single(beca.Tramos);
        Assert.Equal("2026-2", tramo.Periodo.Valor);
        Assert.Equal(1200m, tramo.MontoAprobado.Cantidad);
        Assert.Equal(OrigenTramo.Oferta, tramo.Origen);
    }

    [Fact]
    public void BecaFactory_DesdeOferta_CopiaLaUniversidadDeLaOferta_HU24_2()
    {
        var oferta = CrearOferta(exigeCompromiso: true);
        var ahora = new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.FromHours(-4));
        oferta.Aceptar(ahora);

        var beca = BecaFactory.DesdeOferta(Guid.NewGuid(), oferta, Alcance.Completo, ModalidadPago.Mensual, ahora);

        Assert.NotEqual(Guid.Empty, oferta.UniversidadId);
        Assert.Equal(oferta.UniversidadId, beca.UniversidadId);
    }

    [Fact]
    public void BecaFactory_DesdeOfertaSinCompromiso_ActivaAutomaticamenteS10()
    {
        var oferta = CrearOferta(exigeCompromiso: false);
        var ahora = new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.FromHours(-4));
        oferta.Aceptar(ahora);

        var beca = BecaFactory.DesdeOferta(Guid.NewGuid(), oferta, Alcance.Completo, ModalidadPago.DirectoUniversidad, ahora);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(1, beca.Version);
        var evento = Assert.IsType<BecaActivada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal("2026-2", evento.CodigoPeriodo);
    }

    [Fact]
    public void Beca_ActivarDesdeEstadoNoOtorgada_FallaPorTransicionNoPermitida()
    {
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), ProgramaIngenieria, Guid.NewGuid(),
            EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.Activar(new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.FromHours(-4))));

        Assert.Equal("TRANSICION_BECA_NO_PERMITIDA", ex.Codigo);
    }

    [Fact]
    public void OfertaFactory_EmitirValida_CreaPendienteConCartaPrivadaYEventoEmitido()
    {
        var ahora = new DateTimeOffset(2026, 10, 10, 9, 0, 0, TimeSpan.FromHours(-4));
        var ofertaId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();

        var oferta = OfertaFactory.Emitir(
            ofertaId,
            postulacionId,
            Guid.NewGuid(),
            ProgramaIngenieria,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            8,
            exigeCompromiso: true,
            new CondicionesPermanencia(15.0m, 20, "Notas semestrales"),
            new FechaLimite(FechaLimite),
            new ReferenciaArchivo("ofertas/ingenieria/carta.pdf"),
            ahora);

        Assert.Equal(EstadoOferta.Pendiente, oferta.Estado);
        Assert.Equal(9600m, oferta.MontoTotal.Cantidad);
        Assert.Equal("ofertas/ingenieria/carta.pdf", oferta.CartaReferencia);
        var evento = Assert.IsType<OfertaEmitida>(Assert.Single(oferta.EventosPendientes));
        Assert.Equal(ofertaId, evento.OfertaId);
        Assert.Equal(postulacionId, evento.PostulacionId);
    }

    [Fact]
    public void OfertaFactory_ProgramaSinCondiciones_FallaConMensajeLiteralHu151E2()
    {
        var ahora = new DateTimeOffset(2026, 10, 10, 9, 0, 0, TimeSpan.FromHours(-4));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => OfertaFactory.Emitir(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            ProgramaArte,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(800m, "USD"),
            4,
            exigeCompromiso: false,
            condiciones: null,
            new FechaLimite(FechaLimite),
            new ReferenciaArchivo("ofertas/arte/carta.pdf"),
            ahora));

        Assert.Equal("PROGRAMA_SIN_CONDICIONES", ex.Codigo);
        Assert.Equal("El programa no tiene condiciones de permanencia definidas.", ex.Message);
    }

    [Fact]
    public void OfertaFactory_FechaLimiteVencida_Falla()
    {
        var diaSiguiente = new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.FromHours(-4));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => OfertaFactory.Emitir(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            ProgramaIngenieria,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            4,
            exigeCompromiso: true,
            new CondicionesPermanencia(15.0m, 20, "Notas"),
            new FechaLimite(FechaLimite),
            new ReferenciaArchivo("ofertas/ingenieria/carta.pdf"),
            diaSiguiente));

        Assert.Equal("FECHA_LIMITE_VENCIDA", ex.Codigo);
    }

    [Fact]
    public void Oferta_ExpirarVigenteOAceptada_FallaSinCambiarEstado()
    {
        var pendiente = CrearOferta(estado: EstadoOferta.Pendiente);
        var antesDe2359 = new DateTimeOffset(2026, 10, 15, 23, 59, 0, TimeSpan.FromHours(-4));

        var exVigente = Assert.Throws<ExcepcionDeDominio>(() => pendiente.Expirar(antesDe2359));
        Assert.Equal("OFERTA_VIGENTE", exVigente.Codigo);
        Assert.Equal(EstadoOferta.Pendiente, pendiente.Estado);

        var aceptada = CrearOferta(estado: EstadoOferta.Aceptada);
        var despues = new DateTimeOffset(2026, 10, 16, 0, 1, 0, TimeSpan.FromHours(-4));

        var exAceptada = Assert.Throws<ExcepcionDeDominio>(() => aceptada.Expirar(despues));
        Assert.Equal("OFERTA_NO_PENDIENTE", exAceptada.Codigo);
        Assert.Equal(EstadoOferta.Aceptada, aceptada.Estado);
    }
}
