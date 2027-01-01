using Ascenso.S1.Identidad.Domain.Agregados;
using Ascenso.S1.Identidad.Domain.Servicios;
using Ascenso.S1.Identidad.Domain.Repositorios;
using MediatR;

namespace Ascenso.S1.Identidad.Application.CasosDeUso.Usuarios;

public sealed record EvaluadorDisponible(Guid UsuarioId, string Nombre);
public sealed record DirectorioComite(string Autor, IReadOnlyList<EvaluadorDisponible> Evaluadores);
public sealed record DirectorioComiteQuery(Guid ActorId, Guid ProgramaId) : IRequest<DirectorioComite?>;

public sealed class DirectorioComiteHandler(IUsuarioRepository usuarios, ITipoUsuarioRepository tipos)
    : IRequestHandler<DirectorioComiteQuery, DirectorioComite?>
{
    public async Task<DirectorioComite?> Handle(DirectorioComiteQuery request, CancellationToken ct)
    {
        var actor = await usuarios.ObtenerPorIdAsync(request.ActorId, ct);
        if (actor is not { Estado: EstadoUsuario.ACTIVO } || !actor.ProgramasAsignados.Contains(request.ProgramaId))
            return null;

        var roles = await tipos.ObtenerTodosAsync(ct);
        if (!roles.Any(t => actor.TipoUsuarioIds.Contains(t.Id) && t.NombreNormalizado == "COORDINADOR"))
            return null;

        var habilitados = roles.Where(t => (t.NombreNormalizado is "COMITE" or "EVALUADOR")
                && t.TienePermiso(CatalogoPermisos.EvaluacionesPuntuar))
            .Select(t => t.Id).ToHashSet();
        var candidatos = (await usuarios.ObtenerTodosAsync(ct))
            .Where(u => u.Estado == EstadoUsuario.ACTIVO && u.TipoUsuarioIds.Any(habilitados.Contains))
            .OrderBy(u => u.NombreCompleto)
            .Select(u => new EvaluadorDisponible(u.Id, u.NombreCompleto)).ToArray();
        return new DirectorioComite(actor.NombreCompleto, candidatos);
    }
}
