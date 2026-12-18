using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Reglas de dominio de la consecuencia por incumplimiento de permanencia (RF-25, HU-25.2, DDD-18). R41 es orden de
/// gravedad, no una secuencia obligatoria: la revocación directa está permitida (R19).
/// </summary>
public sealed class ConsecuenciaPermanenciaBecaTests
{
    private static readonly DateTimeOffset Ahora = FabricaBecasPrueba.Ahora;
    private static readonly Guid Coordinador = Guid.NewGuid();

    private static readonly Consecuencia[] PoliticaCompleta =
        [Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION, Consecuencia.REVOCACION];

    internal static CasoIncumplimiento CasoDe(Beca beca, string condicion = "Promedio mínimo 14", Guid? evaluacionId = null) =>
        new(evaluacionId ?? Guid.NewGuid(), beca.Id, new CodigoPeriodo("2026-2"), [condicion]);

    [Fact]
    public void HU25_2_E1_LlamadoDeAtencion_QuedaRegistradoYLaBecaSigueActiva()
    {
        var beca = FabricaBecasPrueba.Crear();
        var caso = CasoDe(beca, "Entrega del reporte académico");
        var version = beca.Version;

        var resultado = beca.AplicarConsecuenciaPermanencia(
            caso,
            Consecuencia.LLAMADO_ATENCION,
            "Entregar el reporte a tiempo el próximo periodo",
            "No entregó el reporte del periodo",
            [Consecuencia.LLAMADO_ATENCION],
            fechaRevision: null,
            indefinida: false,
            Coordinador,
            Ahora);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(version + 1, beca.Version);
        Assert.Null(resultado.Suspension);
        Assert.Null(resultado.MontoNoDesembolsado);

        var consecuencia = Assert.Single(beca.ConsecuenciasPermanencia);
        Assert.Equal(Consecuencia.LLAMADO_ATENCION, consecuencia.Tipo);
        Assert.Equal(caso.EvaluacionCumplimientoId, consecuencia.EvaluacionCumplimientoId);
        Assert.Equal("2026-2", consecuencia.CodigoPeriodo.Valor);
        Assert.Equal(["Entrega del reporte académico"], consecuencia.CondicionesIncumplidas);
        Assert.Equal("Entregar el reporte a tiempo el próximo periodo", consecuencia.SiguientePaso);
        Assert.Equal("No entregó el reporte del periodo", consecuencia.Justificacion.Texto);
        Assert.Equal(Coordinador, consecuencia.AutorId);
        Assert.Equal(Ahora, consecuencia.AplicadaUtc);

        var evento = Assert.IsType<ConsecuenciaPermanenciaAplicada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal("LLAMADO_ATENCION", evento.Tipo);
    }

    [Fact]
    public void HU25_2_E2_Suspension_DejaLaBecaSuspendidaConMotivoYFechaDeRevision()
    {
        var beca = FabricaBecasPrueba.Crear();
        var version = beca.Version;

        var resultado = beca.AplicarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.SUSPENSION,
            "Presentar plan de recuperación académica",
            "Promedio por debajo del mínimo del programa",
            PoliticaCompleta,
            new DateOnly(2027, 3, 15),
            indefinida: false,
            Coordinador,
            Ahora);

        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.Equal(version + 1, beca.Version);

        var suspension = Assert.IsType<Suspension>(resultado.Suspension);
        Assert.Same(suspension, beca.SuspensionVigente);
        Assert.Equal("Promedio por debajo del mínimo del programa", suspension.Motivo.Texto);
        Assert.Equal("Presentar plan de recuperación académica", suspension.AccionRequerida);
        Assert.Equal(new DateOnly(2027, 3, 15), suspension.FechaRevision);

