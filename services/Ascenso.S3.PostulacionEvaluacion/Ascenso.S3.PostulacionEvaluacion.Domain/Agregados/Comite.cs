using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

public sealed class Comite : RaizDeAgregado<Guid>
{
    private readonly List<MiembroComite> _miembros = [];
    public IReadOnlyCollection<MiembroComite> Miembros => _miembros.AsReadOnly();
    public Guid ProgramaId { get; private set; }
    public Guid AutorId { get; private set; }
    public string Autor { get; private set; } = null!;
    public DateTimeOffset ModificadoEnUtc { get; private set; }

    private Comite() { }

    private Comite(Guid programaId, Guid autorId, string autor, DateTimeOffset fecha) : base(Guid.NewGuid())
    {
        ProgramaId = programaId;
        AutorId = autorId;
        Autor = autor;
        ModificadoEnUtc = fecha.ToUniversalTime();
    }

    public static Comite Conformar(Guid programaId, Guid autorId, string autor,
        DateTimeOffset fecha, IEnumerable<MiembroComite> miembros)
    {
        if (programaId == Guid.Empty || autorId == Guid.Empty || string.IsNullOrWhiteSpace(autor) || fecha == default)
            throw new ExcepcionDeDominio("Programa, autor y fecha son obligatorios.", "COMITE_INVALIDO");

        var comite = new Comite(programaId, autorId, autor, fecha);
        var ids = new HashSet<Guid>();
        foreach (var miembro in miembros)
        {
            if (!ids.Add(miembro.UsuarioId))
                throw new ExcepcionDeDominio($"{miembro.Nombre} ya forma parte de este comité.", "MIEMBRO_DUPLICADO");
            comite._miembros.Add(miembro);
        }

        if (ids.Count == 0)
            throw new ExcepcionDeDominio("El comité debe tener al menos un evaluador.", "COMITE_VACIO");
        var jefaturas = comite.Miembros.Count(m => m.EsJefatura);
        if (jefaturas == 0)
            throw new ExcepcionDeDominio("Designa a un miembro del comité como jefatura.", "SIN_JEFATURA");
        if (jefaturas > 1)
            throw new ExcepcionDeDominio("El comité solo puede tener una jefatura.", "VARIAS_JEFATURAS");
        return comite;
    }
}
