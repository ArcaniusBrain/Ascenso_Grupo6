using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.LineaTiempo;

/// <summary>
/// Colecciones MongoDB del modelo de lectura linea_tiempo_beca (RF-28, HU-28.1; ADR-07, D-14).
/// Los GUID se guardan como texto "D" y las fechas como ticks UTC (orden exacto) más una fecha legible.
/// </summary>
public static class ColeccionesLineaTiempo
{
    public const string Eventos = "linea_tiempo_beca";
    public const string Cabeceras = "linea_tiempo_beca_cabeceras";
    public const string Inbox = "lt_inbox";

    internal const string Id = "_id";
    internal const string BecaId = "becaId";
    internal const string ProgramaId = "programaId";
    internal const string PropietarioUsuarioId = "propietarioUsuarioId";
    internal const string OtorgadaEnUtcTicks = "otorgadaEnUtcTicks";
    internal const string ActualizadoEnUtcTicks = "actualizadoEnUtcTicks";
    internal const string OcurridoEnUtcTicks = "ocurridoEnUtcTicks";
    internal const string OcurridoEnUtc = "ocurridoEnUtc";
    internal const string RangoCategoria = "rangoCategoria";
    internal const string EstadoNuevo = "estadoNuevo";

    /// <summary>Crea los índices de la decisión 3 (idempotente). Se invoca al arrancar S6.</summary>
    public static async Task AsegurarIndicesAsync(IMongoDatabase baseDatos, CancellationToken ct = default)
    {
        var eventos = baseDatos.GetCollection<BsonDocument>(Eventos);
        await eventos.Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys
                    .Ascending(BecaId)
                    .Ascending(OcurridoEnUtcTicks)
                    .Ascending(RangoCategoria)
                    .Ascending(Id),
                new CreateIndexOptions { Name = "ix_linea_tiempo_beca_fecha" }),
            cancellationToken: ct);

        var cabeceras = baseDatos.GetCollection<BsonDocument>(Cabeceras);
        await cabeceras.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending(ProgramaId),
                    new CreateIndexOptions { Name = "ix_linea_tiempo_cabeceras_programa" }),
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending(PropietarioUsuarioId),
                    new CreateIndexOptions { Name = "ix_linea_tiempo_cabeceras_titular" })
            ],
            ct);

        var inbox = baseDatos.GetCollection<BsonDocument>(Inbox);
        await inbox.Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Ascending("consumidor").Ascending("eventId"),
                new CreateIndexOptions { Name = "ux_lt_inbox_consumidor_evento", Unique = true }),
            cancellationToken: ct);
    }

    internal static string Texto(Guid id) => id.ToString("D");

    internal static BsonValue TextoONulo(Guid? id) => id is { } g ? Texto(g) : BsonNull.Value;

    internal static BsonValue Cadena(string? valor) => valor is null ? BsonNull.Value : new BsonString(valor);

    internal static Guid? LeerGuid(BsonDocument doc, string campo) =>
        doc.TryGetValue(campo, out var v) && v.IsString && Guid.TryParse(v.AsString, out var g) ? g : null;

    internal static string? LeerTexto(BsonDocument doc, string campo) =>
        doc.TryGetValue(campo, out var v) && v.IsString ? v.AsString : null;

    internal static DateTimeOffset? LeerTicks(BsonDocument doc, string campo) =>
        doc.TryGetValue(campo, out var v) && v.IsInt64 ? new DateTimeOffset(v.AsInt64, TimeSpan.Zero) : null;

    internal static FilterDefinition<BsonDocument> FiltroAlcance(AlcanceLineaTiempo alcance)
    {
        var f = Builders<BsonDocument>.Filter;
        return alcance.Tipo switch
        {
            TipoAlcanceLineaTiempo.BECAS_PROPIAS => f.Eq(PropietarioUsuarioId, Texto(alcance.UsuarioId)),
            TipoAlcanceLineaTiempo.PROGRAMAS_ASIGNADOS => f.In(ProgramaId, alcance.ProgramasAsignados.Select(Texto)),
            _ => f.Eq(Id, "__ninguno__")
        };
    }

    internal static CabeceraLineaTiempoBeca ACabecera(BsonDocument doc) =>
        new(
            Guid.Parse(doc[Id].AsString),
            LeerGuid(doc, ProgramaId),
            LeerGuid(doc, PropietarioUsuarioId),
            LeerTicks(doc, OtorgadaEnUtcTicks),
            LeerTicks(doc, ActualizadoEnUtcTicks) ?? DateTimeOffset.MinValue);

    internal static BsonDocument ADocumento(EventoLineaTiempo e) =>
        new()
        {
            { Id, Texto(e.RegistroDecisionId) },
            { BecaId, Texto(e.BecaId) },
            { "tipoDecision", e.TipoDecision },
            { "categoria", e.Categoria.ToString() },
            { RangoCategoria, e.RangoCategoria },
            { OcurridoEnUtcTicks, e.OcurridoEnUtc.UtcTicks },
            { OcurridoEnUtc, e.OcurridoEnUtc.UtcDateTime },
            { "estadoAnterior", Cadena(e.EstadoAnterior) },
            { EstadoNuevo, Cadena(e.EstadoNuevo) },
            { "justificacion", e.Justificacion },
            { "actorRol", e.ActorRol },
            { "actorEsSistema", e.ActorEsSistema },
            { "servicioOrigen", e.ServicioOrigen },
            { "datosResumen", Cadena(e.DatosResumenJson) }
        };

    internal static EventoLineaTiempo AEvento(BsonDocument doc) =>
        new(
            Guid.Parse(doc[Id].AsString),
            Guid.Parse(doc[BecaId].AsString),
            doc["tipoDecision"].AsString,
            CategoriaLeida(doc),
            new DateTimeOffset(doc[OcurridoEnUtcTicks].AsInt64, TimeSpan.Zero),
            LeerTexto(doc, "estadoAnterior"),
            LeerTexto(doc, EstadoNuevo),
            LeerTexto(doc, "justificacion") ?? string.Empty,
            LeerTexto(doc, "actorRol") ?? string.Empty,
            doc.TryGetValue("actorEsSistema", out var s) && s.IsBoolean && s.AsBoolean,
            LeerTexto(doc, "servicioOrigen") ?? string.Empty,
            LeerTexto(doc, "datosResumen"));

    /// <summary>
    /// La categoría vigente del catálogo manda sobre la guardada: corrige los eventos proyectados cuando su tipo aún no
    /// estaba en el catálogo (mostrar-excepcion-renovacion-linea-tiempo). Un tipo desconocido conserva la guardada.
    /// </summary>
    private static CategoriaEventoLineaTiempo CategoriaLeida(BsonDocument doc) =>
        CatalogoEventosLineaTiempo.CategoriaDe(doc["tipoDecision"].AsString)
        ?? (Enum.TryParse<CategoriaEventoLineaTiempo>(LeerTexto(doc, "categoria"), out var c) ? c : CategoriaEventoLineaTiempo.OTRO);

    internal static SortDefinition<BsonDocument> OrdenEventos =>
        Builders<BsonDocument>.Sort
            .Ascending(OcurridoEnUtcTicks)
            .Ascending(RangoCategoria)
            .Ascending(Id);

    /// <summary>El mismo orden total invertido: MongoDB recorre el índice ix_linea_tiempo_beca_fecha hacia atrás.</summary>
    internal static SortDefinition<BsonDocument> OrdenEventosDescendente =>
        Builders<BsonDocument>.Sort
            .Descending(OcurridoEnUtcTicks)
            .Descending(RangoCategoria)
            .Descending(Id);
}

