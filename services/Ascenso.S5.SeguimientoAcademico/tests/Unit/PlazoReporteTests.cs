using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Reglas del agregado PlazoReporte (HU-24.1 Escenarios 5, 7 y 8; R20).</summary>
public sealed class PlazoReporteTests
{
    private static readonly Guid BecasIngenieria = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    [Fact]
    public void HU24_1_E7_RegistroDeLaFechaLimitePorElCoordinador()
    {
        var plazo = PlazoReporte.Registrar(Guid.NewGuid(), BecasIngenieria, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 20));

        Assert.Equal(BecasIngenieria, plazo.ProgramaId);
        Assert.Equal("2026-2", plazo.Periodo.Valor);
        Assert.Equal(new DateOnly(2027, 2, 20), plazo.FechaLimite.Fecha);
        Assert.Equal(0, plazo.Version);
    }

    [Fact]
    public void HU24_1_E5_EntregaALas2359DelDiaLimite_NoEstaVencida()
    {
        var plazo = Plazo20Feb();

        Assert.False(plazo.Vencido(Caracas(2027, 2, 20, 23, 59)));
    }

    [Fact]
    public void HU24_1_E8_EntregaALas0005DelDiaSiguiente_EstaVencida()
    {
        var plazo = Plazo20Feb();

        Assert.True(plazo.Vencido(Caracas(2027, 2, 21, 0, 5)));
    }

    [Fact]
    public void HU24_1_E1_EntregaAntesDelDiaLimite_NoEstaVencida()
    {
        Assert.False(Plazo20Feb().Vencido(Caracas(2027, 2, 15, 10, 0)));
    }

    [Fact]
    public void Vencido_ComparaEnUtcMenos4AunqueElMomentoLlegueEnUtc()
    {
        // 21/02/2027 03:30 UTC = 20/02/2027 23:30 UTC-4: todavía a tiempo.
        Assert.False(Plazo20Feb().Vencido(new DateTimeOffset(2027, 2, 21, 3, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Registrar_SinProgramaOSinFecha_Falla()
    {
        Assert.Throws<ExcepcionDeDominio>(() =>
            PlazoReporte.Registrar(Guid.NewGuid(), Guid.Empty, new CodigoPeriodo("2026-2"), new DateOnly(2027, 2, 20)));
        Assert.Throws<ExcepcionDeDominio>(() =>
            PlazoReporte.Registrar(Guid.NewGuid(), BecasIngenieria, new CodigoPeriodo("2026-2"), default));
    }

    internal static PlazoReporte Plazo20Feb(string periodo = "2026-2") =>
        PlazoReporte.Registrar(Guid.NewGuid(), BecasIngenieria, new CodigoPeriodo(periodo), new DateOnly(2027, 2, 20));

    internal static DateTimeOffset Caracas(int anio, int mes, int dia, int hora, int minuto) =>
        new(anio, mes, dia, hora, minuto, 0, TimeSpan.FromHours(-4));
}
