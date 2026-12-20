using System.Globalization;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Auditoria;

public sealed record ExportacionAuditoriaDto(
    Guid ExportacionId,
    string Tipo,
    Guid? ProgramaId,
    string Formato,
    string Estado,
    string MensajeEstado,
    string? NombreArchivo,
    string? ContentType,
    long? TamanoBytes,
    string? EnlaceDescarga,
    DateTimeOffset SolicitadoEnUtc,
    DateTimeOffset? CompletadoEnUtc);

public sealed record ArchivoDescargaAuditoriaDto(
    string NombreArchivo,
    string ContentType,
    byte[] Contenido);

public static class ExportacionAuditoriaMapeo
{
    public static ExportacionAuditoriaDto ADto(ExportacionAuditoria e) =>
        new(
            e.ExportacionId,
            e.Tipo.ToString(),
            e.ProgramaId,
            e.Formato.ToString(),
            e.Estado.ToString(),
            e.MensajeEstado,
            e.NombreArchivo,
            e.ContentType,
            e.TamanoBytes,
            e.Estado == EstadoExportacionAuditoria.LISTO
                ? $"/api/v1/reportes/auditoria/exportaciones/{e.ExportacionId:D}/archivo"
                : null,
            e.SolicitadoEnUtc,
            e.CompletadoEnUtc);
}

/// <summary>Solicita la exportación asíncrona de uso de fondos o registro de decisiones (RF-36, HU-36.1).</summary>
public sealed record SolicitarExportacionAuditoriaCommand(
    ActorSolicitudComunicaciones Actor,
    string? Tipo,
    string? ProgramaId,
    string? Formato) : IRequest<ExportacionAuditoriaDto>;

public sealed class SolicitarExportacionAuditoriaHandler : IRequestHandler<SolicitarExportacionAuditoriaCommand, ExportacionAuditoriaDto>
{
    private readonly IProyeccionAuditoriaFondos _fondos;
    private readonly IConsultaAuditoriaDecisiones _decisiones;
    private readonly IRepositorioExportacionesAuditoria _exportaciones;
    private readonly IColaExportacionesAuditoria _cola;
    private readonly IRelojNegocio _reloj;

    public SolicitarExportacionAuditoriaHandler(
        IProyeccionAuditoriaFondos fondos,
        IConsultaAuditoriaDecisiones decisiones,
        IRepositorioExportacionesAuditoria exportaciones,
        IColaExportacionesAuditoria cola,
        IRelojNegocio reloj)
    {
        _fondos = fondos;
        _decisiones = decisiones;
        _exportaciones = exportaciones;
        _cola = cola;
        _reloj = reloj;
    }

    public async Task<ExportacionAuditoriaDto> Handle(
        SolicitarExportacionAuditoriaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionAuditoria.ExigirDireccion(request.Actor);

        var tipo = FormateadorExportacionAuditoria.ParsearTipo(request.Tipo);
        var formato = FormateadorExportacionAuditoria.ParsearFormato(request.Formato);

        Guid? programaId = null;
        if (!string.IsNullOrWhiteSpace(request.ProgramaId))
        {
            if (!Guid.TryParse(request.ProgramaId.Trim(), out var parsed) || parsed == Guid.Empty)
            {
                throw new ExcepcionDeDominio(MensajesAuditoria.ProgramaNoExiste, "PROGRAMA_NO_ENCONTRADO");
            }

            if (!await _fondos.ExisteProgramaAsync(parsed, cancellationToken))
            {
                throw new ExcepcionDeDominio(MensajesAuditoria.ProgramaNoExiste, "PROGRAMA_NO_ENCONTRADO");
            }

            programaId = parsed;
        }

        if (tipo == TipoExportacionAuditoria.REGISTRO_DECISIONES
            && !await _decisiones.ExistenDecisionesAsync(programaId, cancellationToken))
        {
            throw new ExcepcionDeDominio(MensajesAuditoria.SinDecisiones, "SIN_DECISIONES_PARA_EXPORTAR");
        }

        var exportacion = new ExportacionAuditoria(
            Guid.NewGuid(),
            tipo,
            programaId,
            formato,
            EstadoExportacionAuditoria.PREPARANDO,
            MensajesAuditoria.ExportacionEnCurso,
            NombreArchivo: null,
            ContentType: null,
            TamanoBytes: null,
            request.Actor.UsuarioId,
            _reloj.AhoraUtc,
            CompletadoEnUtc: null);

        await _exportaciones.GuardarExportacionAsync(exportacion, cancellationToken);
        await _cola.EncolarAsync(exportacion.ExportacionId, cancellationToken);

        return ExportacionAuditoriaMapeo.ADto(exportacion);
    }
}

