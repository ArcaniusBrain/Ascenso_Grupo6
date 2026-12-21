using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Bandeja de suspensiones del coordinador (HU-21.3 paso 6, mostrar-gestion-estado-beca D7): el handler solo autoriza,
/// pasa los programas coordinados y el día de UTC-4 del reloj, y devuelve lo que lee el puerto.
/// </summary>
public sealed class ListarSuspensionesVigentesHandlerTests
{
    private static readonly Guid CoordinadorId = Guid.NewGuid();

    [Fact]
    public async Task CoordinadorConProgramas_RecibeLaListaDelPuerto()
    {
        var fila = new SuspensionVigenteProgramaDto(
            Guid.NewGuid(), FabricaBecasPrueba.ProgramaIngenieria, "Becas Ingeniería", Guid.NewGuid(), "Pedro Pérez",
            "V-10000002", Guid.NewGuid(), "Constancia de matrícula pendiente", "Entregar la constancia de matrícula",
            new DateOnly(2026, 11, 15), false, FabricaBecasPrueba.Ahora, true, null);
        var consulta = new ConsultaSuspensionesEnMemoria([fila]);
        var handler = new ListarSuspensionesVigentesHandler(consulta, new RelojFijo(FabricaBecasPrueba.Ahora));

        var lista = await handler.Handle(
            new ListarSuspensionesVigentesQuery(new ActorActual(CoordinadorId, "COORDINADOR", [FabricaBecasPrueba.ProgramaIngenieria])),
            CancellationToken.None);

        Assert.Equal(fila, Assert.Single(lista));
        Assert.Equal([FabricaBecasPrueba.ProgramaIngenieria], consulta.ProgramasConsultados);
    }

    [Fact]
    public async Task HU21_3_E5_PasaElDiaDeUtcMenos4DelReloj()
    {
        // 23:00 del 14/11/2026 en UTC-4 ya es 15/11/2026 en UTC: el día que cuenta es el 14.
        var reloj = new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 14, 23));
        var consulta = new ConsultaSuspensionesEnMemoria([]);
        var handler = new ListarSuspensionesVigentesHandler(consulta, reloj);

        await handler.Handle(
            new ListarSuspensionesVigentesQuery(new ActorActual(CoordinadorId, "COORDINADOR", [FabricaBecasPrueba.ProgramaIngenieria])),
            CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 11, 14), consulta.HoyConsultado);
    }

    public static TheoryData<string, bool> ActoresSinProgramasCoordinados => new()
    {
        { "BECARIO", true },
        { "FINANZAS", true },
        { "DIRECCION", true },
        { "COORDINADOR", false }
    };

    [Theory]
    [MemberData(nameof(ActoresSinProgramasCoordinados))]
    public async Task SinFuncionDeCoordinacionConProgramas_RecibeAccesoDenegado(string rol, bool conProgramas)
    {
        var consulta = new ConsultaSuspensionesEnMemoria([]);
        var handler = new ListarSuspensionesVigentesHandler(consulta, new RelojFijo(FabricaBecasPrueba.Ahora));
        var actor = new ActorActual(Guid.NewGuid(), rol, conProgramas ? [FabricaBecasPrueba.ProgramaIngenieria] : []);

        var error = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ListarSuspensionesVigentesQuery(actor), CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_BECA", error.Codigo);
        Assert.Null(consulta.ProgramasConsultados);
    }

    [Fact]
    public async Task SinActor_NoAutenticado()
    {
        var handler = new ListarSuspensionesVigentesHandler(new ConsultaSuspensionesEnMemoria([]), new RelojFijo(FabricaBecasPrueba.Ahora));

        var error = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ListarSuspensionesVigentesQuery(null), CancellationToken.None));

        Assert.Equal("NO_AUTENTICADO", error.Codigo);
    }

    private sealed class ConsultaSuspensionesEnMemoria(IReadOnlyList<SuspensionVigenteProgramaDto> filas) : IConsultaSuspensionesBeca
    {
        public IReadOnlyCollection<Guid>? ProgramasConsultados { get; private set; }
        public DateOnly? HoyConsultado { get; private set; }

        public Task<IReadOnlyList<SuspensionVigenteProgramaDto>> ListarSuspensionesVigentesAsync(
            IReadOnlyCollection<Guid> programas,
            DateOnly hoyCaracas,
            CancellationToken ct = default)
        {
            ProgramasConsultados = programas;
            HoyConsultado = hoyCaracas;
            return Task.FromResult(filas);
        }
    }
}
