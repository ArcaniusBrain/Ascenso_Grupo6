using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Fábrica de tiempo de diseño para generar migraciones EF Core de S4 sin depender de credenciales reales.
/// </summary>
public sealed class BecaDbContextFactory : IDesignTimeDbContextFactory<BecaDbContext>
{
    public BecaDbContext CreateDbContext(string[] args)
    {
        var cadenaConexion = Environment.GetEnvironmentVariable("ASCENSO_MIGRATION_CONNECTION_STRING")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__BecasDb")
            ?? "Host=postgres;Port=5432;Database=ascenso;Username=s4_becas_migrator;Password=placeholder";

        var opciones = new DbContextOptionsBuilder<BecaDbContext>()
            .UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", BecaDbContext.Schema))
            .Options;

        return new BecaDbContext(opciones);
    }
}
