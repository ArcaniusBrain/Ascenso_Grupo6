using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Consecuencias;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Casos de uso de la consecuencia por incumplimiento de permanencia (RF-25, HU-25.2) con dobles.</summary>
public sealed class ConsecuenciasHandlersTests
{
    private static readonly Guid CoordinadorId = Guid.NewGuid();
    private static readonly Guid ChallengeId = Guid.NewGuid();
    private static readonly Guid Programa = FabricaBecasPrueba.ProgramaIngenieria;

    private static ActorActual Coordinador(Guid? programaId = null) =>
        new(CoordinadorId, "COORDINADOR", [programaId ?? Programa]);

    private sealed class Contexto
    {
        public Contexto(params Beca[] becas)
        {
            Becas = becas;
            Unidad = new UnidadTrabajoEnMemoria();
            Repo = new BecaRepositoryEnMemoria(becas) { Unidad = Unidad };
            Casos = new CasosIncumplimientoEnMemoria(becas);
            Politicas = new PoliticasConsecuenciasEnMemoria();
            Politicas.Guardar(Programa, Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION, Consecuencia.REVOCACION);
            Otp = new ValidadorOtpFalso();
        }

        public Beca[] Becas { get; }
        public Beca Beca => Becas[0];
        public BecaRepositoryEnMemoria Repo { get; }
        public UnidadTrabajoEnMemoria Unidad { get; }
        public CasosIncumplimientoEnMemoria Casos { get; }
        public PoliticasConsecuenciasEnMemoria Politicas { get; }
        public ValidadorOtpFalso Otp { get; }

        public AplicarConsecuenciaHandler Aplicar =>
            new(Repo, Casos, Politicas, Otp, Unidad, new RelojFijo(FabricaBecasPrueba.Ahora));

        public ValidarConsecuenciaHandler Validar => new(Repo, Casos, Politicas);
        public ConsultarOpcionesConsecuenciaHandler Opciones => new(Repo, Casos, Politicas);
        public ListarCasosPendientesConsecuenciaHandler Pendientes => new(Casos);
    }

    private static AplicarConsecuenciaCommand Comando(
        Beca beca,
        CasoIncumplimientoProyectado caso,
        string consecuencia,
        string? siguientePaso = "Presentar plan de recuperación académica",
        DateOnly? fechaRevision = null,
        Guid? operationId = null,
        string? codigo = "123456") =>
        new(
            Coordinador(),
            beca.Id,
            caso.EvaluacionCumplimientoId,
            consecuencia,
            siguientePaso,
            "Promedio por debajo del mínimo del programa",
            fechaRevision,
            ChallengeId,
            codigo,
            operationId ?? Guid.NewGuid());

    // ── 3.2: pendientes y opciones ───────────────────────────────────────────

    [Fact]
    public async Task HU25_2_E8_PoliticaSinRevocacion_NoApareceEnLasOpciones()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Politicas.Guardar(Programa, Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION);

        var opciones = await ctx.Opciones.Handle(
            new ConsultarOpcionesConsecuenciaQuery(Coordinador(), ctx.Beca.Id, caso.EvaluacionCumplimientoId),
            CancellationToken.None);

