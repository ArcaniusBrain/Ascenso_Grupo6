using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;

public sealed record MiembroSolicitud(Guid UsuarioId, bool EsJefatura);
public sealed record ComiteDto(Guid Id, Guid ProgramaId, Guid AutorId, string Autor,
    DateTimeOffset ModificadoEnUtc, int Version, IReadOnlyCollection<MiembroComite> Miembros)
{
    public static ComiteDto Desde(Comite c) =>
        new(c.Id, c.ProgramaId, c.AutorId, c.Autor, c.ModificadoEnUtc, c.Version, c.Miembros);
}

public sealed record ObtenerComiteQuery(ActorActual Actor, Guid ProgramaId) : IRequest<ComiteDto?>;
public sealed record ConformarComiteCommand(ActorActual Actor, Guid ProgramaId,
    IReadOnlyList<MiembroSolicitud?> Miembros, Guid CorrelationId) : IRequest<ComiteDto>;

// La identidad se obtiene de la evidencia de S1 autenticada en el borde, nunca del formulario.
public interface IDirectorioComite
{
    string Autor { get; }
    string? NombreEvaluador(Guid usuarioId);
}

public sealed class ComitesHandler(IComiteRepository repo, IConsultorCatalogoS2 catalogo,
    IDirectorioComite directorio, IRelojNegocio reloj, IUnidadAtomicaPostulacionEvaluacion unidad)
    : IRequestHandler<ObtenerComiteQuery, ComiteDto?>, IRequestHandler<ConformarComiteCommand, ComiteDto>
{
    private async Task<Comite?> ConsultarAsync(ActorActual actor, Guid programaId, CancellationToken ct)
    {
        PoliticaAutorizacionCiclos.ValidarAutenticado(actor);
        if (!PoliticaAutorizacionCiclos.EsCoordinadorDePrograma(actor, programaId))
            throw new ExcepcionDeDominio("No tienes permiso para gestionar este programa.", "ACCESO_DENEGADO_COMITE");
        if (!await catalogo.ProgramaExisteAsync(programaId, ct))
            throw new ExcepcionDeDominio("El programa de becas indicado no existe.", "PROGRAMA_NO_ENCONTRADO");
        return await repo.ObtenerAsync(programaId, ct);
    }

    public async Task<ComiteDto?> Handle(ObtenerComiteQuery request, CancellationToken ct)
    {
        var actual = await ConsultarAsync(request.Actor, request.ProgramaId, ct);
        return actual is null ? null : ComiteDto.Desde(actual);
    }

    public async Task<ComiteDto> Handle(ConformarComiteCommand request, CancellationToken ct)
    {
        if (await ConsultarAsync(request.Actor, request.ProgramaId, ct) is not null)
            throw new ExcepcionDeDominio("El programa ya tiene comité evaluador.", "COMITE_EXISTENTE");

        var comite = Comite.Conformar(request.ProgramaId, request.Actor.UsuarioId, directorio.Autor,
            reloj.AhoraUtc, request.Miembros.Select(m =>
            {
                if (m is null || directorio.NombreEvaluador(m.UsuarioId) is not { } nombre)
                    throw new ExcepcionDeDominio("Solo se pueden agregar usuarios con rol de evaluador.", "ROL_EVALUADOR_REQUERIDO");
                return new MiembroComite(m.UsuarioId, nombre, m.EsJefatura);
            }));

        await unidad.ConfirmarConDecisionAsync(_ =>
        {
            repo.Agregar(comite);
            return Task.FromResult(RegistroDecision.Crear(
                TipoDecision.ASIGNACION_EVALUADOR, SujetoRef.DesdeGuid(TipoSujeto.PROGRAMA, comite.ProgramaId),
                ActorDecision.Usuario(comite.AutorId, request.Actor.Rol), comite.ModificadoEnUtc,
                "Conformación inicial del comité evaluador del programa.", "Ascenso.S3.PostulacionEvaluacion",
                request.CorrelationId, programaId: comite.ProgramaId, estadoNuevo: "COMITE_CONFORMADO"));
        }, ct);
        return ComiteDto.Desde(comite);
    }
}