/// <summary>
/// Adaptador de escritura del proyector (IProyeccionLineaTiempo). Sin transacciones de varios documentos:
/// cada efecto es idempotente por construcción y la marca de Inbox se escribe después (decisión 3).
/// </summary>
public sealed class ProyeccionLineaTiempoMongo(IMongoDatabase baseDatos) : IProyeccionLineaTiempo
{
    private readonly IMongoCollection<BsonDocument> _eventos = baseDatos.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos);
    private readonly IMongoCollection<BsonDocument> _cabeceras = baseDatos.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Cabeceras);
    private readonly IMongoCollection<BsonDocument> _inbox = baseDatos.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Inbox);

    public async Task<bool> ConsumoRegistradoAsync(string consumidor, Guid eventId, CancellationToken ct = default)
    {
        var filtro = Builders<BsonDocument>.Filter.Eq("consumidor", consumidor)
                     & Builders<BsonDocument>.Filter.Eq("eventId", ColeccionesLineaTiempo.Texto(eventId));
        return await _inbox.Find(filtro).Limit(1).AnyAsync(ct);
    }

    public async Task<CabeceraLineaTiempoBeca?> ObtenerCabeceraAsync(Guid becaId, CancellationToken ct = default)
    {
        var doc = await _cabeceras
            .Find(Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.Id, ColeccionesLineaTiempo.Texto(becaId)))
            .FirstOrDefaultAsync(ct);
        return doc is null ? null : ColeccionesLineaTiempo.ACabecera(doc);
    }

    public async Task GuardarCabeceraAsync(CabeceraLineaTiempoBeca cabecera, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cabecera);

        BsonValue otorgada = cabecera.OtorgadaEnUtc is { } o ? o.UtcTicks : BsonNull.Value;

        // Pipeline idempotente: solo completa valores nulos, conserva el otorgamiento más antiguo
        // y la actualización más reciente, aunque dos réplicas del mismo evento lleguen a la vez.
        var etapa = new BsonDocument("$set", new BsonDocument
        {
            { ColeccionesLineaTiempo.ProgramaId, new BsonDocument("$ifNull", new BsonArray { "$" + ColeccionesLineaTiempo.ProgramaId, ColeccionesLineaTiempo.TextoONulo(cabecera.ProgramaId) }) },
            { ColeccionesLineaTiempo.PropietarioUsuarioId, new BsonDocument("$ifNull", new BsonArray { "$" + ColeccionesLineaTiempo.PropietarioUsuarioId, ColeccionesLineaTiempo.TextoONulo(cabecera.PropietarioUsuarioId) }) },
            { ColeccionesLineaTiempo.OtorgadaEnUtcTicks, new BsonDocument("$min", new BsonArray { "$" + ColeccionesLineaTiempo.OtorgadaEnUtcTicks, otorgada }) },
            { ColeccionesLineaTiempo.ActualizadoEnUtcTicks, new BsonDocument("$max", new BsonArray { "$" + ColeccionesLineaTiempo.ActualizadoEnUtcTicks, cabecera.ActualizadoEnUtc.UtcTicks }) }
        });

        var update = Builders<BsonDocument>.Update.Pipeline(
            PipelineDefinition<BsonDocument, BsonDocument>.Create(new[] { etapa }));

        await _cabeceras.UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.Id, ColeccionesLineaTiempo.Texto(cabecera.BecaId)),
            update,
            new UpdateOptions { IsUpsert = true },
            ct);
    }

    public async Task<bool> AgregarEventoSiNoExisteAsync(EventoLineaTiempo evento, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var documento = ColeccionesLineaTiempo.ADocumento(evento);
        var sets = documento.Elements
            .Where(e => e.Name != ColeccionesLineaTiempo.Id)
            .Select(e => Builders<BsonDocument>.Update.SetOnInsert(e.Name, e.Value));

        try
        {
            var resultado = await _eventos.UpdateOneAsync(
                Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.Id, documento[ColeccionesLineaTiempo.Id]),
                Builders<BsonDocument>.Update.Combine(sets),
                new UpdateOptions { IsUpsert = true },
                ct);
            return resultado.UpsertedId is not null;
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task RegistrarConsumoAsync(
        string consumidor,
        Guid eventId,
        string tipoEvento,
        DateTimeOffset procesadoEnUtc,
        CancellationToken ct = default)
    {
        try
        {
            await _inbox.InsertOneAsync(
                new BsonDocument
                {
                    { "consumidor", consumidor },
                    { "eventId", ColeccionesLineaTiempo.Texto(eventId) },
                    { "tipoEvento", tipoEvento },
                    { "procesadoEnUtc", procesadoEnUtc.UtcDateTime }
                },
                cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            // Otra réplica ya dejó la marca: el efecto es idempotente.
        }
    }
}

/// <summary>
/// Adaptador de lectura pura (IConsultaLineaTiempo, DDD v3.3 §18). El alcance es parte del filtro de MongoDB.
/// </summary>
public sealed class ConsultaLineaTiempoMongo(IMongoDatabase baseDatos) : IConsultaLineaTiempo
{
    private readonly IMongoCollection<BsonDocument> _eventos = baseDatos.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos);
    private readonly IMongoCollection<BsonDocument> _cabeceras = baseDatos.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Cabeceras);

    public async Task<PaginaResultados<BecaConsultableLineaTiempo>> ListarBecasAsync(
        AlcanceLineaTiempo alcance,
        Guid? programaId,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default)
    {
        var filtro = ColeccionesLineaTiempo.FiltroAlcance(alcance);
        if (programaId is { } p)
        {
            filtro &= Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.ProgramaId, ColeccionesLineaTiempo.Texto(p));
        }

        var total = (int)await _cabeceras.CountDocumentsAsync(filtro, cancellationToken: ct);
        var cabeceras = await _cabeceras.Find(filtro)
            .Sort(Builders<BsonDocument>.Sort.Ascending(ColeccionesLineaTiempo.OtorgadaEnUtcTicks).Ascending(ColeccionesLineaTiempo.Id))
            .Skip((pagina - 1) * tamanoPagina)
            .Limit(tamanoPagina)
            .ToListAsync(ct);

        var ids = cabeceras.Select(c => c[ColeccionesLineaTiempo.Id].AsString).ToArray();
        var resumen = ids.Length == 0
            ? []
            : await _eventos.Aggregate()
                .Match(Builders<BsonDocument>.Filter.In(ColeccionesLineaTiempo.BecaId, ids))
                .Sort(Builders<BsonDocument>.Sort
                    .Ascending(ColeccionesLineaTiempo.BecaId)
                    .Ascending(ColeccionesLineaTiempo.OcurridoEnUtcTicks)
                    .Ascending(ColeccionesLineaTiempo.RangoCategoria)
                    .Ascending(ColeccionesLineaTiempo.Id))
                .Group(new BsonDocument
                {
                    { "_id", "$" + ColeccionesLineaTiempo.BecaId },
                    { "cantidad", new BsonDocument("$sum", 1) },
                    { "estados", new BsonDocument("$push", "$" + ColeccionesLineaTiempo.EstadoNuevo) }
                })
                .ToListAsync(ct);

        var porBeca = resumen.ToDictionary(r => r["_id"].AsString);

        var items = cabeceras.Select(doc =>
        {
            var cabecera = ColeccionesLineaTiempo.ACabecera(doc);
            var cantidad = 0;
            string? estado = null;
            if (porBeca.TryGetValue(doc[ColeccionesLineaTiempo.Id].AsString, out var r))
            {
                cantidad = r["cantidad"].ToInt32();
                estado = r["estados"].AsBsonArray.Where(v => v.IsString).Select(v => v.AsString).LastOrDefault();
            }

            return new BecaConsultableLineaTiempo(cabecera.BecaId, cabecera.ProgramaId, cabecera.OtorgadaEnUtc, estado, cantidad);
        }).ToArray();

        // Hora de la última proyección entre todas las becas visibles (no solo la página): actualizadoEnUtc, v1.3 §7.2.
        var masReciente = await _cabeceras.Find(filtro)
            .Sort(Builders<BsonDocument>.Sort.Descending(ColeccionesLineaTiempo.ActualizadoEnUtcTicks))
            .Limit(1)
            .FirstOrDefaultAsync(ct);
        DateTimeOffset? ultimaProyeccion = masReciente is null ? null : ColeccionesLineaTiempo.ACabecera(masReciente).ActualizadoEnUtc;

        return new PaginaResultados<BecaConsultableLineaTiempo>(items, total, ultimaProyeccion);
    }

    public async Task<PaginaLineaTiempoBeca?> ObtenerLineaTiempoAsync(
        AlcanceLineaTiempo alcance,
        Guid becaId,
        int pagina,
        int tamanoPagina,
        bool descendente = false,
        CancellationToken ct = default)
    {
        var cabecera = await ObtenerCabeceraVisibleAsync(alcance, becaId, ct);
        if (cabecera is null)
        {
            return null;
        }

        var filtro = Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.BecaId, ColeccionesLineaTiempo.Texto(becaId));
        var total = (int)await _eventos.CountDocumentsAsync(filtro, cancellationToken: ct);
        var docs = await _eventos.Find(filtro)
            .Sort(descendente ? ColeccionesLineaTiempo.OrdenEventosDescendente : ColeccionesLineaTiempo.OrdenEventos)
            .Skip((pagina - 1) * tamanoPagina)
            .Limit(tamanoPagina)
            .ToListAsync(ct);

        return new PaginaLineaTiempoBeca(cabecera, docs.Select(ColeccionesLineaTiempo.AEvento).ToArray(), total);
    }

    public async Task<EventoLineaTiempoVisible?> ObtenerEventoAsync(
        AlcanceLineaTiempo alcance,
        Guid becaId,
        Guid eventoId,
        CancellationToken ct = default)
    {
        var cabecera = await ObtenerCabeceraVisibleAsync(alcance, becaId, ct);
        if (cabecera is null)
        {
            return null;
        }

        var filtro = Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.Id, ColeccionesLineaTiempo.Texto(eventoId))
                     & Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.BecaId, ColeccionesLineaTiempo.Texto(becaId));
        var doc = await _eventos.Find(filtro).FirstOrDefaultAsync(ct);
        return doc is null ? null : new EventoLineaTiempoVisible(ColeccionesLineaTiempo.AEvento(doc), cabecera.ActualizadoEnUtc);
    }

    private async Task<CabeceraLineaTiempoBeca?> ObtenerCabeceraVisibleAsync(
        AlcanceLineaTiempo alcance,
        Guid becaId,
        CancellationToken ct)
    {
        var filtro = Builders<BsonDocument>.Filter.Eq(ColeccionesLineaTiempo.Id, ColeccionesLineaTiempo.Texto(becaId))
                     & ColeccionesLineaTiempo.FiltroAlcance(alcance);
        var doc = await _cabeceras.Find(filtro).FirstOrDefaultAsync(ct);
        return doc is null ? null : ColeccionesLineaTiempo.ACabecera(doc);
    }
}
