using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Handlers de la revocación (RF-22) con dobles de persistencia y de S1.</summary>
public sealed class RevocacionHandlersTests
{
    private static readonly Guid CoordinadorId = Guid.NewGuid();
    private static readonly Guid ChallengeId = Guid.NewGuid();

    private static ActorActual Coordinador(Guid? programaId = null) =>
        new(CoordinadorId, "COORDINADOR", [programaId ?? FabricaBecasPrueba.ProgramaIngenieria]);

    private sealed record Contexto(Beca Beca, BecaRepositoryEnMemoria Repo, UnidadTrabajoEnMemoria Unidad, ValidadorOtpFalso Otp, RevocarBecaHandler Handler);

    private static Contexto Preparar(Beca beca)
    {
        var unidad = new UnidadTrabajoEnMemoria();
        var repo = new BecaRepositoryEnMemoria(beca) { Unidad = unidad };
        var otp = new ValidadorOtpFalso();
        return new Contexto(beca, repo, unidad, otp, new RevocarBecaHandler(repo, otp, unidad, new RelojFijo(FabricaBecasPrueba.Ahora)));
    }

    private static RevocarBecaCommand Comando(Beca beca, string? motivo = "Retiro de la universidad", bool grave = false, Guid? operationId = null, ActorActual? actor = null) =>
        new(actor ?? Coordinador(), beca.Id, motivo, grave, ChallengeId, "123456", operationId ?? Guid.NewGuid());

