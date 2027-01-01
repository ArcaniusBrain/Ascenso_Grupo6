using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class ConsultasDominioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 15, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void HU_32_1_Escenario_1_CrearConsulta_AsociadaAPostulacionPropia_QuedaAbiertaConVersion1()
    {
        var mariaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var sujeto = SujetoOpcional.Crear(TipoSujetoConsulta.POSTULACION, postulacionId);

        var consulta = Consulta.Crear(
            mariaId,
            "POSTULANTE",
            programaId,
            "Duda sobre resultado",
            "¿Cuándo sabré el resultado?",
            sujeto,
            Ahora);

        Assert.NotEqual(Guid.Empty, consulta.Id);
        Assert.Equal(EstadoConsulta.ABIERTA, consulta.Estado);
        Assert.Equal(1, consulta.Version);
        Assert.Equal(mariaId, consulta.AutorUsuarioId);
        Assert.Equal(programaId, consulta.ProgramaId);
        Assert.Equal(sujeto, consulta.Sujeto);
        Assert.Equal(Ahora, consulta.CreadaEnUtc);
        Assert.Equal(Ahora, consulta.ActualizadaEnUtc);
        Assert.Null(consulta.CerradaEnUtc);

        var mensaje = Assert.Single(consulta.Mensajes);
        Assert.Equal("¿Cuándo sabré el resultado?", mensaje.Texto);
        Assert.Equal(mariaId, mensaje.AutorUsuarioId);
        Assert.Equal("POSTULANTE", mensaje.AutorRol);
        Assert.Equal(Ahora, mensaje.EnviadoEnUtc);
    }

    [Fact]
    public void HU_32_1_Escenario_8_R30_CrearConsulta_SobreBecaInactiva_QuedaAsociadaABeca()
    {
        var pedroId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var becaInactivaId = Guid.NewGuid();
        var sujeto = SujetoOpcional.Crear(TipoSujetoConsulta.BECA, becaInactivaId);

        var consulta = Consulta.Crear(
            pedroId,
            "BECARIO",
            programaId,
            "Reactivación de beca",
            "¿Qué datos me faltan para reactivar mi beca?",
            sujeto,
            Ahora);

        Assert.Equal(EstadoConsulta.ABIERTA, consulta.Estado);
        Assert.NotNull(consulta.Sujeto);
        Assert.Equal(TipoSujetoConsulta.BECA, consulta.Sujeto!.Tipo);
        Assert.Equal(becaInactivaId, consulta.Sujeto.ReferenciaId);
    }

    [Fact]
    public void R44_CrearConsulta_SinSujetoEspecifico_QuedaAbiertaConSujetoNulo()
    {
        var mariaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();

        var consulta = Consulta.Crear(
            mariaId,
            "POSTULANTE",
            programaId,
            "Consulta general",
            "¿Cuál es el horario de atención de la Fundación?",
            sujeto: null,
            Ahora);

        Assert.Equal(EstadoConsulta.ABIERTA, consulta.Estado);
        Assert.Null(consulta.Sujeto);
        Assert.Single(consulta.Mensajes);
    }

    [Fact]
    public void HU_32_1_Escenario_3_PoliticaAcceso_SinPostulacionesNiBecas_RechazaConMensajeLiteral()
    {
        var jorgeId = Guid.NewGuid();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAccesoConsultas.ExigirElegibilidadParaCrear(jorgeId, "POSTULANTE", cantidadReferenciasPropias: 0));

        Assert.Equal(PoliticaAccesoConsultas.CodigoSinPostulacionNiBeca, ex.Codigo);
        Assert.Equal("Para enviar una consulta necesitas tener una postulación o una beca.", ex.Message);
    }

    [Fact]
    public void HU_32_1_Escenario_4_PoliticaAcceso_ReferenciaAjena_RechazaConAccesoDenegado()
    {
        var mariaId = Guid.NewGuid();
        var jorgeId = Guid.NewGuid();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAccesoConsultas.ExigirReferenciaPropia(mariaId, jorgeId));

        Assert.Equal(PoliticaAccesoConsultas.CodigoAccesoDenegado, ex.Codigo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void HU_32_1_Escenario_6_CrearConsulta_MensajeVacio_Rechaza(string mensajeVacio)
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Consulta.Crear(
                Guid.NewGuid(),
                "POSTULANTE",
                Guid.NewGuid(),
                "Consulta sobre postulación",
                mensajeVacio,
                null,
                Ahora));

        Assert.Equal(Consulta.CodigoMensajeVacio, ex.Codigo);
    }

    [Fact]
    public void HU_32_1_Escenario_5_MensajeConEtiquetaScript_SeConservaComoTextoPlanoLiteral()
    {
        const string textoConScript = "Hola <script>alert('xss')</script> ¿cuándo publican resultados?";

        var consulta = Consulta.Crear(
            Guid.NewGuid(),
            "POSTULANTE",
            Guid.NewGuid(),
            "Duda técnica",
            textoConScript,
            null,
            Ahora);

        var mensaje = Assert.Single(consulta.Mensajes);
        Assert.Equal(textoConScript, mensaje.Texto);
    }

    [Fact]
    public void HU_32_2_Escenario_1_ResponderConsulta_CambiaARespondidaEIncrementaVersion_ADR25()
    {
        var mariaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var consulta = Consulta.Crear(
            mariaId,
            "POSTULANTE",
            Guid.NewGuid(),
            "Resultados",
            "¿Cuándo sabré el resultado?",
            null,
            Ahora);

        var enRespuesta = Ahora.AddMinutes(10);
        var respuesta = consulta.Responder(
            coordinadorId,
            "COORDINADOR",
            "Los resultados se publican el viernes 20.",
            enRespuesta);

        Assert.Equal(EstadoConsulta.RESPONDIDA, consulta.Estado);
        Assert.Equal(2, consulta.Version);
        Assert.Equal(enRespuesta, consulta.ActualizadaEnUtc);
        Assert.Equal(2, consulta.Mensajes.Count);
        Assert.Equal(coordinadorId, respuesta.AutorUsuarioId);
        Assert.Equal("COORDINADOR", respuesta.AutorRol);
        Assert.Equal("Los resultados se publican el viernes 20.", respuesta.Texto);
        Assert.Equal(enRespuesta, respuesta.EnviadoEnUtc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    public void HU_32_2_Escenario_4_ResponderVacio_RechazaConMensajeLiteralYMantieneAbierta(string textoVacio)
    {
        var consulta = Consulta.Crear(
            Guid.NewGuid(),
            "POSTULANTE",
            Guid.NewGuid(),
            "Resultados",
            "¿Cuándo sabré el resultado?",
            null,
            Ahora);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            consulta.Responder(Guid.NewGuid(), "COORDINADOR", textoVacio, Ahora.AddMinutes(5)));

        Assert.Equal(Consulta.CodigoRespuestaVacia, ex.Codigo);
        Assert.Equal("Escribe una respuesta antes de enviarla.", ex.Message);
        Assert.Equal(EstadoConsulta.ABIERTA, consulta.Estado);
        Assert.Equal(1, consulta.Version);
        Assert.Single(consulta.Mensajes);
    }

    [Fact]
    public void HU_32_2_Escenario_3_CerrarConsultaRespondida_CambiaACerradaEIncrementaVersion_ADR25()
    {
        var consulta = Consulta.Crear(
            Guid.NewGuid(),
            "POSTULANTE",
            Guid.NewGuid(),
            "Resultados",
            "¿Cuándo sabré el resultado?",
            null,
            Ahora);
        consulta.Responder(Guid.NewGuid(), "COORDINADOR", "Se publican el viernes.", Ahora.AddMinutes(5));

        var enCierre = Ahora.AddMinutes(20);
        consulta.Cerrar(enCierre);

        Assert.Equal(EstadoConsulta.CERRADA, consulta.Estado);
        Assert.Equal(3, consulta.Version);
        Assert.Equal(enCierre, consulta.CerradaEnUtc);
        Assert.Equal(enCierre, consulta.ActualizadaEnUtc);

        // Una consulta cerrada no admite respuestas ni un segundo cierre
        Assert.Throws<ExcepcionDeDominio>(() =>
            consulta.Responder(Guid.NewGuid(), "COORDINADOR", "Respuesta tardía", enCierre.AddMinutes(1)));
        Assert.Throws<ExcepcionDeDominio>(() =>
            consulta.Cerrar(enCierre.AddMinutes(2)));
    }

    [Fact]
    public void HU_32_2_Escenario_5_CoordinadorOtroPrograma_BloqueadoConMensajeLiteral()
    {
        var programaIng = Guid.NewGuid();
        var programaSalud = Guid.NewGuid();
        var carlaId = Guid.NewGuid();

        var consulta = Consulta.Crear(
            Guid.NewGuid(),
            "POSTULANTE",
            programaIng,
            "Consulta ingeniería",
            "Pregunta sobre ingeniería",
            null,
            Ahora);

        var exLectura = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAccesoConsultas.ExigirTitularOCoordinadorDePrograma(carlaId, "COORDINADOR", [programaSalud], consulta));
        Assert.Equal(PoliticaAccesoConsultas.CodigoAccesoDenegado, exLectura.Codigo);
        Assert.Equal("No tienes permiso para gestionar este programa.", exLectura.Message);

        var exGestion = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAccesoConsultas.ExigirCoordinadorDePrograma(carlaId, "COORDINADOR", [programaSalud], programaIng));
        Assert.Equal(PoliticaAccesoConsultas.CodigoAccesoDenegado, exGestion.Codigo);
        Assert.Equal("No tienes permiso para gestionar este programa.", exGestion.Message);
    }
}
