using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class PoliticaDobleBeneficioTests
{
    private static readonly Guid ProgramaIngenieriaId = Guid.Parse("11111111-1111-4111-8111-111111111201");
    private static readonly Guid ProgramaSaludId = Guid.Parse("11111111-1111-4111-8111-111111111202");
    private static readonly Guid BecaExistenteId = Guid.Parse("66666666-6666-4666-8666-666666666601");

    [Fact]
    public void HU01_2_Escenario1_Postulacion_Permitida_Sin_Becas_Activas_En_El_Periodo()
    {
        var programa = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId,
            "2026-2",
            AlcancePrograma.Completo,
            PermiteAcumulacion: false,
            MontoPeriodo: 2500m,
            Moneda: "USD");

        var resultado = PoliticaDobleBeneficio.Evaluar(
            programa,
            new ContextoBeneficiosPostulante([]),
            costoMatriculaVigente: 2500m);

        Assert.True(resultado.Permitido);
        Assert.Null(resultado.CodigoError);
        Assert.Null(resultado.CapaBloqueo);
    }

    [Theory]
    [InlineData(EstadoBeneficioVigente.Activa)]
    [InlineData(EstadoBeneficioVigente.Suspendida)]
    [InlineData(EstadoBeneficioVigente.Otorgada)]
    [InlineData(EstadoBeneficioVigente.Renovada)]
    public void HU01_2_Escenarios2_A_5_Bloqueo_Capa1_Por_Beca_Activa_Cuando_Programa_No_Permite_Acumulacion(
        EstadoBeneficioVigente estadoActivo)
    {
        var programa = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId,
            "2026-2",
            AlcancePrograma.Parcial,
            PermiteAcumulacion: false,
            MontoPeriodo: 500m,
            Moneda: "USD");

        var contexto = new ContextoBeneficiosPostulante(
        [
            new BeneficioExistente(
                BecaExistenteId,
                ProgramaSaludId,
                "2026-2",
                AlcancePrograma.Parcial,
                MontoPeriodo: 500m,
                Moneda: "USD",
                Estado: estadoActivo)
        ]);

        var resultado = PoliticaDobleBeneficio.Evaluar(programa, contexto, costoMatriculaVigente: 2500m);

        Assert.False(resultado.Permitido);
        Assert.Equal(PoliticaDobleBeneficio.CodigoCapa1NoAcumulable, resultado.CodigoError);
        Assert.Equal(1, resultado.CapaBloqueo);
        Assert.Equal(
            "Ya tienes una beca activa en el periodo 2026-2. Este programa no permite acumular becas.",
            resultado.Mensaje);
    }

    [Theory]
    [InlineData("2026-1", EstadoBeneficioVigente.Activa)]
    [InlineData("2026-2", EstadoBeneficioVigente.Concluida)]
    [InlineData("2026-2", EstadoBeneficioVigente.Revocada)]
    [InlineData("2026-2", EstadoBeneficioVigente.Inactiva)]
    public void HU01_2_Escenarios6_A_10_Beca_En_Otro_Periodo_O_En_Estado_No_Activo_No_Bloquea(
        string periodoBeca,
        EstadoBeneficioVigente estado)
    {
        var programa = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId,
            "2026-2",
            AlcancePrograma.Completo,
            PermiteAcumulacion: false,
            MontoPeriodo: 2500m,
            Moneda: "USD");

        var contexto = new ContextoBeneficiosPostulante(
        [
            new BeneficioExistente(
                BecaExistenteId,
                ProgramaSaludId,
                periodoBeca,
                AlcancePrograma.Completo,
                MontoPeriodo: 2500m,
                Moneda: "USD",
                Estado: estado)
        ]);

        var resultado = PoliticaDobleBeneficio.Evaluar(programa, contexto, costoMatriculaVigente: 2500m);

        Assert.True(resultado.Permitido);
        Assert.Null(resultado.CodigoError);
    }

    [Fact]
    public void HU01_2_Escenario11_Bloqueo_Capa2_Por_Dos_Becas_De_Programas_Completos_Aunque_Se_Declare_Acumulacion()
    {
        var programa = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId,
            "2026-2",
            AlcancePrograma.Completo,
            PermiteAcumulacion: true,
            MontoPeriodo: 1000m,
            Moneda: "USD");

        var contexto = new ContextoBeneficiosPostulante(
        [
            new BeneficioExistente(
                BecaExistenteId,
                ProgramaSaludId,
                "2026-2",
                AlcancePrograma.Completo,
                MontoPeriodo: 1000m,
                Moneda: "USD",
                Estado: EstadoBeneficioVigente.Activa)
        ]);

        var resultado = PoliticaDobleBeneficio.Evaluar(programa, contexto, costoMatriculaVigente: 5000m);

        Assert.False(resultado.Permitido);
        Assert.Equal(PoliticaDobleBeneficio.CodigoCapa2ProgramaCompleto, resultado.CodigoError);
        Assert.Equal(2, resultado.CapaBloqueo);
    }

    [Fact]
    public void HU01_2_Escenario12_Bloqueo_Capa3_Por_Superar_Costo_De_Matricula_Vigente_De_La_Universidad()
    {
        var programa = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId,
            "2026-2",
            AlcancePrograma.Parcial,
            PermiteAcumulacion: true,
            MontoPeriodo: 1000m,
            Moneda: "USD");

        var contexto = new ContextoBeneficiosPostulante(
        [
            new BeneficioExistente(
                BecaExistenteId,
                ProgramaSaludId,
                "2026-2",
                AlcancePrograma.Parcial,
                MontoPeriodo: 2000m,
                Moneda: "USD",
                Estado: EstadoBeneficioVigente.Activa)
        ]);

        var resultado = PoliticaDobleBeneficio.Evaluar(programa, contexto, costoMatriculaVigente: 2500m);

        Assert.False(resultado.Permitido);
        Assert.Equal(PoliticaDobleBeneficio.CodigoCapa3TopeMatricula, resultado.CodigoError);
        Assert.Equal(3, resultado.CapaBloqueo);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(500)]
    public void HU01_2_Escenario13_Acumulacion_Permitida_De_Programas_Parciales_Dentro_Del_Tope_De_Matricula(
        decimal montoNuevoPrograma)
    {
        var programa = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId,
            "2026-2",
            AlcancePrograma.Parcial,
            PermiteAcumulacion: true,
            MontoPeriodo: montoNuevoPrograma,
            Moneda: "USD");

        var contexto = new ContextoBeneficiosPostulante(
        [
            new BeneficioExistente(
                BecaExistenteId,
                ProgramaSaludId,
                "2026-2",
                AlcancePrograma.Parcial,
                MontoPeriodo: 2000m,
                Moneda: "USD",
                Estado: EstadoBeneficioVigente.Activa)
        ]);

        var resultado = PoliticaDobleBeneficio.Evaluar(programa, contexto, costoMatriculaVigente: 2500m);

        Assert.True(resultado.Permitido);
        Assert.Null(resultado.CodigoError);
        Assert.Null(resultado.CapaBloqueo);
    }

    [Fact]
    public void DetalleIncompletoConBecaActiva_Bloquea_Conservadoramente_En_Todos_Los_Casos()
    {
        var contextoIncompleto = new ContextoBeneficiosPostulante([], DetalleIncompletoConBecaActiva: true);

        var noAcumulable = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId, "2026-2", AlcancePrograma.Parcial, PermiteAcumulacion: false, 500m, "USD");
        var resNoAcumulable = PoliticaDobleBeneficio.Evaluar(noAcumulable, contextoIncompleto, 2500m);
        Assert.False(resNoAcumulable.Permitido);
        Assert.Equal(PoliticaDobleBeneficio.CodigoCapa1NoAcumulable, resNoAcumulable.CodigoError);
        Assert.Equal(
            "Ya tienes una beca activa en el periodo 2026-2. Este programa no permite acumular becas.",
            resNoAcumulable.Mensaje);

        var completo = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId, "2026-2", AlcancePrograma.Completo, PermiteAcumulacion: true, 500m, "USD");
        var resCompleto = PoliticaDobleBeneficio.Evaluar(completo, contextoIncompleto, 2500m);
        Assert.False(resCompleto.Permitido);
        Assert.Equal(PoliticaDobleBeneficio.CodigoCapa2ProgramaCompleto, resCompleto.CodigoError);

        var parcialAcumulable = new ProgramaDestinoEvaluacion(
            ProgramaIngenieriaId, "2026-2", AlcancePrograma.Parcial, PermiteAcumulacion: true, 500m, "USD");
        var resParcial = PoliticaDobleBeneficio.Evaluar(parcialAcumulable, contextoIncompleto, 2500m);
        Assert.False(resParcial.Permitido);
        Assert.Equal(PoliticaDobleBeneficio.CodigoDetalleIncompleto, resParcial.CodigoError);
    }
}
