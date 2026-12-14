using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias 1:1 de las reglas de dominio de Pago, Desembolso, Beca.TotalDesembolsado y DatosPago (RF-20: HU-20.1, HU-20.2, HU-20.3).
/// </summary>
public sealed class PagosYDatosPagoDominioTests
{
    private static readonly Guid ActorFinanzasId = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid BecarioId = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 1, 10, 0, 0, TimeSpan.FromHours(-4));

    private static (Beca Beca, Desembolso Desembolso) CrearBecaConDesembolso(
        EstadoBeca estado = EstadoBeca.Activa,
        ModalidadPago modalidad = ModalidadPago.Mensual,
        DestinatarioDesembolso destinatario = DestinatarioDesembolso.Becario,
        decimal montoAprobado = 1200m,
        decimal montoDesembolso = 300m,
        bool exigeCompromiso = false,
        Compromiso? compromiso = null,
        IEnumerable<Desembolso>? desembolsosExtra = null)
    {
        var periodo = new CodigoPeriodo("2026-2");
        var desembolso = new Desembolso(
            Guid.NewGuid(),
            periodo,
            new DateOnly(2026, 10, 1),
            new Dinero(montoDesembolso, "USD"),
            destinatario,
            EstadoDesembolso.Programado);

        var todos = new List<Desembolso> { desembolso };
        if (desembolsosExtra is not null)
        {
            todos.AddRange(desembolsosExtra);
        }

        var beca = new Beca(
            Guid.NewGuid(),
            BecarioId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            modalidad,
            [new TramoBeca(Guid.NewGuid(), periodo, new Dinero(montoAprobado, "USD"), OrigenTramo.Oferta)],
            universidadId: Guid.NewGuid(),
            exigeCompromiso: exigeCompromiso,
            compromiso: compromiso,
            desembolsos: todos);

        return (beca, desembolso);
    }

    [Fact]
    public void RegistrarPago_Valido_CreaPagoRegistradoIncrementaVersionYEmiteEvento()
    {
        var (beca, desembolso) = CrearBecaConDesembolso();

        var pago = beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(300m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora);

        Assert.Equal(EstadoPago.Registrado, pago.Estado);
        Assert.Equal(EstadoDesembolso.Programado, desembolso.Estado);
        Assert.Equal(0m, beca.TotalDesembolsado);
        Assert.Equal(1, beca.Version);
        Assert.Contains(beca.EventosPendientes, e => e is PagoRegistrado r && r.PagoId == pago.Id);
    }

    [Fact]
    public void RegistrarPago_FaltaMetodo_RechazaConMensajeLiteral()
    {
        var (beca, desembolso) = CrearBecaConDesembolso();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(300m, "USD"),
            "   ",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora));

        Assert.Equal("METODO_DESEMBOLSO_OBLIGATORIO", ex.Codigo);
        Assert.Equal("Indica el método del desembolso.", ex.Message);
        Assert.Equal(0, beca.Version);
    }

    [Fact]
    public void RegistrarPago_CompromisoPendiente_RechazaConMensajeLiteral()
    {
        var (beca, desembolso) = CrearBecaConDesembolso(
            estado: EstadoBeca.Otorgada,
            exigeCompromiso: true,
            compromiso: null);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(300m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora));

        Assert.Equal("COMPROMISO_PENDIENTE", ex.Codigo);
        Assert.Equal("El becario no ha firmado el compromiso que exige el programa.", ex.Message);
    }

    [Fact]
    public void RegistrarPago_DestinatarioDistintoAlCalendario_Rechaza()
    {
        var (beca, desembolso) = CrearBecaConDesembolso(
            modalidad: ModalidadPago.DirectoUniversidad,
            destinatario: DestinatarioDesembolso.Universidad);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(300m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora));

        Assert.Equal("DESTINATARIO_NO_COINCIDE_MODALIDAD", ex.Codigo);
    }

    [Fact]
    public void RegistrarPago_SuperaLoAprobadoEnElPeriodo_RechazaConMensajeLiteral()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var pagoPrevio = new Pago(
            Guid.NewGuid(),
            new DateOnly(2026, 9, 15),
            new Dinero(1200m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora.AddDays(-5),
            EstadoPago.Confirmado,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora.AddDays(-5));

        var previoDesembolso = new Desembolso(
            Guid.NewGuid(),
            periodo,
            new DateOnly(2026, 9, 15),
            new Dinero(1200m, "USD"),
            DestinatarioDesembolso.Becario,
            EstadoDesembolso.Pagado,
            [pagoPrevio]);

        var (beca, desembolso2) = CrearBecaConDesembolso(
            montoAprobado: 1200m,
            montoDesembolso: 100m,
            desembolsosExtra: [previoDesembolso]);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarPago(
            desembolso2.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(100m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora));

        Assert.Equal("PAGO_SUPERA_APROBADO", ex.Codigo);
        Assert.Equal("Este desembolso supera lo aprobado en la oferta para 2026-2 (1.200).", ex.Message);
    }

    [Fact]
    public void ConfirmarPago_ActualizaTotalDesembolsadoYConectaConMontoNoDesembolsadoDeRF22()
    {
        var (beca, desembolso) = CrearBecaConDesembolso(montoAprobado: 1200m, montoDesembolso: 400m);

        var pago = beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(400m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora);

        var confirmado = beca.ConfirmarPago(desembolso.Id, pago.Id, ActorFinanzasId, "Ana Finanzas", Ahora.AddMinutes(2));

        Assert.Equal(EstadoPago.Confirmado, confirmado.Estado);
        Assert.Equal(EstadoDesembolso.Pagado, desembolso.Estado);
        Assert.Equal(400m, beca.TotalDesembolsado);
        Assert.Equal(new Dinero(800m, "USD"), beca.MontoNoDesembolsado());
        Assert.Contains(beca.EventosPendientes, e => e is PagoConfirmado c && c.PagoId == pago.Id);

        // Si se confirma un segundo intento sobre el mismo desembolso ya pagado -> rechaza con mensaje literal.
        var exDoble = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ConfirmarPago(desembolso.Id, pago.Id, ActorFinanzasId, "Otro Admin", Ahora.AddMinutes(3)));
        Assert.Equal("DESEMBOLSO_YA_CONFIRMADO", exDoble.Codigo);
        Assert.Equal("Este desembolso ya fue confirmado.", exDoble.Message);
    }

    [Theory]
    [InlineData(EstadoBeca.Revocada, "BECA_REVOCADA", "La beca fue revocada. No se puede confirmar el desembolso.")]
    [InlineData(EstadoBeca.Suspendida, "BECA_SUSPENDIDA", "La beca está suspendida. Sus desembolsos están en pausa.")]
    [InlineData(EstadoBeca.Inactiva, "BECA_INACTIVA", "La beca está inactiva y no recibe dinero en ese periodo.")]
    [InlineData(EstadoBeca.Concluida, "BECA_CONCLUIDA", "La beca está concluida. No recibe más desembolsos.")]
    public void ValidarConfirmacionPago_EstadosQueBloquean_RetornanMensajesEsperados(
        EstadoBeca estadoBloqueante,
        string codigoEsperado,
        string mensajeEsperado)
    {
        var (beca, desembolso) = CrearBecaConDesembolso();
        var pago = beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(300m, "USD"),
            "transferencia",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora);

        if (estadoBloqueante == EstadoBeca.Revocada)
        {
            beca.Revocar("Incumplimiento grave", true, Ahora.AddHours(1));
        }
        else if (estadoBloqueante == EstadoBeca.Suspendida)
        {
            beca.Suspender("Revisión", "Subir constancia", new DateOnly(2026, 11, 1), false, Ahora.AddHours(1));
        }
        else
        {
            // Construcción directa en el estado indicado con el pago ya registrado.
            var d = new Desembolso(
                desembolso.Id,
                new CodigoPeriodo("2026-2"),
                new DateOnly(2026, 10, 1),
                new Dinero(300m, "USD"),
                DestinatarioDesembolso.Becario,
                EstadoDesembolso.Programado,
                [pago]);
            beca = new Beca(
                Guid.NewGuid(),
                BecarioId,
                Guid.NewGuid(),
                Guid.NewGuid(),
                estadoBloqueante,
                Alcance.Completo,
                ModalidadPago.Mensual,
                [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
                desembolsos: [d]);
        }

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.ConfirmarPago(desembolso.Id, pago.Id, ActorFinanzasId, "Ana", Ahora.AddHours(2)));
        Assert.Equal(codigoEsperado, ex.Codigo);
        Assert.Equal(mensajeEsperado, ex.Message);
    }

    [Fact]
    public void MarcarIncidenciaYResolverDesembolso_ExcluyeFallidoDelTotalYConservaMarcaOriginal()
    {
        var (beca, desembolso) = CrearBecaConDesembolso(montoAprobado: 1200m, montoDesembolso: 300m);
        var pago1 = beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2026, 10, 1),
            new Dinero(300m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            ActorFinanzasId,
            "Ana Finanzas",
            Ahora);
        beca.ConfirmarPago(desembolso.Id, pago1.Id, ActorFinanzasId, "Ana Finanzas", Ahora.AddMinutes(1));
        Assert.Equal(300m, beca.TotalDesembolsado);

        // Sin tipo de incidencia -> rechaza con mensaje literal.
        var exTipo = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.MarcarIncidenciaDesembolso(desembolso.Id, null, ActorFinanzasId, "Ana Finanzas", Ahora.AddHours(1)));
        Assert.Equal("TIPO_INCIDENCIA_OBLIGATORIO", exTipo.Codigo);
        Assert.Equal("Indica si el desembolso fue fallido o devuelto.", exTipo.Message);

        // Marcar como fallido -> deja de contarse como pagado.
        var marcado = beca.MarcarIncidenciaDesembolso(desembolso.Id, TipoIncidenciaPago.Fallido, ActorFinanzasId, "Ana Finanzas", Ahora.AddHours(2));
        Assert.Equal(EstadoPago.Fallido, marcado.Estado);
        Assert.Equal(EstadoDesembolso.ConIncidencia, desembolso.Estado);
        Assert.Equal(0m, beca.TotalDesembolsado);
        Assert.Equal(new Dinero(1200m, "USD"), beca.MontoNoDesembolsado());

        // Doble marca -> rechaza conservando autor y fecha originales.
        var exDobleMarca = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.MarcarIncidenciaDesembolso(desembolso.Id, TipoIncidenciaPago.Devuelto, Guid.NewGuid(), "Otro Admin", Ahora.AddHours(3)));
        Assert.Equal("DESEMBOLSO_YA_MARCADO_INCIDENCIA", exDobleMarca.Codigo);
        Assert.Equal("Este desembolso ya está marcado como fallido o devuelto.", exDobleMarca.Message);
        Assert.Equal("Ana Finanzas", marcado.IncidenciaRegistradaPorNombre);
        Assert.Equal(Ahora.AddHours(2), marcado.IncidenciaRegistradaEnUtc);

        // Sin descripción al resolver -> rechaza con mensaje literal.
        var exSinDesc = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ResolverDesembolso(
                desembolso.Id,
                new DateOnly(2026, 10, 5),
                new Dinero(300m, "USD"),
                "transferencia",
                DestinatarioDesembolso.Becario,
                " ",
                ActorFinanzasId,
                "Carlos Finanzas",
                Ahora.AddHours(4)));
        Assert.Equal("DESCRIPCION_RESOLUCION_OBLIGATORIA", exSinDesc.Codigo);
        Assert.Equal("Describe cómo se resolvió el desembolso.", exSinDesc.Message);

        // Resolución válida crea un nuevo Pago enlazado y conserva el fallido original intacto.
        var pago2 = beca.ResolverDesembolso(
            desembolso.Id,
            new DateOnly(2026, 10, 5),
            new Dinero(300m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            "Se corrigió la cuenta y se transfirió de nuevo",
            ActorFinanzasId,
            "Carlos Finanzas",
            Ahora.AddHours(5));

        Assert.Equal(2, desembolso.Pagos.Count);
        Assert.Equal(EstadoPago.Fallido, pago1.Estado);
        Assert.Equal(EstadoPago.Confirmado, pago2.Estado);
        Assert.Equal(pago1.Id, pago2.PagoAnteriorId);
        Assert.Equal("Se corrigió la cuenta y se transfirió de nuevo", pago2.DescripcionResolucion);
        Assert.Equal(EstadoDesembolso.Pagado, desembolso.Estado);
        Assert.Equal(300m, beca.TotalDesembolsado);
    }

    [Fact]
    public void DatosPago_RegistroCambioConsultaYBloqueoPorEstado()
    {
        var cuenta1 = new CuentaBancaria(
            "Luis Pérez",
            new Cedula("V-20111222"),
            "Banco Mercantil",
            "Corriente",
            new NumeroCuentaCifrado("cifrado-1", "1234"));

        var datos = DatosPago.Registrar(Guid.NewGuid(), BecarioId, cuenta1, BecarioId, "Luis Pérez", Ahora);

        Assert.Equal(0, datos.Version);
        Assert.Equal("****1234", datos.Cuenta.Numero.Enmascarado());
        Assert.Contains(datos.EventosPendientes, e => e is DatosPagoRegistrados r && r.UltimosDigitos == "1234");

        var cuenta2 = new CuentaBancaria(
            "Luis Pérez",
            new Cedula("V-20111222"),
            "Banesco",
            "Ahorro",
            new NumeroCuentaCifrado("cifrado-2", "5678"),
            telefonoPagoMovil: "04141234567",
            bancoPagoMovil: "Banesco");

        datos.Cambiar(cuenta2, BecarioId, "Luis Pérez", Ahora.AddDays(1));
        Assert.Equal(1, datos.Version);
        Assert.Equal("****5678", datos.Cuenta.Numero.Enmascarado());
        Assert.Contains(datos.EventosPendientes, e => e is DatosPagoModificados m && m.UltimosDigitos == "5678");

        var consulta = datos.RegistrarConsulta(ActorFinanzasId, "Ana Finanzas", "FINANZAS", "Revisión para pago", Ahora.AddDays(2));
        Assert.Single(datos.Consultas);
        Assert.Equal("Ana Finanzas", consulta.UsuarioNombre);

        var exRevocada = Assert.Throws<ExcepcionDeDominio>(() => DatosPago.ValidarEstadoBecaParaModificar(EstadoBeca.Revocada));
        Assert.Equal("BECA_REVOCADA", exRevocada.Codigo);

        var exConcluida = Assert.Throws<ExcepcionDeDominio>(() => DatosPago.ValidarEstadoBecaParaModificar(EstadoBeca.Concluida));
        Assert.Equal("BECA_CONCLUIDA", exConcluida.Codigo);
    }
}
