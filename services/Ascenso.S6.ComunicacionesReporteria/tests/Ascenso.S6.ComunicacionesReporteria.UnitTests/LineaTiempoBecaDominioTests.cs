using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

/// <summary>
/// Reglas de dominio de la línea de tiempo de una beca (RF-28, HU-28.1).
/// </summary>
public sealed class LineaTiempoBecaDominioTests
{
    private static readonly DateTimeOffset Base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    // ── 1.1 Cabecera ──

    [Fact]
    public void Cabecera_Completar_Llena_El_Titular_Que_Faltaba()
    {
        var becaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var cabecera = CabeceraLineaTiempoBeca.Crear(becaId, Base);

        Assert.False(cabecera.Completar(programa, null, Base));
        Assert.Equal(programa, cabecera.ProgramaId);
        Assert.Null(cabecera.PropietarioUsuarioId);

        Assert.False(cabecera.Completar(programa, titular, Base.AddMinutes(1)));
        Assert.Equal(titular, cabecera.PropietarioUsuarioId);
        Assert.Equal(Base.AddMinutes(1), cabecera.ActualizadoEnUtc);
    }

    [Fact]
    public void Cabecera_Completar_No_Cambia_Un_ProgramaId_Conocido_E_Informa_Conflicto()
    {
        var programa = Guid.NewGuid();
        var cabecera = new CabeceraLineaTiempoBeca(Guid.NewGuid(), programa, null, null, Base);

        var conflicto = cabecera.Completar(Guid.NewGuid(), null, Base);

        Assert.True(conflicto);
        Assert.Equal(programa, cabecera.ProgramaId);
    }

    [Fact]
    public void Cabecera_Otorgamiento_Conserva_La_Fecha_Mas_Antigua()
    {
        var cabecera = CabeceraLineaTiempoBeca.Crear(Guid.NewGuid(), Base);

        cabecera.RegistrarOtorgamiento(Base.AddDays(2), Base);
        cabecera.RegistrarOtorgamiento(Base.AddDays(1), Base);
        cabecera.RegistrarOtorgamiento(Base.AddDays(3), Base);

        Assert.Equal(Base.AddDays(1), cabecera.OtorgadaEnUtc);
    }

    // ── 1.2 Catálogo ──

    [Theory]
    [InlineData("COMPROMISO_FIRMADO", CategoriaEventoLineaTiempo.COMPROMISO)]
    [InlineData("ACTIVACION", CategoriaEventoLineaTiempo.CAMBIO_ESTADO)]
    [InlineData("REANUDACION", CategoriaEventoLineaTiempo.CAMBIO_ESTADO)]
    [InlineData("REVOCACION", CategoriaEventoLineaTiempo.CAMBIO_ESTADO)]
    [InlineData("SUSPENSION", CategoriaEventoLineaTiempo.SUSPENSION)]
    [InlineData("PAUSA", CategoriaEventoLineaTiempo.SUSPENSION)]
    [InlineData("INACTIVACION", CategoriaEventoLineaTiempo.INACTIVACION)]
    [InlineData("PAGO_REGISTRADO", CategoriaEventoLineaTiempo.DESEMBOLSO)]
    [InlineData("PAGO_CONFIRMADO", CategoriaEventoLineaTiempo.DESEMBOLSO)]
    [InlineData("PAGO_FALLIDO", CategoriaEventoLineaTiempo.DESEMBOLSO)]
    [InlineData("PAGO_DEVUELTO", CategoriaEventoLineaTiempo.DESEMBOLSO)]
    [InlineData("REPORTE_ACADEMICO", CategoriaEventoLineaTiempo.SEGUIMIENTO_ACADEMICO)]
    [InlineData("CUMPLIMIENTO_EVALUADO", CategoriaEventoLineaTiempo.SEGUIMIENTO_ACADEMICO)]
    [InlineData("CONSECUENCIA_APLICADA", CategoriaEventoLineaTiempo.SEGUIMIENTO_ACADEMICO)]
    [InlineData("RENOVACION_APROBADA", CategoriaEventoLineaTiempo.RENOVACION)]
    public void Catalogo_Clasifica_Decisiones_Con_Sujeto_Beca(string tipo, CategoriaEventoLineaTiempo esperada)
    {
        var becaId = Guid.NewGuid();

        var clasificacion = CatalogoEventosLineaTiempo.Clasificar(tipo, "BECA", becaId.ToString(), null);

        Assert.NotNull(clasificacion);
        Assert.Equal(becaId, clasificacion!.BecaId);
        Assert.Equal(esperada, clasificacion.Categoria);
    }

