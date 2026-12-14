using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.DatosPago;
using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.S4.Becas.Infrastructure.Seguridad;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas de integración EF Core para pagos, incidencias, presupuesto, concurrencia optimista y DatosPago cifrados (RF-20).
/// </summary>
public sealed class PersistenciaPagosYDatosPagoTests : IAsyncLifetime
{
    private static readonly Guid ProgramaArte = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid UniversidadUcab = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid BecarioId = Guid.Parse("cccccccc-3333-3333-3333-333333333333");
    private static readonly Guid FinanzasId = Guid.Parse("dddddddd-4444-4444-4444-444444444444");
    private static readonly Guid CoordinadorId = Guid.Parse("eeeeeeee-5555-5555-5555-555555555555");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 1, 10, 0, 0, TimeSpan.FromHours(-4));

    private SqliteConnection _conexion = null!;
    private ICifradorDatosPago _cifrador = null!;

    private sealed class ValidadorOtpConHook(Func<CancellationToken, Task>? alConsumir = null) : IValidadorOtp
    {
        public async Task ValidarYConsumirAsync(
            Guid usuarioId,
            TipoOperacionSensible operacion,
            Guid recursoId,
            Guid challengeId,
            string codigo,
            Guid operationId,
            CancellationToken ct = default)
        {
            if (alConsumir is not null)
            {
                await alConsumir(ct);
            }
        }
    }

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasPersonas.Add(new ReferenciaPersona(BecarioId, "V-20111222", "Luis Pérez"));
        db.ReferenciasUniversidades.Add(new ReferenciaUniversidad(UniversidadUcab, "UCAB"));
        db.ReferenciasProgramas.Add(new ReferenciaPrograma(
            ProgramaArte,
            "Becas Arte",
            Alcance.Completo,
            ModalidadPago.Mensual,
            montoPorPeriodo: 1800m,
            presupuestoAprobado: 50000m,
            desembolsadoBase: 49400m));
        await db.SaveChangesAsync();

        var clave = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [CifradorDatosPagoAesGcm.ClaveConfiguracion] = clave
            })
            .Build();
        _cifrador = new CifradorDatosPagoAesGcm(config);
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private async Task<(Guid BecaId, Guid DesembolsoId)> SembrarBecaConDesembolsoAsync(decimal monto = 500m)
    {
        var desembolsoId = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(),
            BecarioId,
            ProgramaArte,
            Guid.NewGuid(),
            EstadoBeca.Activa,
            Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1800m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab,
            desembolsos:
            [
                new Desembolso(
                    desembolsoId,
                    new CodigoPeriodo("2026-2"),
                    new DateOnly(2026, 10, 1),
                    new Dinero(monto, "USD"),
                    DestinatarioDesembolso.Becario,
                    EstadoDesembolso.Programado)
            ]);

        await using var db = CrearContexto();
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return (beca.Id, desembolsoId);
    }

    [Fact]
    public async Task CicloCompletoPagos_PersisteTotalDesembolsadoMontoNoDesembolsadoYPresupuesto()
    {
        var (becaId, desembolsoId) = await SembrarBecaConDesembolsoAsync(500m);

        // 1. Registrar pago pendiente
        Guid pagoId;
        await using (var db = CrearContexto())
        {
            var registrar = new RegistrarPagoHandler(
                new BecaRepositoryEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora));

            var resp = await registrar.Handle(
                new RegistrarPagoCommand(
                    new ActorActual(FinanzasId, "FINANZAS", Nombre: "Laura Finanzas"),
                    becaId,
                    desembolsoId,
                    new DateOnly(2026, 10, 1),
                    500m,
                    "USD",
                    "transferencia bancaria",
                    "becario"),
                CancellationToken.None);
            pagoId = resp.PagoId;
        }

        // 2. Confirmar pago (presupuesto disponible: 50000 - 49400 = 600 >= 500 -> OK)
        await using (var db = CrearContexto())
        {
            var confirmar = new ConfirmarPagoHandler(
                new BecaRepositoryEfCore(db),
                new ConsultaPresupuestoProgramaDesembolsoEfCore(db),
                new ValidadorOtpConHook(),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora.AddMinutes(2)));

            await confirmar.Handle(
                new ConfirmarPagoCommand(
                    new ActorActual(FinanzasId, "FINANZAS", Nombre: "Laura Finanzas"),
                    becaId,
                    desembolsoId,
                    pagoId,
                    Guid.NewGuid(),
                    "123456",
                    Guid.NewGuid()),
                CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var beca = (await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId))!;
            Assert.Equal(500m, beca.TotalDesembolsado);
            Assert.Equal(new Dinero(1300m, "USD"), beca.MontoNoDesembolsado());
            var estadoPresupuesto = await new ConsultaPresupuestoProgramaDesembolsoEfCore(db).ObtenerAsync(ProgramaArte);
            Assert.Equal(49900m, estadoPresupuesto!.TotalDesembolsadoPrograma);
        }

        // 3. Marcar incidencia -> deja de contar en TotalDesembolsado y presupuesto
        await using (var db = CrearContexto())
        {
            var marcar = new MarcarIncidenciaDesembolsoHandler(
                new BecaRepositoryEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora.AddDays(1)));

            await marcar.Handle(
                new MarcarIncidenciaDesembolsoCommand(
                    new ActorActual(FinanzasId, "FINANZAS", Nombre: "Laura Finanzas"),
                    desembolsoId,
                    "FALLIDO",
                    Guid.NewGuid()),
                CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var beca = (await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId))!;
            Assert.Equal(0m, beca.TotalDesembolsado);
            Assert.Equal(new Dinero(1800m, "USD"), beca.MontoNoDesembolsado());
        }

        // 4. Intentar resolver con 700 cuando presupuesto disponible es 600 -> rechaza por presupuesto
        await using (var db = CrearContexto())
        {
            var resolverExceso = new ResolverDesembolsoHandler(
                new BecaRepositoryEfCore(db),
                new ConsultaPresupuestoProgramaDesembolsoEfCore(db),
                new ValidadorOtpConHook(),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora.AddDays(2)));

            var exPresupuesto = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
                resolverExceso.Handle(
                    new ResolverDesembolsoCommand(
                        new ActorActual(FinanzasId, "FINANZAS", Nombre: "Carlos Finanzas"),
                        desembolsoId,
                        "Reintento de pago",
                        new DateOnly(2026, 10, 4),
                        700m,
                        "USD",
                        "transferencia bancaria",
                        "becario",
                        Guid.NewGuid(),
                        "123456",
                        Guid.NewGuid()),
                    CancellationToken.None));
            Assert.Equal("EXCEDE_PRESUPUESTO_PROGRAMA", exPresupuesto.Codigo);
        }

        // 5. Resolver con 500 -> pasa a Pagado y conserva ambos pagos + Outbox + RegistroDecision
        await using (var db = CrearContexto())
        {
            var resolver = new ResolverDesembolsoHandler(
                new BecaRepositoryEfCore(db),
                new ConsultaPresupuestoProgramaDesembolsoEfCore(db),
                new ValidadorOtpConHook(),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora.AddDays(2)));

            var resuelto = await resolver.Handle(
                new ResolverDesembolsoCommand(
                    new ActorActual(FinanzasId, "FINANZAS", Nombre: "Carlos Finanzas"),
                    desembolsoId,
                    "Se corrigió la cuenta y se transfirió de nuevo",
                    new DateOnly(2026, 10, 4),
                    500m,
                    "USD",
                    "transferencia bancaria",
                    "becario",
                    Guid.NewGuid(),
                    "654321",
                    Guid.NewGuid()),
                CancellationToken.None);

            Assert.Equal("PAGADO", resuelto.Estado);
        }

        await using (var db = CrearContexto())
        {
            var beca = (await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId))!;
            Assert.Equal(500m, beca.TotalDesembolsado);
            Assert.Equal(2, beca.Desembolsos.Single().Pagos.Count);
            Assert.Equal(4, await db.RegistrosDecision.CountAsync());
            Assert.True(await db.OutboxMessages.AnyAsync(m => m.EventType == "PagoFallido.v1"));
            Assert.Equal(2, await db.OutboxMessages.CountAsync(m => m.EventType == "PagoConfirmado.v1"));
        }
    }

    [Fact]
    public async Task CarrerasConcurrenciaEnBd_RevocacionVsConfirmacionYDobleConfirmacion()
    {
        // Escenario 6: Revocación se confirma en otro DbContext mientras ConfirmarPago valida OTP.
        var (becaRevId, desRevId) = await SembrarBecaConDesembolsoAsync(300m);
        Guid pagoRevId;
        await using (var db = CrearContexto())
        {
            var r = await new RegistrarPagoHandler(new BecaRepositoryEfCore(db), new UnidadTrabajoBecasEfCore(db), new RelojFijoIntegracion(Ahora))
                .Handle(new RegistrarPagoCommand(new ActorActual(FinanzasId, "FINANZAS"), becaRevId, desRevId, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"), CancellationToken.None);
            pagoRevId = r.PagoId;
        }

        await using (var dbConfirmar = CrearContexto())
        {
            var confirmar = new ConfirmarPagoHandler(
                new BecaRepositoryEfCore(dbConfirmar),
                new ConsultaPresupuestoProgramaDesembolsoEfCore(dbConfirmar),
                new ValidadorOtpConHook(async ct =>
                {
                    await using var dbRevocar = CrearContexto();
                    var revocar = new RevocarBecaHandler(
                        new BecaRepositoryEfCore(dbRevocar),
                        new ValidadorOtpConHook(),
                        new UnidadTrabajoBecasEfCore(dbRevocar),
                        new RelojFijoIntegracion(Ahora.AddMinutes(1)));
                    await revocar.Handle(
                        new RevocarBecaCommand(
                            new ActorActual(CoordinadorId, "COORDINADOR", [ProgramaArte]),
                            becaRevId,
                            "Incumplimiento grave verificado",
                            true,
                            Guid.NewGuid(),
                            "999999",
                            Guid.NewGuid()),
                        ct);
                }),
                new UnidadTrabajoBecasEfCore(dbConfirmar),
                new RelojFijoIntegracion(Ahora.AddMinutes(2)));

            var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
                confirmar.Handle(
                    new ConfirmarPagoCommand(new ActorActual(FinanzasId, "FINANZAS"), becaRevId, desRevId, pagoRevId, Guid.NewGuid(), "123456", Guid.NewGuid()),
                    CancellationToken.None));

            Assert.Equal("BECA_REVOCADA", ex.Codigo);
            Assert.Equal("La beca fue revocada. No se puede confirmar el desembolso.", ex.Message);
        }

        await using (var dbCheck = CrearContexto())
        {
            var becaFinal = (await new BecaRepositoryEfCore(dbCheck).ObtenerPorIdAsync(becaRevId))!;
            Assert.Equal(EstadoBeca.Revocada, becaFinal.Estado);
            Assert.Equal(0m, becaFinal.TotalDesembolsado);
        }

        // Escenario 7: Dos confirmaciones simultáneas sobre el mismo pago -> solo gana la primera.
        var (becaDobleId, desDobleId) = await SembrarBecaConDesembolsoAsync(300m);
        Guid pagoDobleId;
        await using (var db = CrearContexto())
        {
            var r = await new RegistrarPagoHandler(new BecaRepositoryEfCore(db), new UnidadTrabajoBecasEfCore(db), new RelojFijoIntegracion(Ahora))
                .Handle(new RegistrarPagoCommand(new ActorActual(FinanzasId, "FINANZAS"), becaDobleId, desDobleId, new DateOnly(2026, 10, 1), 300m, "USD", "transferencia", "becario"), CancellationToken.None);
            pagoDobleId = r.PagoId;
        }

        await using var dbA = CrearContexto();
        var confirmarA = new ConfirmarPagoHandler(
            new BecaRepositoryEfCore(dbA),
            new ConsultaPresupuestoProgramaDesembolsoEfCore(dbA),
            new ValidadorOtpConHook(async ct =>
            {
                await using var dbB = CrearContexto();
                var confirmarB = new ConfirmarPagoHandler(
                    new BecaRepositoryEfCore(dbB),
                    new ConsultaPresupuestoProgramaDesembolsoEfCore(dbB),
                    new ValidadorOtpConHook(),
                    new UnidadTrabajoBecasEfCore(dbB),
                    new RelojFijoIntegracion(Ahora.AddMinutes(1)));
                await confirmarB.Handle(
                    new ConfirmarPagoCommand(new ActorActual(FinanzasId, "FINANZAS"), becaDobleId, desDobleId, pagoDobleId, Guid.NewGuid(), "111111", Guid.NewGuid()),
                    ct);
            }),
            new UnidadTrabajoBecasEfCore(dbA),
            new RelojFijoIntegracion(Ahora.AddMinutes(2)));

        var exDoble = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            confirmarA.Handle(
                new ConfirmarPagoCommand(new ActorActual(FinanzasId, "FINANZAS"), becaDobleId, desDobleId, pagoDobleId, Guid.NewGuid(), "222222", Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal("DESEMBOLSO_YA_CONFIRMADO", exDoble.Codigo);
        Assert.Equal("Este desembolso ya fue confirmado.", exDoble.Message);
    }

    [Fact]
    public async Task DatosPagoEnBd_CifraNumeroCuentaEnReposoYRegistraBitacoraDeLecturaAppendOnly()
    {
        var (becaId, _) = await SembrarBecaConDesembolsoAsync();
        const string cuentaPlana = "01050011223344551234";

        await using (var db = CrearContexto())
        {
            var guardar = new GuardarDatosPagoHandler(
                new BecaRepositoryEfCore(db),
                new DatosPagoRepositoryEfCore(db),
                new ReferenciaPersonasBecaEfCore(db),
                _cifrador,
                new ValidadorOtpConHook(),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora));

            var dto = await guardar.Handle(
                new GuardarDatosPagoCommand(
                    new ActorActual(BecarioId, "BECARIO", Cedula: "V-20111222", Nombre: "Luis Pérez"),
                    becaId,
                    "Luis Pérez",
                    "V-20111222",
                    "Banco Mercantil",
                    "Corriente",
                    cuentaPlana,
                    "04141112233",
                    "Banco Mercantil",
                    Guid.NewGuid(),
                    "123456",
                    Guid.NewGuid()),
                CancellationToken.None);

            Assert.Equal("****1234", dto.NumeroCuentaEnmascarado);
        }

        // Verificar directamente en SQL que el número plano NO existe en BD y se descifra correctamente.
        string valorCifradoBd;
        string ultimosDigitosBd;
        await using (var cmd = _conexion.CreateCommand())
        {
            cmd.CommandText = "SELECT numero_cuenta_cifrado, numero_cuenta_ultimos_digitos FROM datos_pago LIMIT 1";
            await using var reader = await cmd.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            valorCifradoBd = reader.GetString(0);
            ultimosDigitosBd = reader.GetString(1);
        }

        Assert.DoesNotContain(cuentaPlana, valorCifradoBd);
        Assert.Equal("1234", ultimosDigitosBd);
        Assert.Equal(cuentaPlana, _cifrador.Descifrar(new NumeroCuentaCifrado(valorCifradoBd, ultimosDigitosBd)));

        await using (var db = CrearContexto())
        {
            var decision = await db.RegistrosDecision.AsNoTracking().SingleAsync();
            Assert.Equal(TipoDecision.DATOS_PAGO_MODIFICADOS, decision.Tipo);
            Assert.DoesNotContain(cuentaPlana, decision.DatosJson);
        }

        // Consulta financiera registra entrada en bitacora_consultas_datos_pago sin modificar DatosPago.
        await using (var db = CrearContexto())
        {
            var consultar = new ConsultarDatosPagoHandler(
                new BecaRepositoryEfCore(db),
                new DatosPagoRepositoryEfCore(db),
                new ReferenciaPersonasBecaEfCore(db),
                new RelojFijoIntegracion(Ahora.AddHours(3)));

            var dto = await consultar.Handle(
                new ConsultarDatosPagoQuery(new ActorActual(FinanzasId, "FINANZAS", Nombre: "Laura Finanzas"), becaId),
                CancellationToken.None);

            Assert.Equal("****1234", dto.NumeroCuentaEnmascarado);
            Assert.False(dto.PuedeModificar);
            var consulta = Assert.Single(dto.Consultas);
            Assert.Equal("Laura Finanzas", consulta.UsuarioNombre);
            Assert.Equal(1, await db.BitacoraConsultasDatosPago.CountAsync());
        }
    }
}
