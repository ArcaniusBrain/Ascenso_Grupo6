using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;

public sealed record DeclararConflictoCommand(ActorActual Actor, Guid PostulacionId, Guid CorrelationId)
    : IRequest<DeclaracionDto>;
public sealed record DeclaracionDto(Guid Id, Guid UsuarioId, Guid PostulanteId, DateTimeOffset DeclaradoEnUtc);
public sealed record AsignarEvaluadoresCommand(ActorActual Actor, Guid ProgramaId, Guid PostulacionId,
    Guid[] Evaluadores, bool AutorizarExcepcion, int Version, Guid CorrelationId) : IRequest<int>;
public sealed record BandejaEvaluacionQuery(ActorActual Actor, Guid? CicloId) : IRequest<CasoEvaluacionDto[]>;
public sealed record EvaluadorDto(Guid UsuarioId, string Nombre, bool Vigente, bool Conflicto);
public sealed record HistorialDto(Guid Id, Guid UsuarioId, DateTimeOffset? RetiradaEnUtc, Guid? ReemplazaId);
public sealed record CasoEvaluacionDto(Guid PostulacionId, Guid PostulanteId, Guid ProgramaId, Guid CicloId,
    string Periodo, string Carrera, int Version, bool EnEvaluacion, bool ConflictoPropio, bool Excepcion,
    string? Aviso, EvaluadorDto[] Evaluadores, HistorialDto[] Historial);

