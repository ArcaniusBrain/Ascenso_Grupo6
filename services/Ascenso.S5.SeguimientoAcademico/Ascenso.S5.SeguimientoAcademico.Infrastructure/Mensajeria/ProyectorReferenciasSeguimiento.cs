using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;

public enum ResultadoConsumoEvento
{
    PROCESADO = 1,
    DUPLICADO_OMITIDO = 2,
    EVENTO_NO_RELEVANTE = 3
}

/// <summary>
/// Proyector idempotente de las referencias locales de S5 (design.md §4, ADR-13): actualiza referencia_becas con
/// BecaActivada.v1 (S4), referencia_periodos con PeriodoAbierto.v1 y PeriodoMarcadoActual.v1 (S2),
/// referencia_universidades con ConvenioUniversidadActualizado.v1 (S2) y referencia_condiciones_programa con
/// CondicionesPermanenciaConfiguradas.v1 (S2), y registra en EvaluacionCumplimiento la consecuencia de
/// ConsecuenciaPermanenciaAplicada.v1 (S4, HU-25.2), registrando el InboxMessage en la misma transacción. Acepta el payload solo o envuelto en el sobre común (S2 y S4 publican de forma distinta).
/// </summary>
public sealed class ProyectorReferenciasSeguimiento(SeguimientoDbContext db, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s5.referencias-seguimiento";
    public const string EventoBecaActivada = "BecaActivada.v1";
    public const string EventoPeriodoMarcadoActual = "PeriodoMarcadoActual.v1";
    public const string EventoCondicionesPermanencia = "CondicionesPermanenciaConfiguradas.v1";
    public const string EventoConsecuenciaAplicada = "ConsecuenciaPermanenciaAplicada.v1";
    public const string EventoPeriodoAbierto = "PeriodoAbierto.v1";
    public const string EventoConvenioUniversidad = "ConvenioUniversidadActualizado.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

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

        var yaProcesado = await db.InboxMessages
            .AsNoTracking()
            .AnyAsync(x => x.ConsumerName == NombreConsumidor && x.EventId == eventId, ct);

        if (yaProcesado)
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        switch (eventType.Trim())
        {
            case EventoBecaActivada:
                await ProyectarBecaActivadaAsync(Deserializar<BecaActivadaV1>(payloadJson), ct);
                break;

            case EventoPeriodoMarcadoActual:
                await ProyectarPeriodoMarcadoActualAsync(Deserializar<PeriodoMarcadoActualV1>(payloadJson), ct);
                break;
            case EventoCondicionesPermanencia:
                await ProyectarCondicionesPermanenciaAsync(Deserializar<CondicionesPermanenciaConfiguradasV1>(payloadJson), ct);
                break;
            case EventoConsecuenciaAplicada:
                await RegistrarConsecuenciaAsync(Deserializar<ConsecuenciaPermanenciaAplicadaV1>(payloadJson), ct);
                break;
            case EventoPeriodoAbierto:
                await AsegurarPeriodoAsync(Deserializar<PeriodoAbiertoV1>(payloadJson).CodigoPeriodo, ct);
                break;
            case EventoConvenioUniversidad:
                await ProyectarConvenioAsync(Deserializar<ConvenioUniversidadActualizadoV1>(payloadJson), ct);
                break;

            default:
                return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, eventType, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }

    /// <summary>Lee el payload directo o el campo <c>payload</c> del sobre <c>IntegrationEventEnvelope</c>.</summary>
    public static T Deserializar<T>(string json)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;

        if (raiz.ValueKind == JsonValueKind.Object)
        {
            foreach (var propiedad in raiz.EnumerateObject())
            {
                if (string.Equals(propiedad.Name, "payload", StringComparison.OrdinalIgnoreCase)
                    && propiedad.Value.ValueKind == JsonValueKind.Object)
                {
                    return propiedad.Value.Deserialize<T>(JsonOptions)
                        ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
                }
            }
        }

        return raiz.Deserialize<T>(JsonOptions)
            ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
    }

    private async Task ProyectarBecaActivadaAsync(BecaActivadaV1 evento, CancellationToken ct)
    {
        var existente = await db.ReferenciasBecas.FirstOrDefaultAsync(b => b.BecaId == evento.BecaId, ct);
        var universidad = evento.UniversidadId is { } u && u != Guid.Empty ? u : (Guid?)null;

        if (existente is null)
        {
            await db.ReferenciasBecas.AddAsync(
                new ReferenciaBecaSeguimiento
                {
                    BecaId = evento.BecaId,
                    ProgramaId = evento.ProgramaId,
                    UniversidadId = universidad,
                    PostulanteId = evento.PostulanteId,
                    // Convención de S4: el PostulanteId identifica al usuario dueño de la beca (design.md §4).
                    PropietarioUsuarioId = evento.PostulanteId,
                    CodigoPeriodo = evento.CodigoPeriodo
                },
                ct);
            return;
        }

        existente.ProgramaId = evento.ProgramaId;
        existente.CodigoPeriodo = evento.CodigoPeriodo;
        // Un mensaje v1 sin universidad no borra la universidad ya conocida.
        existente.UniversidadId = universidad ?? existente.UniversidadId;
    }

    private async Task ProyectarPeriodoMarcadoActualAsync(PeriodoMarcadoActualV1 evento, CancellationToken ct)
    {
        await AsegurarPeriodoAsync(evento.CodigoPeriodo, ct);

        if (!string.IsNullOrWhiteSpace(evento.CodigoPeriodoAnterior))
        {
            await AsegurarPeriodoAsync(evento.CodigoPeriodoAnterior, ct);
        }
    }

    /// <summary>
    /// Upsert de la foto completa de condiciones de permanencia por programa (RF-25, design.md §3). Una foto con
    /// <c>ActualizadoEnUtc</c> anterior a la guardada se descarta: los eventos pueden llegar desordenados
    /// (garantía 4 de contracts/EVENTOS_E_INTERFACES.md). El Inbox se registra igual para no reprocesarla.
    /// </summary>
    private async Task ProyectarCondicionesPermanenciaAsync(CondicionesPermanenciaConfiguradasV1 evento, CancellationToken ct)
    {
        var reportes = string.Join(
            ReferenciaCondicionesPrograma.SeparadorReportes,
            (evento.ReportesExigidos ?? []).Select(r => (r ?? string.Empty).Trim()).Where(r => r.Length > 0));

        var existente = await db.ReferenciasCondicionesPrograma.FirstOrDefaultAsync(c => c.ProgramaId == evento.ProgramaId, ct);
        if (existente is null)
        {
            await db.ReferenciasCondicionesPrograma.AddAsync(
                new ReferenciaCondicionesPrograma
                {
                    ProgramaId = evento.ProgramaId,
                    PromedioMinimo = evento.PromedioMinimo,
                    ExigeHorasServicio = evento.ExigeHorasServicio,
                    HorasServicio = evento.ExigeHorasServicio ? evento.HorasServicio : null,
                    ReportesExigidos = reportes,
                    ActualizadoEnUtc = evento.ActualizadoEnUtc
                },
                ct);
            return;
        }

        if (evento.ActualizadoEnUtc < existente.ActualizadoEnUtc)
        {
            return;
        }

        existente.PromedioMinimo = evento.PromedioMinimo;
        existente.ExigeHorasServicio = evento.ExigeHorasServicio;
        existente.HorasServicio = evento.ExigeHorasServicio ? evento.HorasServicio : null;
        existente.ReportesExigidos = reportes;
        existente.ActualizadoEnUtc = evento.ActualizadoEnUtc;
    }

    /// <summary>
    /// Refleja en la evaluación la consecuencia que S4 aplicó (HU-25.2, DDD-18; design.md §7) mediante
    /// <see cref="EvaluacionCumplimiento.RegistrarConsecuencia"/>. No deja RegistroDecision: la decisión ya está
    /// registrada en S4. Un código desconocido o una evaluación que S5 no tiene se ignoran (el Inbox se marca igual).
    /// </summary>
    private async Task RegistrarConsecuenciaAsync(ConsecuenciaPermanenciaAplicadaV1 evento, CancellationToken ct)
    {
        if (!Enum.TryParse<Consecuencia>(evento.Consecuencia, ignoreCase: false, out var tipo) || !Enum.IsDefined(tipo))
        {
            return;
        }

        var evaluacion = await db.EvaluacionesCumplimiento
            .FirstOrDefaultAsync(e => e.Id == evento.EvaluacionCumplimientoId, ct);

        evaluacion?.RegistrarConsecuencia(tipo, evento.SiguientePaso, evento.AplicadaUtc);
    }

    /// <summary>
    /// Convenio vigente de la universidad (HU-24.3 FA-1). Una foto anterior a la guardada se descarta; la siembra de
    /// desarrollo no tiene fecha y siempre cede ante S2.
    /// </summary>
    private async Task ProyectarConvenioAsync(ConvenioUniversidadActualizadoV1 evento, CancellationToken ct)
    {
        var universidad = await db.ReferenciasUniversidades.FirstOrDefaultAsync(u => u.UniversidadId == evento.UniversidadId, ct);
        if (universidad is null)
        {
            universidad = new ReferenciaUniversidadAliada { UniversidadId = evento.UniversidadId };
            await db.ReferenciasUniversidades.AddAsync(universidad, ct);
        }
        else if (universidad.ActualizadoEnUtc > evento.ActualizadoEnUtc)
        {
            return;
        }

        universidad.Nombre = evento.Nombre;
        universidad.ViaDatosAcademicos = evento.ViaDatosAcademicos;
        universidad.ActualizadoEnUtc = evento.ActualizadoEnUtc;
    }

    private async Task AsegurarPeriodoAsync(string codigoPeriodo, CancellationToken ct)
    {
        var codigo = new CodigoPeriodo(codigoPeriodo).Valor;
        var existe = await db.ReferenciasPeriodos.AnyAsync(p => p.CodigoPeriodo == codigo, ct)
            || db.ReferenciasPeriodos.Local.Any(p => p.CodigoPeriodo == codigo);

        if (!existe)
        {
            await db.ReferenciasPeriodos.AddAsync(new ReferenciaPeriodoRegistrado { CodigoPeriodo = codigo }, ct);
        }
    }
}
