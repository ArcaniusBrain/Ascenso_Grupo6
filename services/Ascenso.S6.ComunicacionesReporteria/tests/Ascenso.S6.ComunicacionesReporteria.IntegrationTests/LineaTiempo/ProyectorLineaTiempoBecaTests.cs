using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.LineaTiempo;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Ascenso.SharedKernel.Trazabilidad;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;
using static Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LineaTiempo.DecisionesLineaTiempoPrueba;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LineaTiempo;

/// <summary>
/// Proyector de linea_tiempo_beca con mensajes DecisionRegistradaV1 reales (RF-28, HU-28.1; ADR-13).
/// </summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class ProyectorLineaTiempoBecaTests(MongoLecturaFixture mongo)
{
    private static readonly DateTimeOffset Base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Oferta_Aceptada_Con_BecaId_Crea_Cabecera_Y_Otorgamiento()
    {
        var (db, proyector, consulta) = Preparar("lt_otorga");
        var becaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();

        var resultado = await proyector.ProcesarAsync(Otorgamiento(becaId, programa, titular, Base));

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        var linea = await consulta.ObtenerLineaTiempoAsync(Becario(titular), becaId, 1, 50);
        Assert.NotNull(linea);
        Assert.Equal(programa, linea!.Cabecera.ProgramaId);
        Assert.Equal(Base, linea.Cabecera.OtorgadaEnUtc);
        var evento = Assert.Single(linea.Eventos);
        Assert.Equal(CategoriaEventoLineaTiempo.OTORGAMIENTO, evento.Categoria);
        Assert.Equal("OFERTA_ACEPTADA", evento.TipoDecision);
        Assert.Equal(1L, await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Inbox).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    }

    [Fact]
    public async Task Repetir_El_Mismo_EventId_Devuelve_Duplicado_Sin_Duplicar_Documentos()
    {
        var (db, proyector, _) = Preparar("lt_dup");
        var mensaje = DeBeca(TipoDecision.SUSPENSION, Guid.NewGuid(), Guid.NewGuid(), null, Base);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await proyector.ProcesarAsync(mensaje));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await proyector.ProcesarAsync(mensaje));

        Assert.Equal(1L, await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
        Assert.Equal(1L, await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Inbox).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    }

    [Fact]
    public async Task Reprocesar_Un_Efecto_Aplicado_Sin_Marca_Inbox_No_Duplica_Nada()
    {
        var (db, proyector, _) = Preparar("lt_reproceso");
        var becaId = Guid.NewGuid();
        var mensaje = DeBeca(TipoDecision.PAGO_CONFIRMADO, becaId, Guid.NewGuid(), Guid.NewGuid(), Base, new { monto = 100m, moneda = "USD" });

        await proyector.ProcesarAsync(mensaje);
        // Simula una caída entre el efecto y la marca de Inbox.
        await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Inbox).DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await proyector.ProcesarAsync(mensaje));
        Assert.Equal(1L, await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
        Assert.Equal(1L, await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Cabeceras).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    }

    [Fact]
    public async Task Suspension_Sin_Titular_Antes_Del_Otorgamiento_Queda_Invisible_Hasta_Que_Llega()
    {
        var (_, proyector, consulta) = Preparar("lt_desorden");
        var becaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();

        // S4 registra SUSPENSION con programa pero sin propietarioUsuarioId.
        await proyector.ProcesarAsync(DeBeca(TipoDecision.SUSPENSION, becaId, programa, null, Base.AddDays(20), estadoNuevo: "Suspendida"));

        Assert.Null(await consulta.ObtenerLineaTiempoAsync(Becario(titular), becaId, 1, 50));
        Assert.NotNull(await consulta.ObtenerLineaTiempoAsync(Coordinador(programa), becaId, 1, 50));

        await proyector.ProcesarAsync(Otorgamiento(becaId, programa, titular, Base));

        var linea = await consulta.ObtenerLineaTiempoAsync(Becario(titular), becaId, 1, 50);
        Assert.NotNull(linea);
        Assert.Equal(new[] { "OFERTA_ACEPTADA", "SUSPENSION" }, linea!.Eventos.Select(e => e.TipoDecision));
    }

    [Fact]
    public async Task Reporte_Academico_Y_Cumplimiento_De_S5_Se_Proyectan()
    {
        var (_, proyector, consulta) = Preparar("lt_s5");
        var becaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();

        await proyector.ProcesarAsync(DeBeca(TipoDecision.REPORTE_ACADEMICO, becaId, programa, titular, Base,
            new { reporteId = Guid.NewGuid(), codigoPeriodo = "2026-2", origen = "BECARIO", tardio = false }, servicio: "S5"));
        await proyector.ProcesarAsync(DeBeca(TipoDecision.CUMPLIMIENTO_EVALUADO, becaId, programa, titular, Base.AddHours(1),
            new { codigoPeriodo = "2026-2", resultado = "CUMPLE", condicionesIncumplidas = Array.Empty<string>() }, servicio: "S5"));

        var linea = await consulta.ObtenerLineaTiempoAsync(Coordinador(programa), becaId, 1, 50);
        Assert.Equal(2, linea!.Total);
        Assert.All(linea.Eventos, e => Assert.Equal(CategoriaEventoLineaTiempo.SEGUIMIENTO_ACADEMICO, e.Categoria));
        Assert.All(linea.Eventos, e => Assert.Equal("S5", e.ServicioOrigen));
    }

    [Fact]
    public async Task Datos_De_Pago_Y_Retiro_De_Postulacion_No_Son_Relevantes_Y_No_Dejan_Marca()
    {
        var (db, proyector, _) = Preparar("lt_irrelevantes");

        var datosPago = Crear(RegistroDecision.Crear(
            TipoDecision.DATOS_PAGO_MODIFICADOS,
            SujetoRef.DesdeGuid(TipoSujeto.DATOS_PAGO, Guid.NewGuid()),
            ActorDecision.Usuario(Guid.NewGuid(), "BECARIO"),
            Base,
            "Datos de pago modificados",
            "S4",
            Guid.NewGuid()));
        var retiro = Crear(RegistroDecision.Crear(
            TipoDecision.RETIRO,
            SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, Guid.NewGuid()),
            ActorDecision.Usuario(Guid.NewGuid(), "POSTULANTE"),
            Base,
            "Retiro voluntario",
            "S3",
            Guid.NewGuid()));

        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, await proyector.ProcesarAsync(datosPago));
        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, await proyector.ProcesarAsync(retiro));
        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE,
            await proyector.ProcesarEventoAsync(Guid.NewGuid(), "PagoConfirmado.v1", "{}"));
        Assert.Equal(0L, await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Inbox).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
        Assert.Equal(0L, await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    }

    [Fact]
    public async Task Excepcion_De_Renovacion_Se_Proyecta_En_La_Categoria_De_Renovacion()
    {
        var (db, proyector, consulta) = Preparar("lt_excepcion");
        var becaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        await proyector.ProcesarAsync(Otorgamiento(becaId, programa, titular, Base));

        var resultado = await proyector.ProcesarAsync(DeBeca(
            TipoDecision.EXCEPCION_RENOVACION, becaId, programa, titular, Base.AddDays(30),
            new { codigoPeriodo = "2027-1", excepcionId = Guid.NewGuid() },
            justificacion: "El programa exceptúa a quienes cursan la pasantía obligatoria.",
            estadoNuevo: "Activa"));

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
        var guardada = await db.GetCollection<BsonDocument>(ColeccionesLineaTiempo.Eventos)
            .Find(Builders<BsonDocument>.Filter.Eq("tipoDecision", "EXCEPCION_RENOVACION")).FirstAsync();
        Assert.Equal("RENOVACION", guardada["categoria"].AsString);
        var linea = await consulta.ObtenerLineaTiempoAsync(Becario(titular), becaId, 1, 50);
        var excepcion = Assert.Single(linea!.Eventos, e => e.TipoDecision == "EXCEPCION_RENOVACION");
        Assert.Equal(CategoriaEventoLineaTiempo.RENOVACION, excepcion.Categoria);
    }

    private (IMongoDatabase Db, ProyectorLineaTiempoBeca Proyector, ConsultaLineaTiempoMongo Consulta) Preparar(string prefijo)
    {
        var db = mongo.CrearBaseAislada(prefijo);
        var proyector = new ProyectorLineaTiempoBeca(new ProyeccionLineaTiempoMongo(db), new RelojFijo(Base.AddDays(400)));
        return (db, proyector, new ConsultaLineaTiempoMongo(db));
    }

    private static AlcanceLineaTiempo Becario(Guid usuario) =>
        PoliticaAccesoLineaTiempo.ResolverAlcance(usuario, "BECARIO", null);

    private static AlcanceLineaTiempo Coordinador(Guid programa) =>
        PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.NewGuid(), "COORDINADOR", [programa]);
}
