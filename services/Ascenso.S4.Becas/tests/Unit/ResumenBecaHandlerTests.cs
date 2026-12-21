using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Resumen de la beca (HU-17.2, HU-18.1, HU-21.1; design §5 y §14 de preparar-base-frontend-becas):
/// acceso por rol, beca ajena tratada como inexistente y montos del resumen.
/// </summary>
public sealed class ResumenBecaHandlerTests
{
    private const string CedulaMaria = "V-20333444";
    private static readonly Guid MariaId = Guid.NewGuid();

    private sealed class ReferenciasResumenFijas(string? cedulaTitular) : IConsultaReferenciasResumenBeca
    {
        public Task<ReferenciasResumenBecaDto> ObtenerAsync(Guid programaId, Guid postulanteId, CancellationToken ct = default) =>
            Task.FromResult(new ReferenciasResumenBecaDto("Becas Ingeniería", "María Gómez", cedulaTitular));
    }

    private static Beca BecaDeMaria(EstadoBeca estado = EstadoBeca.Activa)
    {
        var tramo1 = new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-1"), new Dinero(1000m, "USD"), OrigenTramo.Oferta);
        var tramo2 = new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Renovacion);
        var ahora = FabricaBecasPrueba.Ahora;
        var finanzasId = Guid.NewGuid();

        var pagado = new Desembolso(
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 9, 1),
            new Dinero(400m, "USD"),
            DestinatarioDesembolso.Becario,
            EstadoDesembolso.Pagado,
            [
                new Pago(Guid.NewGuid(), new DateOnly(2026, 9, 1), new Dinero(400m, "USD"), "transferencia",
                    DestinatarioDesembolso.Becario, finanzasId, "Laura Finanzas", ahora, EstadoPago.Confirmado,
                    finanzasId, "Laura Finanzas", ahora)
            ]);
        var soloRegistrado = new Desembolso(
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new Dinero(400m, "USD"),
            DestinatarioDesembolso.Becario,
            EstadoDesembolso.Programado,
            [
                new Pago(Guid.NewGuid(), new DateOnly(2026, 10, 1), new Dinero(400m, "USD"), "transferencia",
                    DestinatarioDesembolso.Becario, finanzasId, "Laura Finanzas", ahora)
            ]);

        return new Beca(
            Guid.NewGuid(),
            MariaId,
            FabricaBecasPrueba.ProgramaIngenieria,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            ModalidadPago.Mensual,
            [tramo2, tramo1],
            universidadId: FabricaBecasPrueba.UniversidadNorte,
            desembolsos: [pagado, soloRegistrado]);
    }

    private static Task<ResumenBecaDto> ConsultarAsync(Beca beca, ActorActual? actor, string? cedulaTitular = CedulaMaria) =>
        new ConsultarResumenBecaHandler(new BecaRepositoryEnMemoria(beca), new ReferenciasResumenFijas(cedulaTitular))
            .Handle(new ConsultarResumenBecaQuery(actor, beca.Id), CancellationToken.None);

    [Fact]
    public async Task HU17_2_Titular_Ve_Programa_Periodo_Estado_Y_Lo_Recibido_Del_Monto_Aprobado()
    {
        var beca = BecaDeMaria();

        var resumen = await ConsultarAsync(beca, new ActorActual(Guid.NewGuid(), "BECARIO", Cedula: "v-20333444"));

        Assert.Equal(beca.Id, resumen.BecaId);
        Assert.Equal(FabricaBecasPrueba.ProgramaIngenieria, resumen.ProgramaId);
        Assert.Equal("Becas Ingeniería", resumen.NombrePrograma);
        Assert.Equal(FabricaBecasPrueba.UniversidadNorte, resumen.UniversidadId);
        Assert.Equal(MariaId, resumen.PostulanteId);
        Assert.Equal("María Gómez", resumen.NombreTitular);
        Assert.Equal("2026-2", resumen.CodigoPeriodo);
        Assert.Equal(["2026-1", "2026-2"], resumen.Periodos);
        Assert.Equal("Activa", resumen.Estado);
        Assert.Equal(2200m, resumen.MontoAprobado);
        // Solo el pago confirmado cuenta como recibido
        Assert.Equal(400m, resumen.MontoRecibido);
        Assert.Equal("USD", resumen.Moneda);
    }

    [Fact]
    public async Task Design14_Titular_Con_Rol_Postulante_Tambien_Ve_Su_Beca()
    {
        var resumen = await ConsultarAsync(BecaDeMaria(EstadoBeca.Otorgada), new ActorActual(Guid.NewGuid(), "POSTULANTE", Cedula: CedulaMaria));

        Assert.Equal("Otorgada", resumen.Estado);
    }

    [Theory]
    [InlineData("DIRECCION")]
    [InlineData("FINANZAS")]
    public async Task HU18_1_Direccion_Y_Finanzas_Ven_El_Resumen(string rol)
    {
        var resumen = await ConsultarAsync(BecaDeMaria(), new ActorActual(Guid.NewGuid(), rol));

        Assert.Equal("Becas Ingeniería", resumen.NombrePrograma);
    }

    [Fact]
    public async Task HU21_1_Coordinador_Del_Programa_Ve_El_Resumen()
    {
        var actor = new ActorActual(Guid.NewGuid(), "COORDINADOR", [FabricaBecasPrueba.ProgramaIngenieria]);

        var resumen = await ConsultarAsync(BecaDeMaria(), actor);

        Assert.Equal(FabricaBecasPrueba.ProgramaIngenieria, resumen.ProgramaId);
    }

    [Theory]
    // Escenario «Becaria ajena»: Pedro, becario de otro programa
    [InlineData("BECARIO", "V-20111222", "ninguno")]
    // La cédula de la titular con un rol que no es de titular
    [InlineData("EVALUADOR", CedulaMaria, "ninguno")]
    // Coordinador de otro programa y coordinador sin programas asignados
    [InlineData("COORDINADOR", null, "otro")]
    [InlineData("COORDINADOR", null, "ninguno")]
    // Finanzas acotado a otro programa
    [InlineData("FINANZAS", null, "otro")]
    [InlineData("ENLACE_UNIVERSIDAD", null, "ninguno")]
    public async Task HU17_2_Persona_Ajena_Recibe_Beca_Inexistente(string rol, string? cedula, string programas)
    {
        IReadOnlyCollection<Guid>? asignados = programas == "otro" ? [Guid.NewGuid()] : null;
        var actor = new ActorActual(Guid.NewGuid(), rol, asignados, cedula);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ConsultarAsync(BecaDeMaria(), actor));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
        Assert.Equal("La beca no existe.", ex.Message);
    }

    [Fact]
    public async Task Titular_Sin_Cedula_Proyectada_No_Accede()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ConsultarAsync(BecaDeMaria(), new ActorActual(Guid.NewGuid(), "BECARIO", Cedula: CedulaMaria), cedulaTitular: null));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public async Task Sin_Actor_Exige_Autenticacion()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ConsultarAsync(BecaDeMaria(), null));

        Assert.Equal("NO_AUTENTICADO", ex.Codigo);
    }
}
