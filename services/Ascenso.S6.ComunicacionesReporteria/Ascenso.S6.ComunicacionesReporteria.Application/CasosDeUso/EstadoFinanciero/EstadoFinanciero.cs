using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.EstadoFinanciero;

public sealed record EstadoFinancieroDto(
    Guid SnapshotId,
    Guid ProgramaId,
    string Moneda,
    decimal PresupuestoTotal,
    decimal Comprometido,
    decimal ComprometidoBecas,
    decimal ComprometidoOfertasPendientes,
    decimal ComprometidoRenovacionesPendientes,
    decimal Desembolsado,
    decimal Disponible,
    DesgloseBecasEstado DesgloseBecas,
    bool SinMovimientos,
    DateTimeOffset CalculadoEnUtc)
{
    public static EstadoFinancieroDto Desde(SnapshotEstadoFinanciero s) => new(
        s.SnapshotId,
        s.ProgramaId,
        s.Resultado.Moneda,
        s.Resultado.PresupuestoTotal,
        s.Resultado.Comprometido,
        s.Resultado.ComprometidoBecas,
        s.Resultado.ComprometidoOfertasPendientes,
        s.Resultado.ComprometidoRenovacionesPendientes,
        s.Resultado.Desembolsado,
        s.Resultado.Disponible,
        s.Resultado.DesgloseBecas,
        s.Resultado.SinMovimientos,
        s.CalculadoEnUtc);
}

public sealed record ExportacionEstadoFinancieroDto(
    Guid ExportacionId,
    Guid ProgramaId,
    Guid SnapshotId,
    string Formato,
    string Estado,
    string? Mensaje,
    string? NombreArchivo,
    string? ContentType,
    long? TamanoBytes,
    string? RutaDescarga,
    DateTimeOffset SolicitadoEnUtc,
    DateTimeOffset? CompletadoEnUtc)
{
    public static ExportacionEstadoFinancieroDto Desde(ExportacionEstadoFinanciero e) => new(
        e.ExportacionId,
        e.ProgramaId,
        e.SnapshotId,
        e.Formato.ToString(),
        e.Estado.ToString(),
        e.MensajeEstado,
        e.NombreArchivo,
        e.ContentType,
        e.TamanoBytes,
        e.Estado == EstadoExportacionFinanciera.LISTO
            ? $"/api/v1/reportes/financiero/exportaciones/{e.ExportacionId}/archivo"
            : null,
        e.SolicitadoEnUtc,
        e.CompletadoEnUtc);
}

// ── Consultar estado financiero (guarda snapshot inmutable) ──

public sealed record ConsultarEstadoFinancieroQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId) : IRequest<EstadoFinancieroDto>;

public sealed class ConsultarEstadoFinancieroHandler
    : IRequestHandler<ConsultarEstadoFinancieroQuery, EstadoFinancieroDto>
{
    private readonly IProyeccionEstadoFinanciero _proyeccion;
    private readonly IRepositorioExportacionesFinancieras _repositorio;
    private readonly IRelojNegocio _reloj;

    public ConsultarEstadoFinancieroHandler(
        IProyeccionEstadoFinanciero proyeccion,
        IRepositorioExportacionesFinancieras repositorio,
        IRelojNegocio reloj)
    {
        _proyeccion = proyeccion;
        _repositorio = repositorio;
        _reloj = reloj;
    }

    public async Task<EstadoFinancieroDto> Handle(
        ConsultarEstadoFinancieroQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionEstadoFinanciero.ExigirAccesoPrograma(request.Actor, request.ProgramaId);

        var hechos = await _proyeccion.CargarHechosProgramaAsync(request.ProgramaId, cancellationToken);
        var resultado = CalculadoraEstadoFinanciero.Calcular(hechos);
        var snapshot = new SnapshotEstadoFinanciero(
            Guid.NewGuid(),
            request.ProgramaId,
            resultado,
            _reloj.AhoraUtc,
            request.Actor.UsuarioId);

        await _repositorio.GuardarSnapshotAsync(snapshot, cancellationToken);
        return EstadoFinancieroDto.Desde(snapshot);
    }
}

// ── Solicitar exportación asíncrona desde snapshot ──

public sealed record SolicitarExportacionEstadoFinancieroCommand(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId,
    Guid? SnapshotId,
    string? Formato) : IRequest<ExportacionEstadoFinancieroDto>;

