using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;

public sealed record AsociarDonanteAProgramaCommand(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId,
    Guid DonanteId) : IRequest<ProgramaDetalleDto>;

public sealed class AsociarDonanteAProgramaHandler
    : IRequestHandler<AsociarDonanteAProgramaCommand, ProgramaDetalleDto>
{
    public const string MensajeSinDonantes = "No hay donantes registrados. Registra uno primero.";

    private readonly IProgramaRepository _programaRepo;
    private readonly IConsultorDonantesYAportes _consultorDonantes;
    private readonly IUniversidadAliadaRepository _universidadRepo;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public AsociarDonanteAProgramaHandler(
        IProgramaRepository programaRepo,
        IConsultorDonantesYAportes consultorDonantes,
        IUniversidadAliadaRepository universidadRepo,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj)
    {
        _programaRepo = programaRepo;
        _consultorDonantes = consultorDonantes;
        _universidadRepo = universidadRepo;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ProgramaDetalleDto> Handle(
        AsociarDonanteAProgramaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionPrograma(request.Actor, request.ProgramaId);

        if (!await _consultorDonantes.ExistenDonantesRegistradosAsync(cancellationToken))
        {
            throw new ExcepcionDeDominio(MensajeSinDonantes, "SIN_DONANTES_REGISTRADOS");
        }

        var donante = await _consultorDonantes.ObtenerDonanteAsync(request.DonanteId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El donante indicado no está registrado.", "DONANTE_NO_ENCONTRADO");

        var programa = await _programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        programa.AsociarDonante(donante.Id, _reloj.AhoraUtc);
        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return await ConsultarProgramaDetalleHandler.ConstruirDetalleAsync(
            programa,
            _consultorDonantes,
            _universidadRepo,
            cancellationToken);
    }
}

public sealed record ConfigurarElegibilidadProgramaCommand(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId,
    IReadOnlyList<RestriccionUniversidadInput>? Restricciones) : IRequest<ProgramaDetalleDto>;

public sealed class ConfigurarElegibilidadProgramaHandler
    : IRequestHandler<ConfigurarElegibilidadProgramaCommand, ProgramaDetalleDto>
{
    public const string MensajeSinUniversidades = "No hay universidades aliadas registradas.";

    private readonly IProgramaRepository _programaRepo;
    private readonly IUniversidadAliadaRepository _universidadRepo;
    private readonly IConsultorDonantesYAportes _consultorDonantes;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;

    public ConfigurarElegibilidadProgramaHandler(
        IProgramaRepository programaRepo,
        IUniversidadAliadaRepository universidadRepo,
        IConsultorDonantesYAportes consultorDonantes,
        IUnidadTrabajoCatalogo unidadTrabajo)
    {
        _programaRepo = programaRepo;
        _universidadRepo = universidadRepo;
        _consultorDonantes = consultorDonantes;
        _unidadTrabajo = unidadTrabajo;
    }

    public async Task<ProgramaDetalleDto> Handle(
        ConfigurarElegibilidadProgramaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionPrograma(request.Actor, request.ProgramaId);

        var programa = await _programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var entradas = request.Restricciones ?? [];
        var listaValidada = new List<(Guid UniversidadId, string NombreUniversidad, string? CarreraNombre)>();

        if (entradas.Count > 0)
        {
            var todasUniversidades = await _universidadRepo.ListarTodasAsync(cancellationToken);
            if (todasUniversidades.Count == 0)
            {
                throw new ExcepcionDeDominio(MensajeSinUniversidades, "SIN_UNIVERSIDADES_ALIADAS");
            }

            foreach (var item in entradas)
            {
                var universidad = await _universidadRepo.ObtenerPorIdAsync(item.UniversidadId, cancellationToken)
                    ?? throw new ExcepcionDeDominio(
                        "La universidad aliada indicada no está registrada.",
                        "UNIVERSIDAD_NO_ENCONTRADA");

                var carrerasSolicitadas = (item.Carreras ?? [])
                    .Select(c => (c ?? string.Empty).Trim())
                    .Where(c => c.Length > 0)
                    .ToArray();

                if (carrerasSolicitadas.Length == 0)
                {
                    listaValidada.Add((universidad.Id, universidad.Nombre, null));
                    continue;
                }

                foreach (var carreraSolicitada in carrerasSolicitadas)
                {
                    var clave = UniversidadAliada.NormalizarClaveTexto(carreraSolicitada);
                    var carreraRegistrada = universidad.Carreras.FirstOrDefault(c => c.NombreNormalizado == clave);
                    if (carreraRegistrada is null)
                    {
                        throw new ExcepcionDeDominio(
                            $"La carrera '{carreraSolicitada}' no está registrada como elegible en {universidad.Nombre}.",
                            "CARRERA_NO_ELEGIBLE");
                    }

                    listaValidada.Add((universidad.Id, universidad.Nombre, carreraRegistrada.Nombre));
                }
            }
        }

        programa.ReemplazarRestricciones(listaValidada);
        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return await ConsultarProgramaDetalleHandler.ConstruirDetalleAsync(
            programa,
            _consultorDonantes,
            _universidadRepo,
            cancellationToken);
    }
}
