using System.Net;
using System.Net.WebSockets;
using System.Text;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests;

public class IndicadoresApiTests
{
    internal const string Clave = "clave-exclusiva-para-pruebas-rf40-jwt";
    internal static string Token(string rol, bool mfa, bool permiso) => new JsonWebTokenHandler().CreateToken(
        new SecurityTokenDescriptor
        {
            Issuer = "ascenso-s1-identidad", Audience = "ascenso-plataforma",
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Guid.NewGuid().ToString(), ["roles"] = new[] { rol },
                ["amr"] = new[] { mfa ? "mfa" : "pwd" },
                ["permisos"] = new[] { permiso ? "reportes.institucional" : "otro" }
            },
            SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Clave)), SecurityAlgorithms.HmacSha256)
        });

    private sealed class Vacio : IConsultaPanel
    {
        public Task<Panel> LeerAsync(CancellationToken ct) =>
            Task.FromResult(PoliticaPanel.Crear(null, DateTime.UtcNow, [], []));
    }

    [Theory]
    [InlineData("", false, false, 401)]
    [InlineData("COORDINADOR", true, true, 403)]
    [InlineData("DIRECCION", false, true, 403)]
    [InlineData("DIRECCION", true, false, 403)]
    [InlineData("Dirección", true, true, 200)]
    public async Task PoliticaCompartida(string rol, bool mfa, bool permiso, int estado)
    {
        using var factory = new EstadoFinancieroApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", Clave)
            .ConfigureServices(s => s.AddSingleton<IConsultaPanel>(new Vacio())));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Actor-Rol", "DIRECCION");
        if (rol.Length > 0) client.DefaultRequestHeaders.Authorization = new("Bearer", Token(rol, mfa, permiso));
        var api = await client.GetAsync("/api/v1/indicadores");
        Assert.Equal(estado, (int)api.StatusCode);
        Assert.Equal(estado, (int)(await client.PostAsync("/hubs/indicadores/negotiate?negotiateVersion=1", null)).StatusCode);
        if (estado == 200) Assert.Contains("SIN_CICLOS", await api.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SignalRNotificaSinExponerDatos()
    {
        using var factory = new EstadoFinancieroApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", Clave));
        var ws = host.Server.CreateWebSocketClient();
        ws.ConfigureRequest = r => r.Headers.Authorization = "Bearer " + Token("DIRECCION", true, true);
        using var espera = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var canal = await ws.ConnectAsync(new Uri("ws://localhost/hubs/indicadores"), espera.Token);
        await canal.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e").AsMemory(),
            WebSocketMessageType.Text, true, espera.Token);
        var buffer = new byte[2048];
        await canal.ReceiveAsync(buffer.AsMemory(), espera.Token);
        await host.Services.GetRequiredService<IAvisoPanel>().ActualizarAsync(espera.Token);
        var recibido = await canal.ReceiveAsync(buffer.AsMemory(), espera.Token);
        var texto = Encoding.UTF8.GetString(buffer, 0, recibido.Count);
        Assert.Contains("IndicadoresActualizados", texto);
        Assert.Contains("\"arguments\":[]", texto);
    }
}