public sealed class SolicitarExportacionEstadoFinancieroHandler
    : IRequestHandler<SolicitarExportacionEstadoFinancieroCommand, ExportacionEstadoFinancieroDto>
{
    private readonly IProyeccionEstadoFinanciero _proyeccion;
    private readonly IRepositorioExportacionesFinancieras _repositorio;
    private readonly IColaExportacionesFinancieras _cola;
    private readonly IRelojNegocio _reloj;

    public SolicitarExportacionEstadoFinancieroHandler(
        IProyeccionEstadoFinanciero proyeccion,
        IRepositorioExportacionesFinancieras repositorio,
        IColaExportacionesFinancieras cola,
        IRelojNegocio reloj)
    {
        _proyeccion = proyeccion;
        _repositorio = repositorio;
        _cola = cola;
        _reloj = reloj;
    }

    public async Task<ExportacionEstadoFinancieroDto> Handle(
        SolicitarExportacionEstadoFinancieroCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionEstadoFinanciero.ExigirAccesoPrograma(request.Actor, request.ProgramaId);
        var formato = FormateadorExportacionFinanciera.ParsearFormato(request.Formato);

        SnapshotEstadoFinanciero snapshot;
        if (request.SnapshotId.HasValue)
        {
            var existente = await _repositorio.ObtenerSnapshotAsync(request.SnapshotId.Value, cancellationToken);
            if (existente is null || existente.ProgramaId != request.ProgramaId)
            {
                throw new ExcepcionDeDominio(
                    "La instantánea de consulta indicada no existe para este programa.",
                    "SNAPSHOT_NO_ENCONTRADO");
            }

            snapshot = existente;
        }
        else
        {
            var hechos = await _proyeccion.CargarHechosProgramaAsync(request.ProgramaId, cancellationToken);
            var resultado = CalculadoraEstadoFinanciero.Calcular(hechos);
            snapshot = new SnapshotEstadoFinanciero(
                Guid.NewGuid(),
                request.ProgramaId,
                resultado,
                _reloj.AhoraUtc,
                request.Actor.UsuarioId);
            await _repositorio.GuardarSnapshotAsync(snapshot, cancellationToken);
        }

        var exportacion = new ExportacionEstadoFinanciero(
            Guid.NewGuid(),
            request.ProgramaId,
            snapshot.SnapshotId,
            formato,
            EstadoExportacionFinanciera.PREPARANDO,
            MensajesEstadoFinanciero.ExportacionEnCurso,
            NombreArchivo: null,
            ContentType: null,
            TamanoBytes: null,
            request.Actor.UsuarioId,
            _reloj.AhoraUtc,
            CompletadoEnUtc: null);

        await _repositorio.GuardarExportacionAsync(exportacion, cancellationToken);
        await _cola.EncolarAsync(exportacion.ExportacionId, cancellationToken);

        return ExportacionEstadoFinancieroDto.Desde(exportacion);
    }
}

// ── Generar archivo en segundo plano leyendo solo el snapshot ──

public sealed record GenerarExportacionEstadoFinancieroCommand(Guid ExportacionId) : IRequest;

