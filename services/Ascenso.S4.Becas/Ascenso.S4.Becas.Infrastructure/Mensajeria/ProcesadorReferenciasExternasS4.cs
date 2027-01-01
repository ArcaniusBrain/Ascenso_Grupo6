using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

/// <summary>
/// Proyecta en <c>s4_becas</c> las referencias externas publicadas por otros microservicios:
/// <list type="bullet">
/// <item><c>PostulacionSeleccionada.v1</c> (S3 → <c>postulaciones_seleccionadas</c>, RF-15)</item>
/// <item><c>UsuarioRegistrado.v1</c> (S1 → <c>referencia_personas</c>, RF-18)</item>
/// <item><c>ConvenioUniversidadActualizado.v1</c> (S2 → <c>referencia_universidades</c>, RF-19)</item>
/// <item><c>ProgramaActualizado.v1</c>, <c>CompromisoRequerido.v1</c>, <c>CondicionesPermanenciaConfiguradas.v1</c>
/// y <c>AporteRegistrado.v1</c> (S2 → <c>referencia_programas</c>, RF-15/16/17/19)</item>
/// </list>
/// Garantiza idempotencia atómica mediante <c>InboxMessages</c> en la misma transacción (ADR-13).
/// </summary>
public sealed class ProcesadorReferenciasExternasS4(BecaDbContext db, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s4.referencias-externas";
    public const string EventoPostulacionSeleccionada = "PostulacionSeleccionada.v1";
    public const string EventoUsuarioRegistrado = "UsuarioRegistrado.v1";
    public const string EventoConvenioUniversidadActualizado = "ConvenioUniversidadActualizado.v1";
    public const string EventoProgramaActualizado = "ProgramaActualizado.v1";
    public const string EventoCompromisoRequerido = "CompromisoRequerido.v1";
    public const string EventoCondicionesPermanencia = "CondicionesPermanenciaConfiguradas.v1";
    public const string EventoAporteRegistrado = "AporteRegistrado.v1";

    public static bool EsRelevante(string eventType) =>
        eventType.Trim() is EventoPostulacionSeleccionada
            or EventoUsuarioRegistrado
            or EventoConvenioUniversidadActualizado
            or EventoProgramaActualizado
            or EventoCompromisoRequerido
            or EventoCondicionesPermanencia
            or EventoAporteRegistrado;

    public async Task<ResultadoConsumoEvento> ProcesarEventoAsync(
        Guid eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct = default)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId obligatorio para idempotencia Inbox.", nameof(eventId));
        }

        var tipo = eventType.Trim();
        if (!EsRelevante(tipo))
        {
            return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        var yaProcesado = await db.InboxMessages
            .AsNoTracking()
            .AnyAsync(x => x.ConsumerName == NombreConsumidor && x.EventId == eventId, ct);

        if (yaProcesado)
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        switch (tipo)
        {
            case EventoPostulacionSeleccionada:
                await ProyectarPostulacionSeleccionadaAsync(payloadJson, ct);
                break;

            case EventoUsuarioRegistrado:
                await ProyectarUsuarioRegistradoAsync(payloadJson, ct);
                break;

            case EventoConvenioUniversidadActualizado:
                await ProyectarUniversidadActualizadaAsync(payloadJson, ct);
                break;

            case EventoProgramaActualizado:
                await ProyectarProgramaActualizadoAsync(payloadJson, ct);
                break;

            case EventoCompromisoRequerido:
                await ProyectarCompromisoProgramaAsync(payloadJson, ct);
                break;

            case EventoCondicionesPermanencia:
                await ProyectarCondicionesProgramaAsync(payloadJson, ct);
                break;

            case EventoAporteRegistrado:
                await ProyectarAporteProgramaAsync(payloadJson, ct);
                break;
        }

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }

    private async Task ProyectarPostulacionSeleccionadaAsync(string payloadJson, CancellationToken ct)
    {
        var ev = ProcesadorEventosBeneficios.Deserializar<PostulacionSeleccionadaV1>(payloadJson);
        if (ev.PostulacionId == Guid.Empty)
        {
            return;
        }

        var existe = await db.PostulacionesSeleccionadas
            .AsNoTracking()
            .AnyAsync(p => p.PostulacionId == ev.PostulacionId, ct);

        if (existe)
        {
            return;
        }

        var origen = string.IsNullOrWhiteSpace(ev.OrigenSeleccion) ? "Ranking" : ev.OrigenSeleccion.Trim();
        db.PostulacionesSeleccionadas.Add(new ReferenciaPostulacionSeleccionada(
            postulacionId: ev.PostulacionId,
            postulanteId: ev.PostulanteId,
            programaId: ev.ProgramaId,
            universidadId: Guid.Empty,
            cicloId: ev.CicloId,
            codigoPeriodo: ev.CodigoPeriodo.Trim(),
            estadoPostulacion: "EnEvaluacion",
            origenSeleccion: origen,
            actualizadoUtc: reloj.AhoraUtc));
    }

    private async Task ProyectarUsuarioRegistradoAsync(string payloadJson, CancellationToken ct)
    {
        var ev = ProcesadorEventosBeneficios.Deserializar<UsuarioRegistradoV1>(payloadJson);
        if (ev.UsuarioId == Guid.Empty)
        {
            return;
        }

        var existe = await db.ReferenciasPersonas
            .AsNoTracking()
            .AnyAsync(p => p.PersonaId == ev.UsuarioId, ct);

        if (existe)
        {
            return;
        }

        var cedula = string.IsNullOrWhiteSpace(ev.Cedula) ? ev.UsuarioId.ToString("N")[..12] : ev.Cedula.Trim();
        db.ReferenciasPersonas.Add(new ReferenciaPersona(ev.UsuarioId, cedula, cedula));
    }

    private async Task ProyectarUniversidadActualizadaAsync(string payloadJson, CancellationToken ct)
    {
        var ev = ProcesadorEventosBeneficios.Deserializar<ConvenioUniversidadActualizadoV1>(payloadJson);
        if (ev.UniversidadId == Guid.Empty || string.IsNullOrWhiteSpace(ev.Nombre))
        {
            return;
        }

        var actual = await db.ReferenciasUniversidades
            .FirstOrDefaultAsync(u => u.UniversidadId == ev.UniversidadId, ct);

        if (actual is null)
        {
            db.ReferenciasUniversidades.Add(new ReferenciaUniversidad(ev.UniversidadId, ev.Nombre.Trim()));
        }
        else
        {
            actual.ActualizarNombre(ev.Nombre);
        }
    }

    private async Task ProyectarProgramaActualizadoAsync(string payloadJson, CancellationToken ct)
    {
        var ev = ProcesadorEventosBeneficios.Deserializar<ProgramaActualizadoV1>(payloadJson);
        if (ev.ProgramaId == Guid.Empty || string.IsNullOrWhiteSpace(ev.Nombre))
        {
            return;
        }

        var alcance = ParsearAlcance(ev.Alcance);
        var modalidad = ParsearModalidad(ev.ModalidadPago);

        var actual = await db.ReferenciasProgramas
            .FirstOrDefaultAsync(p => p.ProgramaId == ev.ProgramaId, ct);

        if (actual is null)
        {
            db.ReferenciasProgramas.Add(new ReferenciaPrograma(
                ev.ProgramaId,
                ev.Nombre.Trim(),
                alcance,
                modalidad: modalidad,
                exigeCompromiso: false,
                tieneCondicionesPermanencia: false,
                montoPorPeriodo: ev.MontoPorPeriodo > 0m ? ev.MontoPorPeriodo : null));
        }
        else
        {
            actual.ActualizarDesdeCatalogo(ev.Nombre, alcance, modalidad, ev.MontoPorPeriodo);
        }
    }

    private async Task ProyectarCompromisoProgramaAsync(string payloadJson, CancellationToken ct)
    {
        var ev = ProcesadorEventosBeneficios.Deserializar<CompromisoRequeridoV1>(payloadJson);
        if (ev.ProgramaId == Guid.Empty)
        {
            return;
        }

        var actual = await db.ReferenciasProgramas
            .FirstOrDefaultAsync(p => p.ProgramaId == ev.ProgramaId, ct);

        if (actual is null)
        {
            db.ReferenciasProgramas.Add(new ReferenciaPrograma(
                ev.ProgramaId,
                $"Programa {ev.ProgramaId:N}",
                Alcance.Parcial,
                exigeCompromiso: ev.ExigeCompromiso,
                tieneCondicionesPermanencia: false,
                condicionesCompromiso: ev.CondicionesCompromiso));
        }
        else
        {
            actual.ActualizarCompromiso(ev.ExigeCompromiso, ev.CondicionesCompromiso);
        }
    }

    private async Task ProyectarCondicionesProgramaAsync(string payloadJson, CancellationToken ct)
    {
        var ev = ProcesadorEventosBeneficios.Deserializar<CondicionesPermanenciaConfiguradasV1>(payloadJson);
        if (ev.ProgramaId == Guid.Empty)
        {
            return;
        }

        var actual = await db.ReferenciasProgramas
            .FirstOrDefaultAsync(p => p.ProgramaId == ev.ProgramaId, ct);

        if (actual is null)
        {
            actual = new ReferenciaPrograma(
                ev.ProgramaId,
                $"Programa {ev.ProgramaId:N}",
                Alcance.Parcial,
                tieneCondicionesPermanencia: true);
            db.ReferenciasProgramas.Add(actual);
        }

        actual.ActualizarCondicionesPermanencia(
            ev.PromedioMinimo,
            ev.ExigeHorasServicio ? ev.HorasServicio : 0,
            ev.ReportesExigidos ?? []);
    }

    private async Task ProyectarAporteProgramaAsync(string payloadJson, CancellationToken ct)
    {
        var ev = ProcesadorEventosBeneficios.Deserializar<AporteRegistradoV1>(payloadJson);
        if (ev.ProgramaId == Guid.Empty || ev.Monto <= 0m)
        {
            return;
        }

        var actual = await db.ReferenciasProgramas
            .FirstOrDefaultAsync(p => p.ProgramaId == ev.ProgramaId, ct);

        if (actual is null)
        {
            actual = new ReferenciaPrograma(
                ev.ProgramaId,
                $"Programa {ev.ProgramaId:N}",
                Alcance.Parcial,
                tieneCondicionesPermanencia: false,
                presupuestoAprobado: ev.Monto);
            db.ReferenciasProgramas.Add(actual);
        }
        else
        {
            actual.SumarAporteAprobado(ev.Monto);
        }
    }

    private static Alcance ParsearAlcance(string? valor) =>
        string.Equals(valor?.Trim(), "COMPLETO", StringComparison.OrdinalIgnoreCase)
            ? Alcance.Completo
            : Alcance.Parcial;

    private static ModalidadPago ParsearModalidad(string? valor) =>
        valor?.Trim().ToUpperInvariant() switch
        {
            "MENSUAL" => ModalidadPago.Mensual,
            "DIRECTO_UNIVERSIDAD" => ModalidadPago.DirectoUniversidad,
            _ => ModalidadPago.PorPeriodo
        };
}
