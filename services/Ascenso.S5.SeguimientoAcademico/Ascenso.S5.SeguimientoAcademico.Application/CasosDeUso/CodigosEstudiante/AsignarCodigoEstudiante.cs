using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.CodigosEstudiante;

public sealed record CodigoEstudianteDto(Guid BecaId, string CodigoEstudiante);

/// <summary>
/// El enlace asigna o corrige el código de estudiante de un becario de su universidad (HU-24.3; decisión del usuario
/// del 19-dic-2026). La beca solo sirve para ubicar a la persona: el código vale para todas sus becas allí (DDD-23).
/// </summary>
public sealed record AsignarCodigoEstudianteCommand(ActorActual? Actor, Guid BecaId, string? CodigoEstudiante)
    : IRequest<CodigoEstudianteDto>;

public sealed class AsignarCodigoEstudianteHandler(
    IConsultaBecasSeguimiento becas,
    ICodigosEstudiante codigos,
    IUnidadTrabajoSeguimiento unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<AsignarCodigoEstudianteCommand, CodigoEstudianteDto>
{
    public async Task<CodigoEstudianteDto> Handle(AsignarCodigoEstudianteCommand request, CancellationToken cancellationToken)
    {
        var universidadId = PoliticaAutorizacionSeguimiento.ExigirUniversidadDelEnlace(request.Actor);
        var beca = await becas.ObtenerAsync(request.BecaId, cancellationToken);
        if (beca is null || !PoliticaAutorizacionSeguimiento.EsEnlaceDeLaUniversidad(request.Actor, beca))
        {
            throw PoliticaAutorizacionSeguimiento.BecaNoEncontrada();
        }

        var codigo = new CodigoEstudiante(request.CodigoEstudiante);
        var persona = await codigos.ObtenerPersonaAsync(universidadId, codigo.Normalizado, cancellationToken);
        if (persona is not null && persona != beca.PostulanteId)
        {
            throw new ExcepcionCodigoEnUso();
        }

        await codigos.AsignarAsync(
            universidadId, beca.PostulanteId, codigo, request.Actor!.UsuarioId, reloj.AhoraUtc, cancellationToken);
        await unidadTrabajo.ConfirmarAsync([], cancellationToken);

        return new CodigoEstudianteDto(beca.BecaId, codigo.Valor);
    }
}
