using Ascenso.S4.Becas.Application.CasosDeUso.DatosPago;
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
/// Pruebas unitarias de aplicación cubriendo los 10 escenarios de HU-20.3 (DatosPago cifrados, OTP y auditoría de lectura).
/// </summary>
public sealed class DatosPagoHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 10, 1, 10, 0, 0, TimeSpan.FromHours(-4));
    private static readonly Guid ProgramaArte = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid LuisId = Guid.Parse("11111111-aaaa-aaaa-aaaa-111111111111");
    private static readonly Guid MariaId = Guid.Parse("22222222-bbbb-bbbb-bbbb-222222222222");
    private static readonly Guid FinanzasId = Guid.Parse("99999999-ffff-ffff-ffff-999999999999");

    private sealed class CifradorFalso : ICifradorDatosPago
    {
        public NumeroCuentaCifrado Cifrar(string numeroCuentaPlano) =>
            new($"ENC({numeroCuentaPlano})", numeroCuentaPlano[^4..]);

        public string Descifrar(NumeroCuentaCifrado cifrado) =>
            cifrado.ValorCifrado.StartsWith("ENC(", StringComparison.Ordinal)
                ? cifrado.ValorCifrado[4..^1]
                : cifrado.ValorCifrado;
    }

    private sealed class DatosPagoRepoEnMemoria : IDatosPagoRepository
    {
        private readonly Dictionary<Guid, DatosPago> _porBecario = [];

        public DatosPagoRepoEnMemoria(params DatosPago[] existentes)
        {
            foreach (var item in existentes)
            {
                _porBecario[item.BecarioId] = item;
            }
        }

        public Task<DatosPago?> ObtenerPorBecarioAsync(Guid becarioId, CancellationToken ct = default) =>
            Task.FromResult(_porBecario.GetValueOrDefault(becarioId));

        public Task AgregarAsync(DatosPago datosPago, CancellationToken ct = default)
        {
            _porBecario[datosPago.BecarioId] = datosPago;
            return Task.CompletedTask;
        }

        public Task AgregarConsultaAsync(ConsultaDatosPago consulta, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private static Beca CrearBeca(Guid becarioId, EstadoBeca estado = EstadoBeca.Activa) =>
        new(
            Guid.NewGuid(),
            becarioId,
            ProgramaArte,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1800m, "USD"), OrigenTramo.Oferta)]);

    private static ReferenciaPersonasEnMemoria Personas() => new(new Dictionary<Guid, string>
    {
        [LuisId] = "V-20111222",
        [MariaId] = "V-20333444"
    });

    [Fact]
    public async Task HU20_3_E8_PrimerRegistroDeDatosDePagoConOtpValido()
    {
        var beca = CrearBeca(LuisId);
        var uow = new UnidadTrabajoEnMemoria();
        var repoDatos = new DatosPagoRepoEnMemoria();
        var otp = new ValidadorOtpFalso();
        var guardar = new GuardarDatosPagoHandler(
            new BecaRepositoryEnMemoria(beca) { Unidad = uow },
            repoDatos,
            Personas(),
            new CifradorFalso(),
            otp,
            uow,
            new RelojFijo(Ahora));

        var dto = await guardar.Handle(
            new GuardarDatosPagoCommand(
                new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez"),
                beca.Id,
                "Luis Pérez",
                "V-20111222",
                "Banco Mercantil",
                "Corriente",
                "01050011223344551234",
                null,
                null,
                Guid.NewGuid(),
                "123456",
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("****1234", dto.NumeroCuentaEnmascarado);
        Assert.Equal("Luis Pérez", dto.UltimaActualizacionPorNombre);
        Assert.Equal(Ahora, dto.UltimaActualizacionEnUtc);
        Assert.True(dto.PuedeModificar);
        Assert.Equal(TipoOperacionSensible.MODIFICAR_DATOS_PAGO, Assert.Single(otp.Llamadas).Operacion);

        var persistido = (await repoDatos.ObtenerPorBecarioAsync(LuisId))!;
        Assert.Equal("ENC(01050011223344551234)", persistido.Cuenta.Numero.ValorCifrado);
        var decision = Assert.Single(uow.Decisiones);
        Assert.Equal(TipoDecision.DATOS_PAGO_MODIFICADOS, decision.Tipo);
        Assert.DoesNotContain("01050011223344551234", decision.DatosJson);
    }

    [Fact]
    public async Task HU20_3_E1_ModificacionDeDatosDePagoConCodigoValido()
    {
        var beca = CrearBeca(LuisId);
        var previo = DatosPago.Registrar(
            Guid.NewGuid(),
            LuisId,
            new CuentaBancaria("Luis Pérez", new Cedula("V-20111222"), "Mercantil", "Corriente", new NumeroCuentaCifrado("ENC(01051234)", "1234")),
            LuisId,
            "Luis Pérez",
            Ahora.AddDays(-10));

        var uow = new UnidadTrabajoEnMemoria();
        var repoDatos = new DatosPagoRepoEnMemoria(previo);
        var guardar = new GuardarDatosPagoHandler(
            new BecaRepositoryEnMemoria(beca) { Unidad = uow },
            repoDatos,
            Personas(),
            new CifradorFalso(),
            new ValidadorOtpFalso(),
            uow,
            new RelojFijo(Ahora));

        var dto = await guardar.Handle(
            new GuardarDatosPagoCommand(
                new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez"),
                beca.Id,
                "Luis Pérez",
                "V-20111222",
                "Banesco",
                "Ahorro",
                "01340011223344555678",
                "04141234567",
                "Banesco",
                Guid.NewGuid(),
                "715204",
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal("****5678", dto.NumeroCuentaEnmascarado);
        Assert.Equal("Luis Pérez", dto.UltimaActualizacionPorNombre);
        Assert.Equal(Ahora, dto.UltimaActualizacionEnUtc);
        Assert.Equal(1, dto.Version);
    }

    [Fact]
    public async Task HU20_3_E2_E3_Y_E7_CodigoIncorrectoReutilizadoOCanceladoConservaCuentaAnterior()
    {
        var beca = CrearBeca(LuisId);
        var previo = DatosPago.Registrar(
            Guid.NewGuid(),
            LuisId,
            new CuentaBancaria("Luis Pérez", new Cedula("V-20111222"), "Mercantil", "Corriente", new NumeroCuentaCifrado("ENC(01051234)", "1234")),
            LuisId,
            "Luis Pérez",
            Ahora.AddDays(-5));

        var uow = new UnidadTrabajoEnMemoria();
        var repoDatos = new DatosPagoRepoEnMemoria(previo);
        var otp = new ValidadorOtpFalso { Respuesta = ValidadorOtpFalso.Resultado.Invalido };
        var guardar = new GuardarDatosPagoHandler(
            new BecaRepositoryEnMemoria(beca) { Unidad = uow },
            repoDatos,
            Personas(),
            new CifradorFalso(),
            otp,
            uow,
            new RelojFijo(Ahora));

        // E2 y E3: código incorrecto o reutilizado 715204
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            guardar.Handle(
                new GuardarDatosPagoCommand(
                    new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez"),
                    beca.Id, "Luis Pérez", "V-20111222", "Banesco", "Corriente", "013400005678",
                    null, null, Guid.NewGuid(), "715204", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal("El código no es válido. No se modificaron los datos de pago.", ex.Message);
        Assert.Equal("****1234", (await repoDatos.ObtenerPorBecarioAsync(LuisId))!.Cuenta.Numero.Enmascarado());

        // E7: cancelación (sin código ingresado) tampoco altera los datos existentes
        var exCancel = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            guardar.Handle(
                new GuardarDatosPagoCommand(
                    new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez"),
                    beca.Id, "Luis Pérez", "V-20111222", "Banesco", "Corriente", "013400005678",
                    null, null, Guid.Empty, null, Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("****1234", (await repoDatos.ObtenerPorBecarioAsync(LuisId))!.Cuenta.Numero.Enmascarado());
        Assert.Empty(uow.Decisiones);
    }

    [Theory]
    [InlineData(EstadoBeca.Revocada, "BECA_REVOCADA", "La beca está revocada y no recibirá más desembolsos.")]
    [InlineData(EstadoBeca.Concluida, "BECA_CONCLUIDA", "La beca está concluida y no recibirá más desembolsos.")]
    public async Task HU20_3_E4_Y_E5_BecaRevocadaOConcluidaImpideModificarDatosDePago(
        EstadoBeca estado,
        string codigoEsperado,
        string mensajeEsperado)
    {
        var beca = CrearBeca(LuisId, estado);
        var otp = new ValidadorOtpFalso();
        var guardar = new GuardarDatosPagoHandler(
            new BecaRepositoryEnMemoria(beca),
            new DatosPagoRepoEnMemoria(),
            Personas(),
            new CifradorFalso(),
            otp,
            new UnidadTrabajoEnMemoria(),
            new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            guardar.Handle(
                new GuardarDatosPagoCommand(
                    new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez"),
                    beca.Id, "Luis Pérez", "V-20111222", "Banesco", "Corriente", "013400005678",
                    null, null, Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal(codigoEsperado, ex.Codigo);
        Assert.Equal(mensajeEsperado, ex.Message);
        Assert.Empty(otp.Llamadas);
    }

    /// <summary>
    /// Motivo de no modificación en la consulta (HU-20.3 Escenarios 4 y 5; mostrar-desembolsos-pagos D6): la vista
    /// muestra el texto del sistema y no ofrece «Modificar».
    /// </summary>
    [Theory]
    [InlineData(EstadoBeca.Revocada, "La beca está revocada y no recibirá más desembolsos.")]
    [InlineData(EstadoBeca.Concluida, "La beca está concluida y no recibirá más desembolsos.")]
    [InlineData(EstadoBeca.Activa, null)]
    public async Task HU20_3_E4_Y_E5_LaConsultaDelTitularTraeElMotivoDeNoModificacion(
        EstadoBeca estado,
        string? motivoEsperado)
    {
        var beca = CrearBeca(LuisId, estado);
        var datos = DatosPago.Registrar(
            Guid.NewGuid(),
            LuisId,
            new CuentaBancaria("Luis Pérez", new Cedula("V-20111222"), "Banesco", "Ahorro", new NumeroCuentaCifrado("ENC(01341234)", "1234")),
            LuisId,
            "Luis Pérez",
            Ahora.AddDays(-1));
        var consultar = new ConsultarDatosPagoHandler(
            new BecaRepositoryEnMemoria(beca),
            new DatosPagoRepoEnMemoria(datos),
            Personas(),
            new RelojFijo(Ahora));

        var dto = await consultar.Handle(
            new ConsultarDatosPagoQuery(new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez"), beca.Id),
            CancellationToken.None);

        Assert.Equal(motivoEsperado, dto.MotivoNoModificable);
        Assert.Equal(motivoEsperado is null, dto.PuedeModificar);
    }

    [Fact]
    public async Task HU20_3_E6_Y_E9_ConsultaDeFinanzasMuestraEnmascaradoRegistraBitacoraYNoPuedeModificar()
    {
        var beca = CrearBeca(LuisId);
        var datos = DatosPago.Registrar(
            Guid.NewGuid(),
            LuisId,
            new CuentaBancaria("Luis Pérez", new Cedula("V-20111222"), "Banesco", "Ahorro", new NumeroCuentaCifrado("ENC(01345678)", "5678")),
            LuisId,
            "Luis Pérez",
            Ahora.AddDays(-1));

        var repoDatos = new DatosPagoRepoEnMemoria(datos);
        var repoBecas = new BecaRepositoryEnMemoria(beca);
        var consultar = new ConsultarDatosPagoHandler(repoBecas, repoDatos, Personas(), new RelojFijo(Ahora));

        // E6: Finanzas consulta y queda entrada en historial con nombre y fecha
        var dto = await consultar.Handle(
            new ConsultarDatosPagoQuery(new ActorActual(FinanzasId, "FINANZAS", Nombre: "Laura Finanzas"), beca.Id),
            CancellationToken.None);

        Assert.Equal("****5678", dto.NumeroCuentaEnmascarado);
        Assert.False(dto.PuedeModificar);
        var entrada = Assert.Single(dto.Consultas);
        Assert.Equal("Laura Finanzas", entrada.UsuarioNombre);
        Assert.Equal(Ahora, entrada.ConsultadoEnUtc);

        // E9: Finanzas intenta modificar -> rechazado 403 y la cuenta no cambia
        var guardar = new GuardarDatosPagoHandler(
            repoBecas, repoDatos, Personas(), new CifradorFalso(), new ValidadorOtpFalso(), new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            guardar.Handle(
                new GuardarDatosPagoCommand(
                    new ActorActual(FinanzasId, "FINANZAS", Nombre: "Laura Finanzas"),
                    beca.Id, "Luis Pérez", "V-20111222", "Otro", "Corriente", "010599990000",
                    null, null, Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal("SOLO_TITULAR_MODIFICA_DATOS_PAGO", ex.Codigo);
        Assert.Equal("****5678", datos.Cuenta.Numero.Enmascarado());
    }

    [Fact]
    public async Task HU20_3_E10_UnBecarioNoAccedeNiModificaDatosDePagoDeOtroBecario()
    {
        var becaMaria = CrearBeca(MariaId);
        var datosMaria = DatosPago.Registrar(
            Guid.NewGuid(),
            MariaId,
            new CuentaBancaria("María Gómez", new Cedula("V-20333444"), "Mercantil", "Ahorro", new NumeroCuentaCifrado("ENC(01059876)", "9876")),
            MariaId,
            "María Gómez",
            Ahora.AddDays(-2));

        var repoBecas = new BecaRepositoryEnMemoria(becaMaria);
        var repoDatos = new DatosPagoRepoEnMemoria(datosMaria);
        var luis = new ActorActual(LuisId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez");

        var consultar = new ConsultarDatosPagoHandler(repoBecas, repoDatos, Personas(), new RelojFijo(Ahora));
        var exGet = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            consultar.Handle(new ConsultarDatosPagoQuery(luis, becaMaria.Id), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_DATOS_PAGO", exGet.Codigo);

        var guardar = new GuardarDatosPagoHandler(
            repoBecas, repoDatos, Personas(), new CifradorFalso(), new ValidadorOtpFalso(), new UnidadTrabajoEnMemoria(), new RelojFijo(Ahora));
        var exPut = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            guardar.Handle(
                new GuardarDatosPagoCommand(
                    luis, becaMaria.Id, "Luis Pérez", "V-20111222", "Banesco", "Corriente", "013400001111",
                    null, null, Guid.NewGuid(), "123456", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_DATOS_PAGO", exPut.Codigo);
        Assert.Equal("****9876", datosMaria.Cuenta.Numero.Enmascarado());
    }
}
