using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.LineaTiempo;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LineaTiempo;

/// <summary>
/// Adaptadores MongoDB de linea_tiempo_beca (RF-28, HU-28.1) contra un MongoDB real en Testcontainers.
/// </summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class LineaTiempoMongoTests(MongoLecturaFixture mongo)
{
    private static readonly DateTimeOffset Base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Indices_De_La_Linea_De_Tiempo_Existen()
    {
        var db = mongo.CrearBaseAislada("lt_indices");

        await ColeccionesLineaTiempo.AsegurarIndicesAsync(db);
        await ColeccionesLineaTiempo.AsegurarIndicesAsync(db); // idempotente

        var eventos = await (await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos).Indexes.ListAsync()).ToListAsync();
        var cabeceras = await (await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Cabeceras).Indexes.ListAsync()).ToListAsync();
        var inbox = await (await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Inbox).Indexes.ListAsync()).ToListAsync();

        Assert.Contains(eventos, i => i["name"] == "ix_linea_tiempo_beca_fecha");
        Assert.Contains(cabeceras, i => i["name"] == "ix_linea_tiempo_cabeceras_programa");
        Assert.Contains(cabeceras, i => i["name"] == "ix_linea_tiempo_cabeceras_titular");
        Assert.Contains(inbox, i => i["name"] == "ux_lt_inbox_consumidor_evento" && i["unique"].ToBoolean());
    }

    [Fact]
    public async Task Pagina_2_De_60_Eventos_Con_Tamano_50_Trae_10_En_Orden()
    {
        var db = mongo.CrearBaseAislada("lt_paginas");
        await ColeccionesLineaTiempo.AsegurarIndicesAsync(db);
        var proyeccion = new ProyeccionLineaTiempoMongo(db);
        var consulta = new ConsultaLineaTiempoMongo(db);

        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, programa, titular, Base, Base));

        // Se insertan en orden inverso para comprobar que el orden sale de la fecha y no de la inserción.
        for (var i = 59; i >= 0; i--)
        {
            await proyeccion.AgregarEventoSiNoExisteAsync(Evento(becaId, "PAGO_CONFIRMADO", Base.AddDays(i).AddTicks(7)));
        }

        var alcance = PoliticaAccesoLineaTiempo.ResolverAlcance(titular, "BECARIO", null);
        var pagina1 = await consulta.ObtenerLineaTiempoAsync(alcance, becaId, 1, 50);
        var pagina2 = await consulta.ObtenerLineaTiempoAsync(alcance, becaId, 2, 50);

        Assert.NotNull(pagina2);
        Assert.Equal(60, pagina2!.Total);
        Assert.Equal(50, pagina1!.Eventos.Count);
        Assert.Equal(10, pagina2.Eventos.Count);
        var todos = pagina1.Eventos.Concat(pagina2.Eventos).ToArray();
        Assert.Equal(todos.OrderBy(e => e.OcurridoEnUtc), todos);
        Assert.Equal(Base.AddDays(50).AddTicks(7), pagina2.Eventos[0].OcurridoEnUtc);
    }

    [Fact]
    public async Task Orden_Descendente_Con_Tamano_4_Trae_Los_4_Ultimos_Y_La_Pagina_2_Los_3_Primeros()
    {
        // mostrar-linea-tiempo D3: los últimos eventos sin recorrer el histórico, con el mismo índice compuesto.
        var db = mongo.CrearBaseAislada("lt_desc");
        await ColeccionesLineaTiempo.AsegurarIndicesAsync(db);
        var proyeccion = new ProyeccionLineaTiempoMongo(db);
        var consulta = new ConsultaLineaTiempoMongo(db);

        var titular = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, Guid.NewGuid(), titular, Base, Base));
        var fechas = Enumerable.Range(0, 7).Select(i => Base.AddDays(i * 10)).ToArray();
        foreach (var fecha in fechas.Reverse())
        {
            await proyeccion.AgregarEventoSiNoExisteAsync(Evento(becaId, "PAGO_CONFIRMADO", fecha));
        }

        var alcance = PoliticaAccesoLineaTiempo.ResolverAlcance(titular, "BECARIO", null);
        var pagina1 = await consulta.ObtenerLineaTiempoAsync(alcance, becaId, 1, 4, descendente: true);
        var pagina2 = await consulta.ObtenerLineaTiempoAsync(alcance, becaId, 2, 4, descendente: true);

        Assert.Equal(7, pagina1!.Total);
        Assert.Equal(fechas.Reverse().Take(4), pagina1.Eventos.Select(e => e.OcurridoEnUtc));
        Assert.Equal(fechas.Take(3).Reverse(), pagina2!.Eventos.Select(e => e.OcurridoEnUtc));
    }

    [Fact]
    public async Task Coordinador_Sin_El_Programa_Asignado_Obtiene_Lista_Vacia()
    {
        var db = mongo.CrearBaseAislada("lt_coord");
        var proyeccion = new ProyeccionLineaTiempoMongo(db);
        var consulta = new ConsultaLineaTiempoMongo(db);
        var ingenieria = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, ingenieria, Guid.NewGuid(), Base, Base));

        var ajeno = PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.NewGuid(), "COORDINADOR", [Guid.NewGuid()]);
        var sinProgramas = PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.NewGuid(), "COORDINADOR", null);
        var propio = PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.NewGuid(), "COORDINADOR", [ingenieria]);

        Assert.Equal(0, (await consulta.ListarBecasAsync(ajeno, null, 1, 50)).Total);
        Assert.Equal(0, (await consulta.ListarBecasAsync(sinProgramas, null, 1, 50)).Total);
        Assert.Null(await consulta.ObtenerLineaTiempoAsync(ajeno, becaId, 1, 50));
        Assert.Equal(1, (await consulta.ListarBecasAsync(propio, null, 1, 50)).Total);
    }

    [Fact]
    public async Task Becario_Solo_Ve_Sus_Becas_Con_Cantidad_Y_Estado_Actual()
    {
        var db = mongo.CrearBaseAislada("lt_becario");
        var proyeccion = new ProyeccionLineaTiempoMongo(db);
        var consulta = new ConsultaLineaTiempoMongo(db);
        var pedro = Guid.NewGuid();
        var becaIngenieria = Guid.NewGuid();
        var becaSalud = Guid.NewGuid();
        var becaLucia = Guid.NewGuid();
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaIngenieria, Guid.NewGuid(), pedro, Base, Base));
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaSalud, Guid.NewGuid(), pedro, Base.AddDays(1), Base));
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaLucia, Guid.NewGuid(), Guid.NewGuid(), Base, Base));
        await proyeccion.AgregarEventoSiNoExisteAsync(Evento(becaIngenieria, "OFERTA_ACEPTADA", Base, estadoNuevo: "Aceptada"));
        await proyeccion.AgregarEventoSiNoExisteAsync(Evento(becaIngenieria, "SUSPENSION", Base.AddDays(9), estadoNuevo: "Suspendida"));
        await proyeccion.AgregarEventoSiNoExisteAsync(Evento(becaIngenieria, "PAGO_CONFIRMADO", Base.AddDays(3)));

        var alcance = PoliticaAccesoLineaTiempo.ResolverAlcance(pedro, "BECARIO", null);
        var lista = await consulta.ListarBecasAsync(alcance, null, 1, 50);

        Assert.Equal(2, lista.Total);
        Assert.Equal(new[] { becaIngenieria, becaSalud }, lista.Items.Select(i => i.BecaId));
        var ingenieria = lista.Items[0];
        Assert.Equal(3, ingenieria.CantidadEventos);
        Assert.Equal("Suspendida", ingenieria.EstadoActual);
        Assert.Null(await consulta.ObtenerLineaTiempoAsync(alcance, becaLucia, 1, 50));
    }

    [Fact]
    public async Task Insertar_Dos_Veces_El_Mismo_Registro_Deja_Un_Documento()
    {
        var db = mongo.CrearBaseAislada("lt_idem");
        var proyeccion = new ProyeccionLineaTiempoMongo(db);
        var consulta = new ConsultaLineaTiempoMongo(db);
        var titular = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, Guid.NewGuid(), titular, Base, Base));
        var evento = Evento(becaId, "SUSPENSION", Base);

        Assert.True(await proyeccion.AgregarEventoSiNoExisteAsync(evento));
        Assert.False(await proyeccion.AgregarEventoSiNoExisteAsync(evento with { Justificacion = "otra" }));

        var alcance = PoliticaAccesoLineaTiempo.ResolverAlcance(titular, "BECARIO", null);
        var linea = await consulta.ObtenerLineaTiempoAsync(alcance, becaId, 1, 50);
        var unico = Assert.Single(linea!.Eventos);
        Assert.Equal("Justificación", unico.Justificacion);
        Assert.Equal(1, (await consulta.ListarBecasAsync(alcance, null, 1, 50)).Items[0].CantidadEventos);
    }

    [Fact]
    public async Task Cabecera_Solo_Completa_Valores_Nulos_Y_Conserva_El_Otorgamiento_Mas_Antiguo()
    {
        var db = mongo.CrearBaseAislada("lt_cabecera");
        var proyeccion = new ProyeccionLineaTiempoMongo(db);
        var becaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();

        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, programa, null, null, Base));
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, Guid.NewGuid(), titular, Base.AddDays(2), Base.AddDays(2)));
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, null, null, Base.AddDays(1), Base.AddDays(1)));

        var cabecera = await proyeccion.ObtenerCabeceraAsync(becaId);
        Assert.Equal(programa, cabecera!.ProgramaId);
        Assert.Equal(titular, cabecera.PropietarioUsuarioId);
        Assert.Equal(Base.AddDays(1), cabecera.OtorgadaEnUtc);
        Assert.Equal(Base.AddDays(2), cabecera.ActualizadoEnUtc);
    }

    [Fact]
    public async Task Excepcion_Registrada_Antes_De_La_Correccion_Se_Lee_Como_Excepcion_De_Renovacion()
    {
        var db = mongo.CrearBaseAislada("lt_excepcion_antigua");
        await ColeccionesLineaTiempo.AsegurarIndicesAsync(db);
        var proyeccion = new ProyeccionLineaTiempoMongo(db);
        var consulta = new ConsultaLineaTiempoMongo(db);

        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        await proyeccion.GuardarCabeceraAsync(new CabeceraLineaTiempoBeca(becaId, programa, titular, Base, Base));

        // Así quedó guardada antes de la corrección: el catálogo no conocía el tipo y la proyectó como OTRO.
        var antigua = Evento(becaId, "EXCEPCION_RENOVACION", Base.AddDays(1)) with
        {
            Categoria = CategoriaEventoLineaTiempo.OTRO,
            DatosResumenJson = """{"codigoPeriodo":"2027-1","excepcionId":"3f2a5c1e-0000-4000-8000-000000000001"}"""
        };
        await proyeccion.AgregarEventoSiNoExisteAsync(antigua);
        var guardada = await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos)
            .Find(Builders<BsonDocument>.Filter.Eq("tipoDecision", "EXCEPCION_RENOVACION")).FirstAsync();
        Assert.Equal("OTRO", guardada["categoria"].AsString);

        var alcance = PoliticaAccesoLineaTiempo.ResolverAlcance(titular, "BECARIO", null);
        var linea = await consulta.ObtenerLineaTiempoAsync(alcance, becaId, 1, 50);

        var evento = Assert.Single(linea!.Eventos);
        Assert.Equal(CategoriaEventoLineaTiempo.RENOVACION, evento.Categoria);
        var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.BECARIO);
        Assert.Equal("Excepción de renovación", detalle.Etiqueta);
        Assert.Equal("2027-1", detalle.Campos["codigoPeriodo"]);
    }

    private static EventoLineaTiempo Evento(Guid becaId, string tipo, DateTimeOffset ocurrido, string? estadoNuevo = null) =>
        new(
            Guid.NewGuid(),
            becaId,
            tipo,
            CatalogoEventosLineaTiempo.Clasificar(tipo, "BECA", becaId.ToString(), null)?.Categoria ?? CategoriaEventoLineaTiempo.OTRO,
            ocurrido,
            null,
            estadoNuevo,
            "Justificación",
            "COORDINADOR",
            false,
            "S4",
            null);
}