        Assert.Equal(["LLAMADO_ATENCION", "SUSPENSION"], opciones.ConsecuenciasDisponibles);
        Assert.Equal(["Promedio mínimo 14"], opciones.CondicionesIncumplidas);
        Assert.Equal("2026-2", opciones.CodigoPeriodo);
        Assert.Null(opciones.ConsecuenciaAplicada);
    }

    [Fact]
    public async Task HU25_2_ProgramaSinPolitica_NoOfreceConsecuencias()
    {
        var otroPrograma = Guid.NewGuid();
        var ctx = new Contexto(FabricaBecasPrueba.Crear(programaId: otroPrograma));
        var caso = ctx.Casos.Agregar(ctx.Beca);

        var opciones = await ctx.Opciones.Handle(
            new ConsultarOpcionesConsecuenciaQuery(Coordinador(otroPrograma), ctx.Beca.Id, caso.EvaluacionCumplimientoId),
            CancellationToken.None);

        Assert.Empty(opciones.ConsecuenciasDisponibles);
    }

    [Fact]
    public async Task HU25_2_CoordinadorDeOtroPrograma_NoVeLasOpciones()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Opciones.Handle(
            new ConsultarOpcionesConsecuenciaQuery(Coordinador(Guid.NewGuid()), ctx.Beca.Id, caso.EvaluacionCumplimientoId),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
    }

    [Fact]
    public async Task HU25_2_CasoDeOtraBeca_NoExisteParaEstaBeca()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear(), FabricaBecasPrueba.Crear());
        var casoDeOtra = ctx.Casos.Agregar(ctx.Becas[1]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Opciones.Handle(
            new ConsultarOpcionesConsecuenciaQuery(Coordinador(), ctx.Beca.Id, casoDeOtra.EvaluacionCumplimientoId),
            CancellationToken.None));

        Assert.Equal("CASO_INCUMPLIMIENTO_NO_ENCONTRADO", ex.Codigo);
    }

    [Fact]
    public async Task HU25_2_Pendientes_SoloDeLosProgramasDelCoordinadorYSinConsecuencia()
    {
        var otroPrograma = Guid.NewGuid();
        var ctx = new Contexto(FabricaBecasPrueba.Crear(), FabricaBecasPrueba.Crear(programaId: otroPrograma));
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Casos.Agregar(ctx.Becas[1]);

        var antes = await ctx.Pendientes.Handle(
            new ListarCasosPendientesConsecuenciaQuery(Coordinador(), null), CancellationToken.None);

        var pendiente = Assert.Single(antes);
        Assert.Equal(caso.EvaluacionCumplimientoId, pendiente.EvaluacionCumplimientoId);

        await ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "LLAMADO_ATENCION"), CancellationToken.None);

        var despues = await ctx.Pendientes.Handle(
            new ListarCasosPendientesConsecuenciaQuery(Coordinador(), Programa), CancellationToken.None);
        Assert.Empty(despues);
    }

    [Fact]
    public async Task HU25_2_Pendientes_DeUnProgramaNoAsignado_SeRechaza()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Pendientes.Handle(
            new ListarCasosPendientesConsecuenciaQuery(Coordinador(), Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
    }

    [Fact]
    public async Task HU25_2_Pendientes_UnBecarioNoLosVe()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Pendientes.Handle(
            new ListarCasosPendientesConsecuenciaQuery(new ActorActual(Guid.NewGuid(), "BECARIO"), null),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
    }

    // ── 3.3: validación previa sin código ────────────────────────────────────

    [Fact]
    public async Task HU25_2_ValidarRevocacion_NoLlamaAlValidadorDeCodigos()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);

        await ctx.Validar.Handle(
            new ValidarConsecuenciaQuery(
                Coordinador(), ctx.Beca.Id, caso.EvaluacionCumplimientoId, "REVOCACION",
                "Postular de nuevo", "Incumplimiento de permanencia", null),
            CancellationToken.None);

        Assert.Empty(ctx.Otp.Llamadas);
        Assert.Equal(EstadoBeca.Activa, ctx.Beca.Estado);
    }

    [Fact]
    public async Task HU25_2_E8_ValidarConsecuenciaNoContemplada_SeRechaza()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Politicas.Guardar(Programa, Consecuencia.LLAMADO_ATENCION);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Validar.Handle(
            new ValidarConsecuenciaQuery(
                Coordinador(), ctx.Beca.Id, caso.EvaluacionCumplimientoId, "REVOCACION",
                "Postular de nuevo", "Incumplimiento de permanencia", null),
            CancellationToken.None));

        Assert.Equal("CONSECUENCIA_NO_CONTEMPLADA", ex.Codigo);
        Assert.Empty(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task HU25_2_E3_ValidarSinSiguientePaso_SeRechaza()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Validar.Handle(
            new ValidarConsecuenciaQuery(
                Coordinador(), ctx.Beca.Id, caso.EvaluacionCumplimientoId, "SUSPENSION",
                null, "Promedio por debajo del mínimo", new DateOnly(2027, 3, 15)),
            CancellationToken.None));

        Assert.Equal("Indica el siguiente paso para el becario.", ex.Message);
    }

    [Fact]
    public async Task HU25_2_ConsecuenciaDesconocida_EsInvalida()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Validar.Handle(
            new ValidarConsecuenciaQuery(
                Coordinador(), ctx.Beca.Id, caso.EvaluacionCumplimientoId, "AMONESTACION",
                "Paso", "Justificación", null),
            CancellationToken.None));

        Assert.Equal("CONSECUENCIA_INVALIDA", ex.Codigo);
    }

    // ── 3.4: aplicar ─────────────────────────────────────────────────────────

    [Fact]
    public async Task HU25_2_E1_LlamadoDeAtencion_SinEventoDeEstadoYConConsecuenciaAplicada()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca, "Entrega del reporte académico");
        var operationId = Guid.NewGuid();

        var resultado = await ctx.Aplicar.Handle(
            Comando(ctx.Beca, caso, "LLAMADO_ATENCION", "Entregar el reporte a tiempo el próximo periodo", operationId: operationId),
            CancellationToken.None);

        Assert.Equal("Activa", resultado.Estado);
        Assert.Equal("LLAMADO_ATENCION", resultado.Consecuencia);
        Assert.Equal(operationId, resultado.OperationId);
        Assert.Empty(ctx.Otp.Llamadas);

        var evento = Assert.Single(ctx.Unidad.Eventos);
        Assert.Equal("ConsecuenciaPermanenciaAplicada.v1", evento.EventType);
        var payload = Assert.IsType<ConsecuenciaPermanenciaAplicadaV1>(evento.Payload);
        Assert.Equal(caso.EvaluacionCumplimientoId, payload.EvaluacionCumplimientoId);
        Assert.Equal("LLAMADO_ATENCION", payload.Consecuencia);
        Assert.Equal("Entregar el reporte a tiempo el próximo periodo", payload.SiguientePaso);
        Assert.Equal(["Entrega del reporte académico"], payload.CondicionesIncumplidas);

        var decision = Assert.Single(ctx.Unidad.Decisiones);
        Assert.Equal(TipoDecision.CONSECUENCIA_APLICADA, decision.Tipo);
        Assert.Equal("Activa", decision.EstadoAnterior);
        Assert.Equal("Activa", decision.EstadoNuevo);
        Assert.Equal(ctx.Beca.PostulanteId, decision.PropietarioUsuarioId);
        Assert.Equal("Promedio por debajo del mínimo del programa", decision.Justificacion.Texto);

        using var datos = JsonDocument.Parse(decision.DatosJson!);
        Assert.Equal("LLAMADO_ATENCION", datos.RootElement.GetProperty("tipo").GetString());
        Assert.Equal("2026-2", datos.RootElement.GetProperty("codigoPeriodo").GetString());
        Assert.Equal(caso.EvaluacionCumplimientoId, datos.RootElement.GetProperty("evaluacionCumplimientoId").GetGuid());
    }

    [Fact]
    public async Task HU25_2_E2_Suspension_PublicaBecaSuspendidaConAccionRequeridaIgualAlSiguientePaso()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);

        var resultado = await ctx.Aplicar.Handle(
            Comando(ctx.Beca, caso, "SUSPENSION", fechaRevision: new DateOnly(2027, 3, 15)),
            CancellationToken.None);

        Assert.Equal("Suspendida", resultado.Estado);
        Assert.Empty(ctx.Otp.Llamadas);

        var suspendida = Assert.IsType<BecaSuspendidaV1>(
            Assert.Single(ctx.Unidad.Eventos, e => e.EventType == "BecaSuspendida.v1").Payload);
        Assert.Equal("Presentar plan de recuperación académica", suspendida.AccionRequerida);
        Assert.Equal("Promedio por debajo del mínimo del programa", suspendida.Motivo);
        Assert.Equal(new DateOnly(2027, 3, 15), suspendida.FechaRevision);
        Assert.Single(ctx.Unidad.Eventos, e => e.EventType == "ConsecuenciaPermanenciaAplicada.v1");
        Assert.Single(ctx.Unidad.Decisiones);
    }

    [Fact]
    public async Task HU25_2_SuspensionSinFechaDeRevision_QuedaIndefinida()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);

        await ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "SUSPENSION"), CancellationToken.None);

        Assert.True(ctx.Beca.SuspensionVigente!.EsIndefinida);
    }

    [Fact]
    public async Task HU25_2_E7_RevocacionConCodigoIncorrecto_LaBecaSigueSuspendida()
    {
        var ctx = new Contexto(FabricaBecasPrueba.SuspendidaConRevision());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Otp.Respuesta = ValidadorOtpFalso.Resultado.Invalido;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "REVOCACION"), CancellationToken.None));

        Assert.Equal("El código no es válido. Solicita uno nuevo.", ex.Message);
        Assert.Equal(EstadoBeca.Suspendida, ctx.Beca.Estado);
        Assert.Empty(ctx.Beca.ConsecuenciasPermanencia);
        Assert.Empty(ctx.Unidad.Decisiones);
        Assert.Empty(ctx.Unidad.Eventos);
    }

    [Fact]
    public async Task HU25_2_E11_RevocacionDirecta_ConsumeElCodigoDeLaOperacionYPublicaBecaRevocada()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        var operationId = Guid.NewGuid();

        var resultado = await ctx.Aplicar.Handle(
            Comando(ctx.Beca, caso, "REVOCACION", "Postular de nuevo en el próximo ciclo", operationId: operationId),
            CancellationToken.None);

        Assert.Equal("Revocada", resultado.Estado);

        var llamada = Assert.Single(ctx.Otp.Llamadas);
        Assert.Equal(TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA, llamada.Operacion);
        Assert.Equal(ctx.Beca.Id, llamada.RecursoId);
        Assert.Equal(ChallengeId, llamada.ChallengeId);
        Assert.Equal(operationId, llamada.OperationId);
        Assert.Equal(CoordinadorId, llamada.UsuarioId);

        var revocada = Assert.IsType<BecaRevocadaV1>(
            Assert.Single(ctx.Unidad.Eventos, e => e.EventType == "BecaRevocada.v1").Payload);
        Assert.Equal(1200m, revocada.MontoNoDesembolsado);
        Assert.Single(ctx.Unidad.Eventos, e => e.EventType == "ConsecuenciaPermanenciaAplicada.v1");

        var decision = Assert.Single(ctx.Unidad.Decisiones);
        Assert.Equal("Activa", decision.EstadoAnterior);
        Assert.Equal("Revocada", decision.EstadoNuevo);
    }

    [Fact]
    public async Task HU25_2_E12_RevocacionConCodigoVencido_LaBecaSigueActiva()
    {
        // S1 responde que el código no es válido cuando venció a los 15 minutos (HU-22.1, R4).
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Otp.Respuesta = ValidadorOtpFalso.Resultado.Invalido;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "REVOCACION"), CancellationToken.None));

        Assert.Equal(ErroresOtp.CodigoInvalido, ex.Codigo);
        Assert.Equal(EstadoBeca.Activa, ctx.Beca.Estado);
        Assert.Empty(ctx.Unidad.Decisiones);
    }

    [Fact]
    public async Task HU25_2_RevocacionSinCodigo_EsCodigoInvalidoSinLlamarAS1()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "REVOCACION", codigo: " "), CancellationToken.None));

        Assert.Equal(ErroresOtp.CodigoInvalido, ex.Codigo);
        Assert.Empty(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task HU25_2_RevocacionNoContemplada_NoConsumeElCodigo()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Politicas.Guardar(Programa, Consecuencia.SUSPENSION);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "REVOCACION"), CancellationToken.None));

        Assert.Equal("CONSECUENCIA_NO_CONTEMPLADA", ex.Codigo);
        Assert.Empty(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task HU25_2_ReintentoConElMismoOperationId_DevuelveElMismoResultadoSinRepetir()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        var operationId = Guid.NewGuid();

        var primero = await ctx.Aplicar.Handle(
            Comando(ctx.Beca, caso, "REVOCACION", operationId: operationId), CancellationToken.None);
        var segundo = await ctx.Aplicar.Handle(
            Comando(ctx.Beca, caso, "REVOCACION", operationId: operationId), CancellationToken.None);

        Assert.Equal(primero, segundo);
        Assert.Single(ctx.Otp.Llamadas);
        Assert.Single(ctx.Unidad.Decisiones);
        Assert.Single(ctx.Beca.ConsecuenciasPermanencia);
    }

    [Fact]
    public async Task HU25_2_R42_ConfirmacionFallidaTrasConsumirElCodigo_PideUnCodigoNuevo()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Unidad.SimularConflicto = true;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "REVOCACION"), CancellationToken.None));

        Assert.Equal("REVOCACION_NO_CONFIRMADA", ex.Codigo);
        Assert.Single(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task HU25_2_ConflictoSinCodigo_SeInformaComoConcurrencia()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear());
        var caso = ctx.Casos.Agregar(ctx.Beca);
        ctx.Unidad.SimularConflicto = true;

        var ex = await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() =>
            ctx.Aplicar.Handle(Comando(ctx.Beca, caso, "LLAMADO_ATENCION"), CancellationToken.None));

        Assert.Equal("CONCURRENCIA_BECA", ex.Codigo);
    }

    [Fact]
    public async Task HU25_2_E10_SuspensionSobreBecaRevocada_NoSeAplica()
    {
        var ctx = new Contexto(FabricaBecasPrueba.Crear(EstadoBeca.Revocada));
        var caso = ctx.Casos.Agregar(ctx.Beca);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Aplicar.Handle(
            Comando(ctx.Beca, caso, "SUSPENSION", fechaRevision: new DateOnly(2027, 3, 15)), CancellationToken.None));

        Assert.Equal("BECA_NO_ACTIVA", ex.Codigo);
        Assert.Equal(EstadoBeca.Revocada, ctx.Beca.Estado);
        Assert.Empty(ctx.Unidad.Decisiones);
    }
}
