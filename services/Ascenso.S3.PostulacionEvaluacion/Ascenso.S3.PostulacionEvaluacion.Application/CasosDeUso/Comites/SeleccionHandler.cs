using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;
using System.Text.Json;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;

public interface IFondosSeleccion
{
    Task<Fondos> ConsultarAsync(Guid programa, CancellationToken ct);
}

public interface ICasosSeleccion
{
    Task<T> LeerAsync<T>(Guid ciclo, bool escritura, Func<CicloPostulacion, Postulacion[], Task<T>> ejecutar, CancellationToken ct);
    Task<Evaluacion[]> NotasAsync(Guid caso, CancellationToken ct);
}

public sealed class ConsolidarCaso(ConsolidadorPuntuaciones calculo, ICasosSeleccion casos,
    IRelojNegocio reloj, IUnidadAtomicaPostulacionEvaluacion unidad)
{
    public async Task<string?> Ejecutar(Postulacion p, RubricaAplicada? rubrica, bool guardar, Guid correlacion, CancellationToken ct)
    {
        if (p.ConsolidacionVigente()) return null;
        if (rubrica == null) return "Periodo no abierto.";
        var salida = calculo.Calcular(p, rubrica, await casos.NotasAsync(p.Id, ct), reloj.AhoraUtc);
        if (salida.Resultado == null) return salida.Pendiente;
        if (!guardar) return "Pendiente de consolidar";
        p.Consolidar(salida.Resultado);
        await unidad.ConfirmarConDecisionAsync(_ => Task.FromResult(RegistroDecision.CrearAutomatica(
            TipoDecision.CONSOLIDACION, SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, p.Id),
            reloj.AhoraUtc, "Promedio de evaluaciones enviadas.",
            "Ascenso.S3.PostulacionEvaluacion", correlacion, programaId: p.ProgramaId,
            datosJson: JsonSerializer.Serialize(salida.Resultado))), ct);
        return null;
    }
}

public enum AccionSeleccion { Ranking, Consolidar, Confirmar, Espera, ConfirmarEspera }
public record DecisionSeleccion(Guid[] Seleccionados, string Justificacion, Guid CorrelationId, string Revision);
public record ConfirmacionEspera(string Revision, Guid[] Orden);
public record GestionSeleccion(ActorActual Actor, Guid Ciclo, AccionSeleccion Accion, DecisionSeleccion? Decision,
    Guid Correlacion, ConfirmacionEspera? Lista = null) : IRequest<VistaSeleccion>;
public record EsperaDto(Guid Id, int Puesto, DateOnly Vence);
public record VistaSeleccion(Ranking? Ranking, Dictionary<Guid,string> Pendientes, Guid[] Seleccionados,
    EsperaDto[] Espera, string Revision, bool PuedeConfirmarEspera);

