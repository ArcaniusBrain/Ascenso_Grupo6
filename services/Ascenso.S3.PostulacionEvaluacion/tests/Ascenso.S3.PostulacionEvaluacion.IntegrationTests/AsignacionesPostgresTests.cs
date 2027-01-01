using System.Net;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using System.Net.Http.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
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

    private static async Task VerificarEnviosConcurrentes(HttpClient client, Postulacion p, PostulacionEvaluacionDbContext db)
    {
        var abrir = Peticion(HttpMethod.Post, $"/api/v1/ciclos/{p.CicloId}/abrir-evaluacion",
            Carlos, p.ProgramaId, "DIRECCION", new Apertura(DateTimeOffset.UtcNow.AddDays(2), 0));
        var resultado = await client.SendAsync(abrir);
        Assert.True(resultado.IsSuccessStatusCode, await resultado.Content.ReadAsStringAsync());
        var rubrica = (await resultado.Content.ReadFromJsonAsync<PeriodoDto>())!.Rubrica!;
        Task<HttpResponseMessage> Guardar(Guid usuario, int puntos, int version) =>
            client.SendAsync(Peticion(HttpMethod.Post, $"/api/v1/postulaciones/{p.Id}/evaluaciones",
                usuario, p.ProgramaId, "COMITE", new Edicion(rubrica.Id, version,
                    [new(rubrica.Criterios.Single().Id, puntos, "Independiente")], null, version == 1)));
        Evaluacion? borradorAnterior = null;
        foreach (var version in new[] { 0, 1 })
        {
            var respuestas = await Task.WhenAll(Guardar(Ana, 6, version), Guardar(Luis, 9, version));
            foreach (var r in respuestas) Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
            if (version == 0)
            {
                borradorAnterior = await db.Set<Evaluacion>().SingleAsync(e => e.EvaluadorId == Ana);
                Assert.Equal(1, borradorAnterior.Version);
                Assert.Null(borradorAnterior.EnviadaUtc);
            }
        }

        // El contexto local aún conserva la versión previa al envío HTTP de Ana.
        Assert.NotNull(borradorAnterior);
        borradorAnterior.Guardar(rubrica, 1, [], "Edición obsoleta", false, DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        var duplicada = new Evaluacion(p.Id, Ana, rubrica);
        duplicada.Guardar(rubrica, 0, [], null, false, DateTimeOffset.UtcNow);
        db.Add(duplicada);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("IX_evaluaciones_PostulacionId_EvaluadorId", postgres.ConstraintName);
        db.ChangeTracker.Clear();

        var ciclo = await db.CiclosPostulacion.AsNoTracking().SingleAsync();
        Assert.Equal(rubrica.Id, ciclo.RubricaAplicada!.Id);
        Assert.Equal(rubrica.Criterios.Single(), ciclo.RubricaAplicada.Criterios.Single());
        Assert.Equal(Carlos, ciclo.AbiertoPor);
        Assert.NotNull(ciclo.CierreRevision);
        var notas = await db.Set<Evaluacion>().AsNoTracking().ToListAsync();
        Assert.Equal(2, notas.Count);
        Assert.All(notas, n =>
        {
            Assert.NotNull(n.EnviadaUtc);
            Assert.Equal(2, n.Version);
            Assert.Equal(rubrica.Id, n.RubricaAplicadaId);
            Assert.Equal("Independiente", n.Puntuaciones.Single().Comentario);
        });
        Assert.Equal(6m, notas.Single(n => n.EvaluadorId == Ana).Puntuaciones.Single().Puntos);
        Assert.Equal(9m, notas.Single(n => n.EvaluadorId == Luis).Puntuaciones.Single().Puntos);
    }

    [PostgresAislado]
    public async Task HU39_1_E3_E8_HU06_2_E5_E6_MigracionHistoricaYConflictoSimultaneo()
    {
        var conn = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ASCENSO_HU39_TEST_PG"));
        Assert.Equal("127.0.0.1", conn.Host);
        Assert.StartsWith("ascenso_hu39_test_", conn.Database!);
        await using var factory = new WebApplicationFactory<Program>();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey)
            .UseSetting("ConnectionStrings:PostulacionEvaluacionDb", conn.ConnectionString)
            .ConfigureServices(s => s.AddSingleton<IFuenteRubrica, FuentePrueba>()
                .AddSingleton<IPoliticaTotal, FondosPrueba>().AddSingleton<IFondosSeleccion, FondosPrueba>()));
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
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var comite = await db.Set<Comite>().AsNoTracking().SingleAsync();
        Assert.Equal(p.ProgramaId, comite.ProgramaId);
        Assert.Contains(comite.Miembros, m => m.UsuarioId == Ana);
        Assert.Contains(comite.Miembros, m => m.UsuarioId == Luis);
        var previas = await db.Set<AsignacionEvaluador>().AsNoTracking().ToListAsync();
        Assert.Contains(previas, a => a.EvaluadorUsuarioId == Ana && a.RetiradaEnUtc == null);
        Assert.Contains(previas, a => a.EvaluadorUsuarioId == Luis && a.RetiradaEnUtc == null);
        Assert.Equal(2, previas.Select(a => a.Id).Distinct().Count());
        Assert.All(previas, a => Assert.NotEqual(Guid.Empty, a.Id));
        await VerificarEnviosConcurrentes(client, p, db);
        var consolidada = await db.Postulaciones.AsNoTracking().SingleAsync();
        Assert.Equal(7.5m, consolidada.Consolidado!.Total);
        Assert.True(consolidada.Consolidado.Discrepancia);
        Assert.Equal(1, await db.Set<RegistroDecision>().CountAsync(d => d.Tipo == TipoDecision.CONSOLIDACION));
        var raiz = $"/api/v1/ciclos/{p.CicloId}/";
        var ranking = await client.SendAsync(Peticion(HttpMethod.Get, raiz + "ranking", Carlos, p.ProgramaId, "COORDINADOR"));
        Assert.True(ranking.IsSuccessStatusCode, await ranking.Content.ReadAsStringAsync());
        var vista = (await ranking.Content.ReadFromJsonAsync<VistaSeleccion>())!;
        var decision = new DecisionSeleccion([p.Id], "Revisión documentada", Guid.NewGuid(), vista.Revision);
        Task<HttpResponseMessage> Confirmar() => client.SendAsync(Peticion(HttpMethod.Post, raiz + "seleccion",
            Carlos, p.ProgramaId, "COORDINADOR", decision));
        foreach (var respuesta in await Task.WhenAll(Confirmar(), Confirmar()))
            Assert.True(respuesta.IsSuccessStatusCode, await respuesta.Content.ReadAsStringAsync());
        Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.EventType == "PostulacionSeleccionada.v1"));
        Assert.Equal(1, await db.Set<RegistroDecision>().CountAsync(d => d.Tipo == TipoDecision.CASO_LIMITE_RESUELTO));
        Assert.Equal(EstadoPostulacion.EnEvaluacion, (await db.Postulaciones.AsNoTracking().SingleAsync()).Estado);
        var reversion = await Assert.ThrowsAsync<PostgresException>(() =>
            db.GetService<IMigrator>().MigrateAsync("20261229224246_ConflictosYAsignaciones"));
        Assert.Equal(PostgresErrorCodes.RaiseException, reversion.SqlState);
        Assert.Equal(2, await db.Set<Evaluacion>().CountAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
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
