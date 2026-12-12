using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

public sealed class RegistroAuditoriaAccesoDenegadoEf : IRegistroAuditoriaAccesoDenegado
{
    private readonly PostulacionEvaluacionDbContext _db;

    public RegistroAuditoriaAccesoDenegadoEf(PostulacionEvaluacionDbContext db) => _db = db;

    public async Task RegistrarAsync(EntradaAuditoriaAccesoDenegado entrada, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        var registro = AuditoriaAccesoDenegado.Crear(
            entrada.ActorUsuarioId,
            entrada.ActorRol,
            entrada.RecursoTipo,
            entrada.RecursoId,
            entrada.Accion,
            entrada.Motivo,
            entrada.CorrelationId,
            entrada.OcurridoEnUtc);

        await _db.AuditoriaAccesosDenegados.AddAsync(registro, ct);
        await _db.SaveChangesAsync(ct);
    }
}

public sealed class UnidadAtomicaPostulacionEvaluacionEf : IUnidadAtomicaPostulacionEvaluacion
{
    private readonly PostulacionEvaluacionDbContext _db;

    public UnidadAtomicaPostulacionEvaluacionEf(PostulacionEvaluacionDbContext db) => _db = db;

    public Task<RegistroDecision> ConfirmarConDecisionAsync(
        Func<CancellationToken, Task<RegistroDecision>> ejecutarOperacion,
        CancellationToken ct = default)
    {
        return UnidadAtomicaDecisiones.ConfirmarAsync(
            _db,
            ejecutarOperacion,
            cancellationToken: ct);
    }
}