public sealed class AsignacionesHandler(IConflictoInteresRepository casos, IComiteRepository comites,
    IDirectorioComite directorio, IRelojNegocio reloj, IUnidadAtomicaPostulacionEvaluacion unidad,
    IEscritorOutboxPostulacionEvaluacion outbox)
    : IRequestHandler<DeclararConflictoCommand, DeclaracionDto>,
      IRequestHandler<AsignarEvaluadoresCommand, int>, IRequestHandler<BandejaEvaluacionQuery, CasoEvaluacionDto[]>
{
    private const string Origen = "Ascenso.S3.PostulacionEvaluacion";

    private static bool EsCoordinador(ActorActual actor)
    {
        PoliticaAutorizacionCiclos.ValidarAutenticado(actor);
        if (PoliticaAutorizacionCiclos.EsCoordinador(actor)) return true;
        if (PoliticaAutorizacionPostulaciones.EsEvaluador(actor)) return false;
        throw new ExcepcionDeDominio("No tienes permiso para participar en la evaluación.", "ACCESO_DENEGADO_EVALUACION");
    }

    public async Task<DeclaracionDto> Handle(DeclararConflictoCommand q, CancellationToken ct)
    {
        var coord = EsCoordinador(q.Actor);
        var usuario = q.Actor.UsuarioId;
        var (conflicto, repetido) = await casos.EnCasoAsync(q.PostulacionId, async p =>
        {
            if (coord) PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(q.Actor, p.ProgramaId);
            else if ((await comites.ObtenerAsync(p.ProgramaId, ct))?.Miembros.Any(m => m.UsuarioId == usuario) != true)
                throw new ExcepcionDeDominio("No perteneces al comité del programa.", "ACCESO_DENEGADO_COMITE");

            var previo = await casos.BuscarAsync(usuario, p.PostulanteId, ct);
            if (previo is not null) return (previo, true);
            var nuevo = ConflictoInteres.Declarar(usuario, p.PostulanteId, reloj.AhoraUtc);
            await unidad.ConfirmarConDecisionAsync(_ =>
            {
                casos.Agregar(nuevo);
                return Task.FromResult(RegistroDecision.Crear(TipoDecision.CONFLICTO_DECLARADO,
                    SujetoRef.DesdeGuid(TipoSujeto.POSTULANTE, p.PostulanteId),
                    ActorDecision.Usuario(usuario, q.Actor.Rol), nuevo.DeclaradoEnUtc,
                    "Declaración de conflicto de interés.", Origen, q.CorrelationId, programaId: p.ProgramaId));
            }, ct);
            return (nuevo, false);
        }, ct);

        // Una transacción por raíz. Un reintento completa retiradas pendientes sin repetir decisiones.
        foreach (var id in await casos.PendientesAsync(usuario, conflicto.PostulanteId, ct))
        {
            await casos.EnCasoAsync(id, async p =>
            {
                if (!p.RetirarPorConflicto(conflicto)) return false;
                await RegistrarAsignacion(p, q.Actor, q.CorrelationId, "Retirada por conflicto de interés.", false, ct);
                return true;
            }, ct);
        }
        if (repetido) throw new ExcepcionDeDominio(ConflictoInteres.Duplicado, "CONFLICTO_DUPLICADO");
        return new(conflicto.Id, usuario, conflicto.PostulanteId, conflicto.DeclaradoEnUtc);
    }

    public async Task<int> Handle(AsignarEvaluadoresCommand q, CancellationToken ct)
    {
        if (!PoliticaAutorizacionCiclos.EsCoordinadorDePrograma(q.Actor, q.ProgramaId))
            throw new ExcepcionDeDominio(q.AutorizarExcepcion
                ? "Solo el coordinador del programa puede autorizar esta excepción."
                : "No tienes permiso para gestionar este programa.", "ACCESO_DENEGADO_ASIGNACION");
        // Recuperar retiradas que pudieron quedar pendientes tras una desconexión del declarante.
        await casos.EnCasoAsync(q.PostulacionId, async p =>
        {
            if (p.ProgramaId != q.ProgramaId)
                throw new ExcepcionDeDominio("No tienes permiso para gestionar este programa.", "ACCESO_DENEGADO_ASIGNACION");
            p.ExigirSinConflicto(q.Actor.UsuarioId, decision: true);
            foreach (var a in p.EvaluadoresAsignados.Where(a => a.RetiradaEnUtc is null && p.TieneConflicto(a.EvaluadorUsuarioId)))
            {
                var conflicto = await casos.BuscarAsync(a.EvaluadorUsuarioId, p.PostulanteId, ct);
                if (conflicto is not null && p.RetirarPorConflicto(conflicto))
                    await RegistrarAsignacion(p, q.Actor, q.CorrelationId, "Regularización de retirada por conflicto.", false, ct);
            }
            return true;
        }, ct);
        return await casos.EnCasoAsync(q.PostulacionId, async p =>
        {
            if (p.ProgramaId != q.ProgramaId)
                throw new ExcepcionDeDominio("No tienes permiso para gestionar este programa.", "ACCESO_DENEGADO_ASIGNACION");
            var comite = await comites.ObtenerAsync(p.ProgramaId, ct)
                ?? throw new ExcepcionDeDominio("Este programa aún no tiene comité evaluador.", "SIN_COMITE");
            if (p.ConfigurarEvaluadores(comite, q.Evaluadores, q.AutorizarExcepcion, q.Actor.UsuarioId,
                reloj.AhoraUtc, q.Version, directorio.NombreEvaluador))
                await RegistrarAsignacion(p, q.Actor, q.CorrelationId,
                    q.AutorizarExcepcion ? "Excepción autorizada para un evaluador." : "Asignación de evaluadores del comité.",
                    q.AutorizarExcepcion, ct);
            return p.Version;
        }, ct);
    }

    private Task<RegistroDecision> RegistrarAsignacion(Postulacion p, ActorActual actor, Guid correlationId,
        string motivo, bool excepcion, CancellationToken ct) =>
        unidad.ConfirmarConDecisionAsync(async token =>
        {
            // La foto de cada vínculo permite que S6 acepte las bajas incluso si llegan antes del alta.
            foreach (var a in p.EvaluadoresAsignados)
            {
                var cambio = new AsignacionEvaluadorActualizadaV1(a.Id, p.Id, p.CicloId, p.ProgramaId,
                    p.CodigoPeriodo.Valor, a.EvaluadorUsuarioId, p.TieneEvaluadorAsignado(a.EvaluadorUsuarioId),
                    p.Version, a.ReemplazaId);
                await outbox.RegistrarEventoAsync(Guid.NewGuid(), "AsignacionEvaluadorActualizada.v1", 1,
                    cambio, correlationId, correlationId, reloj.AhoraUtc, token);
            }
            return RegistroDecision.Crear(
            excepcion ? TipoDecision.EXCEPCION_UN_EVALUADOR : TipoDecision.ASIGNACION_EVALUADOR,
            SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, p.Id), ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            reloj.AhoraUtc, motivo, Origen, correlationId, programaId: p.ProgramaId);
        }, ct);

    public async Task<CasoEvaluacionDto[]> Handle(BandejaEvaluacionQuery q, CancellationToken ct)
    {
        var coord = EsCoordinador(q.Actor);
        var lista = await casos.BandejaAsync(q.Actor.UsuarioId,
            coord ? q.Actor.ProgramasAsignados?.ToArray() ?? [] : null, q.CicloId, ct);
        var resultado = new List<CasoEvaluacionDto>();
        foreach (var grupo in lista.GroupBy(p => p.ProgramaId))
        {
            var comite = await comites.ObtenerAsync(grupo.Key, ct);
            if (!coord && comite?.Miembros.Any(m => m.UsuarioId == q.Actor.UsuarioId) != true) continue;
            foreach (var p in grupo)
            {
                var propio = p.TieneConflicto(q.Actor.UsuarioId);
                if (!coord && propio) continue;
                EvaluadorDto[] personas = coord && !propio && comite is not null
                    ? comite.Miembros.Select(m => new EvaluadorDto(m.UsuarioId, m.Nombre,
                        p.TieneEvaluadorAsignado(m.UsuarioId), p.TieneConflicto(m.UsuarioId))).ToArray() : [];
                HistorialDto[] historial = coord && !propio ? p.EvaluadoresAsignados
                    .Select(a => new HistorialDto(a.Id, a.EvaluadorUsuarioId, a.RetiradaEnUtc, a.ReemplazaId)).ToArray() : [];
                var bajas = personas.Where(e => e.Conflicto && historial.Any(a => a.UsuarioId == e.UsuarioId)).ToArray();
                string? aviso = null;
                if (coord && !propio && bajas.Length > 0 && !p.ExcepcionAutorizadaPor.HasValue && personas.Count(e => e.Vigente) < 2)
                    aviso = personas.All(e => e.Conflicto)
                        ? "No quedan evaluadores habilitados. Se requiere otro evaluador del comité."
                        : $"Pendiente de reasignación: asigna a otro evaluador del comité en lugar de {string.Join(", ", bajas.Select(b => b.Nombre))} o autoriza una excepción.";
                resultado.Add(new(p.Id, p.PostulanteId, p.ProgramaId, p.CicloId, p.CodigoPeriodo.Valor, p.CopiaPerfil.Carrera,
                    p.Version, p.Estado == EstadoPostulacion.EnEvaluacion, propio, coord && p.ExcepcionAutorizadaPor.HasValue,
                    aviso, personas, historial));
            }
        }
        return resultado.ToArray();
    }
}
