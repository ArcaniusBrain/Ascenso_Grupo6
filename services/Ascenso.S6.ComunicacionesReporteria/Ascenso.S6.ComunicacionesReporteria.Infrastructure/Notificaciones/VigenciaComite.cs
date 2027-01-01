using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;

internal sealed class VigenciaComite(ComunicacionesDbContext db, IRelojNegocio reloj,
    IRepositorioCorrelacionNotificaciones contactos,
    Microsoft.Extensions.Options.IOptions<NotificacionesOptions> opciones) : IVigenciaComite
{
    public async Task<bool> PrepararIntentoAsync(RegistroEnvio envio, CancellationToken ct)
    {
        var asignacion = envio.Hito == AvisosComite.Asignacion;
        var activas = db.Set<AsignacionComiteLocal>().AsNoTracking().Where(a => a.Vigente &&
            a.EvaluadorId == envio.DestinatarioId && a.ProgramaId == envio.ProgramaId);
        var ciclo = await activas.Where(a => asignacion ? a.Id == envio.SujetoId : a.CicloId == envio.SujetoId)
            .Select(a => a.CicloId).FirstOrDefaultAsync(ct);
        var cierre = await db.Set<CierreComiteLocal>().AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == ciclo && c.ProgramaId == envio.ProgramaId, ct);
        if (ciclo == Guid.Empty || cierre?.CierreRevision < reloj.HoyCaracas ||
            (!asignacion && (cierre == null || cierre.CierreRevision.DayNumber - reloj.HoyCaracas.DayNumber != envio.AnticipacionDias)))
        {
            envio.OmitirAviso(reloj.AhoraUtc);
            return false;
        }

        if (envio.DiaValidado != reloj.HoyCaracas ||
            reloj.AhoraUtc - envio.ActualizadoEnUtc > opciones.Value.VigenciaVerificacionComite)
        {
            var solicitud = new VerificarAvisoComiteV1(envio.Id, Guid.NewGuid(), envio.ProgramaId, ciclo,
                envio.DestinatarioId, asignacion ? envio.SujetoId : null, cierre?.CierreRevision, envio.AnticipacionDias);
            envio.SolicitarVigencia(solicitud.VerificacionId, reloj.AhoraUtc);
            db.OutboxMessages.Add(OutboxMessage.Crear(solicitud.VerificacionId, "VerificarAvisoComite.v1", 1,
                JsonSerializer.Serialize(solicitud, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                envio.Id, envio.Id, reloj.AhoraUtc));
            return false;
        }

        var contacto = await contactos.ObtenerContactoUsuarioAsync(envio.DestinatarioId, ct);
        if (contacto != null && contacto.TipoUsuario?.Trim().ToUpperInvariant() is not ("EVALUADOR" or "COMITE"))
        {
            envio.OmitirAviso(reloj.AhoraUtc);
            return false;
        }
        envio.ActualizarDestino(envio.Canal == CanalNotificacionTipo.Correo ? contacto?.Correo : contacto?.Telefono);
        return true;
    }
}