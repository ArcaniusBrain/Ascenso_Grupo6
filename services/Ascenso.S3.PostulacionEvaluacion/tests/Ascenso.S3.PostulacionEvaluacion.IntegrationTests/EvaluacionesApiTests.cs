using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed partial class CiclosPostulacionApiTests
{
    [Fact]
    public async Task HU07_2_SinProveedorNoAbreNiPublica()
    {
        await using var factory = new PostulacionEvaluacionApiFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        var p = await SembrarCaso(host.Services);
        var ruta = $"/api/v1/ciclos/{p.CicloId}/abrir-evaluacion";
        var apertura = new Apertura(DateTimeOffset.UtcNow.AddDays(2), 0);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(ruta, apertura)).StatusCode);
        var listado = await client.SendAsync(Peticion(HttpMethod.Get, "/api/v1/evaluaciones/periodos",
            Carlos, p.ProgramaId, "DIRECCION"));
        Assert.Null(Assert.Single((await listado.Content.ReadFromJsonAsync<PeriodoDto[]>())!).Rubrica);
        // S1 firma TipoUsuario.Nombre tal cual, incluida la tilde de la semilla de Dirección.
        using var direccionS1 = await client.SendAsync(Peticion(HttpMethod.Get, "/api/v1/evaluaciones/periodos",
            Carlos, p.ProgramaId, "Dirección"));
        Assert.Equal(HttpStatusCode.OK, direccionS1.StatusCode);
        var resultado = await client.SendAsync(Peticion(HttpMethod.Post, ruta, Carlos, p.ProgramaId, "DIRECCION", apertura));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resultado.StatusCode);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        Assert.Null((await db.CiclosPostulacion.SingleAsync()).RubricaAplicada);
        Assert.Empty(await db.OutboxMessages.ToListAsync());
    }

    private sealed class FuentePrueba : IFuenteRubrica
    {
        public Task<RubricaAplicada?> VigenteAsync(Guid programa, Guid ciclo, CancellationToken ct) =>
            Task.FromResult<RubricaAplicada?>(new(Guid.NewGuid(), ciclo, 3,
                [new(Guid.NewGuid(), "Ensayo", 100, 0, 10)], "PROMEDIO", 2));
    }

    [Fact]
    public async Task HU07_HU08_AperturaEnvioConfidencialidadYConflicto()
    {
        var reloj = new RelojPruebaMutable(DateTimeOffset.Parse("2026-11-14T03:59:59Z"));
        await using var factory = new PostulacionEvaluacionApiFactory(relojPersonalizado: reloj);
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey)
            .ConfigureServices(s => s.AddSingleton<IFuenteRubrica, FuentePrueba>()));
        using var client = host.CreateClient();
        var p = await SembrarCaso(host.Services);
        (await client.SendAsync(Asignar(p, [Ana, Luis]))).EnsureSuccessStatusCode();
        var ruta = $"/api/v1/postulaciones/{p.Id}/evaluaciones";
        Task<HttpResponseMessage> Ficha(Guid id, object? datos = null, string rol = "COMITE") =>
            client.SendAsync(Peticion(datos == null ? HttpMethod.Get : HttpMethod.Post, ruta, id, p.ProgramaId, rol, datos));
        Task<HttpResponseMessage> Abrir(string rol) => client.SendAsync(Peticion(HttpMethod.Post,
            $"/api/v1/ciclos/{p.CicloId}/abrir-evaluacion", Carlos, p.ProgramaId, rol,
            new { cierreRevision = "2026-11-15T23:59:59-04:00", version = 0 }));
        Assert.Equal(HttpStatusCode.Conflict, (await Ficha(Ana)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Abrir("COORDINADOR")).StatusCode);
        var respuesta = await Abrir("DIRECCION");
        Assert.True(respuesta.IsSuccessStatusCode, await respuesta.Content.ReadAsStringAsync());
        var rubrica = (await respuesta.Content.ReadFromJsonAsync<PeriodoDto>())!.Rubrica!;
        Assert.Equal(3, rubrica.Version);
        Assert.Equal(HttpStatusCode.Conflict, (await Abrir("DIRECCION")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ficha(Rosa)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ficha(Ana, rol: "COORDINADOR")).StatusCode);
        Edicion Nota(int puntos, int version, bool enviar) => new(rubrica.Id, version,
            [new(rubrica.Criterios.Single().Id, puntos, "Comentario")], "Observación", enviar);
        Assert.Equal(HttpStatusCode.BadRequest, (await Ficha(Ana, Nota(11, 0, false))).StatusCode);
        (await Ficha(Ana, Nota(0, 0, false))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Ficha(Ana, Nota(1, 0, true))).StatusCode);
        (await Ficha(Luis, Nota(10, 0, true))).EnsureSuccessStatusCode();
        (await Ficha(Ana, Nota(8, 1, true))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Ficha(Ana, Nota(9, 2, true))).StatusCode);
        using (var validacion = host.Services.CreateScope())
        {
            var dbAvisos = validacion.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
            // El proveedor de rúbrica se sustituye en esta prueba. La política de total es la real de producción.
            var casoReal = await dbAvisos.Postulaciones.Include(x => x.EvaluadoresAsignados).SingleAsync(x => x.Id == p.Id);
            var enviadas = await dbAvisos.Set<Evaluacion>().Where(x => x.PostulacionId == p.Id).ToArrayAsync();
            Assert.Equal(2, enviadas.Length);
            Assert.Null(casoReal.Consolidado);
            var calculo = validacion.ServiceProvider.GetRequiredService<Ascenso.S3.PostulacionEvaluacion.Domain.Servicios.ConsolidadorPuntuaciones>();
            var pendiente = calculo.Calcular(casoReal, rubrica, enviadas, DateTimeOffset.UtcNow);
            Assert.Null(pendiente.Resultado);
            Assert.Contains("total individual", pendiente.Pendiente);
            var procesador = validacion.ServiceProvider.GetRequiredService<Ascenso.S3.PostulacionEvaluacion.Infrastructure.Mensajeria.ProcesadorEventosIntegracionS3>();
            var verificar = new Ascenso.Contracts.Eventos.VerificarAvisoComiteV1(Guid.NewGuid(),Guid.NewGuid(),
                p.ProgramaId,p.CicloId,Ana,null,new DateOnly(2026,11,15),2);
            await procesador.ProcesarEventoAsync(Guid.NewGuid(),"VerificarAvisoComite.v1",JsonSerializer.Serialize(verificar));
            var mensaje = await dbAvisos.OutboxMessages.SingleAsync(m => m.CorrelationId == verificar.VerificacionId);
            var permiso = JsonSerializer.Deserialize<Ascenso.Contracts.Eventos.VigenciaAvisoComiteV1>(
                mensaje.PayloadJson,JsonSerializerOptions.Web)!;
            Assert.True(permiso.Vigente);
            Assert.False(permiso.Pendiente);
            Assert.DoesNotContain("Comentario",mensaje.PayloadJson);
        }
        var antes = await (await Ficha(Ana)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(antes.GetProperty("ajenas").EnumerateArray());
        reloj.EstablecerUtc(DateTimeOffset.Parse("2026-11-16T03:59:59Z"));
        var abierta = await (await Ficha(Ana)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(abierta.GetProperty("ajenas").EnumerateArray());
        Assert.Equal("Observación", abierta.GetProperty("propia").GetProperty("observaciones").GetString());
        reloj.EstablecerUtc(DateTimeOffset.Parse("2026-11-16T04:00:00Z"));
        var cerrada = await (await Ficha(Ana)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(cerrada.GetProperty("ajenas")[0].GetProperty("puntuaciones")[0].TryGetProperty("comentario", out _));
        Assert.Equal(Luis, cerrada.GetProperty("ajenas")[0].GetProperty("evaluadorId").GetGuid());
        var limitada = await (await Ficha(Ana, rol: "EVALUADOR")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(limitada.GetProperty("ajenas").EnumerateArray());
        Assert.Equal(HttpStatusCode.Conflict, (await Ficha(Ana, Nota(9, 2, false))).StatusCode);
        (await client.SendAsync(Declarar(p, Ana))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await Ficha(Ana)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ficha(Ana, Nota(8, 2, false))).StatusCode);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        Assert.Equal(2, await db.Set<Evaluacion>().CountAsync());
        Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "PeriodoEvaluacionAbierto.v1").ToArrayAsync());
        var evento = await db.OutboxMessages.SingleAsync(m => m.EventType == "CierreEvaluacionFijado.v1");
        var cierre = JsonSerializer.Deserialize<Ascenso.Contracts.Eventos.CierreEvaluacionFijadoV1>(
            evento.PayloadJson, JsonSerializerOptions.Web)!;
        Assert.Equal(p.CicloId, cierre.CicloId);
        Assert.Equal(new DateOnly(2026,11,15), cierre.CierreRevision);
    }
}