public sealed class GenerarExportacionEstadoFinancieroHandler
    : IRequestHandler<GenerarExportacionEstadoFinancieroCommand>
{
    private readonly IRepositorioExportacionesFinancieras _repositorio;
    private readonly IAlmacenamientoExportacionFinanciera _almacenamiento;
    private readonly IRelojNegocio _reloj;

    public GenerarExportacionEstadoFinancieroHandler(
        IRepositorioExportacionesFinancieras repositorio,
        IAlmacenamientoExportacionFinanciera almacenamiento,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _almacenamiento = almacenamiento;
        _reloj = reloj;
    }

    public async Task Handle(
        GenerarExportacionEstadoFinancieroCommand request,
        CancellationToken cancellationToken)
    {
        var exportacion = await _repositorio.ObtenerExportacionAsync(request.ExportacionId, cancellationToken);
        if (exportacion is null || exportacion.Estado != EstadoExportacionFinanciera.PREPARANDO)
        {
            return;
        }

        ExportacionEstadoFinanciero actualizada;
        try
        {
            var snapshot = await _repositorio.ObtenerSnapshotAsync(exportacion.SnapshotId, cancellationToken)
                ?? throw new ExcepcionDeDominio("No se encontró la instantánea para exportar.", "SNAPSHOT_NO_ENCONTRADO");

            var archivo = FormateadorExportacionFinanciera.Formatear(
                snapshot.Resultado,
                snapshot.SnapshotId,
                snapshot.CalculadoEnUtc,
                exportacion.Formato);

            await _almacenamiento.GuardarArchivoAsync(
                new ArchivoExportacionFinanciera(
                    exportacion.ExportacionId,
                    archivo.NombreArchivo,
                    archivo.ContentType,
                    archivo.Contenido),
                cancellationToken);

            actualizada = exportacion with
            {
                Estado = EstadoExportacionFinanciera.LISTO,
                MensajeEstado = MensajesEstadoFinanciero.ExportacionLista,
                NombreArchivo = archivo.NombreArchivo,
                ContentType = archivo.ContentType,
                TamanoBytes = archivo.Contenido.LongLength,
                CompletadoEnUtc = _reloj.AhoraUtc
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            actualizada = exportacion with
            {
                Estado = EstadoExportacionFinanciera.FALLIDO,
                MensajeEstado = MensajesEstadoFinanciero.ExportacionFallida,
                CompletadoEnUtc = _reloj.AhoraUtc
            };
        }

        await _repositorio.GuardarExportacionAsync(actualizada, cancellationToken);
    }
}

// ── Consultar estado de exportación ──

public sealed record ConsultarExportacionEstadoFinancieroQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ExportacionId) : IRequest<ExportacionEstadoFinancieroDto>;

public sealed class ConsultarExportacionEstadoFinancieroHandler
    : IRequestHandler<ConsultarExportacionEstadoFinancieroQuery, ExportacionEstadoFinancieroDto>
{
    private readonly IConsultaEstadoFinanciero _consulta;

    public ConsultarExportacionEstadoFinancieroHandler(IConsultaEstadoFinanciero consulta) =>
        _consulta = consulta;

    public async Task<ExportacionEstadoFinancieroDto> Handle(
        ConsultarExportacionEstadoFinancieroQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionEstadoFinanciero.ExigirRolPermitido(request.Actor);

        var exportacion = await _consulta.ObtenerExportacionAsync(request.ExportacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio("La exportación solicitada no existe.", "EXPORTACION_NO_ENCONTRADA");

        PoliticaAutorizacionEstadoFinanciero.ExigirAccesoPrograma(request.Actor, exportacion.ProgramaId);
        return ExportacionEstadoFinancieroDto.Desde(exportacion);
    }
}

// ── Descargar archivo exportado ──

public sealed record DescargarArchivoExportacionFinancieraQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ExportacionId) : IRequest<ArchivoExportacionFinanciera>;

public sealed class DescargarArchivoExportacionFinancieraHandler
    : IRequestHandler<DescargarArchivoExportacionFinancieraQuery, ArchivoExportacionFinanciera>
{
    private readonly IConsultaEstadoFinanciero _consulta;
    private readonly IAlmacenamientoExportacionFinanciera _almacenamiento;

    public DescargarArchivoExportacionFinancieraHandler(
        IConsultaEstadoFinanciero consulta,
        IAlmacenamientoExportacionFinanciera almacenamiento)
    {
        _consulta = consulta;
        _almacenamiento = almacenamiento;
    }

    public async Task<ArchivoExportacionFinanciera> Handle(
        DescargarArchivoExportacionFinancieraQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionEstadoFinanciero.ExigirRolPermitido(request.Actor);

        var exportacion = await _consulta.ObtenerExportacionAsync(request.ExportacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio("La exportación solicitada no existe.", "EXPORTACION_NO_ENCONTRADA");

        PoliticaAutorizacionEstadoFinanciero.ExigirAccesoPrograma(request.Actor, exportacion.ProgramaId);

        if (exportacion.Estado != EstadoExportacionFinanciera.LISTO)
        {
            throw new ExcepcionDeDominio(
                "El archivo de exportación aún no está disponible para descarga.",
                "EXPORTACION_NO_LISTA");
        }

        return await _almacenamiento.ObtenerArchivoAsync(exportacion.ExportacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El archivo de exportación no está disponible.", "EXPORTACION_NO_ENCONTRADA");
    }
}
