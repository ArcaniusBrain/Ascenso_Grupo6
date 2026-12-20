using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>
/// Resumen de una beca para su titular, el coordinador de su programa, Dirección y Finanzas
/// (HU-17.2, HU-18.1, HU-21.1; design §5 y §14 de preparar-base-frontend-becas). Consulta de solo lectura.
/// </summary>
public sealed record ConsultarResumenBecaQuery(ActorActual? Actor, Guid BecaId) : IRequest<ResumenBecaDto>;

/// <summary>
/// Respuesta de <c>GET /api/v1/becas/{becaId}</c>. <c>CodigoPeriodo</c> es el periodo del último tramo,
/// <c>MontoAprobado</c> la suma de los tramos y <c>MontoRecibido</c> la suma de los pagos confirmados.
/// <c>Periodos</c> son todos los periodos de la beca, ordenados: S4 no conoce el calendario, así que el periodo en
/// curso lo elige quien lo consulta en S2.
/// </summary>
public sealed record ResumenBecaDto(
    Guid BecaId,
    Guid ProgramaId,
    string? NombrePrograma,
    Guid? UniversidadId,
    Guid PostulanteId,
    string? NombreTitular,
    string? CodigoPeriodo,
    string Estado,
    decimal MontoAprobado,
    decimal MontoRecibido,
    string? Moneda,
    IReadOnlyList<string> Periodos);

public sealed class ConsultarResumenBecaHandler(
    IBecaRepository repositorio,
    IConsultaReferenciasResumenBeca referencias) : IRequestHandler<ConsultarResumenBecaQuery, ResumenBecaDto>
{
    public async Task<ResumenBecaDto> Handle(ConsultarResumenBecaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);

        var datos = await referencias.ObtenerAsync(beca.ProgramaId, beca.PostulanteId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirAccesoResumen(request.Actor, beca.ProgramaId, datos.CedulaTitular);

        var montoAprobado = beca.MontoAprobadoTotal();

        return new ResumenBecaDto(
            beca.Id,
            beca.ProgramaId,
            datos.NombrePrograma,
            beca.UniversidadId,
            beca.PostulanteId,
            datos.NombreTitular,
            beca.PeriodoVigente()?.Valor,
            beca.Estado.ToString(),
            montoAprobado?.Cantidad ?? 0m,
            beca.TotalDesembolsado,
            montoAprobado?.Moneda ?? beca.Desembolsos.FirstOrDefault()?.Monto.Moneda,
            beca.PeriodosOrdenados());
    }
}
