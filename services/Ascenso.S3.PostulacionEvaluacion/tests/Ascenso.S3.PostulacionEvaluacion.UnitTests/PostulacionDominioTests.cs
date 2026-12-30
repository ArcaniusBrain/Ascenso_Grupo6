using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed partial class PostulacionDominioTests
{
    private static readonly Guid PostulanteId = Guid.Parse("22222222-2222-4222-8222-222222222210");
    private static readonly Guid OtroUsuarioId = Guid.Parse("22222222-2222-4222-8222-222222222299");
    private static readonly Guid EvaluadorId = Guid.Parse("44444444-4444-4444-8444-444444444401");
    private static readonly Guid UniversidadId = Guid.Parse("33333333-3333-4333-8333-333333333310");
    private static readonly Guid ProgramaId = Guid.Parse("11111111-1111-4111-8111-111111111110");
    private static readonly Guid OfertaId = Guid.Parse("55555555-5555-4555-8555-555555555501");
    private static readonly DateTimeOffset AhoraUtc = new(2026, 10, 10, 15, 0, 0, TimeSpan.Zero);

    // ── TransicionesPostulacion ──────────────────────────────────────────────

    [Theory]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion, true)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.Retirada, true)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.EnEvaluacion, true)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.NoElegible, true)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.Retirada, true)]
    [InlineData(EstadoPostulacion.NoElegible, EstadoPostulacion.EnEvaluacion, true)]
    [InlineData(EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Otorgada, true)]
    [InlineData(EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Retirada, true)]
    [InlineData(EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Rechazada, true)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.EnEvaluacion, false)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.Otorgada, false)]
    [InlineData(EstadoPostulacion.Retirada, EstadoPostulacion.Recibida, false)]
    [InlineData(EstadoPostulacion.Otorgada, EstadoPostulacion.Retirada, false)]
    [InlineData(EstadoPostulacion.Rechazada, EstadoPostulacion.Retirada, false)]
    public void TransicionesPostulacion_Valida_Tabla_Explicita(
        EstadoPostulacion origen,
        EstadoPostulacion destino,
        bool esperada)
    {
        Assert.Equal(esperada, TransicionesPostulacion.Permite(origen, destino));
    }

    [Fact]
    public void TransicionesPostulacion_Identifica_Estados_Finales_Y_Retiro_Voluntario()
    {
        Assert.True(TransicionesPostulacion.EsFinal(EstadoPostulacion.Otorgada));
        Assert.True(TransicionesPostulacion.EsFinal(EstadoPostulacion.Rechazada));
        Assert.True(TransicionesPostulacion.EsFinal(EstadoPostulacion.Retirada));
        Assert.False(TransicionesPostulacion.EsFinal(EstadoPostulacion.Recibida));
        Assert.False(TransicionesPostulacion.EsFinal(EstadoPostulacion.EnVerificacion));
        Assert.False(TransicionesPostulacion.EsFinal(EstadoPostulacion.EnEvaluacion));

        Assert.True(TransicionesPostulacion.PermiteRetiroVoluntario(EstadoPostulacion.Recibida));
        Assert.True(TransicionesPostulacion.PermiteRetiroVoluntario(EstadoPostulacion.EnVerificacion));
        Assert.False(TransicionesPostulacion.PermiteRetiroVoluntario(EstadoPostulacion.EnEvaluacion));
        Assert.False(TransicionesPostulacion.PermiteRetiroVoluntario(EstadoPostulacion.Otorgada));
        Assert.False(TransicionesPostulacion.PermiteRetiroVoluntario(EstadoPostulacion.NoElegible));
        Assert.False(TransicionesPostulacion.PermiteRetiroVoluntario(EstadoPostulacion.Rechazada));
        Assert.False(TransicionesPostulacion.PermiteRetiroVoluntario(EstadoPostulacion.Retirada));
    }

    // ── HU-01.1: Creación y copia inmutable ──────────────────────────────────

    [Fact]
    public void HU01_1_Postulacion_Recibida_Con_Perfil_Completo_Inicializa_Documentos_Faltantes_Y_Emite_Evento()
    {
        var postulante = CrearPostulanteCompleto(ingresoFamiliar: 400m);
        var ciclo = CrearCicloConDocumentos();

        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraUtc);

        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
        Assert.Equal(postulante.Id, postulacion.PostulanteId);
        Assert.Equal(ciclo.Id, postulacion.CicloId);
        Assert.Equal(ciclo.ProgramaId, postulacion.ProgramaId);
        Assert.Equal("2026-2", postulacion.CodigoPeriodo.Valor);
        Assert.Equal(0, postulacion.Version);
        Assert.Equal(2, postulacion.Documentos.Count);
        Assert.All(postulacion.Documentos, d => Assert.Equal(EstadoDocumentoCargado.Faltante, d.Estado));

        var evento = Assert.Single(postulacion.EventosPendientes);
        var recibida = Assert.IsType<PostulacionRecibidaDominio>(evento);
        Assert.Equal(postulacion.Id, recibida.PostulacionId);
        Assert.Equal(postulante.Id, recibida.PostulanteId);
        Assert.Equal(ciclo.Id, recibida.CicloId);
        Assert.Equal("2026-2", recibida.CodigoPeriodo);
    }

    [Fact]
    public void HU01_1_Escenario7_Bloqueo_De_Postulacion_Con_Perfil_Incompleto()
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
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc,
            ingresoFamiliar: null,
            composicionFamiliar: 4);

        var ciclo = CrearCicloConDocumentos();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => Postulacion.Crear(postulante, ciclo, AhoraUtc));
        Assert.Equal("PERFIL_INCOMPLETO", ex.Codigo);
        Assert.Equal(
            "Completa tu perfil antes de postular. Falta: ingreso familiar declarado.",
            ex.Message);
    }

    [Fact]
    public void HU01_1_Escenario17_Copia_Del_Perfil_En_Postulacion_Permanece_Inmutable_Tras_Edicion_Del_Perfil_Vivo()
    {
        var postulante = CrearPostulanteCompleto(ingresoFamiliar: 400m);
        var ciclo = CrearCicloConDocumentos();

        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraUtc);

        postulante.ActualizarSeccionSocioeconomica(AhoraUtc.AddHours(2), ingresoFamiliar: 500m);

        Assert.Equal(500m, postulante.DatosSocioeconomicos.IngresoFamiliar);
        Assert.Equal(400m, postulacion.CopiaPerfil.IngresoFamiliar);
        Assert.Equal(UniversidadId, postulacion.CopiaPerfil.UniversidadId);
        Assert.Equal(CondicionMatricula.Matriculado, postulacion.CopiaPerfil.Condicion);
    }

    // ── HU-05.1: Retiro voluntario ───────────────────────────────────────────

    [Fact]
    public void HU05_1_Escenario1_Retiro_Exitoso_Desde_Recibida_Registra_Fecha_Motivo_Y_Evento()
    {
        var postulacion = CrearPostulacionRecibida();
        postulacion.LimpiarEventos();

        var fechaRetiro = AhoraUtc.AddDays(1);
        postulacion.RetirarVoluntariamente(PostulanteId, "Cambio de planes académicos", fechaRetiro);

        Assert.Equal(EstadoPostulacion.Retirada, postulacion.Estado);
        Assert.Equal(MotivoRetiro.Voluntario, postulacion.MotivoRetiro);
        Assert.Equal(fechaRetiro, postulacion.FechaRetiroUtc);
        Assert.Equal("Cambio de planes académicos", postulacion.JustificacionRetiro);
        Assert.Equal(1, postulacion.Version);

        var evento = Assert.Single(postulacion.EventosPendientes);
        var retirada = Assert.IsType<PostulacionRetiradaDominio>(evento);
        Assert.Equal(postulacion.Id, retirada.PostulacionId);
        Assert.Equal(MotivoRetiro.Voluntario, retirada.Motivo);
        Assert.Equal(fechaRetiro, retirada.Fecha);
    }

    [Fact]
    public void HU05_1_Escenario1_Retiro_Exitoso_Desde_EnVerificacion()
    {
        var postulacion = CrearPostulacionRecibida();
        postulacion.MarcarEnVerificacion();
        postulacion.LimpiarEventos();

        var fechaRetiro = AhoraUtc.AddDays(2);
        postulacion.RetirarVoluntariamente(PostulanteId, justificacion: null, fechaRetiro);

        Assert.Equal(EstadoPostulacion.Retirada, postulacion.Estado);
        Assert.Equal(MotivoRetiro.Voluntario, postulacion.MotivoRetiro);
        Assert.Equal(fechaRetiro, postulacion.FechaRetiroUtc);
        Assert.Equal(2, postulacion.Version);
    }

    [Fact]
    public void HU05_1_Escenario2_Bloqueo_De_Retiro_Cuando_La_Postulacion_Esta_En_Evaluacion_Con_Mensaje_Literal()
    {
        var postulacion = CrearPostulacionRecibida();
        postulacion.MarcarEnVerificacion();
        postulacion.MarcarEnEvaluacion();
        var versionPrevia = postulacion.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RetirarVoluntariamente(PostulanteId, "Quiero retirar", AhoraUtc.AddDays(3)));

        Assert.Equal("RETIRO_NO_PERMITIDO", ex.Codigo);
        Assert.Equal("Tu postulación ya está en evaluación. No se puede retirar.", ex.Message);
        Assert.Equal(EstadoPostulacion.EnEvaluacion, postulacion.Estado);
        Assert.Equal(versionPrevia, postulacion.Version);
    }

    [Fact]
    public void HU05_1_Escenario7_Aislamiento_Horizontal_En_El_Retiro_De_Postulacion()
    {
        var postulacion = CrearPostulacionRecibida();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RetirarVoluntariamente(OtroUsuarioId, "Intento ajeno", AhoraUtc.AddDays(1)));

        Assert.Equal("ACCESO_DENEGADO_RETIRO", ex.Codigo);
        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
        Assert.Null(postulacion.FechaRetiroUtc);
    }

    [Theory]
    [InlineData(EstadoPostulacion.Otorgada)]
    [InlineData(EstadoPostulacion.NoElegible)]
    [InlineData(EstadoPostulacion.Rechazada)]
    [InlineData(EstadoPostulacion.Retirada)]
    public void HU05_1_Escenarios9_Y_10_Bloqueo_De_Retiro_En_Otorgada_Y_Otros_Estados_No_Retirables(
        EstadoPostulacion estadoNoRetirable)
    {
        var postulacion = CrearPostulacionEnEstado(estadoNoRetirable);
        var versionPrevia = postulacion.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            postulacion.RetirarVoluntariamente(PostulanteId, "Intento tardío", AhoraUtc.AddDays(5)));

        Assert.Equal("RETIRO_NO_PERMITIDO", ex.Codigo);
        Assert.Equal(estadoNoRetirable, postulacion.Estado);
        Assert.Equal(versionPrevia, postulacion.Version);
    }

    // ── Transiciones de oferta (S4) y asignaciones ───────────────────────────

    [Fact]
    public void Transiciones_De_Oferta_Y_Asignacion_De_Evaluadores_Incrementan_Version()
    {
        var postulacion = CrearPostulacionRecibida();
        postulacion.MarcarEnVerificacion();
        postulacion.MarcarEnEvaluacion();
        postulacion.AsignarEvaluador(EvaluadorId);

        Assert.True(postulacion.TieneEvaluadorAsignado(EvaluadorId));
        Assert.False(postulacion.TieneEvaluadorAsignado(OtroUsuarioId));

        var versionAntesOferta = postulacion.Version;
        postulacion.RegistrarOfertaEmitida(OfertaId);
        Assert.Equal(OfertaId, postulacion.OfertaPendienteId);
        Assert.Equal(versionAntesOferta + 1, postulacion.Version);

        postulacion.RegistrarOfertaAceptada(OfertaId);
        Assert.Equal(EstadoPostulacion.Otorgada, postulacion.Estado);
        Assert.Equal(versionAntesOferta + 2, postulacion.Version);
    }

    [Theory]
    [InlineData(MotivoRetiro.OfertaRechazada)]
    [InlineData(MotivoRetiro.OfertaExpirada)]
    public void RegistrarOfertaCerrada_Transiciona_Desde_EnEvaluacion_A_Retirada(MotivoRetiro motivo)
    {
        var postulacion = CrearPostulacionRecibida();
        postulacion.MarcarEnVerificacion();
        postulacion.MarcarEnEvaluacion();
        postulacion.RegistrarOfertaEmitida(OfertaId);
        postulacion.LimpiarEventos();

        var cierreUtc = AhoraUtc.AddDays(4);
        postulacion.RegistrarOfertaCerrada(OfertaId, motivo, cierreUtc);

        Assert.Equal(EstadoPostulacion.Retirada, postulacion.Estado);
        Assert.Equal(motivo, postulacion.MotivoRetiro);
        Assert.Equal(cierreUtc, postulacion.FechaRetiroUtc);

        var evento = Assert.Single(postulacion.EventosPendientes);
        var retirada = Assert.IsType<PostulacionRetiradaDominio>(evento);
        Assert.Equal(motivo, retirada.Motivo);
    }

    private static Postulante CrearPostulanteCompleto(decimal ingresoFamiliar)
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
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc,
            ingresoFamiliar: ingresoFamiliar,
            monedaIngreso: "USD",
            composicionFamiliar: 4);
        return postulante;
    }

    private static CicloPostulacion CrearCicloConDocumentos()
        => CicloPostulacion.Crear(
            ProgramaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            documentos:
            [
                new DocumentoRequerido("Constancia de notas", obligatorio: true),
                new DocumentoRequerido("Carta de recomendación", obligatorio: false)
            ]);

    [Fact]
    public void HU39_1_E4_E8_ConflictoAfectaFuturasPostulacionesSinEliminarHistorial()
    {
        var conflicto = ConflictoInteres.Declarar(EvaluadorId, PostulanteId, AhoraUtc);
        var p = CrearPostulacionRecibida();
        p.AsignarEvaluador(EvaluadorId);
        var version = p.Version;
        Assert.True(p.RetirarPorConflicto(conflicto));
        Assert.False(p.RetirarPorConflicto(conflicto));
        Assert.Equal(version + 1, p.Version);
        Assert.False(p.TieneEvaluadorAsignado(EvaluadorId));
        Assert.Equal(AhoraUtc, Assert.Single(p.EvaluadoresAsignados).RetiradaEnUtc);
        var nueva = CrearPostulacionRecibida();
        nueva.CargarConflictos([EvaluadorId]);
        Assert.Throws<ExcepcionDeDominio>(() => nueva.AsignarEvaluador(EvaluadorId));
        Assert.Equal(ConflictoInteres.BloqueoEvaluacion,
            Assert.Throws<ExcepcionDeDominio>(() => nueva.ExigirSinConflicto(EvaluadorId)).Message);
        nueva.ExigirSinConflicto(OtroUsuarioId);
    }

    [Fact]
    public void HU06_2_E1_E2_E3_E9_ValidaAntesDeCambiarYNoPermiteDuplicados()
    {
        var comite = Comite.Conformar(ProgramaId, OtroUsuarioId, "Carlos", AhoraUtc, [new(EvaluadorId, "Ana", true)]);
        var p = CrearPostulacionRecibida();
        bool Guardar(Guid[] ids, bool excepcion) => p.ConfigurarEvaluadores(comite, ids, excepcion,
            OtroUsuarioId, AhoraUtc, p.Version, _ => "Ana");
        Assert.Equal("ESTADO_ASIGNACION_INVALIDO", Assert.Throws<ExcepcionDeDominio>(() => Guardar([EvaluadorId], true)).Codigo);
        p.MarcarEnVerificacion();
        p.MarcarEnEvaluacion();
        Assert.Throws<ExcepcionDeDominio>(() => Guardar([EvaluadorId, EvaluadorId], false));
        Assert.Throws<ExcepcionDeDominio>(() => Guardar([EvaluadorId], false));
        Assert.Throws<ExcepcionDeDominio>(() => Guardar([], true));
        Assert.Empty(p.EvaluadoresAsignados);
        Assert.True(Guardar([EvaluadorId], true));
        Assert.False(Guardar([EvaluadorId], true));
        Assert.Equal(OtroUsuarioId, p.ExcepcionAutorizadaPor);
    }

    private static Postulacion CrearPostulacionRecibida()
        => Postulacion.Crear(CrearPostulanteCompleto(400m), CrearCicloConDocumentos(), AhoraUtc);

    private static Postulacion CrearPostulacionEnEstado(EstadoPostulacion destino)
    {
        var postulacion = CrearPostulacionRecibida();
        switch (destino)
        {
            case EstadoPostulacion.NoElegible:
                postulacion.MarcarEnVerificacion();
                postulacion.MarcarNoElegible();
                break;
            case EstadoPostulacion.Otorgada:
                postulacion.MarcarEnVerificacion();
                postulacion.MarcarEnEvaluacion();
                postulacion.RegistrarOfertaAceptada(OfertaId);
                break;
            case EstadoPostulacion.Rechazada:
                postulacion.MarcarEnVerificacion();
                postulacion.MarcarEnEvaluacion();
                postulacion.MarcarRechazada();
                break;
            case EstadoPostulacion.Retirada:
                postulacion.RetirarVoluntariamente(PostulanteId, "Retiro previo", AhoraUtc.AddHours(1));
                break;
        }

        return postulacion;
    }
}
