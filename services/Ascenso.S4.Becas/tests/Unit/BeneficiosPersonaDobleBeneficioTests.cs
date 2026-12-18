using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas de dominio de <see cref="BeneficiosPersona.ReflejarEstadoBeca"/>: una beca revocada deja de contar para la
/// regla de no doble beneficio (HU-16.1, S6, HU-22.1; cambio excluir-beca-revocada-del-doble-beneficio).
/// </summary>
public sealed class BeneficiosPersonaDobleBeneficioTests
{
    private static readonly Guid ProgramaSalud = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ProgramaIngenieria = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ProgramaArte = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly CodigoPeriodo Periodo = new("2026-2");

    private static BeneficioVigente Beneficio(Guid becaId, Guid programaId, Alcance alcance, decimal monto) =>
        new(Guid.NewGuid(), becaId, Guid.NewGuid(), programaId, alcance, Periodo, new Dinero(monto, "USD"), true);

    private static BeneficioVigente NuevaAceptacion(Guid programaId, Alcance alcance, decimal monto) =>
        Beneficio(Guid.NewGuid(), programaId, alcance, monto);

    [Fact]
    public void ReflejarEstadoBeca_Revocada_DejaDeContarYSubeLaVersionUnaVez()
    {
        var becaId = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(), Guid.NewGuid(), [Beneficio(becaId, ProgramaSalud, Alcance.Completo, 1000m)]);

        persona.ReflejarEstadoBeca(becaId, EstadoBeca.Revocada);

        Assert.False(Assert.Single(persona.Beneficios).CuentaComoActiva);
        Assert.Equal(1, persona.Version);
    }

    [Fact]
    public void ReflejarEstadoBeca_RepetirRevocada_EsIdempotenteYNoCambiaLaVersion()
    {
        var becaId = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(), Guid.NewGuid(), [Beneficio(becaId, ProgramaSalud, Alcance.Completo, 1000m)]);

        persona.ReflejarEstadoBeca(becaId, EstadoBeca.Revocada);
        persona.ReflejarEstadoBeca(becaId, EstadoBeca.Revocada);

        Assert.Equal(1, persona.Version);
    }

    [Fact]
    public void ReflejarEstadoBeca_Suspendida_SigueContandoComoActiva()
    {
        var becaId = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(), Guid.NewGuid(), [Beneficio(becaId, ProgramaSalud, Alcance.Completo, 1000m)]);

        persona.ReflejarEstadoBeca(becaId, EstadoBeca.Suspendida);

        Assert.True(Assert.Single(persona.Beneficios).CuentaComoActiva);
        Assert.Equal(0, persona.Version);
    }

    [Fact]
    public void ReflejarEstadoBeca_BecaAjenaALaPersona_NoAlteraNada()
    {
        var persona = new BeneficiosPersona(
            Guid.NewGuid(), Guid.NewGuid(), [Beneficio(Guid.NewGuid(), ProgramaSalud, Alcance.Completo, 1000m)]);

        persona.ReflejarEstadoBeca(Guid.NewGuid(), EstadoBeca.Revocada);

        Assert.True(Assert.Single(persona.Beneficios).CuentaComoActiva);
        Assert.Equal(0, persona.Version);
    }

    [Fact]
    public void Escenario_UnaBecaRevocadaNoBloqueaLaAceptacionDeOtroProgramaCompleto()
    {
        var becaSalud = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(), Guid.NewGuid(), [Beneficio(becaSalud, ProgramaSalud, Alcance.Completo, 1000m)]);

        persona.ReflejarEstadoBeca(becaSalud, EstadoBeca.Revocada);
        persona.RegistrarAceptacion(
            NuevaAceptacion(ProgramaIngenieria, Alcance.Completo, 1200m), new Dinero(3000m, "USD"));

        Assert.Equal(2, persona.Beneficios.Count);
    }

    [Fact]
    public void Escenario_ElMontoDeUnaBecaRevocadaNoSumaParaElTopeDeMatriculaDelPeriodo()
    {
        var becaArte = Guid.NewGuid();
        var persona = new BeneficiosPersona(
            Guid.NewGuid(), Guid.NewGuid(), [Beneficio(becaArte, ProgramaArte, Alcance.Parcial, 1500m)]);
        var tope = new Dinero(2000m, "USD");

        // Antes de revocar, 1500 + 1200 superaría el tope de 2000.
        Assert.Throws<ExcepcionDeDominio>(
            () => persona.RegistrarAceptacion(NuevaAceptacion(ProgramaIngenieria, Alcance.Completo, 1200m), tope));

        persona.ReflejarEstadoBeca(becaArte, EstadoBeca.Revocada);
        persona.RegistrarAceptacion(NuevaAceptacion(ProgramaIngenieria, Alcance.Completo, 1200m), tope);

        Assert.Equal(2, persona.Beneficios.Count);
    }
}
