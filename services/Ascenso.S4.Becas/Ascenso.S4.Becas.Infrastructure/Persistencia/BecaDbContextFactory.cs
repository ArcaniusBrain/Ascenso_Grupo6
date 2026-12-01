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
        var cadenaConexion = Environment.GetEnvironmentVariable("ConnectionStrings__BecasDb")
            ?? "Host=localhost;Port=5432;Database=ascenso;Username=postgres;Password=postgres";

        var opciones = new DbContextOptionsBuilder<BecaDbContext>()
            .UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", BecaDbContext.Schema))
            .Options;

        return new BecaDbContext(opciones);
    }
}