/// <summary>Genera en segundo plano el archivo de auditoría sanitizado (HU-36.1 Esc. 1, 2, 3, 4, 6 y 9).</summary>
public sealed record GenerarExportacionAuditoriaCommand(Guid ExportacionId) : IRequest<Unit>;

public sealed class GenerarExportacionAuditoriaHandler : IRequestHandler<GenerarExportacionAuditoriaCommand, Unit>
{
    private readonly IProyeccionAuditoriaFondos _fondos;
    private readonly IConsultaAuditoriaDecisiones _decisiones;
    private readonly IRepositorioExportacionesAuditoria _exportaciones;
    private readonly IAlmacenamientoExportacionAuditoria _almacenamiento;
    private readonly IRelojNegocio _reloj;

    public GenerarExportacionAuditoriaHandler(
        IProyeccionAuditoriaFondos fondos,
        IConsultaAuditoriaDecisiones decisiones,
        IRepositorioExportacionesAuditoria exportaciones,
        IAlmacenamientoExportacionAuditoria almacenamiento,
        IRelojNegocio reloj)
    {
        _fondos = fondos;
        _decisiones = decisiones;
        _exportaciones = exportaciones;
        _almacenamiento = almacenamiento;
        _reloj = reloj;
    }

    public async Task<Unit> Handle(GenerarExportacionAuditoriaCommand request, CancellationToken cancellationToken)
    {
        var exportacion = await _exportaciones.ObtenerExportacionAsync(request.ExportacionId, cancellationToken);
        if (exportacion is null || exportacion.Estado != EstadoExportacionAuditoria.PREPARANDO)
        {
            return Unit.Value;
        }

        try
        {
            var ahora = _reloj.AhoraUtc;
            ExportacionAuditoriaContenido contenido;

            if (exportacion.Tipo == TipoExportacionAuditoria.USO_FONDOS)
            {
                IReadOnlyList<Guid> programasIds = exportacion.ProgramaId.HasValue
                    ? [exportacion.ProgramaId.Value]
                    : await _fondos.ListarProgramasConocidosAsync(cancellationToken);

                var entradas = new List<(ResultadoEstadoFinanciero Estado, IReadOnlyList<DesembolsoAuditoriaEntrada> Desembolsos)>(programasIds.Count);
                foreach (var pid in programasIds)
                {
                    var hechos = await _fondos.CargarHechosProgramaAsync(pid, cancellationToken);
                    var estadoFinanciero = CalculadoraEstadoFinanciero.Calcular(hechos);

                    var pagoIds = hechos.Pagos.Select(p => p.PagoId).Distinct().ToList();
                    var metodosPorPago = pagoIds.Count > 0
                        ? await _decisiones.ObtenerMetodosPorPagoAsync(pagoIds, cancellationToken)
                        : new Dictionary<Guid, string>();

                    var desembolsos = hechos.Pagos
                        .Select(p => new DesembolsoAuditoriaEntrada(
                            pid,
                            p.BecaId,
                            p.DesembolsoId,
                            p.PagoId,
                            p.FechaPago,
                            p.Monto,
                            p.Moneda,
                            metodosPorPago.TryGetValue(p.PagoId, out var metodo) ? metodo : null,
                            p.Destinatario,
                            ResolverEstadoPago(p),
                            p.CodigoPeriodo))
                        .ToList();

                    entradas.Add((estadoFinanciero, desembolsos));
                }

                contenido = SanitizadorAuditoria.ConstruirUsoFondos(exportacion.ProgramaId, entradas, ahora);
            }
            else
            {
                var decisiones = await _decisiones.ConsultarDecisionesAsync(exportacion.ProgramaId, cancellationToken);
                contenido = SanitizadorAuditoria.ConstruirRegistroDecisiones(exportacion.ProgramaId, decisiones, ahora);
            }

            var archivo = FormateadorExportacionAuditoria.Formatear(contenido, exportacion.Formato);
            var alcance = exportacion.ProgramaId?.ToString("N") ?? "todos";
            var tipoSlug = exportacion.Tipo == TipoExportacionAuditoria.USO_FONDOS ? "uso-fondos" : "decisiones";
            var marcaTiempo = ahora.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var nombreArchivo = $"auditoria-{tipoSlug}-{alcance}-{marcaTiempo}.{archivo.Extension}";

            await _almacenamiento.GuardarArchivoAsync(
                new ArchivoExportacionAuditoria(
                    exportacion.ExportacionId,
                    nombreArchivo,
                    archivo.ContentType,
                    archivo.Contenido),
                cancellationToken);

            var lista = exportacion with
            {
                Estado = EstadoExportacionAuditoria.LISTO,
                MensajeEstado = MensajesAuditoria.ExportacionLista,
                NombreArchivo = nombreArchivo,
                ContentType = archivo.ContentType,
                TamanoBytes = archivo.Contenido.LongLength,
                CompletadoEnUtc = ahora
            };

            await _exportaciones.GuardarExportacionAsync(lista, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var fallida = exportacion with
            {
                Estado = EstadoExportacionAuditoria.FALLIDO,
                MensajeEstado = MensajesAuditoria.ExportacionFallida,
                NombreArchivo = null,
                ContentType = null,
                TamanoBytes = null,
                CompletadoEnUtc = _reloj.AhoraUtc
            };

            try
            {
                await _exportaciones.GuardarExportacionAsync(fallida, cancellationToken);
            }
            catch
            {
                // Si no se pudo persistir el estado fallido, no entregar archivo incompleto ni propagar error no controlado.
            }
        }

        return Unit.Value;
    }

    private static string ResolverEstadoPago(HechoPagoFinanciero pago)
    {
        if (!string.IsNullOrWhiteSpace(pago.Incidencia))
        {
            return pago.Incidencia.Trim().ToUpperInvariant();
        }

        return pago.Confirmado ? "CONFIRMADO" : "PENDIENTE";
    }
}

/// <summary>Consulta el estado de una exportación de auditoría (solo Dirección).</summary>
public sealed record ConsultarExportacionAuditoriaQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ExportacionId) : IRequest<ExportacionAuditoriaDto>;

