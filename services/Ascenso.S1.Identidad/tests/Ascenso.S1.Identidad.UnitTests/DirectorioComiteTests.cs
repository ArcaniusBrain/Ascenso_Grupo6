using Ascenso.S1.Identidad.Application.CasosDeUso.Usuarios;
using Ascenso.S1.Identidad.Domain.Agregados;
using Ascenso.S1.Identidad.Domain.Servicios;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S1.Identidad.UnitTests;

public sealed class DirectorioComiteTests
{
    [Fact]
    public async Task HU06_1_E1_E6_E7_SoloEvaluadoresActivosConPermisoYProgramaDelCoordinador()
    {
        var programa = Guid.NewGuid();
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var coordinador = TipoUsuario.Crear("Coordinador", []);
        var interno = TipoUsuario.Crear("Evaluador", [CatalogoPermisos.EvaluacionesPuntuar]);
        var externo = TipoUsuario.Crear("COMITE", [CatalogoPermisos.EvaluacionesPuntuar]);
        var finanzas = TipoUsuario.Crear("Finanzas", []);
        tipos.Items.AddRange([coordinador, interno, externo, finanzas]);
        Usuario Crear(string nombre, TipoUsuario tipo)
        {
            var cuenta = Usuario.Crear(new Cedula($"V-{15223344 + usuarios.Items.Count}"), nombre,
                new Contacto($"{nombre}@ascenso.org", "+584149998877"), [tipo.Id],
                programasAsignados: [programa], esEvaluadorExterno: tipo == externo);
            usuarios.Items.Add(cuenta);
            return cuenta;
        }

        var carlos = Crear("Carlos", coordinador);
        Crear("Ana", interno);
        Crear("Luis", externo);
        Crear("Pablo", finanzas);
        Crear("Elena", interno).Desactivar();

        var handler = new DirectorioComiteHandler(usuarios, tipos);
        var consulta = new DirectorioComiteQuery(carlos.Id, programa);
        var resultado = await handler.Handle(consulta, default);
        Assert.NotNull(resultado);
        Assert.Equal(new[] { "Ana", "Luis" }, resultado.Evaluadores.Select(e => e.Nombre));
        Assert.Null(await handler.Handle(consulta with { ProgramaId = Guid.NewGuid() }, default));
        Assert.Null(await handler.Handle(consulta with { ActorId = Guid.NewGuid() }, default));
        Assert.Null(await handler.Handle(consulta with { ActorId = usuarios.Items[1].Id }, default));
    }
}
