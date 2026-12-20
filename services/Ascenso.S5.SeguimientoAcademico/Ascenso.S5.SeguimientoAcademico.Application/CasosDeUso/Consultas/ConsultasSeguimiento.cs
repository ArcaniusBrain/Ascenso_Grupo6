using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;

/// <summary>Beca ofrecida para entregar o registrar el reporte académico.</summary>
public sealed record BecaSeguimientoDto(
    Guid BecaId,
    Guid ProgramaId,
    string CodigoPeriodo,
    string? NombreBecario,
    string? CodigoEstudiante = null);

/// <summary>Reporte académico de una beca (lectura).</summary>
public sealed record ReporteAcademicoDto(
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    decimal Promedio,
    int MateriasAprobadas,
    int MateriasReprobadas,
    string EstadoMatricula,
    string EstadoMatriculaClasificado,
    string Origen,
    string OrigenDescripcion,
    Guid AutorId,
    DateTimeOffset EntregadoUtc,
    bool Tardio);

/// <summary>Alerta de entrega tardía para el coordinador (HU-24.1 E3).</summary>
public sealed record AlertaEntregaTardiaDto(
    Guid ReporteId,
    Guid BecaId,
    Guid ProgramaId,
    string CodigoPeriodo,
    string NombreBecario,
    DateTimeOffset EntregadoUtc,
    string Mensaje);

/// <summary>Periodos académicos registrados (HU-24.1 FA-3: no se ofrecen periodos no registrados).</summary>
public sealed record ListarPeriodosQuery(ActorActual? Actor) : IRequest<IReadOnlyList<string>>;

public sealed class ListarPeriodosHandler(IConsultaPeriodosRegistrados periodos)
    : IRequestHandler<ListarPeriodosQuery, IReadOnlyList<string>>
{
    public Task<IReadOnlyList<string>> Handle(ListarPeriodosQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ValidarAutenticado(request.Actor);
        return periodos.ListarAsync(cancellationToken);
    }
}

/// <summary>Becas del becario autenticado: solo las propias (HU-24.1 E4, FA-4).</summary>
public sealed record ListarMisBecasQuery(ActorActual? Actor) : IRequest<IReadOnlyList<BecaSeguimientoDto>>;

public sealed class ListarMisBecasHandler(IConsultaBecasSeguimiento becas)
    : IRequestHandler<ListarMisBecasQuery, IReadOnlyList<BecaSeguimientoDto>>
{
    public async Task<IReadOnlyList<BecaSeguimientoDto>> Handle(ListarMisBecasQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ExigirRol(request.Actor, PoliticaAutorizacionSeguimiento.RolBecario);

        var propias = await becas.ListarPorPropietarioAsync(request.Actor!.UsuarioId, cancellationToken);
        return propias.Select(b => new BecaSeguimientoDto(b.BecaId, b.ProgramaId, b.CodigoPeriodo, null)).ToList();
    }
}

/// <summary>Becarios de la universidad del enlace: solo los de su universidad (HU-24.2 E3, FA-3).</summary>
public sealed record ListarBecariosUniversidadQuery(ActorActual? Actor) : IRequest<IReadOnlyList<BecaSeguimientoDto>>;

public sealed class ListarBecariosUniversidadHandler(
    IConsultaBecasSeguimiento becas,
    IConsultaPersonas personas,
    ICodigosEstudiante codigos)
    : IRequestHandler<ListarBecariosUniversidadQuery, IReadOnlyList<BecaSeguimientoDto>>
{
    public async Task<IReadOnlyList<BecaSeguimientoDto>> Handle(ListarBecariosUniversidadQuery request, CancellationToken cancellationToken)
    {
        var universidadId = PoliticaAutorizacionSeguimiento.ExigirUniversidadDelEnlace(request.Actor);

        var deLaUniversidad = await becas.ListarPorUniversidadAsync(universidadId, cancellationToken);
        var nombres = await personas.ObtenerNombresAsync(
            deLaUniversidad.Select(b => b.PostulanteId).Distinct().ToList(),
            cancellationToken);
        var codigosEstudiante = await codigos.ListarPorUniversidadAsync(universidadId, cancellationToken);

        return deLaUniversidad
            .Select(b => new BecaSeguimientoDto(
                b.BecaId,
                b.ProgramaId,
                b.CodigoPeriodo,
                nombres.TryGetValue(b.PostulanteId, out var nombre) ? nombre : null,
                codigosEstudiante.TryGetValue(b.PostulanteId, out var codigo) ? codigo : null))
            .ToList();
    }
}

/// <summary>Reportes de una beca: becario dueño, enlace de su universidad o coordinador del programa.</summary>
public sealed record ListarReportesBecaQuery(ActorActual? Actor, Guid BecaId) : IRequest<IReadOnlyList<ReporteAcademicoDto>>;