public sealed class ConsultarExportacionAuditoriaHandler : IRequestHandler<ConsultarExportacionAuditoriaQuery, ExportacionAuditoriaDto>
{
    private readonly IRepositorioExportacionesAuditoria _exportaciones;

    public ConsultarExportacionAuditoriaHandler(IRepositorioExportacionesAuditoria exportaciones)
    {
        _exportaciones = exportaciones;
    }

    public async Task<ExportacionAuditoriaDto> Handle(
        ConsultarExportacionAuditoriaQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionAuditoria.ExigirDireccion(request.Actor);

        var exportacion = await _exportaciones.ObtenerExportacionAsync(request.ExportacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio("La exportación solicitada no existe.", "EXPORTACION_NO_ENCONTRADA");

        return ExportacionAuditoriaMapeo.ADto(exportacion);
    }
}

/// <summary>Descarga el archivo generado de una exportación de auditoría lista (solo Dirección).</summary>
public sealed record DescargarArchivoExportacionAuditoriaQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ExportacionId) : IRequest<ArchivoDescargaAuditoriaDto>;

public sealed class DescargarArchivoExportacionAuditoriaHandler : IRequestHandler<DescargarArchivoExportacionAuditoriaQuery, ArchivoDescargaAuditoriaDto>
{
    private readonly IRepositorioExportacionesAuditoria _exportaciones;
    private readonly IAlmacenamientoExportacionAuditoria _almacenamiento;

    public DescargarArchivoExportacionAuditoriaHandler(
        IRepositorioExportacionesAuditoria exportaciones,
        IAlmacenamientoExportacionAuditoria almacenamiento)
    {
        _exportaciones = exportaciones;
        _almacenamiento = almacenamiento;
    }

    public async Task<ArchivoDescargaAuditoriaDto> Handle(
        DescargarArchivoExportacionAuditoriaQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionAuditoria.ExigirDireccion(request.Actor);

        var exportacion = await _exportaciones.ObtenerExportacionAsync(request.ExportacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio("La exportación solicitada no existe.", "EXPORTACION_NO_ENCONTRADA");

        if (exportacion.Estado == EstadoExportacionAuditoria.PREPARANDO)
        {
            throw new ExcepcionDeDominio(MensajesAuditoria.ExportacionEnCurso, "EXPORTACION_NO_LISTA");
        }

        if (exportacion.Estado == EstadoExportacionAuditoria.FALLIDO)
        {
            throw new ExcepcionDeDominio(MensajesAuditoria.ExportacionFallida, "EXPORTACION_FALLIDA");
        }

        var archivo = await _almacenamiento.ObtenerArchivoAsync(request.ExportacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El archivo de exportación no está disponible.", "EXPORTACION_NO_ENCONTRADA");

        return new ArchivoDescargaAuditoriaDto(archivo.NombreArchivo, archivo.ContentType, archivo.Contenido);
    }
}
