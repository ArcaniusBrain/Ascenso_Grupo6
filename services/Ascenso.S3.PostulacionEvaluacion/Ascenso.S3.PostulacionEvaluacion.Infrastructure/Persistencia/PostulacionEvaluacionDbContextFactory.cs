using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

/// <summary>
/// Fábrica de tiempo de diseño para ejecutar `dotnet ef migrations` y `dotnet ef database update`
/// sobre el schema s3_postulacion_evaluacion sin requerir credenciales en código fuente.
/// </summary>
public sealed class PostulacionEvaluacionDbContextFactory : IDesignTimeDbContextFactory<PostulacionEvaluacionDbContext>
{
    public PostulacionEvaluacionDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ASCENSO_MIGRATION_CONNECTION_STRING")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__PostulacionEvaluacionDb")
            ?? "Host=postgres;Port=5432;Database=ascenso;Username=s3_postulacion_evaluacion_migrator;Password=placeholder";

        var options = new DbContextOptionsBuilder<PostulacionEvaluacionDbContext>()
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionEvaluacionDbContext.Schema);
            })
            .Options;

        return new PostulacionEvaluacionDbContext(options);
    }
}
