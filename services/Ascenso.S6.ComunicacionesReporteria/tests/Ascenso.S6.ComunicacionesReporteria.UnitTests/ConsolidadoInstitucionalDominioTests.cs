using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

/// <summary>Reglas de dominio del reporte consolidado institucional (RF-34, HU-34.1).</summary>
public sealed class ConsolidadoInstitucionalDominioTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Ucab = Guid.NewGuid();
    private static readonly Guid OtraUniversidad = Guid.NewGuid();
    private static readonly Guid ProgramaA = Guid.NewGuid();
    private static readonly Guid ProgramaB = Guid.NewGuid();

    // ── 2.1 CodigoPeriodoComparable ──

    [Fact]
    public void CodigoPeriodo_OrdenaCronologicamente()
    {
        Assert.True(CodigoPeriodoComparable.Crear("2025-2").CompareTo(CodigoPeriodoComparable.Crear("2026-1")) < 0);
        Assert.True(CodigoPeriodoComparable.Crear("2026-2").CompareTo(CodigoPeriodoComparable.Crear("2026-10")) < 0);
        Assert.True(CodigoPeriodoComparable.Crear("2026-1").Equals(CodigoPeriodoComparable.Crear(" 2026-1 ")));
    }

    [Fact]
    public void CodigoPeriodo_Vacio_EsInvalido()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => CodigoPeriodoComparable.Crear("  "));
        Assert.Equal("CODIGO_PERIODO_INVALIDO", ex.Codigo);
        Assert.False(CodigoPeriodoComparable.TryCrear(null, out _));
        Assert.False(CodigoPeriodoComparable.TryCrear(new string('9', 21), out _));
    }

    // ── 2.3 Estado de la beca en el periodo ──

    [Fact]
    public void Escenario11_BecaInactivaEnElPeriodo_NoEstaActiva()
    {
        var beca = Beca(Guid.NewGuid(),
            ("2026-1", EstadoBecaProyectado.Activa, 0),
            ("2026-2", EstadoBecaProyectado.Inactiva, 1));

        Assert.Equal(EstadoBecaProyectado.Activa, beca.EstadoEn(CodigoPeriodoComparable.Crear("2026-1")));
        Assert.Equal(EstadoBecaProyectado.Inactiva, beca.EstadoEn(CodigoPeriodoComparable.Crear("2026-2")));
    }

    [Fact]
    public void Escenario12_BecaQueVuelveDeInactivaAActiva_EstaActivaEnElPeriodoNuevo()
    {
        var beca = Beca(Guid.NewGuid(),
            ("2025-2", EstadoBecaProyectado.Activa, 0),
            ("2026-1", EstadoBecaProyectado.Inactiva, 1),
            ("2026-2", EstadoBecaProyectado.Activa, 2));

        Assert.Equal(EstadoBecaProyectado.Inactiva, beca.EstadoEn(CodigoPeriodoComparable.Crear("2026-1")));
        Assert.Equal(EstadoBecaProyectado.Activa, beca.EstadoEn(CodigoPeriodoComparable.Crear("2026-2")));
        Assert.Equal(EstadoBecaProyectado.Activa, beca.EstadoEn(CodigoPeriodoComparable.Crear("2027-1")));
        Assert.Null(beca.EstadoEn(CodigoPeriodoComparable.Crear("2025-1")));
    }

    [Fact]
    public void Transiciones_QueLleganEnDesorden_SeOrdenanPorPeriodoEInstante()
    {
        // Llegan primero la reactivación y luego la inactivación del periodo anterior.
        var beca = Beca(Guid.NewGuid(),
            ("2026-2", EstadoBecaProyectado.Activa, 5),
            ("2026-1", EstadoBecaProyectado.Inactiva, 3),
            ("2026-1", EstadoBecaProyectado.Activa, 1));

        Assert.Equal(EstadoBecaProyectado.Inactiva, beca.EstadoEn(CodigoPeriodoComparable.Crear("2026-1")));
        Assert.Equal(EstadoBecaProyectado.Activa, beca.EstadoEn(CodigoPeriodoComparable.Crear("2026-2")));
        Assert.Equal(EstadoBecaProyectado.Activa, beca.EstadoMasReciente());
    }

    // ── 2.4 Política de conteo ──

    [Fact]
    public void PoliticaProvisional_SoloActivaCuenta_YPorPersonas()
    {
        var politica = PoliticaConteoConsolidado.Provisional;

        Assert.True(politica.CuentaComoActivo(EstadoBecaProyectado.Activa));
        Assert.False(politica.CuentaComoActivo(EstadoBecaProyectado.Suspendida));
        Assert.False(politica.CuentaComoActivo(EstadoBecaProyectado.Otorgada));
        Assert.False(politica.CuentaComoActivo(EstadoBecaProyectado.Inactiva));
        Assert.False(politica.CuentaComoActivo(null));
        Assert.Equal(UnidadConteo.Personas, politica.ContarBecariosPor);
        Assert.Equal(UnidadConteo.Personas, politica.ContarPostulantesPor);
    }

    [Fact]
    public void Politica_AunqueSeAmplieLaDefinicion_InactivaRevocadaYConcluidaNuncaCuentan()
    {
        var amplia = new PoliticaConteoConsolidado(
            [EstadoBecaProyectado.Otorgada, EstadoBecaProyectado.Activa, EstadoBecaProyectado.Suspendida, EstadoBecaProyectado.Renovada],
            UnidadConteo.Registros,
            UnidadConteo.Registros);

        Assert.True(amplia.CuentaComoActivo(EstadoBecaProyectado.Suspendida));
        Assert.False(amplia.CuentaComoActivo(EstadoBecaProyectado.Inactiva));
        Assert.False(amplia.CuentaComoActivo(EstadoBecaProyectado.Revocada));
        Assert.False(amplia.CuentaComoActivo(EstadoBecaProyectado.Concluida));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => new PoliticaConteoConsolidado(
            [EstadoBecaProyectado.Activa, EstadoBecaProyectado.Inactiva], UnidadConteo.Personas, UnidadConteo.Personas));
        Assert.Equal("POLITICA_CONTEO_INVALIDA", ex.Codigo);
        Assert.Throws<ExcepcionDeDominio>(() => new PoliticaConteoConsolidado([], UnidadConteo.Personas, UnidadConteo.Personas));
    }

    [Fact]
    public void Politica_PersonasFrenteARegistros_CambiaLasCifras()
    {
        var persona = Guid.NewGuid();
        var datos = new DatosConsolidado(
            [Postulacion(persona, "2026-1", Ucab, "Medicina"), Postulacion(persona, "2026-2", Ucab, "Medicina")],
            [Beca(persona, ("2026-1", EstadoBecaProyectado.Activa, 0)), Beca(persona, ("2026-1", EstadoBecaProyectado.Activa, 0))],
            [], [], "2026-1");

        var porPersonas = CalculadoraConsolidadoInstitucional.Calcular(datos, CriterioDesglose.VistaGeneral, PoliticaConteoConsolidado.Provisional);
        var porRegistros = CalculadoraConsolidadoInstitucional.Calcular(datos, CriterioDesglose.VistaGeneral,
            new PoliticaConteoConsolidado([EstadoBecaProyectado.Activa], UnidadConteo.Registros, UnidadConteo.Registros));

        Assert.Equal(1, porPersonas.TotalPostulantes);
        Assert.Equal(1, porPersonas.BecariosActivos);
        Assert.Equal(2, porRegistros.TotalPostulantes);
        Assert.Equal(2, porRegistros.BecariosActivos);
    }

    // ── 2.5 Calculadora, nombrada por escenario ──

    [Fact]
    public void Escenario1_VistaGeneral_120Postulantes_30Becarios_50000Gestionados_12000Desembolsados()
    {
        var postulaciones = Enumerable.Range(0, 120)
            .Select(i => Postulacion(Guid.NewGuid(), "2026-1", Ucab, "Medicina", i % 2 == 0 ? ProgramaA : ProgramaB))
            .ToList();
        var becas = postulaciones.Take(30)
            .Select(p => Beca(p.PostulanteId, ("2026-1", EstadoBecaProyectado.Activa, 0)))
            .ToList();
        var aportes = new[] { Aporte(ProgramaA, "2026-1", 30_000m), Aporte(ProgramaB, "2026-1", 20_000m) };
        var pagos = Enumerable.Range(0, 24).Select(i => Pago(becas[i].BecaId, "2026-1", 500m)).ToList();

        var r = Calcular(new DatosConsolidado(postulaciones, becas, pagos, aportes, "2026-1"), CriterioDesglose.VistaGeneral);

        Assert.Equal(120, r.TotalPostulantes);
        Assert.Equal(30, r.BecariosActivos);
        Assert.Equal(50_000m, Usd(r.PresupuestoGestionado));
        Assert.Equal(12_000m, Usd(r.PresupuestoDesembolsado));
        Assert.Null(r.MensajeSinDatos);
    }

    [Fact]
    public void Escenario2_DesembolsoFallidoNoResuelto_NoSumaAlDesembolsado()
    {
        var becaId = Guid.NewGuid();
        var pagos = new[]
        {
            Pago(becaId, "2026-1", 1_000m),
            Pago(becaId, "2026-1", 500m) with { Incidencia = "FALLIDO" },
            Pago(becaId, "2026-1", 300m) with { Incidencia = "DEVUELTO" },
            Pago(becaId, "2026-1", 700m) with { Confirmado = false }
        };

        var r = Calcular(new DatosConsolidado([], [], pagos, [], "2026-1"), CriterioDesglose.VistaGeneral);

        Assert.Equal(1_000m, Usd(r.PresupuestoDesembolsado));
    }

    [Fact]
    public void Escenario4_DesglosePorPeriodo_80PostulantesEn2026_1()
    {
        var postulaciones = Enumerable.Range(0, 80).Select(_ => Postulacion(Guid.NewGuid(), "2026-1", Ucab, "Medicina"))
            .Concat(Enumerable.Range(0, 120).Select(_ => Postulacion(Guid.NewGuid(), "2026-2", Ucab, "Medicina")))
            .ToList();

        var r = Calcular(new DatosConsolidado(postulaciones, [], [], [], "2026-2"),
            CriterioDesglose.Crear(TipoDesglose.PERIODO, "2026-1"));

        Assert.Equal(80, r.TotalPostulantes);
        Assert.Null(r.MensajeSinDatos);
        Assert.Null(r.MotivoSinDesgloseMonetario);
    }

    [Fact]
    public void DesglosePorPeriodo_SumaAportesYPagosDeEsePeriodo()
    {
        var becaId = Guid.NewGuid();
        var datos = new DatosConsolidado([], [],
            [Pago(becaId, "2026-1", 400m), Pago(becaId, "2026-2", 600m)],
            [Aporte(ProgramaA, "2026-1", 1_000m), Aporte(ProgramaA, "2026-2", 2_000m)],
            "2026-2");

        var r = Calcular(datos, CriterioDesglose.Crear(TipoDesglose.PERIODO, "2026-1"));

        Assert.Equal(1_000m, Usd(r.PresupuestoGestionado));
        Assert.Equal(400m, Usd(r.PresupuestoDesembolsado));
    }

    [Fact]
    public void Escenario5_DesglosePorUniversidad_20BecariosActivosDeUcab()
    {
        var postulacionesUcab = Enumerable.Range(0, 20).Select(_ => Postulacion(Guid.NewGuid(), "2026-1", Ucab, "Derecho")).ToList();
        var postulacionesOtra = Enumerable.Range(0, 10).Select(_ => Postulacion(Guid.NewGuid(), "2026-1", OtraUniversidad, "Derecho")).ToList();
        var becas = postulacionesUcab.Concat(postulacionesOtra)
            .Select(p => Beca(p.PostulanteId, p.PostulacionId, null, ("2026-1", EstadoBecaProyectado.Activa, 0)))
            .ToList();

        var r = Calcular(new DatosConsolidado(postulacionesUcab.Concat(postulacionesOtra).ToList(), becas, [], [], "2026-1"),
            CriterioDesglose.Crear(TipoDesglose.UNIVERSIDAD, Ucab.ToString()));

        Assert.Equal(20, r.BecariosActivos);
        Assert.Equal(20, r.TotalPostulantes);
        Assert.Null(r.PresupuestoGestionado);
        Assert.Null(r.PresupuestoDesembolsado);
        Assert.Equal(MensajesConsolidado.SinDesgloseMonetario, r.MotivoSinDesgloseMonetario);
    }

    [Fact]
    public void DesglosePorUniversidad_UsaLaCopiaDeLaPostulacionYNoLaUniversidadDeLaBeca()
    {
        var postulacion = Postulacion(Guid.NewGuid(), "2026-1", Ucab, "Derecho");
        var beca = Beca(postulacion.PostulanteId, postulacion.PostulacionId, OtraUniversidad, ("2026-1", EstadoBecaProyectado.Activa, 0));
        var sinEnlace = Beca(Guid.NewGuid(), null, Ucab, ("2026-1", EstadoBecaProyectado.Activa, 0));

        var r = Calcular(new DatosConsolidado([postulacion], [beca, sinEnlace], [], [], "2026-1"),
            CriterioDesglose.Crear(TipoDesglose.UNIVERSIDAD, Ucab.ToString()));

        Assert.Equal(2, r.BecariosActivos);
    }

    [Fact]
    public void Escenario6_DesglosePorCarreraSinDatos_MuestraMensaje()
    {
        var datos = new DatosConsolidado([Postulacion(Guid.NewGuid(), "2026-1", Ucab, "Medicina")], [], [], [], "2026-1");

        var r = Calcular(datos, CriterioDesglose.Crear(TipoDesglose.CARRERA, "Arquitectura"));

        Assert.Equal("No hay datos para la carrera Arquitectura.", r.MensajeSinDatos);
        Assert.Equal(0, r.TotalPostulantes);
        Assert.Equal(0, r.BecariosActivos);
    }

    [Fact]
    public void DesglosePorCarrera_ComparaNombresNormalizadosYEnlazaLasBecas()
    {
        var postulacion = Postulacion(Guid.NewGuid(), "2026-1", Ucab, "Ingeniería Civil ");
        var beca = Beca(postulacion.PostulanteId, postulacion.PostulacionId, null, ("2026-1", EstadoBecaProyectado.Activa, 0));

        var r = Calcular(new DatosConsolidado([postulacion], [beca], [], [], "2026-1"),
            CriterioDesglose.Crear(TipoDesglose.CARRERA, "ingenieria civil"));

        Assert.Equal(1, r.TotalPostulantes);
        Assert.Equal(1, r.BecariosActivos);
        Assert.Null(r.MensajeSinDatos);
    }

    [Fact]
    public void DesglosePorPeriodoYUniversidadSinDatos_MuestranSusMensajes()
    {
        var datos = new DatosConsolidado([Postulacion(Guid.NewGuid(), "2026-1", Ucab, "Medicina")], [], [], [], "2026-1");

        Assert.Equal("No hay datos para el periodo 2025-1.",
            Calcular(datos, CriterioDesglose.Crear(TipoDesglose.PERIODO, "2025-1")).MensajeSinDatos);
        Assert.Equal(MensajesConsolidado.SinDatosUniversidad,
            Calcular(datos, CriterioDesglose.Crear(TipoDesglose.UNIVERSIDAD, OtraUniversidad.ToString())).MensajeSinDatos);
    }

    [Fact]
    public void Escenario9_SinProgramasRegistrados_TodoEnCero()
    {
        var r = Calcular(DatosConsolidado.Vacios, CriterioDesglose.VistaGeneral);

        Assert.Equal(0, r.TotalPostulantes);
        Assert.Equal(0, r.BecariosActivos);
        Assert.Equal(new MontoPorMoneda("USD", 0m), Assert.Single(r.PresupuestoGestionado!));
        Assert.Equal(new MontoPorMoneda("USD", 0m), Assert.Single(r.PresupuestoDesembolsado!));
    }

    [Fact]
    public void Escenario11_En2026_2_30Activas_Y5Inactivas_Muestra30BecariosActivos()
    {
        var activas = Enumerable.Range(0, 30).Select(_ => Beca(Guid.NewGuid(),
            ("2026-1", EstadoBecaProyectado.Activa, 0), ("2026-2", EstadoBecaProyectado.Activa, 1)));
        var inactivas = Enumerable.Range(0, 5).Select(_ => Beca(Guid.NewGuid(),
            ("2026-1", EstadoBecaProyectado.Activa, 0), ("2026-2", EstadoBecaProyectado.Inactiva, 1)));

        var r = Calcular(new DatosConsolidado([], activas.Concat(inactivas).ToList(), [], [], "2026-2"),
            CriterioDesglose.Crear(TipoDesglose.PERIODO, "2026-2"));

        Assert.Equal(30, r.BecariosActivos);
    }

    [Fact]
    public void Escenario12_En2026_2_25Activas_YUnaQueVolvioDeInactiva_Muestra26BecariosActivos()
    {
        var activas = Enumerable.Range(0, 25).Select(_ => Beca(Guid.NewGuid(), ("2026-2", EstadoBecaProyectado.Activa, 0)));
        var reactivada = Beca(Guid.NewGuid(),
            ("2025-2", EstadoBecaProyectado.Activa, 0),
            ("2026-1", EstadoBecaProyectado.Inactiva, 1),
            ("2026-2", EstadoBecaProyectado.Activa, 2));

        var r = Calcular(new DatosConsolidado([], activas.Append(reactivada).ToList(), [], [], "2026-2"),
            CriterioDesglose.Crear(TipoDesglose.PERIODO, "2026-2"));
        var vistaGeneral = Calcular(new DatosConsolidado([], activas.Append(reactivada).ToList(), [], [], "2026-2"),
            CriterioDesglose.VistaGeneral);

        Assert.Equal(26, r.BecariosActivos);
        Assert.Equal(26, vistaGeneral.BecariosActivos);
    }

    [Fact]
    public void CriterioDesglose_ValoresInvalidos_SonRechazados()
    {
        Assert.Equal("DESGLOSE_INVALIDO", Assert.Throws<ExcepcionDeDominio>(() => CriterioDesglose.Crear(TipoDesglose.PERIODO, " ")).Codigo);
        Assert.Equal("DESGLOSE_INVALIDO", Assert.Throws<ExcepcionDeDominio>(() => CriterioDesglose.Crear(TipoDesglose.UNIVERSIDAD, "ucab")).Codigo);
        Assert.Equal("DESGLOSE_INVALIDO", Assert.Throws<ExcepcionDeDominio>(() => CriterioDesglose.Crear(TipoDesglose.CARRERA, null)).Codigo);
        Assert.Same(CriterioDesglose.VistaGeneral, CriterioDesglose.Crear(TipoDesglose.NINGUNO, "ignorado"));
    }

    // ── 2.6 Normalización de carrera ──

    [Fact]
    public void NormalizadorCarrera_IgnoraMayusculasAcentosYEspacios()
    {
        Assert.Equal("ingenieria civil", NormalizadorCarrera.Normalizar("Ingeniería Civil "));
        Assert.Equal(NormalizadorCarrera.Normalizar("  INGENIERÍA   civil"), NormalizadorCarrera.Normalizar("ingenieria civil"));
        Assert.Equal(string.Empty, NormalizadorCarrera.Normalizar(null));
    }

    // ── Ayudas ──

    private static ResultadoConsolidado Calcular(DatosConsolidado datos, CriterioDesglose criterio) =>
        CalculadoraConsolidadoInstitucional.Calcular(datos, criterio, PoliticaConteoConsolidado.Provisional);

    private static decimal Usd(IReadOnlyList<MontoPorMoneda>? montos) =>
        Assert.Single(montos!, m => m.Moneda == "USD").Monto;

    private static HechoPostulacion Postulacion(Guid postulanteId, string periodo, Guid universidadId, string carrera, Guid? programaId = null) =>
        new(Guid.NewGuid(), postulanteId, programaId ?? ProgramaA, periodo, universidadId, carrera, T0);

    private static HechoBeca Beca(Guid postulanteId, params (string Periodo, EstadoBecaProyectado Estado, int Dia)[] transiciones) =>
        Beca(postulanteId, null, null, transiciones);

    private static HechoBeca Beca(
        Guid postulanteId,
        Guid? postulacionId,
        Guid? universidadIdBeca,
        params (string Periodo, EstadoBecaProyectado Estado, int Dia)[] transiciones) =>
        new(Guid.NewGuid(), postulanteId, ProgramaA, postulacionId, universidadIdBeca,
            transiciones.Select(t => new TransicionBeca(t.Periodo, t.Estado, T0.AddDays(t.Dia), Guid.NewGuid())));

    private static HechoPago Pago(Guid becaId, string periodo, decimal monto) =>
        new(Guid.NewGuid(), becaId, ProgramaA, periodo, monto, "USD", Confirmado: true, Incidencia: null);

    private static HechoAporte Aporte(Guid programaId, string periodo, decimal monto) =>
        new(Guid.NewGuid(), programaId, periodo, monto, "USD");
}
