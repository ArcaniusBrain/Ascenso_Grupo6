namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;

public sealed class AsignacionComiteLocal
{
    public Guid Id { get; set; }
    public Guid PostulacionId { get; set; }
    public Guid CicloId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid EvaluadorId { get; set; }
    public Guid? ReemplazaId { get; set; }
    public int Version { get; set; }
    public bool Vigente { get; set; }
}

public sealed class CierreComiteLocal
{
    public Guid Id { get; set; }
    public Guid ProgramaId { get; set; }
    public string CodigoPeriodo { get; set; } = "";
    public DateOnly CierreRevision { get; set; }
    public int Version { get; set; }
}