public sealed class ListarReportesBecaHandler(
    IConsultaBecasSeguimiento becas,
    IReporteAcademicoRepository reportes,
    IConsultaUniversidades universidades)
    : IRequestHandler<ListarReportesBecaQuery, IReadOnlyList<ReporteAcademicoDto>>
{
    public const string DescripcionOrigenBecario = "Becario";

    public async Task<IReadOnlyList<ReporteAcademicoDto>> Handle(ListarReportesBecaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ValidarAutenticado(request.Actor);
        var beca = await becas.ObtenerAsync(request.BecaId, cancellationToken)
            ?? throw PoliticaAutorizacionSeguimiento.BecaNoEncontrada();
        PoliticaAutorizacionSeguimiento.ExigirLecturaDeBeca(request.Actor, beca);

        var lista = await reportes.ListarPorBecaAsync(beca.BecaId, cancellationToken);
        var nombresUniversidad = await universidades.ObtenerNombresAsync(
            lista.Where(r => r.UniversidadOrigenId is not null).Select(r => r.UniversidadOrigenId!.Value).Distinct().ToList(),
            cancellationToken);

        return lista
            .OrderBy(r => r.EntregadoUtc)
            .Select(r => new ReporteAcademicoDto(
                r.Id,
                r.BecaId,
                r.Periodo.Valor,
                r.Promedio.Valor,
                r.MateriasAprobadas,
                r.MateriasReprobadas,
                r.Matricula.TextoOriginal,
                r.Matricula.Clasificacion.ToString(),
                r.Origen.ToString(),
                DescribirOrigen(r, nombresUniversidad),
                r.AutorId,
                r.EntregadoUtc,
                r.Tardio))
            .ToList();
    }

    /// <summary>
    /// El reporte de la universidad muestra su nombre (HU-24.2 E1) y, si llegó por API, que vino por la integración
    /// (HU-24.3 E1).
    /// </summary>
    private static string DescribirOrigen(ReporteAcademico reporte, IReadOnlyDictionary<Guid, string> nombresUniversidad) =>
        reporte.UniversidadOrigenId is { } universidad && nombresUniversidad.TryGetValue(universidad, out var nombre)
            ? reporte.Origen == OrigenReporte.API_UNIVERSIDAD ? $"{nombre} (integración)" : nombre
            : reporte.Origen == OrigenReporte.BECARIO ? DescripcionOrigenBecario : reporte.Origen.ToString();
}

/// <summary>Alertas de entrega tardía de los programas del coordinador (HU-24.1 E3; design.md §10).</summary>
public sealed record ListarAlertasEntregaTardiaQuery(ActorActual? Actor, Guid? ProgramaId, string? CodigoPeriodo)
    : IRequest<IReadOnlyList<AlertaEntregaTardiaDto>>;

public sealed class ListarAlertasEntregaTardiaHandler(IConsultaReportesSeguimiento consultaReportes, IConsultaPersonas personas)
    : IRequestHandler<ListarAlertasEntregaTardiaQuery, IReadOnlyList<AlertaEntregaTardiaDto>>
{
    /// <summary>Nombre mostrado si la persona todavía no está en la referencia local (pendiente de S3).</summary>
    public const string NombreDesconocido = "becario sin nombre registrado";

    public async Task<IReadOnlyList<AlertaEntregaTardiaDto>> Handle(
        ListarAlertasEntregaTardiaQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ExigirRol(request.Actor, PoliticaAutorizacionSeguimiento.RolCoordinador);
        var asignados = request.Actor!.ProgramasAsignados ?? [];

        IReadOnlyCollection<Guid> programas;
        if (request.ProgramaId is { } programaId && programaId != Guid.Empty)
        {
            PoliticaAutorizacionSeguimiento.ExigirCoordinadorDePrograma(request.Actor, programaId);
            programas = [programaId];
        }
        else
        {
            programas = asignados;
        }

        if (programas.Count == 0)
        {
            return [];
        }

        var periodo = string.IsNullOrWhiteSpace(request.CodigoPeriodo)
            ? null
            : new Ascenso.SharedKernel.ValueObjects.CodigoPeriodo(request.CodigoPeriodo).Valor;

        var tardios = await consultaReportes.ListarTardiosAsync(programas, periodo, cancellationToken);
        var nombres = await personas.ObtenerNombresAsync(
            tardios.Select(t => t.PostulanteId).Distinct().ToList(),
            cancellationToken);

        return tardios
            .OrderByDescending(t => t.EntregadoUtc)
            .Select(t =>
            {
                var nombre = nombres.TryGetValue(t.PostulanteId, out var n) ? n : NombreDesconocido;
                return new AlertaEntregaTardiaDto(
                    t.ReporteId,
                    t.BecaId,
                    t.ProgramaId,
                    t.CodigoPeriodo,
                    nombre,
                    t.EntregadoUtc,
                    MensajesSeguimiento.AlertaEntregaTardia(nombre, t.CodigoPeriodo));
            })
            .ToList();
    }
}