    [Fact]
    public async Task HU22_1_E1_Revocar_ConsumeElCodigoRegistraLaDecisionYPublicaBecaRevocada()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());
        var operationId = Guid.NewGuid();

        var resultado = await ctx.Handler.Handle(Comando(ctx.Beca, operationId: operationId), CancellationToken.None);

        Assert.Equal("Revocada", resultado.Estado);
        Assert.Equal(operationId, resultado.CorrelationId);

        var llamada = Assert.Single(ctx.Otp.Llamadas);
        Assert.Equal(CoordinadorId, llamada.UsuarioId);
        Assert.Equal(TipoOperacionSensible.REVOCAR_BECA, llamada.Operacion);
        Assert.Equal(ctx.Beca.Id, llamada.RecursoId);
        Assert.Equal(ChallengeId, llamada.ChallengeId);
        Assert.Equal(operationId, llamada.OperationId);

        var decision = Assert.Single(ctx.Unidad.Decisiones);
        Assert.Equal(TipoDecision.REVOCACION, decision.Tipo);
        Assert.Equal("Suspendida", decision.EstadoAnterior);
        Assert.Equal("Revocada", decision.EstadoNuevo);
        Assert.Equal("Retiro de la universidad", decision.Justificacion.Texto);
        Assert.Equal(CoordinadorId, decision.Actor.UsuarioId);
        Assert.Equal(operationId, decision.CorrelationId);
    }

    [Fact]
    public async Task HU22_2_E1_ElEventoLlevaElMontoNoDesembolsadoYLaMoneda()
    {
        var ctx = Preparar(FabricaBecasPrueba.Crear());

        await ctx.Handler.Handle(Comando(ctx.Beca, "Incumplimiento grave", grave: true), CancellationToken.None);

        var evento = Assert.Single(ctx.Unidad.Eventos);
        Assert.Equal("BecaRevocada.v1", evento.EventType);
        var payload = Assert.IsType<BecaRevocadaV1>(evento.Payload);
        Assert.Equal(ctx.Beca.PostulanteId, payload.PostulanteId);
        Assert.Equal(FabricaBecasPrueba.ProgramaIngenieria, payload.ProgramaId);
        Assert.Equal(1200m, payload.MontoNoDesembolsado);
        Assert.Equal("USD", payload.Moneda);
    }

    [Fact]
    public async Task HU22_1_E3_CodigoInvalido_LaBecaNoCambia()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());
        ctx.Otp.Respuesta = ValidadorOtpFalso.Resultado.Invalido;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(Comando(ctx.Beca), CancellationToken.None));

        Assert.Equal("El código no es válido. Solicita uno nuevo.", ex.Message);
        Assert.Equal(EstadoBeca.Suspendida, ctx.Beca.Estado);
        Assert.Empty(ctx.Unidad.Decisiones);
    }

    [Fact]
    public async Task HU22_1_SinCodigo_EsCodigoInvalidoSinLlamarAS1()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(
            new RevocarBecaCommand(Coordinador(), ctx.Beca.Id, "Retiro de la universidad", false, ChallengeId, " ", Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal(ErroresOtp.CodigoInvalido, ex.Codigo);
        Assert.Empty(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task HU22_1_FA7_TercerIntentoFallido_Bloquea()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());
        ctx.Otp.Respuesta = ValidadorOtpFalso.Resultado.Bloqueado;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(Comando(ctx.Beca), CancellationToken.None));

        Assert.Equal(ErroresOtp.CodigoBloqueado, ex.Codigo);
        Assert.Equal(EstadoBeca.Suspendida, ctx.Beca.Estado);
    }

    [Fact]
    public async Task S1NoDisponible_FailClosed_LaBecaNoCambia()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());
        ctx.Otp.Respuesta = ValidadorOtpFalso.Resultado.NoDisponible;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(Comando(ctx.Beca), CancellationToken.None));

        Assert.Equal(ErroresOtp.CodigoNoDisponible, ex.Codigo);
        Assert.Equal(EstadoBeca.Suspendida, ctx.Beca.Estado);
        Assert.Empty(ctx.Unidad.Eventos);
    }

    [Fact]
    public async Task HU22_1_E4_ActivaSinIncumplimientoGrave_NoSeConsumeElCodigo()
    {
        var ctx = Preparar(FabricaBecasPrueba.Crear());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(Comando(ctx.Beca, grave: false), CancellationToken.None));

        Assert.Equal(MensajesBeca.ActivaSoloPorIncumplimientoGrave, ex.Message);
        Assert.Empty(ctx.Otp.Llamadas);
        Assert.Equal(EstadoBeca.Activa, ctx.Beca.Estado);
    }

    [Fact]
    public async Task HU22_1_E7_SinMotivo_NoSeConsumeElCodigo()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(Comando(ctx.Beca, motivo: ""), CancellationToken.None));

        Assert.Equal(MensajesBeca.MotivoRevocacionObligatorio, ex.Message);
        Assert.Empty(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task HU22_1_E4_E7_ValidacionPrevia_SinCodigo()
    {
        var activa = FabricaBecasPrueba.Crear();
        var handler = new ValidarRevocacionBecaHandler(new BecaRepositoryEnMemoria(activa));

        var sinGrave = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ValidarRevocacionBecaQuery(Coordinador(), activa.Id, "Retiro de la universidad", false), CancellationToken.None));
        var sinMotivo = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ValidarRevocacionBecaQuery(Coordinador(), activa.Id, null, true), CancellationToken.None));
        await handler.Handle(new ValidarRevocacionBecaQuery(Coordinador(), activa.Id, "Incumplimiento grave", true), CancellationToken.None);

        Assert.Equal(MensajesBeca.ActivaSoloPorIncumplimientoGrave, sinGrave.Message);
        Assert.Equal(MensajesBeca.MotivoRevocacionObligatorio, sinMotivo.Message);
        Assert.Equal(EstadoBeca.Activa, activa.Estado);
    }

    [Fact]
    public async Task HU22_1_FA6_CoordinadorDeOtroPrograma_NoRevocaNiConsumeElCodigo()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ctx.Handler.Handle(Comando(ctx.Beca, actor: Coordinador(Guid.NewGuid())), CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
        Assert.Empty(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task MismoOperationId_EsIdempotente()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());
        var operationId = Guid.NewGuid();

        var primera = await ctx.Handler.Handle(Comando(ctx.Beca, operationId: operationId), CancellationToken.None);
        var segunda = await ctx.Handler.Handle(Comando(ctx.Beca, operationId: operationId), CancellationToken.None);

        Assert.Equal(primera, segunda);
        Assert.Single(ctx.Unidad.Decisiones);
        Assert.Single(ctx.Unidad.Eventos);
        Assert.Single(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task OtroOperationIdSobreBecaRevocada_EsEstadoFinal()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());
        await ctx.Handler.Handle(Comando(ctx.Beca), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(Comando(ctx.Beca), CancellationToken.None));

        Assert.Equal("BECA_ESTADO_FINAL", ex.Codigo);
        Assert.Single(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task R42_FalloAlConfirmarTrasConsumirElCodigo_PideCodigoNuevo()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());
        ctx.Unidad.SimularConflicto = true;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => ctx.Handler.Handle(Comando(ctx.Beca), CancellationToken.None));

        Assert.Equal("REVOCACION_NO_CONFIRMADA", ex.Codigo);
        Assert.Equal(MensajesBeca.RevocacionFallidaTrasCodigo, ex.Message);
        Assert.Single(ctx.Otp.Llamadas);
    }

    [Fact]
    public async Task SinOperationId_SeRechazaSinConsumirElCodigo()
    {
        var ctx = Preparar(FabricaBecasPrueba.SuspendidaConRevision());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            ctx.Handler.Handle(Comando(ctx.Beca, operationId: Guid.Empty), CancellationToken.None));

        Assert.Equal("OPERACION_ID_OBLIGATORIO", ex.Codigo);
        Assert.Empty(ctx.Otp.Llamadas);
    }
}
