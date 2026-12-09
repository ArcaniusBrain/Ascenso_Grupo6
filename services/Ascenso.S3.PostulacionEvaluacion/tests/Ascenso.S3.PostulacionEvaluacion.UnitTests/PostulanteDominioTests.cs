using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class PostulanteDominioTests
{
    private static readonly Guid UsuarioId = Guid.Parse("22222222-2222-4222-8222-222222222201");
    private static readonly Guid UniversidadAId = Guid.Parse("33333333-3333-4333-8333-333333333301");
    private static readonly DateTimeOffset AhoraUtc = new(2026, 10, 5, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void HU01_1_Escenario1_Completar_Ambas_Secciones_Del_Perfil_Con_Universidad_Aliada()
    {
        var postulante = CrearPostulanteInicial();

        Assert.Equal(UsuarioId, postulante.Id);
        Assert.False(postulante.SeccionPersonalAcademicaCompleta);
        Assert.False(postulante.SeccionSocioeconomicaCompleta);
        Assert.False(postulante.SeccionesCompletas);
        Assert.Equal(0, postulante.Version);

        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc.AddMinutes(1),
            universidadId: UniversidadAId,
            condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));

        Assert.True(postulante.SeccionPersonalAcademicaCompleta);
        Assert.False(postulante.SeccionSocioeconomicaCompleta);
        Assert.Equal(1, postulante.Version);

        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc.AddMinutes(2),
            ingresoFamiliar: 400m,
            monedaIngreso: "USD",
            composicionFamiliar: 4);

        Assert.True(postulante.SeccionPersonalAcademicaCompleta);
        Assert.True(postulante.SeccionSocioeconomicaCompleta);
        Assert.True(postulante.SeccionesCompletas);
        Assert.Empty(postulante.ObtenerCamposFaltantes());
        Assert.Null(postulante.ObtenerMensajeFaltantesSeccionPersonalAcademica());
        Assert.Null(postulante.ObtenerMensajeFaltantesSeccionSocioeconomica());
        Assert.Null(postulante.ObtenerMensajeFaltantesParaPostular());
        Assert.Equal(2, postulante.Version);
    }

    [Fact]
    public void HU01_1_Escenario2_Guardar_Parcialmente_Y_Retomar_Tras_Perdida_De_Conexion()
    {
        var postulante = CrearPostulanteInicial();

        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc.AddMinutes(1),
            contacto: new Contacto("ana.actualizada@ucab.edu.ve", "+584121234567"),
            universidadId: UniversidadAId);

        Assert.Equal("ana.actualizada@ucab.edu.ve", postulante.Contacto.Correo);
        Assert.Equal(UniversidadAId, postulante.UniversidadId);
        Assert.False(postulante.SeccionPersonalAcademicaCompleta);

        // Retoma y completa los campos restantes sin reenviar los ya guardados.
        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc.AddMinutes(5),
            condicion: CondicionMatricula.Admitido,
            carrera: "Ingeniería Informática",
            periodoActual: new CodigoPeriodo("2026-2"));

        Assert.Equal("ana.actualizada@ucab.edu.ve", postulante.Contacto.Correo);
        Assert.Equal(UniversidadAId, postulante.UniversidadId);
        Assert.Equal(CondicionMatricula.Admitido, postulante.Condicion);
        Assert.Equal("Ingeniería Informática", postulante.PerfilAcademico.Carrera);
        Assert.Equal("2026-2", postulante.PerfilAcademico.PeriodoActual?.Valor);
        Assert.True(postulante.SeccionPersonalAcademicaCompleta);
    }

    [Fact]
    public void HU01_1_Escenario3_Faltan_Campos_Minimos_Al_Guardar_Una_Seccion_Muestra_Mensaje_Literal()
    {
        var postulante = CrearPostulanteInicial();

        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc.AddMinutes(1),
            universidadId: UniversidadAId,
            condicion: CondicionMatricula.Matriculado,
            carrera: null,
            periodoActual: new CodigoPeriodo("2026-2"));

        Assert.Equal(UniversidadAId, postulante.UniversidadId);
        Assert.Equal(CondicionMatricula.Matriculado, postulante.Condicion);
        Assert.Equal("2026-2", postulante.PerfilAcademico.PeriodoActual?.Valor);
        Assert.False(postulante.SeccionPersonalAcademicaCompleta);
        Assert.Equal(["carrera"], postulante.ObtenerCamposFaltantesSeccionPersonalAcademica());
        Assert.Equal("Falta completar: carrera.", postulante.ObtenerMensajeFaltantesSeccionPersonalAcademica());
    }

    [Fact]
    public void HU01_1_Escenario7_Bloqueo_De_Postulacion_Con_Perfil_Incompleto_Muestra_Mensaje_Literal()
    {
        var postulante = CrearPostulanteInicial();

        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc.AddMinutes(1),
            universidadId: UniversidadAId,
            condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));

        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc.AddMinutes(2),
            ingresoFamiliar: null,
            composicionFamiliar: 4);

        Assert.True(postulante.SeccionPersonalAcademicaCompleta);
        Assert.False(postulante.SeccionSocioeconomicaCompleta);
        Assert.Equal(
            "Completa tu perfil antes de postular. Falta: ingreso familiar declarado.",
            postulante.ObtenerMensajeFaltantesParaPostular());

        var ex = Assert.Throws<ExcepcionDeDominio>(() => postulante.TomarCopia(AhoraUtc.AddMinutes(3)));
        Assert.Equal("PERFIL_INCOMPLETO", ex.Codigo);
        Assert.Equal(
            "Completa tu perfil antes de postular. Falta: ingreso familiar declarado.",
            ex.Message);
    }

    [Fact]
    public void HU01_1_Escenario13_Completitud_Calculada_De_Forma_Independiente_Por_Seccion()
    {
        var postulante = CrearPostulanteInicial();

        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc.AddMinutes(1),
            ingresoFamiliar: 0m,
            monedaIngreso: "usd",
            composicionFamiliar: 1);

        Assert.False(postulante.SeccionPersonalAcademicaCompleta);
        Assert.True(postulante.SeccionSocioeconomicaCompleta);
        Assert.False(postulante.SeccionesCompletas);
        Assert.Equal("USD", postulante.DatosSocioeconomicos.MonedaIngreso);
    }

    [Fact]
    public void HU01_1_Escenario17_Copia_Del_Perfil_Conservada_Tras_Actualizacion_Posterior()
    {
        var postulante = CrearPostulanteCompleto(ingresoFamiliar: 400m);

        var copia = postulante.TomarCopia(AhoraUtc.AddMinutes(10));

        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc.AddMinutes(20),
            ingresoFamiliar: 500m);

        Assert.Equal(500m, postulante.DatosSocioeconomicos.IngresoFamiliar);
        Assert.Equal(400m, copia.IngresoFamiliar);
        Assert.Equal(UniversidadAId, copia.UniversidadId);
        Assert.Equal(CondicionMatricula.Matriculado, copia.Condicion);
        Assert.Equal("Ingeniería Civil", copia.Carrera);
        Assert.Equal("2026-2", copia.PeriodoActual.Valor);
        Assert.Equal(4, copia.ComposicionFamiliar);
    }

    [Fact]
    public void Postulante_Valida_Reglas_De_Datos_Socioeconomicos_Y_Id_Obligatorio()
    {
        var exId = Assert.Throws<ExcepcionDeDominio>(() => Postulante.CrearDesdeRegistro(
            Guid.Empty,
            new Cedula("V-12345678"),
            new Contacto("ana@ucab.edu.ve", "+584121234567"),
            AhoraUtc));
        Assert.Equal("POSTULANTE_ID_INVALIDO", exId.Codigo);

        var postulante = CrearPostulanteInicial();

        var exIngreso = Assert.Throws<ExcepcionDeDominio>(() =>
            postulante.ActualizarSeccionSocioeconomica(AhoraUtc, ingresoFamiliar: -1m));
        Assert.Equal("INGRESO_FAMILIAR_INVALIDO", exIngreso.Codigo);

        var exComposicion = Assert.Throws<ExcepcionDeDominio>(() =>
            postulante.ActualizarSeccionSocioeconomica(AhoraUtc, composicionFamiliar: 0));
        Assert.Equal("COMPOSICION_FAMILIAR_INVALIDA", exComposicion.Codigo);
    }

    private static Postulante CrearPostulanteInicial()
        => Postulante.CrearDesdeRegistro(
            UsuarioId,
            new Cedula("V-12345678"),
            new Contacto("ana@ucab.edu.ve", "+584121234567"),
            AhoraUtc);

    private static Postulante CrearPostulanteCompleto(decimal ingresoFamiliar)
    {
        var postulante = CrearPostulanteInicial();
        postulante.ActualizarSeccionPersonalAcademica(
            AhoraUtc.AddMinutes(1),
            universidadId: UniversidadAId,
            condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            AhoraUtc.AddMinutes(2),
            ingresoFamiliar: ingresoFamiliar,
            monedaIngreso: "USD",
            composicionFamiliar: 4);
        return postulante;
    }
}