    [Fact]
    public void Catalogo_Oferta_Aceptada_Con_BecaId_Es_Otorgamiento_De_Esa_Beca()
    {
        var becaId = Guid.NewGuid();
        var datos = $$"""{"ofertaId":"{{Guid.NewGuid()}}","becaId":"{{becaId}}","periodo":"2026-2","exigeCompromiso":true}""";

        var clasificacion = CatalogoEventosLineaTiempo.Clasificar("OFERTA_ACEPTADA", "POSTULACION", Guid.NewGuid().ToString(), datos);

        Assert.NotNull(clasificacion);
        Assert.Equal(becaId, clasificacion!.BecaId);
        Assert.Equal(CategoriaEventoLineaTiempo.OTORGAMIENTO, clasificacion.Categoria);
        Assert.Equal("Otorgamiento", CatalogoEventosLineaTiempo.Etiqueta("OFERTA_ACEPTADA"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("{\"becaId\":\"no-es-guid\"}")]
    [InlineData("no es json")]
    public void Catalogo_Oferta_Aceptada_Sin_BecaId_Valido_No_Es_Relevante(string? datos)
    {
        Assert.Null(CatalogoEventosLineaTiempo.Clasificar("OFERTA_ACEPTADA", "POSTULACION", Guid.NewGuid().ToString(), datos));
    }

    [Theory]
    [InlineData("DATOS_PAGO_MODIFICADOS", "DATOS_PAGO")]
    [InlineData("DATOS_PAGO_CONSULTADOS", "DATOS_PAGO")]
    [InlineData("RETIRO", "POSTULACION")]
    [InlineData("OFERTA_EMITIDA", "POSTULACION")]
    public void Catalogo_Descarta_Decisiones_Que_No_Son_De_Una_Beca(string tipo, string sujeto)
    {
        Assert.Null(CatalogoEventosLineaTiempo.Clasificar(tipo, sujeto, Guid.NewGuid().ToString(), null));
    }

    [Fact]
    public void Catalogo_Conserva_Un_Tipo_Futuro_Desconocido_Con_Su_Texto_Original()
    {
        var clasificacion = CatalogoEventosLineaTiempo.Clasificar("TIPO_FUTURO_X", "BECA", Guid.NewGuid().ToString(), null);

        Assert.NotNull(clasificacion);
        Assert.Equal(CategoriaEventoLineaTiempo.OTRO, clasificacion!.Categoria);
        Assert.Equal("TIPO_FUTURO_X", CatalogoEventosLineaTiempo.Etiqueta("TIPO_FUTURO_X"));
    }

    // ── 1.3 Orden ──

    [Fact]
    public void Escenario_Linea_De_Tiempo_Con_Varios_Eventos_Queda_En_Orden_Cronologico()
    {
        var becaId = Guid.NewGuid();
        var esperados = new[]
        {
            Evento(becaId, "OFERTA_ACEPTADA", Base),
            Evento(becaId, "PAGO_CONFIRMADO", Base.AddDays(10)),
            Evento(becaId, "PAGO_CONFIRMADO", Base.AddDays(40)),
            Evento(becaId, "REPORTE_ACADEMICO", Base.AddDays(60)),
            Evento(becaId, "SUSPENSION", Base.AddDays(70)),
            Evento(becaId, "PAGO_CONFIRMADO", Base.AddDays(100)),
            Evento(becaId, "RENOVACION_APROBADA", Base.AddDays(150))
        };
        var desordenados = new[] { esperados[4], esperados[0], esperados[6], esperados[2], esperados[5], esperados[1], esperados[3] };

        var ordenados = OrdenLineaTiempo.Ordenar(desordenados);

        Assert.Equal(7, ordenados.Count);
        Assert.Equal(esperados.Select(e => e.RegistroDecisionId), ordenados.Select(e => e.RegistroDecisionId));
    }

    [Fact]
    public void Orden_Otorgamiento_Y_Activacion_En_El_Mismo_Instante_Pone_Primero_El_Otorgamiento()
    {
        var becaId = Guid.NewGuid();
        var activacion = Evento(becaId, "ACTIVACION", Base, id: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var otorgamiento = Evento(becaId, "OFERTA_ACEPTADA", Base, id: Guid.Parse("ffffffff-0000-0000-0000-000000000000"));

        var ordenados = OrdenLineaTiempo.Ordenar([activacion, otorgamiento]);

        Assert.Equal("OFERTA_ACEPTADA", ordenados[0].TipoDecision);
        Assert.Equal("ACTIVACION", ordenados[1].TipoDecision);
    }

    [Fact]
    public void Orden_Descendente_Invierte_El_Orden_Total_Incluido_El_Empate_Otorgamiento_Activacion()
    {
        // mostrar-linea-tiempo D3: «Mi beca» pide los últimos eventos; el sentido descendente invierte el mismo orden.
        var becaId = Guid.NewGuid();
        var activacion = Evento(becaId, "ACTIVACION", Base, id: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var otorgamiento = Evento(becaId, "OFERTA_ACEPTADA", Base, id: Guid.Parse("ffffffff-0000-0000-0000-000000000000"));
        var pago = Evento(becaId, "PAGO_CONFIRMADO", Base.AddDays(10));

        var ascendente = OrdenLineaTiempo.Ordenar([pago, activacion, otorgamiento], descendente: false);
        var descendente = OrdenLineaTiempo.Ordenar([activacion, pago, otorgamiento], descendente: true);

        Assert.Equal(new[] { "OFERTA_ACEPTADA", "ACTIVACION", "PAGO_CONFIRMADO" }, ascendente.Select(e => e.TipoDecision));
        Assert.Equal(new[] { "PAGO_CONFIRMADO", "ACTIVACION", "OFERTA_ACEPTADA" }, descendente.Select(e => e.TipoDecision));
        Assert.Equal(ascendente.Reverse().Select(e => e.RegistroDecisionId), descendente.Select(e => e.RegistroDecisionId));
    }

    [Fact]
    public void Orden_Fecha_De_Negocio_Se_Expresa_En_UTC_Menos_4()
    {
        var fecha = OrdenLineaTiempo.FechaNegocio(new DateTimeOffset(2026, 9, 2, 3, 30, 0, TimeSpan.Zero));

        Assert.Equal(TimeSpan.FromHours(-4), fecha.Offset);
        Assert.Equal(new DateTime(2026, 9, 1, 23, 30, 0), fecha.DateTime);
    }

    // ── 1.4 Acceso ──

    [Fact]
    public void Escenario_Beca_De_Otra_Persona_No_Es_Visible_Para_El_Becario()
    {
        var programa = Guid.NewGuid();
        var pedro = Guid.NewGuid();
        var lucia = Guid.NewGuid();
        var becaLucia = new CabeceraLineaTiempoBeca(Guid.NewGuid(), programa, lucia, Base, Base);
        var becaPedro = new CabeceraLineaTiempoBeca(Guid.NewGuid(), programa, pedro, Base, Base);

        var alcance = PoliticaAccesoLineaTiempo.ResolverAlcance(pedro, "BECARIO", null);

        Assert.Equal(AudienciaLineaTiempo.BECARIO, alcance.Audiencia);
        Assert.False(PoliticaAccesoLineaTiempo.PuedeVer(alcance, becaLucia));
        Assert.True(PoliticaAccesoLineaTiempo.PuedeVer(alcance, becaPedro));
    }

    [Fact]
    public void Escenario_Coordinador_De_Un_Programa_Ajeno_No_Ve_La_Beca()
    {
        var ingenieria = Guid.NewGuid();
        var salud = Guid.NewGuid();
        var becaPedroIngenieria = new CabeceraLineaTiempoBeca(Guid.NewGuid(), ingenieria, Guid.NewGuid(), Base, Base);
        var becaSalud = new CabeceraLineaTiempoBeca(Guid.NewGuid(), salud, Guid.NewGuid(), Base, Base);

        var carla = PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.NewGuid(), "COORDINADOR", [salud]);

        Assert.Equal(AudienciaLineaTiempo.INTERNA, carla.Audiencia);
        Assert.False(PoliticaAccesoLineaTiempo.PuedeVer(carla, becaPedroIngenieria));
        Assert.True(PoliticaAccesoLineaTiempo.PuedeVer(carla, becaSalud));
    }

    [Fact]
    public void Escenario_Becario_Con_Mas_De_Una_Beca_Solo_Ve_Sus_Dos_Becas()
    {
        var pedro = Guid.NewGuid();
        var becas = new[]
        {
            new CabeceraLineaTiempoBeca(Guid.NewGuid(), Guid.NewGuid(), pedro, Base, Base),
            new CabeceraLineaTiempoBeca(Guid.NewGuid(), Guid.NewGuid(), pedro, Base, Base),
            new CabeceraLineaTiempoBeca(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Base, Base)
        };

        var alcance = PoliticaAccesoLineaTiempo.ResolverAlcance(pedro, "becario", null);
        var visibles = becas.Where(b => PoliticaAccesoLineaTiempo.PuedeVer(alcance, b)).ToArray();

        Assert.Equal(2, visibles.Length);
        Assert.All(visibles, b => Assert.Equal(pedro, b.PropietarioUsuarioId));
    }

    [Fact]
    public void Acceso_Cabecera_Incompleta_No_Es_Visible()
    {
        var pedro = Guid.NewGuid();
        var sinTitular = new CabeceraLineaTiempoBeca(Guid.NewGuid(), Guid.NewGuid(), null, null, Base);
        var sinPrograma = new CabeceraLineaTiempoBeca(Guid.NewGuid(), null, pedro, null, Base);

        var becario = PoliticaAccesoLineaTiempo.ResolverAlcance(pedro, "BECARIO", null);
        var coordinador = PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.NewGuid(), "COORDINADOR", [Guid.NewGuid()]);

        Assert.False(PoliticaAccesoLineaTiempo.PuedeVer(becario, sinTitular));
        Assert.False(PoliticaAccesoLineaTiempo.PuedeVer(coordinador, sinPrograma));
    }

    [Theory]
    [InlineData("DIRECCION")]
    [InlineData("FINANZAS")]
    [InlineData("ENLACE_UNIVERSIDAD")]
    [InlineData("COMITE_EVALUADOR")]
    [InlineData("POSTULANTE")]
    [InlineData("")]
    public void Acceso_Otros_Roles_Quedan_Denegados(string rol)
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.NewGuid(), rol, null));

