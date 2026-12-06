using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;

/// <summary>
/// Fábrica de tiempo de diseño para generar migraciones EF Core de S5 sin depender de credenciales reales.
/// </summary>
public sealed class SeguimientoDbContextFactory : IDesignTimeDbContextFactory<SeguimientoDbContext>
{
    public SeguimientoDbContext CreateDbContext(string[] args)
    {
        var cadenaConexion = Environment.GetEnvironmentVariable("ASCENSO_MIGRATION_CONNECTION_STRING")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__SeguimientoDb")
            ?? "Host=postgres;Port=5432;Database=ascenso;Username=s5_seguimiento_migrator;Password=placeholder";

        var opciones = new DbContextOptionsBuilder<SeguimientoDbContext>()
            .UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SeguimientoDbContext.Schema))
            .Options;

        return new SeguimientoDbContext(opciones);
    }
}