public sealed class SeleccionHandler(ICasosSeleccion casos, IComiteRepository comites, IFondosSeleccion fondos,
    ConsolidarCaso consolidar, IRelojNegocio reloj, IConsultorCatalogoS2 catalogo,
    IUnidadAtomicaPostulacionEvaluacion unidad, IEscritorOutboxPostulacionEvaluacion outbox)
    : IRequestHandler<GestionSeleccion, VistaSeleccion>
{
    public Task<VistaSeleccion> Handle(GestionSeleccion q, CancellationToken ct) =>
        casos.LeerAsync<VistaSeleccion>(q.Ciclo, q.Accion is not (AccionSeleccion.Ranking or AccionSeleccion.Espera),
            async (c, todos) =>
        {
            var actor = q.Actor;
            var coord = PoliticaAutorizacionCiclos.EsCoordinadorDePrograma(actor, c.ProgramaId);
            var jefe = PoliticaAutorizacionPostulaciones.EsEvaluador(actor) &&
                (await comites.ObtenerAsync(c.ProgramaId, ct))?.Miembros.Any(m => m.EsJefatura && m.UsuarioId == actor.UsuarioId) == true;
            if (!coord && (!jefe || q.Accion is AccionSeleccion.ConfirmarEspera or AccionSeleccion.Consolidar))
                throw new ExcepcionDeDominio("Solo el coordinador o la jefatura del comité pueden resolver este caso.", "ACCESO_DENEGADO_SELECCION");
            var activos = todos.Where(p => p.Estado == EstadoPostulacion.EnEvaluacion).ToArray();
            foreach (var p in activos) p.ExigirSinConflicto(actor.UsuarioId, decision: true);
            var pendientes = new Dictionary<Guid,string>();
            var elegidos = todos.Where(p => p.Seleccion != null).ToArray();
            string Revision() => string.Join("|", todos.OrderBy(p => p.Id).Select(p => $"{p.Id:N}:{p.Version}"));
            VistaSeleccion Vista(Ranking? ranking) => new(ranking, pendientes,
                todos.Where(p => p.Seleccion != null).Select(p => p.Id).ToArray(),
                activos.Where(p => p.EnEspera(reloj.HoyCaracas)).OrderBy(p => p.Espera!.Puesto)
                    .Select(p => new EsperaDto(p.Id, p.Espera!.Puesto, p.Espera.VigenteHasta)).ToArray(),
                Revision(), coord && !todos.Any(p => p.Espera != null));

            if (q.Accion == AccionSeleccion.Espera) return Vista(null);
            foreach (var p in activos.Where(p => !p.ConsolidacionVigente()))
                if (await consolidar.Ejecutar(p, c.RubricaAplicada, q.Accion == AccionSeleccion.Consolidar, q.Correlacion, ct) is { } razon)
                    pendientes[p.Id] = razon;
            if (q.Accion == AccionSeleccion.Consolidar) return Vista(null);

            var decision = q.Decision;
            if (q.Accion == AccionSeleccion.Confirmar && elegidos.Length > 0)
            {
                if (decision is not null && elegidos.All(p => p.Seleccion!.Operacion == decision.CorrelationId &&
                    p.Seleccion.DecididaPor == actor.UsuarioId && p.Seleccion.Justificacion == decision.Justificacion)
                    && elegidos.Select(p => p.Id).Order().SequenceEqual(decision.Seleccionados.Order())) return Vista(null);
                throw new ExcepcionDeDominio("Ya se confirmó la selección del ciclo.", "SELECCION_CONFLICTO");
            }
            if (q.Accion == AccionSeleccion.ConfirmarEspera && todos.Any(p => p.Espera != null)) return Vista(null);
            if (decision != null && (decision.Revision != Revision() || decision.CorrelationId == Guid.Empty))
                throw new ExcepcionDeDominio("El ranking cambió. Vuelve a consultarlo.", "SELECCION_CONFLICTO");
            if (q.Accion == AccionSeleccion.Ranking && !activos.Any(p => p.ConsolidacionVigente()))
                return Vista(new Ranking(0, false, []));
            var saldo = await fondos.ConsultarAsync(c.ProgramaId, ct);
            var ranking = Ranking.Generar(activos, c.CupoNuevos, saldo);
            if (q.Accion == AccionSeleccion.Ranking) return Vista(ranking);

            async Task Auditar(Postulacion p, TipoDecision tipo, string motivo, Guid id)
            {
                await unidad.ConfirmarConDecisionAsync(_ => Task.FromResult(RegistroDecision.Crear(
                    tipo, SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, p.Id), ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
                    reloj.AhoraUtc, motivo, "Ascenso.S3.PostulacionEvaluacion", id, programaId: c.ProgramaId,
                    datosJson: JsonSerializer.Serialize(new { ranking, p.Seleccion, p.Espera }))), ct);
            }

            if (q.Accion == AccionSeleccion.Confirmar && decision != null)
            {
                ranking.Validar(decision.Seleccionados, decision.Justificacion, c.CupoNuevos, saldo);
                foreach (var id in decision.Seleccionados)
                {
                    var p = activos.Single(x => x.Id == id);
                    var fila = ranking.Filas.Single(f => f.Id == id);
                    var origen = fila.Dentro && fila.Discrepancia != true ? "RANKING" : "CASO_LIMITE";
                    p.Seleccionar(new(origen, actor.UsuarioId, reloj.AhoraUtc, decision.Justificacion,
                        fila.Puesto, decision.CorrelationId));
                    await outbox.RegistrarEventoAsync(Guid.NewGuid(), "PostulacionSeleccionada.v1", 1,
                        new PostulacionSeleccionadaV1(id, p.PostulanteId, c.ProgramaId, c.Id, c.CodigoPeriodo.Valor, origen),
                        decision.CorrelationId, q.Correlacion, reloj.AhoraUtc, ct);
                    await Auditar(p, TipoDecision.CASO_LIMITE_RESUELTO, decision.Justificacion, decision.CorrelationId);
                }
            }
            else if (q.Accion == AccionSeleccion.ConfirmarEspera)
            {
                if (elegidos.Length == 0 && ranking.Filas.Any(f => f.Empate))
                    throw new ExcepcionDeDominio("Resuelve el empate antes de confirmar la lista.", "SELECCION_CONFLICTO");
                var candidatas = ranking.Filas.Where(f => elegidos.Length > 0 || !f.Dentro)
                    .Where(f => activos.Any(p => p.Id == f.Id && p.Seleccion == null && p.OfertaPendienteId == null))
                    .ToArray();
                if (q.Lista?.Orden == null || q.Lista.Revision != Revision() ||
                    !q.Lista.Orden.Order().SequenceEqual(candidatas.Select(f => f.Id).Order()))
                    throw new ExcepcionDeDominio("Actualiza y confirma el orden de espera.", "SELECCION_CONFLICTO");
                var ordenadas = q.Lista.Orden.Select(id => candidatas.Single(f => f.Id == id)).ToArray();
                if (!ordenadas.Select(f => f.Total).SequenceEqual(candidatas.Select(f => f.Total)))
                    throw new ExcepcionDeDominio("Solo se puede ordenar manualmente dentro de un empate.", "ORDEN_INVALIDO");
                var puesto = 0;
                foreach (var fila in ordenadas)
                {
                    var p = activos.Single(x => x.Id == fila.Id);
                    if (p.Seleccion != null || p.OfertaPendienteId != null) continue;
                    var vence = await catalogo.ObtenerInicioInscripcionesUniversidadAsync(
                        p.CopiaPerfil.UniversidadId, p.CodigoPeriodo.Valor, ct)
                        ?? throw new ExcepcionDeDominio("Falta el calendario de inscripciones.", "CALENDARIO_NO_DISPONIBLE");
                    if (vence <= reloj.HoyCaracas) continue;
                    p.IncluirEnEspera(new(++puesto, vence, actor.UsuarioId, reloj.AhoraUtc), reloj.HoyCaracas);
                    await Auditar(p, TipoDecision.LISTA_ESPERA, $"Lista de espera, puesto {puesto}.", q.Correlacion);
                }
            }
            return Vista(ranking);
        }, ct);
}