        Assert.Equal(PoliticaAccesoLineaTiempo.CodigoAccesoDenegado, ex.Codigo);
    }

    [Fact]
    public void Acceso_Sin_Usuario_Es_No_Autenticado()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAccesoLineaTiempo.ResolverAlcance(Guid.Empty, "BECARIO", null));

        Assert.Equal("NO_AUTENTICADO", ex.Codigo);
    }

    // ── 1.5 Detalle por audiencia ──

    [Fact]
    public void Escenario_Detalle_De_Un_Evento_De_Desembolso_Muestra_El_Monto()
    {
        var evento = Evento(Guid.NewGuid(), "PAGO_CONFIRMADO", Base,
            datos: """{"desembolsoId":"d1","pagoId":"p1","monto":500.00,"moneda":"USD","destinatario":"BECARIO","fecha":"2026-09-01"}""");

        var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.INTERNA);

        Assert.Equal("500.00", detalle.Campos["monto"]);
        Assert.Equal("USD", detalle.Campos["moneda"]);
        Assert.Equal("Desembolso confirmado", detalle.Etiqueta);
        Assert.Equal(CategoriaEventoLineaTiempo.DESEMBOLSO, detalle.Categoria);
        Assert.False(detalle.Campos.ContainsKey("pagoId"));
    }

    [Fact]
    public void Escenario_Detalle_De_Un_Evento_De_Reporte_Academico_Muestra_El_Periodo()
    {
        var evento = Evento(Guid.NewGuid(), "REPORTE_ACADEMICO", Base,
            datos: """{"reporteId":"r1","codigoPeriodo":"2026-2","origen":"BECARIO","tardio":false}""");

        var interno = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.INTERNA);
        var becario = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.BECARIO);

        Assert.Equal("2026-2", interno.Campos["codigoPeriodo"]);
        Assert.Equal("2026-2", becario.Campos["codigoPeriodo"]);
    }

    [Fact]
    public void Escenario_Beca_Que_Quedo_Inactiva_Muestra_Fecha_Y_Motivo()
    {
        var ocurrido = new DateTimeOffset(2027, 1, 10, 4, 0, 0, TimeSpan.Zero);
        var evento = Evento(Guid.NewGuid(), "INACTIVACION", ocurrido,
            datos: """{"motivo":"BECA_NO_RENOVADA"}""", estadoNuevo: "Inactiva");

        var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.INTERNA);

        Assert.Equal(CategoriaEventoLineaTiempo.INACTIVACION, detalle.Categoria);
        Assert.Equal("BECA_NO_RENOVADA", detalle.Campos["motivo"]);
        Assert.Equal(ocurrido, detalle.OcurridoEn);
        Assert.Equal("Paso a Inactiva", detalle.Etiqueta);
    }

    [Theory]
    [InlineData("PAUSA", "{\"fase\":\"SOLICITADA\"}", "Pausa solicitada")]
    [InlineData("PAUSA", "{\"fase\":\"APROBADA\"}", "Pausa aprobada")]
    [InlineData("PAUSA", "{\"fase\":\"RECHAZADA\"}", "Pausa rechazada")]
    [InlineData("PAUSA", "{\"fase\":\"OTRA\"}", "Pausa")]
    [InlineData("PAUSA", "{\"fase\":7}", "Pausa")]
    [InlineData("PAUSA", "{}", "Pausa")]
    [InlineData("PAUSA", "no es json", "Pausa")]
    [InlineData("PAUSA", null, "Pausa")]
    [InlineData("REACTIVACION", "{\"resultado\":\"FAVORABLE\"}", "Reactivación")]
    [InlineData("REACTIVACION", "{\"resultado\":\"NO_FAVORABLE\"}", "Verificación académica no favorable")]
    [InlineData("REACTIVACION", "{\"resultado\":\"OTRO\"}", "Reactivación")]
    [InlineData("REACTIVACION", "{}", "Reactivación")]
    [InlineData("REACTIVACION", "no es json", "Reactivación")]
    [InlineData("REACTIVACION", null, "Reactivación")]
    [InlineData("SUSPENSION", "{\"fase\":\"RECHAZADA\"}", "Suspensión")]
    public void Catalogo_Distingue_Las_Fases_De_La_Pausa_Y_El_Resultado_De_La_Verificacion(string tipo, string? datos, string esperada)
    {
        Assert.Equal(esperada, CatalogoEventosLineaTiempo.Etiqueta(tipo, datos));
    }

    [Theory]
    [InlineData("PAUSA", "{\"fase\":\"RECHAZADA\",\"motivoPausa\":\"LICENCIA_MEDICA\"}", "Pausa rechazada")]
    [InlineData("REACTIVACION", "{\"resultado\":\"NO_FAVORABLE\"}", "Verificación académica no favorable")]
    public void Detalle_La_Pausa_Y_La_Verificacion_Se_Distinguen_En_La_Etiqueta_Sin_Agregar_Campos(string tipo, string datos, string esperada)
    {
        var evento = Evento(Guid.NewGuid(), tipo, Base, datos: datos);

        foreach (var audiencia in new[] { AudienciaLineaTiempo.INTERNA, AudienciaLineaTiempo.BECARIO })
        {
            var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, audiencia);
            Assert.Equal(esperada, detalle.Etiqueta);
            Assert.Empty(detalle.Campos);
        }
    }

    [Fact]
    public void Escenario_Mismos_Eventos_Que_El_Coordinador_Misma_Fecha_Y_Tipo()
    {
        var becaId = Guid.NewGuid();
        var eventos = new[]
        {
            Evento(becaId, "OFERTA_ACEPTADA", Base, datos: $$"""{"becaId":"{{becaId}}","periodo":"2026-2"}"""),
            Evento(becaId, "PAGO_CONFIRMADO", Base.AddDays(5), datos: """{"monto":100}"""),
            Evento(becaId, "SUSPENSION", Base.AddDays(9)),
            Evento(becaId, "REANUDACION", Base.AddDays(20)),
            Evento(becaId, "REPORTE_ACADEMICO", Base.AddDays(30))
        };

        var coordinador = eventos.Select(e => PoliticaDetalleEventoLineaTiempo.Construir(e, AudienciaLineaTiempo.INTERNA)).ToArray();
        var becario = eventos.Select(e => PoliticaDetalleEventoLineaTiempo.Construir(e, AudienciaLineaTiempo.BECARIO)).ToArray();

        Assert.Equal(5, becario.Length);
        Assert.Equal(coordinador.Select(d => (d.EventoId, d.OcurridoEn, d.Tipo)), becario.Select(d => (d.EventoId, d.OcurridoEn, d.Tipo)));
    }

    [Fact]
    public void Detalle_Una_Clave_Inesperada_En_Los_Datos_No_Aparece()
    {
        var evento = Evento(Guid.NewGuid(), "PAGO_REGISTRADO", Base,
            datos: """{"monto":10,"numeroCuenta":"0102-1234-5678","ingresoFamiliar":900}""");

        foreach (var audiencia in new[] { AudienciaLineaTiempo.INTERNA, AudienciaLineaTiempo.BECARIO })
        {
            var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, audiencia);
            Assert.False(detalle.Campos.ContainsKey("numeroCuenta"));
            Assert.False(detalle.Campos.ContainsKey("ingresoFamiliar"));
            Assert.Equal("10", detalle.Campos["monto"]);
        }
    }

    [Fact]
    public void Detalle_La_Justificacion_De_Una_Reanudacion_No_Llega_Al_Becario()
    {
        var evento = Evento(Guid.NewGuid(), "REANUDACION", Base, justificacion: "Constancia médica recibida");

        var interno = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.INTERNA);
        var becario = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.BECARIO);

        Assert.Equal("Constancia médica recibida", interno.Justificacion);
        Assert.Equal("COORDINADOR", interno.ActorRol);
        Assert.Null(becario.Justificacion);
        Assert.Null(becario.ActorRol);
    }

    [Fact]
    public void Detalle_El_Becario_Ve_El_Motivo_De_La_Suspension()
    {
        var evento = Evento(Guid.NewGuid(), "SUSPENSION", Base, justificacion: "Bajo rendimiento",
            datos: """{"suspensionId":"s1","accionRequerida":"Entregar constancia","fechaRevision":"2026-10-01","indefinida":false}""");

        var becario = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.BECARIO);

        Assert.Equal("Bajo rendimiento", becario.Justificacion);
        Assert.Equal("Entregar constancia", becario.Campos["accionRequerida"]);
        Assert.False(becario.Campos.ContainsKey("suspensionId"));
    }

    [Fact]
    public void Detalle_Evento_De_Sistema_Muestra_Sistema_Como_Actor_Interno()
    {
        var evento = Evento(Guid.NewGuid(), "ACTIVACION", Base) with { ActorEsSistema = true, ActorRol = "SISTEMA" };

        var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.INTERNA);

        Assert.Equal("Sistema", detalle.ActorRol);
    }

    // ── Excepción de renovación (mostrar-excepcion-renovacion-linea-tiempo, HU-26.2) ──

    private const string DatosExcepcion = """{"codigoPeriodo":"2027-1","excepcionId":"3f2a5c1e-0000-4000-8000-000000000001"}""";

    [Fact]
    public void Excepcion_De_Renovacion_Categoria_RENOVACION()
    {
        var becaId = Guid.NewGuid();

        var clasificacion = CatalogoEventosLineaTiempo.Clasificar("EXCEPCION_RENOVACION", "BECA", becaId.ToString(), DatosExcepcion);

        Assert.NotNull(clasificacion);
        Assert.Equal(becaId, clasificacion!.BecaId);
        Assert.Equal(CategoriaEventoLineaTiempo.RENOVACION, clasificacion.Categoria);
    }

    [Fact]
    public void Excepcion_De_Renovacion_Etiqueta_Legible()
    {
        Assert.Equal("Excepción de renovación", CatalogoEventosLineaTiempo.Etiqueta("EXCEPCION_RENOVACION"));
        Assert.Equal("Excepción de renovación", CatalogoEventosLineaTiempo.Etiqueta("EXCEPCION_RENOVACION", DatosExcepcion));
    }

    [Fact]
    public void El_Coordinador_Ve_La_Excepcion_Con_Su_Periodo_Y_Su_Justificacion()
    {
        var evento = Evento(Guid.NewGuid(), "EXCEPCION_RENOVACION", Base, datos: DatosExcepcion,
            justificacion: "El programa exceptúa a quienes cursan la pasantía obligatoria.");

        var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.INTERNA);

        Assert.Equal("Excepción de renovación", detalle.Etiqueta);
        Assert.Equal(CategoriaEventoLineaTiempo.RENOVACION, detalle.Categoria);
        Assert.Equal("2027-1", detalle.Campos["codigoPeriodo"]);
        Assert.Equal("El programa exceptúa a quienes cursan la pasantía obligatoria.", detalle.Justificacion);
        Assert.Equal("COORDINADOR", detalle.ActorRol);
        Assert.False(detalle.Campos.ContainsKey("excepcionId"));
    }

    [Fact]
    public void La_Becaria_Ve_La_Excepcion_Sin_La_Justificacion()
    {
        var evento = Evento(Guid.NewGuid(), "EXCEPCION_RENOVACION", Base, datos: DatosExcepcion,
            justificacion: "El programa exceptúa a quienes cursan la pasantía obligatoria.");

        var detalle = PoliticaDetalleEventoLineaTiempo.Construir(evento, AudienciaLineaTiempo.BECARIO);

        Assert.Equal("Excepción de renovación", detalle.Etiqueta);
        Assert.Equal("2027-1", detalle.Campos["codigoPeriodo"]);
        Assert.Null(detalle.Justificacion);
        Assert.Null(detalle.ActorRol);
        Assert.False(detalle.Campos.ContainsKey("excepcionId"));
    }

    internal static EventoLineaTiempo Evento(
        Guid becaId,
        string tipo,
        DateTimeOffset ocurrido,
        string? datos = null,
        string justificacion = "Justificación interna",
        string? estadoNuevo = null,
        Guid? id = null)
    {
        var categoria = CatalogoEventosLineaTiempo.Clasificar(
            tipo,
            tipo == "OFERTA_ACEPTADA" ? "POSTULACION" : "BECA",
            becaId.ToString(),
            tipo == "OFERTA_ACEPTADA" ? datos ?? $$"""{"becaId":"{{becaId}}"}""" : datos)?.Categoria
            ?? CategoriaEventoLineaTiempo.OTRO;

        return new EventoLineaTiempo(
            id ?? Guid.NewGuid(),
            becaId,
            tipo,
            categoria,
            ocurrido,
            null,
            estadoNuevo,
            justificacion,
            "COORDINADOR",
            false,
            "S4",
            datos);
    }
}
