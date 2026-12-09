using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

public sealed class PostulanteRepository : IPostulanteRepository
{
    public const string CodigoCedulaDuplicada = "CEDULA_DUPLICADA";
    public const string MensajeCedulaDuplicada = "Ya existe una cuenta registrada con esta cédula.";
    private const string NombreIndiceCedulaUnica = "ux_postulantes_cedula_normalizada";
    private const string NombreColumnaCedula = "cedula_normalizada";

    private readonly PostulacionEvaluacionDbContext _db;

    public PostulanteRepository(PostulacionEvaluacionDbContext db) => _db = db;

    public Task<Postulante?> ObtenerPorIdAsync(Guid postulanteId, CancellationToken ct = default) =>
        _db.Postulantes.FirstOrDefaultAsync(p => p.Id == postulanteId, ct);

    public Task<Postulante?> ObtenerPorCedulaAsync(string cedulaNormalizada, CancellationToken ct = default)
    {
        var cedula = new Cedula(cedulaNormalizada);
        return _db.Postulantes.FirstOrDefaultAsync(p => p.Cedula == cedula, ct);
    }

    public Task<bool> ExisteCedulaAsync(
        string cedulaNormalizada,
        Guid? excluirPostulanteId = null,
        CancellationToken ct = default)
    {
        var cedula = new Cedula(cedulaNormalizada);
        var query = _db.Postulantes.AsNoTracking().Where(p => p.Cedula == cedula);

        if (excluirPostulanteId.HasValue)
        {
            query = query.Where(p => p.Id != excluirPostulanteId.Value);
        }

        return query.AnyAsync(ct);
    }

    public async Task AgregarAsync(Postulante postulante, CancellationToken ct = default)
    {
        await _db.Postulantes.AddAsync(postulante, ct);
    }

    public async Task<int> GuardarCambiosAsync(CancellationToken ct = default)
    {
        try
        {
            return await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (EsViolacionUnicidadCedula(ex))
        {
            throw new ExcepcionDeDominio(MensajeCedulaDuplicada, CodigoCedulaDuplicada);
        }
    }

    public static bool EsViolacionUnicidadCedula(DbUpdateException ex)
    {
        for (Exception? actual = ex; actual is not null; actual = actual.InnerException)
        {
            if (actual is PostgresException pgEx
                && string.Equals(pgEx.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal))
            {
                if (string.Equals(pgEx.ConstraintName, NombreIndiceCedulaUnica, StringComparison.OrdinalIgnoreCase)
                    || (pgEx.ConstraintName?.Contains(NombreColumnaCedula, StringComparison.OrdinalIgnoreCase) ?? false)
                    || pgEx.MessageText.Contains(NombreIndiceCedulaUnica, StringComparison.OrdinalIgnoreCase)
                    || pgEx.MessageText.Contains(NombreColumnaCedula, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            var mensaje = actual.Message;
            if (!string.IsNullOrEmpty(mensaje)
                && ((mensaje.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
                     && mensaje.Contains(NombreColumnaCedula, StringComparison.OrdinalIgnoreCase))
                    || mensaje.Contains(NombreIndiceCedulaUnica, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }
}