        Assert.Contains(beca.EventosPendientes, e => e is BecaSuspendida);
        Assert.Contains(beca.EventosPendientes, e => e is ConsecuenciaPermanenciaAplicada { Tipo: "SUSPENSION" });
    }

    [Fact]
    public void HU25_2_E3_SinSiguientePaso_NoSeAplicaLaConsecuencia()
    {
        var beca = FabricaBecasPrueba.Crear();
        var version = beca.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.AplicarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.SUSPENSION,
            "   ",
            "Promedio por debajo del mínimo del programa",
            PoliticaCompleta,
            new DateOnly(2027, 3, 15),
            indefinida: false,
            Coordinador,
            Ahora));

        Assert.Equal("SIGUIENTE_PASO_OBLIGATORIO", ex.Codigo);
        Assert.Equal("Indica el siguiente paso para el becario.", ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.ConsecuenciasPermanencia);
        Assert.Empty(beca.EventosPendientes);
    }

    [Fact]
    public void HU25_2_E8_ConsecuenciaNoContempladaPorLaPoliticaVigente_SeRechaza()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.AplicarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.REVOCACION,
            "Postular de nuevo en el próximo ciclo",
            "Incumplimiento de las condiciones de permanencia",
            [Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION],
            fechaRevision: null,
            indefinida: false,
            Coordinador,
            Ahora));

        Assert.Equal("CONSECUENCIA_NO_CONTEMPLADA", ex.Codigo);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Empty(beca.ConsecuenciasPermanencia);
    }

    [Fact]
    public void HU25_2_E8_OpcionesSoloIncluyenLasConsecuenciasDeLaPoliticaVigente()
    {
        var beca = FabricaBecasPrueba.Crear();

        var admitidas = beca.ConsecuenciasAdmitidas([Consecuencia.SUSPENSION, Consecuencia.LLAMADO_ATENCION]);

        Assert.Equal([Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION], admitidas);
        Assert.Empty(beca.ConsecuenciasAdmitidas(null));
    }

    [Fact]
    public void HU25_2_E10_BecaRevocada_LaSuspensionNoSeAplicaYElEstadoSeConserva()
    {
        var beca = FabricaBecasPrueba.Crear(EstadoBeca.Revocada);
        var version = beca.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.AplicarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.SUSPENSION,
            "Presentar plan de recuperación académica",
            "Promedio por debajo del mínimo del programa",
            PoliticaCompleta,
            new DateOnly(2027, 3, 15),
            indefinida: false,
            Coordinador,
            Ahora));

        Assert.Equal("BECA_NO_ACTIVA", ex.Codigo);
        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.ConsecuenciasPermanencia);
        Assert.DoesNotContain(Consecuencia.SUSPENSION, beca.ConsecuenciasAdmitidas(PoliticaCompleta));
    }

    [Fact]
    public void HU25_2_E11_RevocacionDirectaDeUnaBecaActiva_SinSuspenderAntes()
    {
        var beca = FabricaBecasPrueba.Crear();
        var version = beca.Version;

        var resultado = beca.AplicarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.REVOCACION,
            "Postular de nuevo en el próximo ciclo",
            "Incumplimiento de las condiciones de permanencia",
            PoliticaCompleta,
            fechaRevision: null,
            indefinida: false,
            Coordinador,
            Ahora);

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
        Assert.Equal(version + 1, beca.Version);
        Assert.Empty(beca.Suspensiones);
        Assert.NotNull(resultado.MontoNoDesembolsado);
        Assert.Equal(1200m, resultado.MontoNoDesembolsado!.Cantidad);

        var revocada = Assert.Single(beca.EventosPendientes.OfType<BecaRevocada>());
        Assert.True(revocada.IncumplimientoGrave);
        Assert.Equal("Incumplimiento de las condiciones de permanencia", revocada.Motivo);
    }

    [Fact]
    public void HU25_2_RevocacionDeUnaBecaSuspendida_CierraLaSuspensionYSubeLaVersionUnaVez()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var version = beca.Version;

        beca.AplicarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.REVOCACION,
            "Postular de nuevo en el próximo ciclo",
            "Incumplimiento de las condiciones de permanencia",
            PoliticaCompleta,
            fechaRevision: null,
            indefinida: false,
            Coordinador,
            Ahora.AddDays(3));

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
        Assert.Equal(version + 1, beca.Version);
        Assert.Null(beca.SuspensionVigente);
    }

    [Fact]
    public void HU25_2_ConsecuenciaDuplicadaParaLaMismaEvaluacion_SeRechaza()
    {
        var beca = FabricaBecasPrueba.Crear();
        var caso = CasoDe(beca);
        beca.AplicarConsecuenciaPermanencia(
            caso,
            Consecuencia.LLAMADO_ATENCION,
            "Mejorar el promedio el próximo periodo",
            "Promedio por debajo del mínimo",
            PoliticaCompleta,
            null,
            false,
            Coordinador,
            Ahora);
        var version = beca.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.AplicarConsecuenciaPermanencia(
            caso,
            Consecuencia.SUSPENSION,
            "Presentar plan de recuperación académica",
            "Promedio por debajo del mínimo",
            PoliticaCompleta,
            new DateOnly(2027, 3, 15),
            false,
            Coordinador,
            Ahora));

        Assert.Equal("CONSECUENCIA_YA_APLICADA", ex.Codigo);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(version, beca.Version);
        Assert.Single(beca.ConsecuenciasPermanencia);
    }

    [Theory]
    [InlineData(EstadoBeca.Revocada)]
    [InlineData(EstadoBeca.Concluida)]
    public void HU25_2_LlamadoDeAtencionSobreUnaBecaEnEstadoFinal_SeRechaza(EstadoBeca estado)
    {
        var beca = FabricaBecasPrueba.Crear(estado);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.AplicarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.LLAMADO_ATENCION,
            "Mejorar el promedio el próximo periodo",
            "Promedio por debajo del mínimo",
            PoliticaCompleta,
            null,
            false,
            Coordinador,
            Ahora));

        Assert.Equal("BECA_EN_ESTADO_FINAL", ex.Codigo);
        Assert.Empty(beca.ConsecuenciasPermanencia);
        Assert.Empty(beca.ConsecuenciasAdmitidas(PoliticaCompleta));
    }

    [Fact]
    public void HU25_2_CasoDeOtraBeca_SeRechaza()
    {
        var beca = FabricaBecasPrueba.Crear();
        var otra = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.ValidarConsecuenciaPermanencia(
            CasoDe(otra),
            Consecuencia.LLAMADO_ATENCION,
            "Mejorar el promedio",
            "Promedio por debajo del mínimo",
            PoliticaCompleta,
            null,
            false));

        Assert.Equal("CASO_NO_CORRESPONDE", ex.Codigo);
    }

    [Fact]
    public void HU25_2_SuspensionSinJustificacion_UsaElMensajeDeHU21_1()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.ValidarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.SUSPENSION,
            "Presentar plan de recuperación académica",
            " ",
            PoliticaCompleta,
            new DateOnly(2027, 3, 15),
            false));

        Assert.Equal("MOTIVO_SUSPENSION_OBLIGATORIO", ex.Codigo);
        Assert.Equal(MensajesBeca.MotivoSuspensionObligatorio, ex.Message);
    }

    [Fact]
    public void HU25_2_ValidarNoCambiaLaBeca()
    {
        var beca = FabricaBecasPrueba.Crear();
        var version = beca.Version;

        beca.ValidarConsecuenciaPermanencia(
            CasoDe(beca),
            Consecuencia.REVOCACION,
            "Postular de nuevo en el próximo ciclo",
            "Incumplimiento de las condiciones de permanencia",
            PoliticaCompleta,
            null,
            false);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.EventosPendientes);
    }
}
