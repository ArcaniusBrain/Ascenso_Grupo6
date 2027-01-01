using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Trazabilidad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed partial class CiclosPostulacionApiTests
{
    internal static readonly string JwtKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    internal static void FirmarExpediente(HttpRequestMessage req)
    {
        var actor = Guid.Parse(req.Headers.GetValues("X-Actor-Usuario-Id").Single());
        var rol = req.Headers.GetValues("X-Actor-Rol").Single();
        var ids = req.Headers.TryGetValues("X-Actor-Programas", out var valores)
            ? valores.Single().Split(',') : Array.Empty<string>();
        req.Headers.Authorization = new("Bearer", Token(actor, rol, Guid.Empty, programas: ids));
    }

    private static string Token(Guid actor, string rol, Guid programa, bool mfa = true, string? key = null,
        string[]? programas = null, string claimProgramas = "programas_asignados")
    {
        var handler = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler();
        return handler.CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Issuer = "ascenso-s1-identidad", Audience = "ascenso-plataforma",
            SigningCredentials = new(new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(key ?? JwtKey)), "HS256"),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = actor.ToString(), ["roles"] = new[] { rol }, [claimProgramas] = programas ?? [programa.ToString()],
                ["amr"] = new[] { mfa ? "mfa" : "pwd" },
                ["permisos"] = rol switch
                {
                    "DIRECCION" or "Dirección" => new[] { "periodos.gestionar" },
                    "COORDINADOR" => new[] { "programas.gestionar" },
                    "COMITE" => new[] { "evaluaciones.puntuar", "evaluaciones.ver_ajenas_post_cierre" },
                    _ => new[] { "evaluaciones.puntuar" }
                }
            }
        });
    }

    private static readonly string Clave = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static readonly Guid Ana = Guid.NewGuid(), Luis = Guid.NewGuid(), Carlos = Guid.NewGuid();

    private static HttpRequestMessage Solicitud(Guid programa, MiembroSolicitud[]? miembros = null,
        bool autorizado = true, string rol = "COORDINADOR")
    {
        var ruta = $"/api/v1/evaluaciones/programas/{programa}/comite";
        var req = new HttpRequestMessage(miembros is null ? HttpMethod.Get : HttpMethod.Post, ruta);
        req.Headers.Add("X-Actor-Usuario-Id", Carlos.ToString());
        req.Headers.Add("X-Actor-Rol", rol);
        req.Headers.Add("X-Actor-Programas", (autorizado ? programa : Guid.NewGuid()).ToString());
        req.Headers.Authorization = new("Bearer", Token(Carlos, rol, autorizado ? programa : Guid.NewGuid()));
        var body = miembros is null ? "" : JsonSerializer.Serialize(new { miembros }, JsonSerializerOptions.Web);
        if (miembros is not null) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
        var prueba = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new
        {
            usuarioId = Carlos, programaId = programa, autor = "Carlos",
            evaluadores = new Dictionary<Guid, string> { [Ana] = "Ana", [Luis] = "Luis" },
            instante = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), metodo = req.Method.Method,
            contenido = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)))
        }));
        req.Headers.Add("X-Comite-Identidad", prueba);
        req.Headers.Add("X-Comite-Firma", Convert.ToHexStringLower(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(JwtKey), Encoding.UTF8.GetBytes("directorio:" + prueba))));
        return req;
    }

    [Fact]
    public async Task HU06_1_E1_E3_E9_AltaLecturaAuditoriaYAltaDuplicada()
    {
        var programa = Guid.NewGuid();
        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: new CatalogoS2Stub().ConPrograma(programa));
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("ASCENSO_COMITE_BFF_KEY", Clave).UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(Solicitud(programa))).StatusCode);
        MiembroSolicitud[] miembros = [new(Ana, false), new(Luis, true)];
        var respuesta = await client.SendAsync(Solicitud(programa, miembros));
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        var consulta = await client.SendAsync(Solicitud(programa));
        var actual = (await consulta.Content.ReadFromJsonAsync<ComiteDto>())!;
        Assert.Equal(Carlos, actual.AutorId);
        Assert.Equal("Carlos", actual.Autor);
        Assert.Equal(Luis, Assert.Single(actual.Miembros, m => m.EsJefatura).UsuarioId);
        Assert.Equal(2, actual.Miembros.Count);
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(Solicitud(programa, miembros))).StatusCode);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var decision = await db.Set<RegistroDecision>().SingleAsync();
        Assert.Equal(actual.ModificadoEnUtc, decision.OcurridoEnUtc);
        Assert.Equal(TipoDecision.ASIGNACION_EVALUADOR, decision.Tipo);
        Assert.Single(await db.OutboxMessages.ToListAsync());
        // Simula la segunda escritura después de que ambos comandos hayan leído el programa vacío.
        db.Add(Comite.Conformar(programa, Carlos, "Carlos", DateTimeOffset.UtcNow, actual.Miembros));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(2, "COMITE_VACIO")]
    [InlineData(4, "SIN_JEFATURA")]
    [InlineData(5, "MIEMBRO_DUPLICADO")]
    [InlineData(7, "ROL_EVALUADOR_REQUERIDO")]
    [InlineData(8, "VARIAS_JEFATURAS")]
    public async Task HU06_1_E2_E4_E5_E7_E8_ValidacionesHttp(int escenario, string codigo)
    {
        var programa = Guid.NewGuid();
        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: new CatalogoS2Stub().ConPrograma(programa));
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("ASCENSO_COMITE_BFF_KEY", Clave).UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        MiembroSolicitud[] miembros = escenario switch
        {
            2 => [],
            4 => [new(Ana, false)],
            5 => [new(Ana, true), new(Ana, false)],
            7 => [new(Guid.NewGuid(), true)],
            _ => [new(Ana, true), new(Luis, true)]
        };
        var respuesta = await client.SendAsync(Solicitud(programa, miembros));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(codigo, await respuesta.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(Solicitud(programa))).StatusCode);
    }

    [Fact]
    public async Task HU06_1_E6_BloqueaOtroProgramaRolYFirmaInvalida()
    {
        var programa = Guid.NewGuid();
        await using var factory = new PostulacionEvaluacionApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("ASCENSO_COMITE_BFF_KEY", Clave).UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Solicitud(programa, autorizado: false))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Solicitud(programa, [new(Ana, true)], false))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Solicitud(programa, rol: "FINANZAS"))).StatusCode);
        using var anterior = Solicitud(programa);
        anterior.Headers.Authorization = new("Bearer", Token(Carlos, "COORDINADOR", programa, claimProgramas: "programas"));
        anterior.Headers.TryAddWithoutValidation("X-Actor-Programas", programa.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(anterior)).StatusCode);
        var req = Solicitud(programa);
        req.Headers.Remove("X-Comite-Firma");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(req)).StatusCode);
        foreach (var jwt in new[] { "", Token(Carlos, "COORDINADOR", programa, false),
            Token(Carlos, "COORDINADOR", programa, key: Clave), Token(Ana, "COORDINADOR", programa) })
        {
            var falsa = Solicitud(programa);
            falsa.Headers.Authorization = jwt == "" ? null : new("Bearer", jwt);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(falsa)).StatusCode);
        }
        var cambio = Solicitud(programa, [new(Ana, true)]);
        cambio.Content = JsonContent.Create(new { miembros = new[] { new MiembroSolicitud(Luis, true) } });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(cambio)).StatusCode);
    }
}
