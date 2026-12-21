using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Presupuesto;

internal static class PresupuestoHandlersHelper
{
    public static async Task<(Programa Programa, PresupuestoPrograma Presupuesto)> ObtenerOCrearPresupuestoAsync(
        IProgramaRepository programaRepo,
        IPresupuestoProgramaRepository presupuestoRepo,
        Guid programaId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        var programa = await programaRepo.ObtenerPorIdAsync(programaId, ct)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var presupuesto = await presupuestoRepo.ObtenerPorProgramaIdAsync(programa.Id, ct);
        if (presupuesto is null)
        {
            presupuesto = PresupuestoPrograma.Crear(programa.Id, programa.CupoBecarios, programa.MontoPorPeriodo.Moneda, ahoraUtc);
            await presupuestoRepo.AgregarAsync(presupuesto, ct);
        }

        return (programa, presupuesto);
    }

    public static ReservaInternaResponseDto MapearRespuesta(ReservaPresupuesto r) =>
        new(
            r.Id,
            r.EstadoContratoInterno(),
            r.Monto.Cantidad,
            r.DuracionPeriodos,
            r.Monto.Moneda);
}

public sealed record ReservarOfertaInternaCommand(
    Guid ProgramaId,
    Guid PostulacionId,
    Guid CicloId,
    Guid OperationId,
    string? CodigoPeriodo = null) : IRequest<ReservaInternaResponseDto>;

public sealed class ReservarOfertaInternaHandler
    : IRequestHandler<ReservarOfertaInternaCommand, ReservaInternaResponseDto>
{
    private readonly IProgramaRepository _programaRepo;
    private readonly IPresupuestoProgramaRepository _presupuestoRepo;
    private readonly ICalendarioAcademicoRepository _calendarioRepo;
    private readonly IEjecutorConcurrenciaPresupuesto _ejecutor;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ReservarOfertaInternaHandler(
        IProgramaRepository programaRepo,
        IPresupuestoProgramaRepository presupuestoRepo,
        ICalendarioAcademicoRepository calendarioRepo,
        IEjecutorConcurrenciaPresupuesto ejecutor,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj)
    {
        _programaRepo = programaRepo;
        _presupuestoRepo = presupuestoRepo;
        _calendarioRepo = calendarioRepo;
        _ejecutor = ejecutor;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public Task<ReservaInternaResponseDto> Handle(
        ReservarOfertaInternaCommand request,
        CancellationToken cancellationToken) =>
        _ejecutor.EjecutarConReintentoAsync(async ct =>
        {
            var ahoraUtc = _reloj.AhoraUtc;
            var (programa, presupuesto) = await PresupuestoHandlersHelper.ObtenerOCrearPresupuestoAsync(
                _programaRepo, _presupuestoRepo, request.ProgramaId, ahoraUtc, ct);

            // S2 determina el periodo y el monto total autoritativamente (R32/A2: toda la duración de la beca).
            string codigoPeriodo;
            if (!string.IsNullOrWhiteSpace(request.CodigoPeriodo))
            {
                codigoPeriodo = new CodigoPeriodo(request.CodigoPeriodo).Valor;
            }
            else
            {
                var calendario = await _calendarioRepo.ObtenerInstitucionalAsync(ct);
                codigoPeriodo = calendario?.PeriodoActual()?.Codigo.Valor ?? programa.PeriodoInicio.Valor;
            }

            var montoTotal = new Dinero(
                programa.MontoPorPeriodo.Cantidad * programa.DuracionPeriodos,
                programa.MontoPorPeriodo.Moneda);

            var reserva = presupuesto.ReservarOferta(
                request.PostulacionId,
                request.CicloId,
                codigoPeriodo,
                montoTotal,
                programa.DuracionPeriodos,
                request.OperationId,
                ahoraUtc);

            await _unidadTrabajo.GuardarCambiosAsync(ct);

            return MapearRespuesta(reserva);
        }, cancellationToken);

    internal static ReservaInternaResponseDto MapearRespuesta(ReservaPresupuesto r) =>
        PresupuestoHandlersHelper.MapearRespuesta(r);
}

public sealed record ReservarRenovacionInternaCommand(
    Guid ProgramaId,
    Guid BecaId,
    string CodigoPeriodo,
    decimal MontoSolicitado,
    string Moneda,
    Guid OperationId) : IRequest<ReservaInternaResponseDto>;

public sealed class ReservarRenovacionInternaHandler
    : IRequestHandler<ReservarRenovacionInternaCommand, ReservaInternaResponseDto>
{
    private readonly IProgramaRepository _programaRepo;
    private readonly IPresupuestoProgramaRepository _presupuestoRepo;
    private readonly IEjecutorConcurrenciaPresupuesto _ejecutor;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ReservarRenovacionInternaHandler(
        IProgramaRepository programaRepo,
        IPresupuestoProgramaRepository presupuestoRepo,
        IEjecutorConcurrenciaPresupuesto ejecutor,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj)
    {
        _programaRepo = programaRepo;
        _presupuestoRepo = presupuestoRepo;
        _ejecutor = ejecutor;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public Task<ReservaInternaResponseDto> Handle(
        ReservarRenovacionInternaCommand request,
        CancellationToken cancellationToken) =>
        _ejecutor.EjecutarConReintentoAsync(async ct =>
        {
            var ahoraUtc = _reloj.AhoraUtc;
            var (programa, presupuesto) = await PresupuestoHandlersHelper.ObtenerOCrearPresupuestoAsync(
                _programaRepo, _presupuestoRepo, request.ProgramaId, ahoraUtc, ct);

            var codigoPeriodo = new CodigoPeriodo(request.CodigoPeriodo);

            if (request.MontoSolicitado <= 0m)
            {
                throw new ExcepcionDeDominio("El monto de la renovación debe ser mayor que cero.", "MONTO_RESERVA_INVALIDO");
            }

            var moneda = string.IsNullOrWhiteSpace(request.Moneda) ? programa.MontoPorPeriodo.Moneda : request.Moneda;
            var reserva = presupuesto.ReservarRenovacion(
                request.BecaId,
                codigoPeriodo,
                new Dinero(request.MontoSolicitado, moneda),
                request.OperationId,
                ahoraUtc);

            await _unidadTrabajo.GuardarCambiosAsync(ct);

            return PresupuestoHandlersHelper.MapearRespuesta(reserva);
        }, cancellationToken);
}
