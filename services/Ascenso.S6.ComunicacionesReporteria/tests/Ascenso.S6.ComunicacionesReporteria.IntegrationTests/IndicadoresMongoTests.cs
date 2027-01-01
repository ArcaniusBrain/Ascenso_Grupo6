using System.Text.Json;
using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Ascenso.SharedKernel.Tiempo;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests;

[Collection(ColeccionMongoLectura.Nombre)]
public class IndicadoresMongoTests(MongoLecturaFixture mongo)
{
    private sealed class Avisos : IAvisoPanel
    {
        public int Total;
        public Task ActualizarAsync(CancellationToken ct) { Interlocked.Increment(ref Total); return Task.CompletedTask; }
    }

    [Fact]
    public async Task EventosConcurrentesRepetidosYRecuperacion()
    {
        var db = mongo.CrearBaseAislada();
        var cols = new ColeccionesEstadoFinanciero(db);
        var reloj = new RelojSistemaCaracas();
        var repo = new ProyeccionEstadoFinancieroMongo(cols, reloj);
        var financiero = new ProyectorEstadoFinanciero(repo, reloj);
        var avisos = new Avisos();
        var panel = new ProyectorIndicadores(db, cols, repo, repo, avisos);
        var p = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        async Task Aplicar(string tipo, object cuerpo)
        {
            var id = Guid.NewGuid();
            var json = JsonSerializer.Serialize(new { payload = cuerpo }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            await financiero.ProcesarEventoAsync(id, tipo, json, ahora);
            Assert.True(await panel.ProcesarEventoAsync(id, tipo, json, ahora, default));
            Assert.False(await panel.ProcesarEventoAsync(id, tipo, json, ahora, default));
        }
        object Pago(Guid pagoId) => new { pagoId, programaId = p, becaId = beca, desembolsoId = Guid.NewGuid(),
            monto = 500, moneda = "USD", destinatario = "UNIVERSIDAD", fechaPago = "2026-12-30" };
        var primero = Guid.NewGuid();
        await Task.WhenAll(Aplicar("PagoConfirmado.v1", Pago(primero)), Aplicar("PagoConfirmado.v1", Pago(Guid.NewGuid())));
        Assert.Equal(2, avisos.Total);
        var saldo = Assert.Single((await panel.LeerAsync(default)).Indicadores.Presupuestos);
        Assert.Equal(1000, saldo.Ejecutado);
        Assert.Null(saldo.Disponible);
        await Aplicar("AporteRegistrado.v1", new { programaId = p, aporteId = Guid.NewGuid(), monto = 50000,
            moneda = "USD", codigoPeriodo = "2026", donanteId = Guid.NewGuid(), nombreDonante = "Privado", registradoEnUtc = ahora });
        await Aplicar("PagoDevuelto.v1", new { pagoId = primero, becaId = beca, motivo = "error" });
        await db.DropCollectionAsync("indicadores_saldos");
        await panel.ReconstruirAsync(default);
        var recuperado = await panel.LeerAsync(default);
        saldo = Assert.Single(recuperado.Indicadores.Presupuestos);
        Assert.Equal(500, saldo.Ejecutado);
        Assert.Equal(49500, saldo.Disponible);
        Assert.DoesNotContain("Privado", JsonSerializer.Serialize(recuperado));
    }

    [Fact]
    public async Task CicloSinPostulacionesYEventosSinFormula()
    {
        var db = mongo.CrearBaseAislada();
        var cols = new ColeccionesEstadoFinanciero(db);
        var repo = new ProyeccionEstadoFinancieroMongo(cols, new RelojSistemaCaracas());
        using var factory = new EstadoFinancieroApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", IndicadoresApiTests.Clave)
            .ConfigureServices(s => s.AddSingleton<IConsultaPanel>(sp =>
                new ProyectorIndicadores(db, cols, repo, repo, sp.GetRequiredService<IAvisoPanel>()))));
        using var client = host.CreateClient();
        var token = IndicadoresApiTests.Token("DIRECCION", true, true);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var panel = (ProyectorIndicadores)host.Services.GetRequiredService<IConsultaPanel>();
        var ws = host.Server.CreateWebSocketClient();
        ws.ConfigureRequest = r => r.Headers.Authorization = "Bearer " + token;
        using var espera = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var canal = await ws.ConnectAsync(new Uri("ws://localhost/hubs/indicadores"), espera.Token);
        var buffer = new byte[2048];
        await canal.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e").AsMemory(),
            WebSocketMessageType.Text, true, espera.Token);
        await canal.ReceiveAsync(buffer.AsMemory(), espera.Token);
        Assert.Contains("SIN_CICLOS", await client.GetStringAsync("/api/v1/indicadores"));
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var ciclo = JsonSerializer.Serialize(new { cicloId = Guid.NewGuid(), programaId = Guid.NewGuid(),
            codigoPeriodo = "2026", apertura = hoy.AddDays(-1), cierre = hoy.AddDays(2) });
        async Task<bool> Aplicar(string tipo, string json) =>
            await panel.ProcesarEventoAsync(Guid.NewGuid(), tipo, json, DateTimeOffset.UtcNow, default);
        Assert.True(await Aplicar("CicloPublicado.v1", ciclo));
        var recibido = await canal.ReceiveAsync(buffer.AsMemory(), espera.Token);
        Assert.Contains("IndicadoresActualizados", Encoding.UTF8.GetString(buffer, 0, recibido.Count));
        Assert.Contains("\"codigoPeriodo\":\"2026\"", await client.GetStringAsync("/api/v1/indicadores"));
        Assert.False(await Aplicar("CicloPublicado.v1", ciclo));
        Assert.True(await Aplicar("IncumplimientoDetectado.v1", JsonSerializer.Serialize(new {
            payload = new { evaluacionCumplimientoId = Guid.NewGuid(), promedio = 13 } })));
        var resultado = await panel.LeerAsync(default);
        Assert.Single(resultado.Ciclos);
        Assert.Equal("DEFINICION_PENDIENTE", resultado.Indicadores.PostulantesActivos.Estado);
        Assert.Null(resultado.Indicadores.BecariosEnRiesgo.Valor);
        Assert.DoesNotContain("promedio", JsonSerializer.Serialize(resultado));
    }
}
