using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class CicloPostulacionDominioTests
{
    private static readonly Guid ProgramaIngenieriaId = Guid.Parse("11111111-1111-4111-8111-111111111101");

    private sealed class RelojFijoCaracas : IRelojNegocio
    {
        public RelojFijoCaracas(int anio, int mes, int dia, int hora = 12, int minuto = 0, int segundo = 0)
        {
            AhoraCaracas = new DateTimeOffset(anio, mes, dia, hora, minuto, segundo, RelojSistemaCaracas.DesfaseCaracas);
        }

        public DateTimeOffset AhoraUtc => AhoraCaracas.ToUniversalTime();
        public DateTimeOffset AhoraCaracas { get; }
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    // ── HU-02.1 ───────────────────────────────────────────────────────────────

    [Fact]
    public void HU02_1_Escenario1_Ciclo_Creado_Sin_Publicar()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        Assert.False(ciclo.Publicado);
        Assert.Null(ciclo.FechaPublicacionUtc);
        Assert.Equal("2026-2", ciclo.CodigoPeriodo.Valor);
        Assert.Equal(new DateOnly(2026, 10, 1), ciclo.FechaApertura);
        Assert.Equal(new DateOnly(2026, 10, 31), ciclo.FechaCierre);
        Assert.Equal(20, ciclo.CupoNuevos);
        Assert.Equal(0, ciclo.Version);
    }

    [Fact]
    public void HU02_1_Escenario2_Rechaza_Cierre_Anterior_A_La_Apertura()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 31),
            new DateOnly(2026, 10, 1),
            cupoNuevos: 20));

        Assert.Equal("CICLO_FECHAS_INVALIDAS", ex.Codigo);
        Assert.Equal("La fecha de cierre debe ser posterior a la fecha de apertura.", ex.Message);
    }

    [Fact]
    public void HU02_1_Escenario8_Rechaza_Fechas_De_Apertura_Y_Cierre_Iguales()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 1),
            cupoNuevos: 20));

        Assert.Equal("CICLO_FECHAS_INVALIDAS", ex.Codigo);
        Assert.Equal("La fecha de cierre debe ser posterior a la fecha de apertura.", ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-5)]
    public void HU02_1_Escenario10_Rechaza_Falta_De_Cupo_Disponible(int? cupoInvalido)
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: cupoInvalido));

        Assert.Equal("CICLO_CUPO_INVALIDO", ex.Codigo);
        Assert.Equal("Indica el cupo disponible del ciclo.", ex.Message);
    }

    [Fact]
    public void HU02_1_Escenario13_Cupo_Del_Ciclo_Es_Independiente_Del_Cupo_Total_Del_Programa()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 5);

        Assert.Equal(5, ciclo.CupoNuevos);
        Assert.Equal(ProgramaIngenieriaId, ciclo.ProgramaId);
    }

    [Fact]
    public void HU02_1_Escenario14_Ventana_Comun_Sin_Fechas_Propias_Por_Universidad()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        Assert.Equal(new DateOnly(2026, 10, 1), ciclo.FechaApertura);
        Assert.Equal(new DateOnly(2026, 10, 31), ciclo.FechaCierre);
    }

    [Fact]
    public void HU02_1_Escenario4_Criterios_Adicionales_Definidos()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        ciclo.ConfigurarCriterios(
        [
            new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14"),
            new CriterioElegibilidad(TipoCriterioElegibilidad.CARRERA_ESPECIFICA, OperadorCriterio.IGUAL, "Ingeniería Civil")
        ]);

        Assert.Equal(2, ciclo.Criterios.Count);
        Assert.Contains(ciclo.Criterios, c => c.Tipo == TipoCriterioElegibilidad.PROMEDIO_MINIMO && c.Valor == "14");
        Assert.Contains(ciclo.Criterios, c => c.Tipo == TipoCriterioElegibilidad.CARRERA_ESPECIFICA && c.Valor == "Ingeniería Civil");
    }

    [Fact]
    public void HU02_1_Escenario5_Ciclo_Sin_Criterios_Adicionales_Es_Valido()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        ciclo.ConfigurarCriterios([]);

        Assert.Empty(ciclo.Criterios);
    }

    [Fact]
    public void HU02_1_FA3_Criterio_Adicional_Sin_Valor_Rechazado()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "   "));

        Assert.Equal("CICLO_CRITERIO_SIN_VALOR", ex.Codigo);
        Assert.Equal("Indica el valor de 'Promedio mínimo'.", ex.Message);
    }

    [Fact]
    public void HU02_1_Escenario6_Documentos_Requeridos_Con_Marca_De_Obligatorio()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        ciclo.ConfigurarDocumentos(
        [
            new DocumentoRequerido("Identificación", obligatorio: true),
            new DocumentoRequerido("Carta de recomendación", obligatorio: false)
        ]);

        Assert.Equal(2, ciclo.Documentos.Count);
        Assert.Contains(ciclo.Documentos, d => d.Nombre == "Identificación" && d.Obligatorio);
        Assert.Contains(ciclo.Documentos, d => d.Nombre == "Carta de recomendación" && !d.Obligatorio);
    }

    [Fact]
    public void HU02_1_FA4_Documento_Requerido_Sin_Nombre_Rechazado()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => new DocumentoRequerido("  ", obligatorio: true));

        Assert.Equal("CICLO_DOCUMENTO_SIN_NOMBRE", ex.Codigo);
        Assert.Equal("Indica el nombre del documento.", ex.Message);
    }

    // ── ADR-25 y mutabilidad ──────────────────────────────────────────────────

    [Fact]
    public void ADR25_Incrementa_Version_En_Cada_Mutacion_Y_Bloquea_Edicion_Tras_Publicar()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        Assert.Equal(0, ciclo.Version);

        ciclo.ConfigurarCriterios([new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "15")]);
        Assert.Equal(1, ciclo.Version);

        ciclo.ConfigurarDocumentos([new DocumentoRequerido("Notas", obligatorio: true)]);
        Assert.Equal(2, ciclo.Version);

        ciclo.ActualizarConfiguracion(new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 31), 25);
        Assert.Equal(3, ciclo.Version);

        var fechaPub = new DateTimeOffset(2026, 9, 25, 14, 0, 0, TimeSpan.Zero);
        ciclo.Publicar(fechaPub);
        Assert.Equal(4, ciclo.Version);

        var exEdit = Assert.Throws<ExcepcionDeDominio>(() => ciclo.ConfigurarDocumentos([]));
        Assert.Equal("CICLO_YA_PUBLICADO", exEdit.Codigo);

        var exDoblePub = Assert.Throws<ExcepcionDeDominio>(() => ciclo.Publicar(fechaPub));
        Assert.Equal("CICLO_YA_PUBLICADO", exDoblePub.Codigo);
    }

    // ── HU-02.2 ───────────────────────────────────────────────────────────────

    [Fact]
    public void HU02_2_Escenario1_Publicar_Ciclo_Emite_Evento_Dominio_Con_Cupo_Nuevos()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            criterios: [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")],
            documentos: [new DocumentoRequerido("Identificación", obligatorio: true)]);

        var fechaPub = new DateTimeOffset(2026, 9, 20, 15, 0, 0, TimeSpan.Zero);
        ciclo.Publicar(fechaPub);

        Assert.True(ciclo.Publicado);
        Assert.Equal(fechaPub, ciclo.FechaPublicacionUtc);

        var evento = Assert.Single(ciclo.EventosPendientes);
        var publicado = Assert.IsType<CicloPublicadoDominio>(evento);
        Assert.Equal(ciclo.Id, publicado.CicloId);
        Assert.Equal(ProgramaIngenieriaId, publicado.ProgramaId);
        Assert.Equal("2026-2", publicado.CodigoPeriodo);
        Assert.Equal(20, publicado.CupoNuevos);
        Assert.Equal(new DateOnly(2026, 10, 1), publicado.FechaApertura);
        Assert.Equal(new DateOnly(2026, 10, 31), publicado.FechaCierre);
    }

    [Fact]
    public void HU02_2_Escenario4_Postulacion_Dentro_De_La_Ventana_Comun()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 10, 15, 10, 0, 0);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, reloj);

        Assert.True(resultado.AdmitePostulaciones);
        Assert.Equal("ABIERTA", resultado.CodigoEstado);
        Assert.Null(resultado.Mensaje);
        Assert.False(resultado.InscripcionesUniversidadIniciadas);
    }

    [Fact]
    public void HU02_2_Escenario5_Intento_Antes_De_La_Fecha_De_Apertura()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 9, 20, 10, 0, 0);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, reloj);

        Assert.False(resultado.AdmitePostulaciones);
        Assert.Equal("VENTANA_NO_ABIERTA", resultado.CodigoEstado);
        Assert.Equal("Esta convocatoria abre el 1 de octubre de 2026. Aún no puedes postular.", resultado.Mensaje);
    }

    [Fact]
    public void HU02_2_Escenario6_Intento_Despues_De_La_Fecha_De_Cierre()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 11, 5, 10, 0, 0);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, reloj);

        Assert.False(resultado.AdmitePostulaciones);
        Assert.Equal("VENTANA_CERRADA", resultado.CodigoEstado);
        Assert.Equal("Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones.", resultado.Mensaje);
    }

    [Fact]
    public void HU02_2_Escenario9_Reloj_Del_Servidor_Determina_La_Ventana_Sin_Aceptar_Reloj_Cliente()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var relojServidor = new RelojFijoCaracas(2026, 11, 2, 9, 0, 0);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, relojServidor);

        Assert.False(resultado.AdmitePostulaciones);
        Assert.Equal("VENTANA_CERRADA", resultado.CodigoEstado);
        Assert.Equal("Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones.", resultado.Mensaje);
    }

    [Fact]
    public void HU02_2_Escenario10_Dia_De_Cierre_Aceptado_Hasta_Las_23_59_Utc4()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 10, 31, 23, 45, 0);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, reloj);

        Assert.True(resultado.AdmitePostulaciones);
        Assert.Equal("ABIERTA", resultado.CodigoEstado);
    }

    [Fact]
    public void HU02_2_Escenario11_Rechazo_Pasada_La_Medianoche_Del_Dia_De_Cierre()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 11, 1, 0, 10, 0);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, reloj);

        Assert.False(resultado.AdmitePostulaciones);
        Assert.Equal("VENTANA_CERRADA", resultado.CodigoEstado);
        Assert.Equal("Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones.", resultado.Mensaje);
    }

    [Fact]
    public void HU02_2_Escenario12_Universidad_Que_Ya_Inicio_Sus_Inscripciones_Rechazada_Desde_00_00_Utc4()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 10, 15, 10, 0, 0);
        var inicioUniversidadA = new DateOnly(2026, 10, 10);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioUniversidadA, reloj);

        Assert.False(resultado.AdmitePostulaciones);
        Assert.Equal("UNIVERSIDAD_INSCRIPCIONES_INICIADAS", resultado.CodigoEstado);
        Assert.True(resultado.InscripcionesUniversidadIniciadas);

        // C15: exactamente a las 00:00:00 UTC-4 del 10 de octubre ya está cerrado.
        var relojExactoC15 = new RelojFijoCaracas(2026, 10, 10, 0, 0, 0);
        var resultadoC15 = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioUniversidadA, relojExactoC15);
        Assert.False(resultadoC15.AdmitePostulaciones);
        Assert.Equal("UNIVERSIDAD_INSCRIPCIONES_INICIADAS", resultadoC15.CodigoEstado);
        Assert.True(resultadoC15.InscripcionesUniversidadIniciadas);
    }

    [Fact]
    public void HU02_2_Escenario13_Universidad_Que_Aun_No_Inicia_Sus_Inscripciones_Admite_Postulaciones()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 10, 15, 10, 0, 0);
        var inicioUniversidadB = new DateOnly(2026, 10, 25);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioUniversidadB, reloj);

        Assert.True(resultado.AdmitePostulaciones);
        Assert.Equal("ABIERTA", resultado.CodigoEstado);
        Assert.False(resultado.InscripcionesUniversidadIniciadas);
    }

    [Fact]
    public void HU02_2_C16_Universidad_Sin_Fecha_De_Inicio_De_Inscripciones_Aplica_Solo_Ventana_Comun()
    {
        var ciclo = CrearCicloPublicadoOctubre();
        var reloj = new RelojFijoCaracas(2026, 10, 15, 10, 0, 0);

        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, reloj);

        Assert.True(resultado.AdmitePostulaciones);
        Assert.Equal("ABIERTA", resultado.CodigoEstado);
        Assert.False(resultado.InscripcionesUniversidadIniciadas);
    }

    [Fact]
    public void PoliticaVentana_Rechaza_Ciclo_No_Publicado()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        var reloj = new RelojFijoCaracas(2026, 10, 15, 10, 0, 0);
        var resultado = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad: null, reloj);

        Assert.False(resultado.AdmitePostulaciones);
        Assert.Equal("CICLO_NO_PUBLICADO", resultado.CodigoEstado);
    }

    private static CicloPostulacion CrearCicloPublicadoOctubre()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);

        ciclo.Publicar(new DateTimeOffset(2026, 9, 15, 14, 0, 0, TimeSpan.Zero));
        ciclo.LimpiarEventos();
        return ciclo;
    }
}
