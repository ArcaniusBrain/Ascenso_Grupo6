using System.Net;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed partial class CiclosPostulacionApiTests
{
    private sealed class PostgresAisladoAttribute : FactAttribute
    {
        public PostgresAisladoAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASCENSO_HU39_TEST_PG")))
                Skip = "Requiere una base PostgreSQL local vacía y exclusiva de pruebas HU-39.";
        }
    }

    [PostgresAislado]
    public async Task HU39_1_E3_E8_HU06_2_E5_E6_MigracionHistoricaYConflictoSimultaneo()
    {
        var conn = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ASCENSO_HU39_TEST_PG"));
        Assert.Equal("127.0.0.1", conn.Host);
        Assert.StartsWith("ascenso_hu39_test_", conn.Database!);
        await using var factory = new WebApplicationFactory<Program>();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey)
            .UseSetting("ConnectionStrings:PostulacionEvaluacionDb", conn.ConnectionString));
        using var client = host.CreateClient();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        Assert.True(db.Database.IsNpgsql());
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        var p = await SembrarCaso(host.Services);
        var actual = await db.Postulaciones.SingleAsync();
        actual.AsignarEvaluador(Ana);
        actual.AsignarEvaluador(Luis);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        // Recrear la forma previa de ambas asignaciones sin tocar otras bases.
        await db.GetService<IMigrator>().MigrateAsync("20261229220743_AgregarComites");
        await db.Database.MigrateAsync();
        var previas = await db.Set<AsignacionEvaluador>().AsNoTracking().ToListAsync();
        Assert.Equal(2, previas.Select(a => a.Id).Distinct().Count());
        Assert.All(previas, a => Assert.NotEqual(Guid.Empty, a.Id));
        var respuestas = await Task.WhenAll(client.SendAsync(Declarar(p, Luis)), client.SendAsync(Declarar(p, Luis)));
        Assert.Contains(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Contains(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
        var caso = Assert.Single(await Bandeja(client, p));
        var carrera = await Task.WhenAll(
            client.SendAsync(Asignar(p, [Ana, Rosa], version: caso.Version)),
            client.SendAsync(Declarar(p, Rosa)));
        Assert.True(carrera[1].IsSuccessStatusCode, await carrera[1].Content.ReadAsStringAsync());
        Assert.Contains(carrera[0].StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.BadRequest, HttpStatusCode.Conflict });
        Assert.Empty(await Bandeja(client, p, Rosa));
        Assert.Equal(Ana, Assert.Single((await Bandeja(client, p)).Single().Evaluadores, e => e.Vigente).UsuarioId);
        Assert.Equal(2, await db.Conflictos.CountAsync());
        await Assert.ThrowsAsync<PostgresException>(() => db.Conflictos.ExecuteDeleteAsync());
        Assert.Equal(2, await db.Conflictos.CountAsync());
    }
}
