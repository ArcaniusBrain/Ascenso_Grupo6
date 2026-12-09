using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

/// <summary>
/// Interceptor EF Core que impide modificar o eliminar cualquier fila de AuditoriaAccesoDenegado.
/// Opera como defensa en aplicación complementaria a los permisos REVOKE y triggers BEFORE UPDATE/DELETE en BD.
/// </summary>
public sealed class AppendOnlyAuditoriaAccesoDenegadoInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ValidarInmutabilidad(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ValidarInmutabilidad(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void ValidarInmutabilidad(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<AuditoriaAccesoDenegado>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Los registros de auditoría de accesos denegados son estrictamente append-only y no pueden modificarse ni eliminarse.");
            }
        }
    }
}
