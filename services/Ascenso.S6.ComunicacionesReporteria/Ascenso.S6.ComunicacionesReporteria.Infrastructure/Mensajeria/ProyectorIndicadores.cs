using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

public sealed class ProyectorIndicadores(IMongoDatabase db, ColeccionesEstadoFinanciero ef,
    IProyeccionEstadoFinanciero financiero, IEscritorProyeccionEstadoFinanciero inbox,
    IAvisoPanel aviso) : IConsultaPanel
{
    public const string NombreConsumidor = "s6.indicadores";
    public static readonly string[] EventosConsumidos = [.. ProyectorEstadoFinanciero.EventosConsumidos,
        "CicloPublicado.v1", "PostulacionRecibida.v1", "PostulacionSeleccionada.v1",
        "CumplimientoEvaluado.v1", "IncumplimientoDetectado.v1"];

    private sealed record Hecho(string Id, string Evento, string Tipo, DateTime Ocurrido, DateTime Procesado,
        CicloPanel? Ciclo, bool Notificado, DateTime? EnvioHasta = null);
    private sealed record Saldo(string Id, long Revision, PresupuestoPanel Datos, DateTime Procesado);
    private readonly IMongoCollection<Hecho> _hechos = db.GetCollection<Hecho>("indicadores");
    private readonly IMongoCollection<Saldo> _saldos = db.GetCollection<Saldo>("indicadores_saldos");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> ProcesarEventoAsync(Guid evento, string tipo, string payload, DateTimeOffset ocurrido, CancellationToken ct)
    {
        if (!EventosConsumidos.Contains(tipo) || evento == Guid.Empty) return false;

        var raiz = LectorEventoIntegracion.Deserializar<JsonElement>(payload, Json);
        Guid Id(string campo) => raiz.EnumerateObject().FirstOrDefault(p =>
            p.Name.Equals(campo, StringComparison.OrdinalIgnoreCase)).Value.GetGuid();
        CicloPanel? ciclo = null;
        Guid? programa = null;
        Guid entidad;
        switch (tipo)
        {
            case "CicloPublicado.v1":
                var c = raiz.Deserialize<CicloPublicadoV1>(Json)!;
                entidad = c.CicloId;
                ciclo = new(c.CicloId.ToString(), c.ProgramaId.ToString(), c.CodigoPeriodo, c.Apertura, c.Cierre);
                break;
            case "PostulacionRecibida.v1":
            case "PostulacionSeleccionada.v1":
                entidad = Id("postulacionId");
                break;
            case "CumplimientoEvaluado.v1":
            case "IncumplimientoDetectado.v1":
                entidad = Id("evaluacionCumplimientoId");
                break;
            default:
                // RF-23 conserva pagos, devoluciones y reservas por identidad de negocio.
                // Su Inbox solo se escribe tras persistir el efecto. Esta cola nunca adelanta a RF-23.
                var clave = $"{ProyectorEstadoFinanciero.NombreConsumidor}:{evento}";
                if (!await inbox.ExisteInboxAsync(clave, ct))
                    throw new InvalidOperationException("La proyección financiera aún no recibió el evento.");
                if (tipo is "PagoDevuelto.v1" or "PagoFallido.v1")
                {
                    var pago = Id("pagoId").ToString();
                    var dato = await ef.PagosCol.Find(p => p.PagoId == pago).FirstOrDefaultAsync(ct);
                    if (Guid.TryParse(dato?.ProgramaId, out var pid)) programa = pid;
                }
                else programa = Id("programaId");
                entidad = evento;
                break;
        }
        if (entidad == Guid.Empty) throw new JsonException("Identidad de evento inválida.");
        var id = $"{tipo}:{entidad}";
        var hecho = new Hecho(id, evento.ToString(), tipo, ocurrido.UtcDateTime, DateTime.UtcNow, ciclo, false);
        try { await _hechos.InsertOneAsync(hecho, cancellationToken: ct); }
        catch (MongoWriteException ex) when (ex.WriteError.Code == 11000)
        {
            if (await _hechos.Find(x => x.Id == id && x.Notificado).AnyAsync(ct)) return false;
        }
        if (programa.HasValue) await RecalcularAsync(programa.Value, ct);
        // Un único consumidor reclama la invalidación. Una caída antes del ACK permite recuperar el envío.
        var ahora = DateTime.UtcNow;
        var turno = await _hechos.UpdateOneAsync(x => x.Id == id && !x.Notificado &&
            (x.EnvioHasta == null || x.EnvioHasta <= ahora),
            Builders<Hecho>.Update.Set(x => x.EnvioHasta, ahora.AddMinutes(1)), cancellationToken: ct);
        if (turno.ModifiedCount == 0)
        {
            if (await _hechos.Find(x => x.Id == id && x.Notificado).AnyAsync(ct)) return false;
            throw new InvalidOperationException("El evento ya se está notificando. Reintentar tras confirmar el envío.");
        }
        try
        {
            await aviso.ActualizarAsync(ct);
            await _hechos.UpdateOneAsync(x => x.Id == id, Builders<Hecho>.Update.Set(x => x.Notificado, true), cancellationToken: ct);
        }
        catch
        {
            await _hechos.UpdateOneAsync(x => x.Id == id, Builders<Hecho>.Update.Set(x => x.EnvioHasta, null), cancellationToken: ct);
            throw;
        }
        return true;
    }

    // CAS por programa. Ante una carrera se vuelven a leer los hechos, nunca se suma un delta dos veces.
    private async Task RecalcularAsync(Guid programa, CancellationToken ct)
    {
        var id = programa.ToString();
        while (true)
        {
            var previo = await _saldos.Find(x => x.Id == id).FirstOrDefaultAsync(ct);
            var valor = PoliticaPanel.Resumir(await financiero.CargarHechosProgramaAsync(programa, ct));
            if (previo?.Datos == valor) return;
            var nuevo = new Saldo(id, (previo?.Revision ?? 0) + 1, valor, DateTime.UtcNow);
            if (previo == null)
            {
                try { await _saldos.InsertOneAsync(nuevo, cancellationToken: ct); return; }
                catch (MongoWriteException ex) when (ex.WriteError.Code == 11000) { continue; }
            }
            var cambio = await _saldos.ReplaceOneAsync(x => x.Id == id && x.Revision == previo.Revision,
                nuevo, cancellationToken: ct);
            if (cambio.MatchedCount == 1) return;
        }
    }

    public async Task ReconstruirAsync(CancellationToken ct)
    {
        await _hechos.Indexes.CreateOneAsync(new CreateIndexModel<Hecho>(
            Builders<Hecho>.IndexKeys.Descending(x => x.Procesado)), cancellationToken: ct);
        await _hechos.Indexes.CreateOneAsync(new CreateIndexModel<Hecho>(
            Builders<Hecho>.IndexKeys.Ascending(x => x.Tipo)), cancellationToken: ct);
        var programas = new HashSet<string>();
        foreach (var nombre in new[] { ColeccionesEstadoFinanciero.Aportes, ColeccionesEstadoFinanciero.Ofertas,
            ColeccionesEstadoFinanciero.Pagos, ColeccionesEstadoFinanciero.Renovaciones, ColeccionesEstadoFinanciero.Becas })
        {
            var col = db.GetCollection<MongoDB.Bson.BsonDocument>(nombre);
            using var cursor = await col.DistinctAsync<string>("programaId", Builders<MongoDB.Bson.BsonDocument>.Filter.Empty, cancellationToken: ct);
            programas.UnionWith(await cursor.ToListAsync(ct));
        }
        foreach (var id in programas)
            if (Guid.TryParse(id, out var pid)) await RecalcularAsync(pid, ct);
        await aviso.ActualizarAsync(ct);
    }

    public async Task<Panel> LeerAsync(CancellationToken ct)
    {
        var ultima = await _hechos.Find(Builders<Hecho>.Filter.Empty).SortByDescending(x => x.Procesado).FirstOrDefaultAsync(ct);
        var ciclos = await _hechos.Find(x => x.Tipo == "CicloPublicado.v1").ToListAsync(ct);
        var saldos = await _saldos.Find(Builders<Saldo>.Filter.Empty).SortBy(x => x.Id).ToListAsync(ct);
        var fecha = saldos.Select(s => (DateTime?)s.Procesado).Append(ultima?.Procesado).Max();
        return PoliticaPanel.Crear(fecha, DateTime.UtcNow, ciclos.Select(c => c.Ciclo!), saldos.Select(s => s.Datos).ToArray());
    }
}
