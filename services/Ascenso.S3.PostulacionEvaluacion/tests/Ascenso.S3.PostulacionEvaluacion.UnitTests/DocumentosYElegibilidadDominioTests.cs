using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class DocumentosYElegibilidadDominioTests
{
    private static readonly Guid PostulanteId = Guid.Parse("22222222-2222-4222-8222-222222222210");
    private static readonly Guid CoordinadorId = Guid.Parse("66666666-6666-4666-8666-666666666601");
    private static readonly Guid UniversidadId = Guid.Parse("33333333-3333-4333-8333-333333333310");
    private static readonly Guid OtraUniversidadId = Guid.Parse("33333333-3333-4333-8333-333333333399");
    private static readonly Guid ProgramaId = Guid.Parse("11111111-1111-4111-8111-111111111110");
    private static readonly DateTimeOffset AhoraUtc = new(2026, 10, 10, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly HoyCaracas = new(2026, 10, 10);

    // ── HU-03.1: Carga de documentos y completitud ───────────────────────────

    [Fact]
    public void HU03_1_CargarDocumento_Guarda_Referencia_Privada_Metadatos_E_Incrementa_Version()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var identificacion = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        var referencia = new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{identificacion.Id}/archivo-1.pdf");

        var cargado = postulacion.CargarDocumento(
            identificacion.Id,
            referencia,
            "cedula.pdf",
            "application/pdf",
            128_000,
            HoyCaracas,
            AhoraUtc);

        Assert.Equal(EstadoDocumentoCargado.Cargado, cargado.Estado);
        Assert.Equal(referencia, cargado.Referencia);
        Assert.Equal("cedula.pdf", cargado.NombreArchivoOriginal);
        Assert.Equal("application/pdf", cargado.TipoMime);
        Assert.Equal(128_000, cargado.TamanoBytes);
        Assert.Equal(AhoraUtc, cargado.CargadoEnUtc);
        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
        Assert.False(postulacion.TieneDocumentosObligatoriosCompletos);
        Assert.Equal(1, postulacion.Version);

        var pendiente = Assert.Single(postulacion.ObtenerDocumentosObligatoriosPendientes());
        Assert.Equal("Constancia de ingresos", pendiente.Nombre);
    }

    [Fact]
    public void HU03_1_Completar_Todos_Los_Obligatorios_Sin_Cargar_Opcional_Transiciona_A_EnVerificacion_Y_Emite_Evento()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        postulacion.LimpiarEventos();

        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        var doc2 = postulacion.Documentos.First(d => d.Nombre == "Constancia de ingresos");

        postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);

        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
        Assert.Empty(postulacion.EventosPendientes);

        var instanteFinal = AhoraUtc.AddMinutes(5);
        postulacion.CargarDocumento(
            doc2.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc2.Id}/2.pdf"),
            "ingresos.pdf",
            "application/pdf",
            2048,
            HoyCaracas,
            instanteFinal);

        Assert.Equal(EstadoPostulacion.EnVerificacion, postulacion.Estado);
        Assert.True(postulacion.TieneDocumentosObligatoriosCompletos);
        Assert.Empty(postulacion.ObtenerDocumentosObligatoriosPendientes());
        Assert.Equal(2, postulacion.Version);

        var opcional = postulacion.Documentos.First(d => d.Nombre == "Carta de recomendación");
        Assert.Equal(EstadoDocumentoCargado.Faltante, opcional.Estado);

        var evento = Assert.Single(postulacion.EventosPendientes);
        var completados = Assert.IsType<DocumentosCompletadosDominio>(evento);
        Assert.Equal(postulacion.Id, completados.PostulacionId);
        Assert.Equal(instanteFinal, completados.Fecha);
    }

    [Fact]
    public void HU03_1_CargarDocumento_Rechaza_Archivo_Vacio_Y_Postulacion_Fuera_De_Recibida()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");

        var exVacio = Assert.Throws<ExcepcionDeDominio>(() => postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/vacio.pdf"),
            "vacio.pdf",
            "application/pdf",
            0,
            HoyCaracas,
            AhoraUtc));
        Assert.Equal("DOCUMENTO_ARCHIVO_VACIO", exVacio.Codigo);
        Assert.Equal(0, postulacion.Version);

        postulacion.MarcarEnVerificacion();
        var versionPrevia = postulacion.Version;

        var exEstado = Assert.Throws<ExcepcionDeDominio>(() => postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/ok.pdf"),
            "ok.pdf",
            "application/pdf",
            100,
            HoyCaracas,
            AhoraUtc));
        Assert.Equal("ESTADO_NO_PERMITE_CARGA_DOCUMENTO", exEstado.Codigo);
        Assert.Equal(versionPrevia, postulacion.Version);
    }

    [Fact]
    public void HU03_1_Reintento_Con_Misma_Referencia_Es_Idempotente_Pero_Otra_Referencia_Bloquea()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        var ref1 = new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf");

        postulacion.CargarDocumento(doc1.Id, ref1, "id.pdf", "application/pdf", 500, HoyCaracas, AhoraUtc);
        Assert.Equal(1, postulacion.Version);

        // Reintento con misma referencia (HU-03.1 E7) no falla ni incrementa versión
        postulacion.CargarDocumento(doc1.Id, ref1, "id.pdf", "application/pdf", 500, HoyCaracas, AhoraUtc.AddSeconds(10));
        Assert.Equal(1, postulacion.Version);

        // Intento de reemplazo con otra referencia sin rechazo previo (Anexo B HU-03.1 #3)
        var ref2 = new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/2.pdf");
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.CargarDocumento(doc1.Id, ref2, "id2.pdf", "application/pdf", 600, HoyCaracas, AhoraUtc.AddMinutes(1)));
        Assert.Equal("DOCUMENTO_YA_CARGADO", ex.Codigo);
    }

    // ── HU-03.2: Rechazo de documento y resubida en UTC-4 (R20) ─────────────

    [Fact]
    public void HU03_2_RechazarDocumento_Exitoso_Marca_Rechazado_Con_Motivo_FechaLimite_E_Incrementa_Version()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);

        var fechaLimite = new FechaLimite(new DateOnly(2026, 10, 20));
        var momentoRechazo = AhoraUtc.AddHours(2);
        var rechazado = postulacion.RechazarDocumento(
            doc1.Id,
            "Documento ilegible",
            fechaLimite,
            CoordinadorId,
            momentoRechazo);

        Assert.Equal(EstadoDocumentoCargado.Rechazado, rechazado.Estado);
        Assert.Equal("Documento ilegible", rechazado.MotivoRechazo?.Texto);
        Assert.Equal(fechaLimite, rechazado.FechaLimiteResubida);
        Assert.Equal(momentoRechazo, rechazado.RechazadoEnUtc);
        Assert.Equal(CoordinadorId, rechazado.RechazadoPorUsuarioId);
        Assert.False(postulacion.TieneDocumentosObligatoriosCompletos);
        Assert.Contains(postulacion.ObtenerDocumentosObligatoriosPendientes(), d => d.Id == doc1.Id);
        Assert.Equal(2, postulacion.Version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void HU03_2_RechazarDocumento_Sin_Motivo_Lanza_Mensaje_Exacto_Y_Mantiene_Cargado(string motivoVacio)
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);

        var versionPrevia = postulacion.Version;
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RechazarDocumento(
                doc1.Id,
                motivoVacio,
                new FechaLimite(new DateOnly(2026, 10, 20)),
                CoordinadorId,
                AhoraUtc.AddHours(1)));

        Assert.Equal("MOTIVO_RECHAZO_OBLIGATORIO", ex.Codigo);
        Assert.Equal("Indica el motivo del rechazo.", ex.Message);
        Assert.Equal(EstadoDocumentoCargado.Cargado, doc1.Estado);
        Assert.Equal(versionPrevia, postulacion.Version);
    }

    [Fact]
    public void HU03_2_RechazarDocumento_Con_Justificacion_Null_Lanza_Mensaje_Exacto()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RechazarDocumento(
                doc1.Id,
                (Justificacion?)null,
                new FechaLimite(new DateOnly(2026, 10, 20)),
                CoordinadorId,
                AhoraUtc.AddHours(1)));

        Assert.Equal("MOTIVO_RECHAZO_OBLIGATORIO", ex.Codigo);
        Assert.Equal("Indica el motivo del rechazo.", ex.Message);
    }

    [Fact]
    public void HU03_2_Resubida_Aceptada_El_Mismo_Dia_Limite_A_Las_23_30_UTC4_Completa_Postulacion()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");
        var doc2 = postulacion.Documentos.First(d => d.Nombre == "Constancia de ingresos");

        postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);
        postulacion.RechazarDocumento(
            doc1.Id,
            "Documento ilegible",
            new FechaLimite(new DateOnly(2026, 10, 20)),
            CoordinadorId,
            AhoraUtc.AddHours(1));
        postulacion.CargarDocumento(
            doc2.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc2.Id}/2.pdf"),
            "ingresos.pdf",
            "application/pdf",
            2048,
            HoyCaracas,
            AhoraUtc.AddHours(2));

        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
        postulacion.LimpiarEventos();

        // 20 de octubre de 2026 a las 23:30 UTC-4 (21 oct 03:30 UTC) — R20 día límite incluido hasta 23:59
        var momento2330Caracas = new DateTimeOffset(2026, 10, 20, 23, 30, 0, RelojSistemaCaracas.DesfaseCaracas);
        var nuevaRef = new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1-resubido.pdf");

        var resubido = postulacion.CargarDocumento(
            doc1.Id,
            nuevaRef,
            "id-nitido.pdf",
            "application/pdf",
            3072,
            new DateOnly(2026, 10, 20),
            momento2330Caracas.ToUniversalTime());

        Assert.Equal(EstadoDocumentoCargado.Cargado, resubido.Estado);
        Assert.Equal(nuevaRef, resubido.Referencia);
        Assert.Null(resubido.MotivoRechazo);
        Assert.Null(resubido.FechaLimiteResubida);
        Assert.Equal(EstadoPostulacion.EnVerificacion, postulacion.Estado);
        Assert.Single(postulacion.EventosPendientes.OfType<DocumentosCompletadosDominio>());
    }

    [Fact]
    public void HU03_2_Resubida_Rechazada_A_Las_00_10_UTC4_Del_Dia_Siguiente_Con_Mensaje_Exacto()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");

        postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/1.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);
        postulacion.RechazarDocumento(
            doc1.Id,
            "Documento ilegible",
            new FechaLimite(new DateOnly(2026, 10, 20)),
            CoordinadorId,
            AhoraUtc.AddHours(1));

        var versionPrevia = postulacion.Version;
        // 21 de octubre de 2026 a las 00:10 UTC-4 (21 oct 04:10 UTC)
        var momento0010Caracas = new DateTimeOffset(2026, 10, 21, 0, 10, 0, RelojSistemaCaracas.DesfaseCaracas);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => postulacion.CargarDocumento(
            doc1.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc1.Id}/tarde.pdf"),
            "id-tarde.pdf",
            "application/pdf",
            1024,
            new DateOnly(2026, 10, 21),
            momento0010Caracas.ToUniversalTime()));

        Assert.Equal("RESUBIDA_DOCUMENTO_VENCIDA", ex.Codigo);
        Assert.Equal("La fecha límite para volver a subir este documento venció el 20 de octubre de 2026.", ex.Message);
        Assert.Equal(EstadoDocumentoCargado.Rechazado, doc1.Estado);
        Assert.Equal(versionPrevia, postulacion.Version);
    }

    [Fact]
    public void HU03_2_No_Permite_Rechazar_Documento_Faltante_Ni_Postulacion_EnVerificacion()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var doc1 = postulacion.Documentos.First(d => d.Nombre == "Identificación");

        var exFaltante = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RechazarDocumento(
                doc1.Id,
                "Falta firma",
                new FechaLimite(new DateOnly(2026, 10, 20)),
                CoordinadorId,
                AhoraUtc));
        Assert.Equal("DOCUMENTO_NO_RECHAZABLE", exFaltante.Codigo);

        postulacion.MarcarEnVerificacion();
        var exEstado = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RechazarDocumento(
                doc1.Id,
                "Falta firma",
                new FechaLimite(new DateOnly(2026, 10, 20)),
                CoordinadorId,
                AhoraUtc));
        Assert.Equal("ESTADO_NO_PERMITE_RECHAZO_DOCUMENTO", exEstado.Codigo);
    }

    // ── HU-04.1: Verificación automática de elegibilidad ─────────────────────

    [Fact]
    public void HU04_1_IniciarVerificacionSiCompleta_Bloquea_Si_Faltan_Obligatorios_Y_Permite_Sin_Obligatorios()
    {
        var incompleta = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var ex = Assert.Throws<ExcepcionDeDominio>(() => incompleta.IniciarVerificacionSiCompleta(AhoraUtc));
        Assert.Equal("POSTULACION_INCOMPLETA", ex.Codigo);
        Assert.Equal(EstadoPostulacion.Recibida, incompleta.Estado);
        Assert.Equal(0, incompleta.Version);

        var cicloSinObligatorios = CicloPostulacion.Crear(
            ProgramaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 10,
            documentos: [new DocumentoRequerido("Carta opcional", obligatorio: false)]);
        var sinObligatorios = Postulacion.Crear(CrearPostulante("Ingeniería Civil", 350m), cicloSinObligatorios, AhoraUtc);
        sinObligatorios.LimpiarEventos();

        sinObligatorios.IniciarVerificacionSiCompleta(AhoraUtc.AddMinutes(1));
        Assert.Equal(EstadoPostulacion.EnVerificacion, sinObligatorios.Estado);
        Assert.Equal(1, sinObligatorios.Version);
        Assert.Single(sinObligatorios.EventosPendientes.OfType<DocumentosCompletadosDominio>());
    }

    [Fact]
    public void HU04_1_Prohibicion_De_Saltar_Etapas_Desde_Recibida_A_EnEvaluacion_O_Otorgada()
    {
        var postulacion = CrearPostulacionConDosObligatoriosYUnoOpcional();

        var exEvaluacion = Assert.Throws<ExcepcionDeDominio>(() => postulacion.MarcarEnEvaluacion());
        Assert.Equal("TRANSICION_POSTULACION_INVALIDA", exEvaluacion.Codigo);

        var exOtorgada = Assert.Throws<ExcepcionDeDominio>(() => postulacion.RegistrarOfertaAceptada(Guid.NewGuid()));
        Assert.Equal("TRANSICION_POSTULACION_INVALIDA", exOtorgada.Codigo);

        var exVerificacion = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RegistrarVerificacion(ResultadoVerificacionElegibilidad.Elegible(), AhoraUtc));
        Assert.Equal("TRANSICION_POSTULACION_INVALIDA", exVerificacion.Codigo);

        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
        Assert.Equal(0, postulacion.Version);
    }

    [Fact]
    public void HU04_1_VerificadorElegibilidad_Elegible_Con_Promedio_API_Transiciona_A_EnEvaluacion_Sin_Motivo()
    {
        var postulacion = CrearPostulacionEnVerificacion("Ingeniería Civil", ingresoFamiliar: 400m);
        postulacion.LimpiarEventos();

        var verificador = new VerificadorElegibilidad();
        var promedioApi = new PromedioCertificado(
            new Promedio(16m),
            ViaDatosAcademicos.API_UNIVERSIDAD,
            "API-UCAB",
            AhoraUtc);

        var resultado = verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            [
                new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14"),
                new CriterioElegibilidad(TipoCriterioElegibilidad.CARRERA_ESPECIFICA, OperadorCriterio.EN_LISTA, "Ingeniería Civil, Ingeniería Industrial"),
                new CriterioElegibilidad(TipoCriterioElegibilidad.UMBRAL_INGRESO, OperadorCriterio.MENOR_O_IGUAL, "600")
            ],
            new RestriccionesProgramaS2([UniversidadId], ["Ingeniería Civil", "Ingeniería Industrial"], UniversidadAliadaActiva: true),
            promedioApi));

        Assert.True(resultado.EsElegible);
        Assert.False(resultado.PendientePromedio);
        Assert.Null(resultado.MotivoNoElegibilidad);
        Assert.Equal(ViaDatosAcademicos.API_UNIVERSIDAD, resultado.ViaEntradaPromedio);
        Assert.Equal("API-UCAB", resultado.OrigenPromedio);

        var instante = AhoraUtc.AddHours(1);
        postulacion.RegistrarVerificacion(resultado, instante);

        Assert.Equal(EstadoPostulacion.EnEvaluacion, postulacion.Estado);
        Assert.Null(postulacion.MotivoNoElegibilidad);
        Assert.Equal(instante, postulacion.VerificadaEnUtc);
        Assert.Equal(ViaDatosAcademicos.API_UNIVERSIDAD, postulacion.ViaPromedioVerificado);
        Assert.Equal("API-UCAB", postulacion.OrigenPromedioVerificado);

        var evento = Assert.Single(postulacion.EventosPendientes);
        var verificada = Assert.IsType<PostulacionVerificadaDominio>(evento);
        Assert.True(verificada.EsElegible);
    }

    [Fact]
    public void HU04_1_VerificadorElegibilidad_Carrera_No_Elegible_Genera_Mensaje_Exacto_Y_Pasa_A_NoElegible()
    {
        var postulacion = CrearPostulacionEnVerificacion("Derecho", ingresoFamiliar: 400m);
        postulacion.LimpiarEventos();

        var verificador = new VerificadorElegibilidad();
        var resultado = verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            [new CriterioElegibilidad(TipoCriterioElegibilidad.CARRERA_ESPECIFICA, OperadorCriterio.IGUAL, "Ingeniería Civil")],
            new RestriccionesProgramaS2([UniversidadId], ["Ingeniería Civil"], UniversidadAliadaActiva: true)));

        Assert.False(resultado.EsElegible);
        Assert.NotNull(resultado.MotivoNoElegibilidad);
        var mensaje = Assert.Single(resultado.MotivoNoElegibilidad!.CriteriosIncumplidos);
        Assert.Equal("La carrera Derecho no está entre las carreras elegibles de esta convocatoria.", mensaje);

        postulacion.RegistrarVerificacion(resultado, AhoraUtc.AddHours(1));

        Assert.Equal(EstadoPostulacion.NoElegible, postulacion.Estado);
        Assert.Equal(mensaje, postulacion.MotivoNoElegibilidad?.Resumen);

        var evento = Assert.Single(postulacion.EventosPendientes);
        var verificada = Assert.IsType<PostulacionVerificadaDominio>(evento);
        Assert.False(verificada.EsElegible);
    }

    [Fact]
    public void HU04_1_VerificadorElegibilidad_Promedio_Manual_Insuficiente_Marca_NoElegible_Con_Via_Manual()
    {
        var postulacion = CrearPostulacionEnVerificacion("Ingeniería Civil", ingresoFamiliar: 400m);
        var verificador = new VerificadorElegibilidad();
        var promedioManual = new PromedioCertificado(
            new Promedio(12m),
            ViaDatosAcademicos.REGISTRO_MANUAL,
            "Registro manual Coordinación",
            AhoraUtc);

        var resultado = verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")],
            RestriccionesProgramaS2.SinRestricciones,
            promedioManual));

        Assert.False(resultado.EsElegible);
        Assert.Equal(ViaDatosAcademicos.REGISTRO_MANUAL, resultado.ViaEntradaPromedio);
        Assert.Equal("Registro manual Coordinación", resultado.OrigenPromedio);
        Assert.Contains(resultado.MotivoNoElegibilidad!.Detalles, d => d.CodigoRegla == VerificadorElegibilidad.CodigoPromedioMinimo);

        postulacion.RegistrarVerificacion(resultado, AhoraUtc.AddHours(1));
        Assert.Equal(EstadoPostulacion.NoElegible, postulacion.Estado);
        Assert.Equal(ViaDatosAcademicos.REGISTRO_MANUAL, postulacion.ViaPromedioVerificado);
    }

    [Fact]
    public void HU04_1_Promedio_Requerido_Ausente_Mantiene_EnVerificacion_Sin_Inventar_NoElegible()
    {
        var postulacion = CrearPostulacionEnVerificacion("Ingeniería Civil", ingresoFamiliar: 400m);
        var versionPrevia = postulacion.Version;
        postulacion.LimpiarEventos();

        var verificador = new VerificadorElegibilidad();
        var resultado = verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")],
            RestriccionesProgramaS2.SinRestricciones,
            PromedioCertificado: null));

        Assert.False(resultado.EsElegible);
        Assert.True(resultado.PendientePromedio);
        Assert.Null(resultado.MotivoNoElegibilidad);

        postulacion.RegistrarVerificacion(resultado, AhoraUtc.AddHours(1));

        Assert.Equal(EstadoPostulacion.EnVerificacion, postulacion.Estado);
        Assert.Equal(versionPrevia, postulacion.Version);
        Assert.Empty(postulacion.EventosPendientes);
    }

    [Fact]
    public void HU04_1_VerificadorElegibilidad_Evalua_Todos_Los_Incumplimientos_Y_Operadores_Umbral_Ingreso()
    {
        var postulacion = CrearPostulacionEnVerificacion("Derecho", ingresoFamiliar: 900m);
        var verificador = new VerificadorElegibilidad();

        var resultado = verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            [
                new CriterioElegibilidad(TipoCriterioElegibilidad.UMBRAL_INGRESO, OperadorCriterio.MENOR_O_IGUAL, "500"),
                new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "15")
            ],
            new RestriccionesProgramaS2([OtraUniversidadId], ["Ingeniería Civil"], UniversidadAliadaActiva: false),
            new PromedioCertificado(new Promedio(13m), ViaDatosAcademicos.API_UNIVERSIDAD, "API-UCAB", AhoraUtc)));

        Assert.False(resultado.EsElegible);
        var codigos = resultado.MotivoNoElegibilidad!.Detalles.Select(d => d.CodigoRegla).ToList();
        Assert.Contains(VerificadorElegibilidad.CodigoUniversidadNoAliada, codigos);
        Assert.Contains(VerificadorElegibilidad.CodigoUniversidadNoElegible, codigos);
        Assert.Contains(VerificadorElegibilidad.CodigoCarreraNoElegible, codigos);
        Assert.Contains(VerificadorElegibilidad.CodigoUmbralIngreso, codigos);
        Assert.Contains(VerificadorElegibilidad.CodigoPromedioMinimo, codigos);

        // Verifica operador MAYOR_O_IGUAL en UMBRAL_INGRESO sin asumir dirección fija (Anexo B HU-04.1 #4)
        var resultadoMayor = verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            [new CriterioElegibilidad(TipoCriterioElegibilidad.UMBRAL_INGRESO, OperadorCriterio.MAYOR_O_IGUAL, "800")],
            RestriccionesProgramaS2.SinRestricciones));
        Assert.True(resultadoMayor.EsElegible);
    }

    [Fact]
    public void HU04_1_VerificadorElegibilidad_Permite_Extender_Evaluadores_Por_Patron_Specification()
    {
        var postulacion = CrearPostulacionEnVerificacion("Ingeniería Civil", ingresoFamiliar: 400m);
        var verificador = new VerificadorElegibilidad([new EvaluadorUmbralSiempreFallaStub()]);

        var resultado = verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            [new CriterioElegibilidad(TipoCriterioElegibilidad.UMBRAL_INGRESO, OperadorCriterio.MENOR_O_IGUAL, "1000")],
            RestriccionesProgramaS2.SinRestricciones));

        Assert.False(resultado.EsElegible);
        Assert.Contains(resultado.MotivoNoElegibilidad!.Detalles, d => d.CodigoRegla == "REGLA_PERSONALIZADA");
    }

    // ── HU-04.2: Anulación justificada de NoElegible ─────────────────────────

    [Fact]
    public void HU04_2_AnularNoElegible_Con_Justificacion_Transiciona_A_EnEvaluacion_E_Incrementa_Version()
    {
        var postulacion = CrearPostulacionNoElegible();
        var versionPrevia = postulacion.Version;

        postulacion.AnularNoElegible(
            CoordinadorId,
            "Cambio de carrera aprobado por su universidad",
            AhoraUtc.AddHours(3));

        Assert.Equal(EstadoPostulacion.EnEvaluacion, postulacion.Estado);
        Assert.Null(postulacion.MotivoNoElegibilidad);
        Assert.Equal(versionPrevia + 1, postulacion.Version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void HU04_2_AnularNoElegible_Sin_Justificacion_Lanza_Mensaje_Exacto_Y_Mantiene_NoElegible(string justificacionVacia)
    {
        var postulacion = CrearPostulacionNoElegible();
        var versionPrevia = postulacion.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.AnularNoElegible(CoordinadorId, justificacionVacia, AhoraUtc.AddHours(3)));

        Assert.Equal("JUSTIFICACION_ANULACION_OBLIGATORIA", ex.Codigo);
        Assert.Equal("Indica la justificación para anular este resultado.", ex.Message);
        Assert.Equal(EstadoPostulacion.NoElegible, postulacion.Estado);
        Assert.Equal(versionPrevia, postulacion.Version);
    }

    [Fact]
    public void HU04_2_AnularNoElegible_Bloquea_Doble_Anulacion_Y_Otros_Estados()
    {
        var postulacion = CrearPostulacionNoElegible();
        postulacion.AnularNoElegible(
            CoordinadorId,
            new Justificacion("Cambio de carrera aprobado por su universidad"),
            AhoraUtc.AddHours(3));
        var versionTrasPrimera = postulacion.Version;

        var exDoble = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.AnularNoElegible(
                CoordinadorId,
                new Justificacion("Segundo intento"),
                AhoraUtc.AddHours(4)));

        Assert.Equal("ANULACION_NO_ELEGIBLE_NO_PERMITIDA", exDoble.Codigo);
        Assert.Equal(EstadoPostulacion.EnEvaluacion, postulacion.Estado);
        Assert.Equal(versionTrasPrimera, postulacion.Version);

        var recibida = CrearPostulacionConDosObligatoriosYUnoOpcional();
        var exRecibida = Assert.Throws<ExcepcionDeDominio>(() =>
            recibida.AnularNoElegible(CoordinadorId, "No aplica", AhoraUtc.AddHours(1)));
        Assert.Equal("ANULACION_NO_ELEGIBLE_NO_PERMITIDA", exRecibida.Codigo);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static Postulante CrearPostulante(string carrera, decimal ingresoFamiliar)
    {
        var postulante = Postulante.CrearDesdeRegistro(
            PostulanteId,
            new Cedula("V-12345678"),
            new Contacto("ana@ucab.edu.ve", "+584121234567"),
            AhoraUtc);
        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc,
            universidadId: UniversidadId,
            condicion: CondicionMatricula.Matriculado,
            carrera: carrera,
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc,
            ingresoFamiliar: ingresoFamiliar,
            monedaIngreso: "USD",
            composicionFamiliar: 4);
        return postulante;
    }

    private static Postulacion CrearPostulacionConDosObligatoriosYUnoOpcional()
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            documentos:
            [
                new DocumentoRequerido("Identificación", obligatorio: true),
                new DocumentoRequerido("Constancia de ingresos", obligatorio: true),
                new DocumentoRequerido("Carta de recomendación", obligatorio: false)
            ]);

        return Postulacion.Crear(CrearPostulante("Ingeniería Civil", 400m), ciclo, AhoraUtc);
    }

    private static Postulacion CrearPostulacionEnVerificacion(string carrera, decimal ingresoFamiliar)
    {
        var ciclo = CicloPostulacion.Crear(
            ProgramaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            documentos: [new DocumentoRequerido("Identificación", obligatorio: true)]);

        var postulacion = Postulacion.Crear(CrearPostulante(carrera, ingresoFamiliar), ciclo, AhoraUtc);
        var doc = postulacion.Documentos.First();
        postulacion.CargarDocumento(
            doc.Id,
            new ReferenciaArchivo($"postulaciones/{postulacion.Id}/documentos/{doc.Id}/id.pdf"),
            "id.pdf",
            "application/pdf",
            1024,
            HoyCaracas,
            AhoraUtc);
        return postulacion;
    }

    private static Postulacion CrearPostulacionNoElegible()
    {
        var postulacion = CrearPostulacionEnVerificacion("Derecho", ingresoFamiliar: 400m);
        var resultado = ResultadoVerificacionElegibilidad.NoElegible(
            new MotivoNoElegibilidad(
            [
                new DetalleIncumplimientoElegibilidad(
                    VerificadorElegibilidad.CodigoCarreraNoElegible,
                    VerificadorElegibilidad.ConstruirMensajeCarreraNoElegible("Derecho"))
            ]));
        postulacion.RegistrarVerificacion(resultado, AhoraUtc.AddHours(1));
        return postulacion;
    }

    private sealed class EvaluadorUmbralSiempreFallaStub : IEvaluadorCriterioElegibilidad
    {
        public TipoCriterioElegibilidad TipoSoportado => TipoCriterioElegibilidad.UMBRAL_INGRESO;

        public ResultadoEvaluacionCriterio Evaluar(
            CriterioElegibilidad criterio,
            ContextoVerificacionElegibilidad contexto)
            => ResultadoEvaluacionCriterio.Fallido("REGLA_PERSONALIZADA", "Evaluador personalizado rechazó el umbral.");
    }
}
