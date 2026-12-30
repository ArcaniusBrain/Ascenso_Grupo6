using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;

public sealed record ResultadoRecordatoriosDiariosDto(
    DateOnly FechaEvaluadaUtc4,
    int VencimientosEvaluados,
    int EnviosCreados,
    int Entregados,
    int Fallidos,
    int OmitidosPorIdempotencia);

public sealed record ProcesarRecordatoriosDiariosCommand(bool DespacharInmediato = true)
    : IRequest<ResultadoRecordatoriosDiariosDto>;

public sealed class ProcesarRecordatoriosDiariosHandler
    : IRequestHandler<ProcesarRecordatoriosDiariosCommand, ResultadoRecordatoriosDiariosDto>
{
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IRepositorioCorrelacionNotificaciones _correlacion;
    private readonly IConsultaVencimientosRecordatorios _consultaVencimientos;
    private readonly IReadOnlyDictionary<CanalNotificacionTipo, ICanalNotificacion> _canales;
    private readonly IColaDespachoNotificaciones _cola;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ProcesarRecordatoriosDiariosHandler(
        IRepositorioNotificaciones repositorio,
        IRepositorioCorrelacionNotificaciones correlacion,
        IConsultaVencimientosRecordatorios consultaVencimientos,
        IEnumerable<ICanalNotificacion> canales,
        IColaDespachoNotificaciones cola,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _correlacion = correlacion;
        _consultaVencimientos = consultaVencimientos;
        _canales = canales.ToDictionary(c => c.Canal);
        _cola = cola;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ResultadoRecordatoriosDiariosDto> Handle(
        ProcesarRecordatoriosDiariosCommand request,
        CancellationToken cancellationToken)
    {
        var hoyUtc4 = _reloj.HoyCaracas;
        var ahoraUtc = _reloj.AhoraUtc;

        var configuraciones = await _repositorio.ListarConfiguracionesConRecordatoriosAsync(cancellationToken);
        var porPrograma = configuraciones
            .Where(c => c.DiasAnticipacionRecordatorio.Count > 0)
            .ToDictionary(c => c.ProgramaId);

        if (porPrograma.Count == 0)
        {
            return new ResultadoRecordatoriosDiariosDto(hoyUtc4, 0, 0, 0, 0, 0);
        }

        var maxAnticipacion = porPrograma.Values
            .SelectMany(c => c.DiasAnticipacionRecordatorio)
            .Max();

        var vencimientos = await _consultaVencimientos.ListarVencimientosActivosAsync(
            hoyUtc4,
            maxAnticipacion,
            cancellationToken);

        var creados = 0;
        var entregados = 0;
        var fallidos = 0;
        var omitidos = 0;
        var porEncolar = new List<Guid>();

        foreach (var vencimiento in vencimientos)
        {
            if (!porPrograma.TryGetValue(vencimiento.ProgramaId, out var config))
            {
                continue;
            }

            if (!EvaluadorRecordatoriosDominio.DebeEnviarRecordatorio(
                    hoyUtc4,
                    vencimiento.FechaLimiteUtc4,
                    vencimiento.EstadoCaso,
                    vencimiento.Cumplido,
                    config.DiasAnticipacionRecordatorio,
                    out var diasRestantes))
            {
                continue;
            }

            var plantilla = GeneradorPlantillaNotificacion.GenerarRecordatorio(
                vencimiento.TipoPlazo,
                vencimiento.NombrePlazo,
                vencimiento.FechaLimiteUtc4,
                diasRestantes);
            var hito = EvaluadorRecordatoriosDominio.ConstruirHitoRecordatorio(vencimiento.TipoPlazo);
            var contacto = await _correlacion.ObtenerContactoUsuarioAsync(vencimiento.DestinatarioId, cancellationToken);

            foreach (var canal in config.ObtenerCanalesActivos())
            {
                var clave = new ClaveIdempotenciaEnvio(
                    vencimiento.DestinatarioId,
                    hito,
                    diasRestantes,
                    vencimiento.SujetoId,
                    canal);

                if (await _repositorio.ExisteEnvioPorClaveAsync(clave, cancellationToken))
                {
                    omitidos++;
                    continue;
                }

                var direccion = DespacharNotificacionHitoHandler.ResolverDireccion(contacto, canal);
                var envio = RegistroEnvio.CrearPendiente(
                    vencimiento.ProgramaId,
                    vencimiento.DestinatarioId,
                    direccion,
                    hito,
                    diasRestantes,
                    vencimiento.SujetoId,
                    canal,
                    plantilla.Asunto,
                    plantilla.Cuerpo,
                    ahoraUtc);

                await _repositorio.AgregarEnvioAsync(envio, cancellationToken);
                creados++;

                if (request.DespacharInmediato && vencimiento.TipoPlazo != TipoPlazoRecordatorio.CIERRE_EVALUACION)
                {
                    var estadoFinal = await DespacharNotificacionHitoHandler.EntregarEnvioAsync(
                        envio,
                        _canales,
                        _reloj,
                        cancellationToken);

                    if (estadoFinal == EstadoEnvio.ENTREGADO)
                    {
                        entregados++;
                    }
                    else
                    {
                        fallidos++;
                    }
                }
                else
                {
                    porEncolar.Add(envio.Id);
                }
            }
        }

        if (creados > 0)
        {
            await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);
        }

        if (porEncolar.Count > 0)
        {
            await _cola.EncolarEnviosAsync(porEncolar, cancellationToken);
        }

        return new ResultadoRecordatoriosDiariosDto(
            hoyUtc4,
            vencimientos.Count,
            creados,
            entregados,
            fallidos,
            omitidos);
    }
}
