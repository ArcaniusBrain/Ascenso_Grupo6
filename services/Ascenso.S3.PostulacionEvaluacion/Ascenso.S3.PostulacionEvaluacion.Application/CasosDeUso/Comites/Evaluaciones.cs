using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;

// Adaptador pendiente de S2. Nunca se acepta una rúbrica aportada por el navegador.
public interface IFuenteRubrica
{
    Task<RubricaAplicada?> VigenteAsync(Guid programa, Guid ciclo, CancellationToken ct);
}

public interface IEvaluaciones
{
    Task<Evaluacion?> PropiaAsync(Guid caso, Guid usuario, CancellationToken ct);
    Task<Evaluacion[]> EnviadasAsync(Guid caso, Guid excepto, CancellationToken ct);
    void Agregar(Evaluacion evaluacion);
    Task GuardarAsync(CancellationToken ct);
}

public record Apertura(DateTimeOffset CierreRevision, [property: System.Text.Json.Serialization.JsonRequired] int Version);
public record Periodos(Guid Usuario, bool Direccion, Guid? Ciclo, Apertura? Datos, Guid Correlacion) : IRequest<PeriodoDto[]>;
public record PeriodoDto(Guid CicloId, Guid ProgramaId, string Periodo, int Version, DateOnly FechaCierre,
    DateOnly? CierreRevision, RubricaAplicada? Rubrica);
public record Edicion(Guid RubricaAplicadaId, [property: System.Text.Json.Serialization.JsonRequired] int Version, Puntuacion[] Puntuaciones, string? Observaciones, bool Enviar);
public record Puntuar(ActorActual Actor, Guid Caso, bool VerAjenas, Edicion? Datos) : IRequest<Ficha>;
public record PuntoVisible(Guid CriterioId, decimal Puntos);
public record NotaVisible(Guid EvaluadorId, PuntoVisible[] Puntuaciones);
public record Ficha(RubricaAplicada Rubrica, DateOnly CierreRevision, bool Cerrado, Evaluacion? Propia, NotaVisible[] Ajenas);

public sealed class EvaluacionesHandler(ICicloPostulacionRepository ciclos, IEscritorOutboxPostulacionEvaluacion outbox,
    IFuenteRubrica fuente, IEvaluaciones notas, IConflictoInteresRepository casos, IComiteRepository comites,
    IRelojNegocio reloj, ConsolidarCaso consolidar) : IRequestHandler<Periodos, PeriodoDto[]>, IRequestHandler<Puntuar, Ficha>
{
    private static PeriodoDto Vista(CicloPostulacion c) => new(c.Id, c.ProgramaId, c.CodigoPeriodo.Valor,
        c.Version, c.FechaCierre, c.CierreRevision, c.RubricaAplicada);

    public async Task<PeriodoDto[]> Handle(Periodos q, CancellationToken ct)
    {
        if (!q.Direccion || q.Usuario == Guid.Empty)
            throw new ExcepcionDeDominio("Solo Dirección puede abrir el periodo.", "ACCESO_DENEGADO_PERIODO");
        if (q.Datos is not { } datos)
            return (await ciclos.ListarAsync(ct: ct)).Select(Vista).ToArray();
        var c = await ciclos.ObtenerPorIdAsync(q.Ciclo!.Value, ct)
            ?? throw new ExcepcionDeDominio("Ciclo inexistente.", "CICLO_NO_ENCONTRADO");
        if (c.RubricaAplicada != null || c.Version != datos.Version)
            throw new ExcepcionDeDominio("Actualiza el ciclo. La apertura no se puede repetir.", "EVALUACION_CONFLICTO");
        var rubrica = await fuente.VigenteAsync(c.ProgramaId, c.Id, ct)
            ?? throw new ExcepcionDeDominio("No se dispone de la rúbrica vigente de S2.", "RUBRICA_NO_DISPONIBLE");
        var cierre = DateOnly.FromDateTime(datos.CierreRevision.ToOffset(TimeSpan.FromHours(-4)).DateTime);
        c.AbrirEvaluacion(rubrica, cierre, q.Usuario, reloj.AhoraUtc, datos.Version);
        await outbox.RegistrarEventoAsync(Guid.NewGuid(), "PeriodoEvaluacionAbierto.v1", 1,
            new PeriodoEvaluacionAbiertoV1(c.Id, c.ProgramaId, c.CodigoPeriodo.Valor), q.Correlacion,
            q.Correlacion, reloj.AhoraUtc, ct);
        await outbox.RegistrarEventoAsync(Guid.NewGuid(), "CierreEvaluacionFijado.v1", 1,
            new CierreEvaluacionFijadoV1(c.Id, c.ProgramaId, c.CodigoPeriodo.Valor, cierre, c.Version),
            q.Correlacion, q.Correlacion, reloj.AhoraUtc, ct);
        await ciclos.GuardarCambiosAsync(ct);
        return [Vista(c)];
    }

    public Task<Ficha> Handle(Puntuar q, CancellationToken ct) => casos.EnCasoAsync<Ficha>(q.Caso, async p =>
    {
        var usuario = q.Actor.UsuarioId;
        if (!PoliticaAutorizacionPostulaciones.EsEvaluador(q.Actor) || p.TieneConflicto(usuario)
            || !p.TieneEvaluadorAsignado(usuario)
            || (await comites.ObtenerAsync(p.ProgramaId, ct))?.Miembros.Any(m => m.UsuarioId == usuario) != true)
            throw new ExcepcionDeDominio("No tienes asignada esta postulación.", "ACCESO_DENEGADO_EVALUACION");
        var ciclo = await ciclos.ObtenerPorIdAsync(p.CicloId, ct);
        if (ciclo?.RubricaAplicada is not { } rubrica || ciclo.CierreRevision is not DateOnly cierre)
            throw new ExcepcionDeDominio("El periodo de evaluación no está abierto.", "EVALUACION_CONFLICTO");
        var cerrado = reloj.HoyCaracas > cierre;
        var propia = await notas.PropiaAsync(p.Id, usuario, ct);
        if (q.Datos is { } datos)
        {
            if (cerrado || p.Estado != EstadoPostulacion.EnEvaluacion || datos.RubricaAplicadaId != rubrica.Id)
                throw new ExcepcionDeDominio("Periodo cerrado, estado o rúbrica inválidos.", "EVALUACION_CONFLICTO");
            if (propia is null)
            {
                propia = new Evaluacion(p.Id, usuario, rubrica);
                notas.Agregar(propia);
            }
            propia.Guardar(rubrica, datos.Version, datos.Puntuaciones, datos.Observaciones, datos.Enviar, reloj.AhoraUtc);
            await notas.GuardarAsync(ct);
            if (datos.Enviar) await consolidar.Ejecutar(p, rubrica, true, Guid.NewGuid(), ct);
        }
        return new Ficha(rubrica, cierre, cerrado, propia,
            cerrado && q.VerAjenas ? (await notas.EnviadasAsync(p.Id, usuario, ct))
                .Select(e => new NotaVisible(e.EvaluadorId, e.Puntuaciones.Select(n =>
                    new PuntoVisible(n.CriterioId, n.Puntos)).ToArray())).ToArray() : []);
    }, ct);
}