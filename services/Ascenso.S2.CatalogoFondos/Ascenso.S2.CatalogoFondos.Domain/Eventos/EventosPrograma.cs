using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S2.CatalogoFondos.Domain.Eventos;

public sealed record ProgramaCreadoEvento(
    Guid ProgramaId,
    string Nombre,
    string PeriodoInicio,
    int CupoBecarios,
    int DuracionPeriodos,
    decimal MontoPorPeriodo,
    string Moneda,
    DateTimeOffset Fecha) : IEventoDeDominio;

public sealed record CompromisoProgramaConfiguradoEvento(
    Guid ProgramaId,
    bool ExigeCompromiso,
    string? CondicionesCompromiso,
    DateTimeOffset Fecha) : IEventoDeDominio;

public sealed record PoliticaConsecuenciasConfiguradaEvento(
    Guid ProgramaId,
    IReadOnlyList<Consecuencia> Contempladas,
    string Descripcion,
    DateTimeOffset Fecha) : IEventoDeDominio;
