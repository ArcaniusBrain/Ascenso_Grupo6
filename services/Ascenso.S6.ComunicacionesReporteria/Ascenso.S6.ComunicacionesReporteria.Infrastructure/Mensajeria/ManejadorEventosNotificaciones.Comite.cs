using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

public sealed partial class ManejadorEventosNotificaciones
{
    public const string EventoAsignacion = "AsignacionEvaluadorActualizada.v1";
    public const string EventoCierre = "CierreEvaluacionFijado.v1";
    public const string EventoVigencia = "VigenciaAvisoComite.v1";

    private async Task AsignacionAsync(AsignacionEvaluadorActualizadaV1 e, List<Guid> cola, CancellationToken ct)
    {
        if (e.AsignacionId == Guid.Empty || e.EvaluadorId == Guid.Empty || e.PostulacionId == Guid.Empty ||
            e.CicloId == Guid.Empty || e.ProgramaId == Guid.Empty || e.Version < 0)
            throw new InvalidOperationException("Asignación de comité inválida.");
        var fila = await _db.Set<AsignacionComiteLocal>().FindAsync([e.AsignacionId], ct);
        var nueva = fila == null;
        if (fila == null)
        {
            fila = new() { Id = e.AsignacionId, EvaluadorId = e.EvaluadorId, CicloId = e.CicloId,
                ProgramaId = e.ProgramaId, PostulacionId = e.PostulacionId, ReemplazaId = e.ReemplazaId };
            _db.Add(fila);
        }
        else
        {
            if (fila.EvaluadorId != e.EvaluadorId || fila.CicloId != e.CicloId ||
                fila.PostulacionId != e.PostulacionId || fila.ProgramaId != e.ProgramaId)
                throw new InvalidOperationException("No se puede reasignar la identidad de un vínculo.");
            if (fila.Version >= e.Version || !fila.Vigente) return;
        }
        fila.Version = e.Version;
        // Un reemplazo también invalida al anterior si la baja explícita aún está en tránsito.
        if (e.ReemplazaId is Guid anterior && anterior != e.AsignacionId)
        {
            var baja = await _db.Set<AsignacionComiteLocal>().SingleOrDefaultAsync(x =>
                x.Id == anterior && x.PostulacionId == e.PostulacionId && x.ProgramaId == e.ProgramaId &&
                x.CicloId == e.CicloId && x.Vigente && x.Version <= e.Version, ct);
            if (baja != null)
            {
                baja.Vigente = false;
                baja.Version = e.Version;
                await OmitirPendientesAsync(baja, ct);
            }
        }
        fila.Vigente = e.Vigente && !await _db.Set<AsignacionComiteLocal>().AnyAsync(x =>
            x.ReemplazaId == e.AsignacionId && x.PostulacionId == e.PostulacionId &&
            x.ProgramaId == e.ProgramaId && x.CicloId == e.CicloId, ct);
        if (!fila.Vigente)
        {
            await OmitirPendientesAsync(fila, ct);
            return;
        }
        if (!nueva) return;
        var nombre = await _db.ProyeccionAportes.AsNoTracking()
            .Where(x => x.ProgramaId == e.ProgramaId && x.CodigoPeriodo == e.CodigoPeriodo)
            .Select(x => x.NombrePrograma).FirstOrDefaultAsync(ct);
        var plantilla = GeneradorPlantillaNotificacion.AsignacionComite(
            string.IsNullOrWhiteSpace(nombre) ? e.ProgramaId.ToString() : nombre, e.CodigoPeriodo, e.PostulacionId);
        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(e.EvaluadorId, ct);
        await CrearEnviosPendientesAsync(e.ProgramaId, e.EvaluadorId, contacto, AvisosComite.Asignacion,
            e.AsignacionId, plantilla, false, cola, ct);
    }

    private async Task OmitirPendientesAsync(AsignacionComiteLocal fila, CancellationToken ct)
    {
        var pendientes = await _db.RegistrosEnvio.Where(x => x.SujetoId == fila.Id &&
            x.DestinatarioId == fila.EvaluadorId && x.Hito == AvisosComite.Asignacion &&
            (x.Estado == EstadoEnvio.PENDIENTE || x.Estado == EstadoEnvio.VALIDANDO)).ToListAsync(ct);
        foreach (var pendiente in pendientes) pendiente.OmitirAviso(_reloj.AhoraUtc);
    }

    private async Task CierreAsync(CierreEvaluacionFijadoV1 e, CancellationToken ct)
    {
        if (e.CicloId == Guid.Empty || e.ProgramaId == Guid.Empty || e.CierreRevision == default || e.Version < 0)
            throw new InvalidOperationException("Cierre de evaluación inválido.");
        var fila = await _db.Set<CierreComiteLocal>().FindAsync([e.CicloId], ct);
        if (fila == null)
        {
            fila = new() { Id = e.CicloId, ProgramaId = e.ProgramaId };
            _db.Add(fila);
        }
        else if (fila.ProgramaId != e.ProgramaId || fila.Version >= e.Version) return;
        fila.CodigoPeriodo = e.CodigoPeriodo;
        fila.Version = e.Version;
        fila.CierreRevision = e.CierreRevision;
    }

    private async Task VigenciaAsync(VigenciaAvisoComiteV1 e, List<Guid> cola, CancellationToken ct)
    {
        var envio = await _db.RegistrosEnvio.SingleOrDefaultAsync(x => x.Id == e.EnvioId &&
            x.DestinatarioId == e.EvaluadorId && x.Estado == EstadoEnvio.VALIDANDO &&
            x.VerificacionComiteId == e.VerificacionId, ct);
        if (envio == null) return;
        if (!e.Vigente || (envio.Hito == AvisosComite.Cierre && !e.Pendiente && !_options.RecordarEvaluacionCompleta))
        {
            envio.OmitirAviso(_reloj.AhoraUtc);
            return;
        }
        if (_reloj.AhoraUtc - envio.ActualizadoEnUtc > _options.VigenciaVerificacionComite)
            envio.DescartarVerificacion(_reloj.AhoraUtc);
        else
            envio.AutorizarIntento(e.VerificacionId, e.DiaCaracas, _reloj.AhoraUtc);
        cola.Add(envio.Id);
    }
}