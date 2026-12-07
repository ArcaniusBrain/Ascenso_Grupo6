using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S2.CatalogoFondos.UnitTests;

public sealed class ProgramaDominioTests
{
    private static readonly DateTimeOffset AhoraBase = new(2026, 8, 20, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Crear_Programa_Valido_Fija_Monto_Modalidad_Alcance_Y_Registra_Evento()
    {
        var programa = Programa.Crear(
            "  Becas   Ingeniería ",
            new CodigoPeriodo("2026-2"),
            cupoBecarios: 20,
            duracionPeriodos: 8,
            montoPorPeriodo: 2000m,
            moneda: "USD",
            modalidadPago: ModalidadPago.DIRECTO_UNIVERSIDAD,
            alcance: AlcancePrograma.COMPLETO,
            permiteAcumulacion: true, // forzado a false por ser COMPLETO (C17 / HU-01.2)
            AhoraBase);

        Assert.Equal("Becas Ingeniería", programa.Nombre);
        Assert.Equal("BECAS INGENIERÍA", programa.NombreNormalizado);
        Assert.Equal(2000m, programa.MontoPorPeriodo.Cantidad);
        Assert.Equal(ModalidadPago.DIRECTO_UNIVERSIDAD, programa.ModalidadPago);
        Assert.Equal(AlcancePrograma.COMPLETO, programa.Alcance);
        Assert.False(programa.PermiteAcumulacion);
        Assert.Single(programa.EventosPendientes.OfType<ProgramaCreadoEvento>());
    }

    [Fact]
    public void Crear_Programa_Rechaza_Campos_Faltantes_O_No_Positivos_Con_Mensajes_Literales_HU11_1()
    {
        var periodo = new CodigoPeriodo("2026-2");

        Assert.Equal("Indica el cupo de becarios.",
            Assert.Throws<ExcepcionDeDominio>(() =>
                Programa.Crear("Becas Arte", periodo, null, 8, 1500m, "USD", ModalidadPago.MENSUAL, AlcancePrograma.PARCIAL, false, AhoraBase)).Message);

        Assert.Equal("El cupo de becarios debe ser mayor que cero.",
            Assert.Throws<ExcepcionDeDominio>(() =>
                Programa.Crear("Becas Arte", periodo, 0, 8, 1500m, "USD", ModalidadPago.MENSUAL, AlcancePrograma.PARCIAL, false, AhoraBase)).Message);

        Assert.Equal("La duración del programa debe ser mayor que cero.",
            Assert.Throws<ExcepcionDeDominio>(() =>
                Programa.Crear("Becas Arte", periodo, 10, 0, 1500m, "USD", ModalidadPago.MENSUAL, AlcancePrograma.PARCIAL, false, AhoraBase)).Message);

        Assert.Equal("Indica el monto de la beca por periodo.",
            Assert.Throws<ExcepcionDeDominio>(() =>
                Programa.Crear("Becas Arte", periodo, 10, 8, null, "USD", ModalidadPago.MENSUAL, AlcancePrograma.PARCIAL, false, AhoraBase)).Message);

        Assert.Equal("El monto de la beca por periodo debe ser mayor que cero.",
            Assert.Throws<ExcepcionDeDominio>(() =>
                Programa.Crear("Becas Arte", periodo, 10, 8, 0m, "USD", ModalidadPago.MENSUAL, AlcancePrograma.PARCIAL, false, AhoraBase)).Message);

        Assert.Equal("Elige si el programa es completo o parcial.",
            Assert.Throws<ExcepcionDeDominio>(() =>
                Programa.Crear("Becas Arte", periodo, 10, 8, 1500m, "USD", ModalidadPago.MENSUAL, null, false, AhoraBase)).Message);
    }

    [Fact]
    public void AsociarDonante_Evita_Duplicados_Con_Mensaje_Literal_HU11_2_E10()
    {
        var programa = Programa.Crear(
            "Becas Ingeniería",
            new CodigoPeriodo("2026-2"),
            20, 8, 2000m, "USD",
            ModalidadPago.SEMESTRAL,
            AlcancePrograma.PARCIAL,
            true,
            AhoraBase);

        Assert.True(programa.PermiteAcumulacion);

        var donanteId = Guid.NewGuid();
        programa.AsociarDonante(donanteId, AhoraBase);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => programa.AsociarDonante(donanteId, AhoraBase));
        Assert.Equal("DONANTE_YA_ASOCIADO", ex.Codigo);
        Assert.Equal("Este donante ya está asociado al programa.", ex.Message);
    }

    [Fact]
    public void CondicionesPermanencia_Valida_Negativos_Y_Sin_Horas_Servicio_HU11_2()
    {
        Assert.Equal("El promedio mínimo debe ser un número.",
            Assert.Throws<ExcepcionDeDominio>(() => CondicionesPermanencia.Crear(null, false, null, null, 0, null)).Message);

        Assert.Equal("El promedio mínimo no puede ser negativo.",
            Assert.Throws<ExcepcionDeDominio>(() => CondicionesPermanencia.Crear(-5m, false, null, null, 0, null)).Message);

        Assert.Equal("Las horas de servicio no pueden ser negativas.",
            Assert.Throws<ExcepcionDeDominio>(() => CondicionesPermanencia.Crear(15m, true, -10, null, 0, null)).Message);

        Assert.Equal("La duración máxima de pausa no puede ser negativa.",
            Assert.Throws<ExcepcionDeDominio>(() => CondicionesPermanencia.Crear(15m, false, null, null, -1, null)).Message);

        var sinHoras = CondicionesPermanencia.Crear(14m, false, 99, ["reporte académico por periodo"], 0, "Renovación anual");
        Assert.Null(sinHoras.HorasServicio);
        Assert.Equal("Horas de servicio: no aplica", sinHoras.ObtenerLeyendaHorasServicio());
        Assert.Equal(0, sinHoras.DuracionMaxPausaMeses);
    }

    [Fact]
    public void PoliticaAutorizacionProgramas_Respeta_Roles_Y_Alcance_De_Coordinador()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();

        PoliticaAutorizacionProgramas.ExigirGestionPrograma(new ActorSolicitudCatalogo(Guid.NewGuid(), "DIRECCION"), p2);
        PoliticaAutorizacionProgramas.ExigirGestionPrograma(new ActorSolicitudCatalogo(Guid.NewGuid(), "COORDINADOR", [p1]), p1);

        var exOtroProg = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionProgramas.ExigirGestionPrograma(new ActorSolicitudCatalogo(Guid.NewGuid(), "COORDINADOR", [p1]), p2));
        Assert.Equal("ACCESO_DENEGADO_PROGRAMAS", exOtroProg.Codigo);

        var exEval = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionProgramas.ExigirCreacion(new ActorSolicitudCatalogo(Guid.NewGuid(), "EVALUADOR")));
        Assert.Equal("ACCESO_DENEGADO_PROGRAMAS", exEval.Codigo);
    }

    [Fact]
    public void ConfigurarCompromiso_GuardaSeparadoDePermanencia_IncrementaVersion_Y_EmiteEvento_HU17_1()
    {
        var programa = Programa.Crear(
            "Becas Ingeniería",
            new CodigoPeriodo("2026-2"),
            20, 8, 2000m, "USD",
            ModalidadPago.DIRECTO_UNIVERSIDAD,
            AlcancePrograma.COMPLETO,
            false,
            AhoraBase);

        Assert.False(programa.ExigeCompromiso);
        Assert.Null(programa.CondicionesCompromiso);

        var permanencia = CondicionesPermanencia.Crear(15m, true, 20, ["Reporte semestral"], 4, "Renovación anual");
        programa.ConfigurarCondiciones(permanencia);
        var versionPrevia = programa.Version;

        programa.ConfigurarCompromiso(true, "  Cumplir 40 horas de servicio por periodo  ", AhoraBase.AddMinutes(5));

        Assert.True(programa.ExigeCompromiso);
        Assert.Equal("Cumplir 40 horas de servicio por periodo", programa.CondicionesCompromiso);
        Assert.Equal(versionPrevia + 1, programa.Version);
        // Las condiciones de permanencia permanecen intactas y separadas (HU-17.1 regla 4).
        Assert.Equal(15m, programa.Condiciones!.PromedioMinimo);
        Assert.Equal(20, programa.Condiciones.HorasServicio);
        var evento = Assert.Single(programa.EventosPendientes.OfType<CompromisoProgramaConfiguradoEvento>());
        Assert.Equal(programa.Id, evento.ProgramaId);
        Assert.True(evento.ExigeCompromiso);
        Assert.Equal("Cumplir 40 horas de servicio por periodo", evento.CondicionesCompromiso);
    }

    [Fact]
    public void ConfigurarCompromiso_ValidaCondicionesObligatoriasYDesactivacion_HU17_1_E2_E4()
    {
        var programa = Programa.Crear(
            "Becas Salud",
            new CodigoPeriodo("2026-2"),
            15, 6, 1500m, "USD",
            ModalidadPago.MENSUAL,
            AlcancePrograma.PARCIAL,
            false,
            AhoraBase);

        // HU-17.1 E2 / FA-2: exige compromiso sin texto -> literal exacto
        var exVacio = Assert.Throws<ExcepcionDeDominio>(() =>
            programa.ConfigurarCompromiso(true, "   ", AhoraBase));
        Assert.Equal("CONDICIONES_COMPROMISO_OBLIGATORIAS", exVacio.Codigo);
        Assert.Equal("Escribe las condiciones del compromiso.", exVacio.Message);
        Assert.False(programa.ExigeCompromiso);

        // Límite de 4000 caracteres (alineado con S4)
        var exLargo = Assert.Throws<ExcepcionDeDominio>(() =>
            programa.ConfigurarCompromiso(true, new string('A', 4001), AhoraBase));
        Assert.Equal("CONDICIONES_COMPROMISO_EXCEDIDAS", exLargo.Codigo);

        // Activar y luego desactivar limpia las condiciones (FA-1 / E4)
        programa.ConfigurarCompromiso(true, "Asistir a mentorías", AhoraBase);
        programa.ConfigurarCompromiso(false, "Texto ignorado al desactivar", AhoraBase.AddMinutes(1));
        Assert.False(programa.ExigeCompromiso);
        Assert.Null(programa.CondicionesCompromiso);
    }

    [Fact]
    public void PoliticaAutorizacionProgramas_ExigirGestionCompromiso_RespetaRolesYMensajeLiteral_HU17_1_E5_E6()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();

        PoliticaAutorizacionProgramas.ExigirGestionCompromiso(new ActorSolicitudCatalogo(Guid.NewGuid(), "COORDINADOR", [p1]), p1);
        PoliticaAutorizacionProgramas.ExigirGestionCompromiso(new ActorSolicitudCatalogo(Guid.NewGuid(), "DIRECCION"), p2);

        // HU-17.1 E5 / FA-3: FINANZAS, EVALUADOR, BECARIO sin permiso
        foreach (var rol in new[] { "FINANZAS", "EVALUADOR", "BECARIO", "POSTULANTE" })
        {
            var exRol = Assert.Throws<ExcepcionDeDominio>(() =>
                PoliticaAutorizacionProgramas.ExigirGestionCompromiso(new ActorSolicitudCatalogo(Guid.NewGuid(), rol), p1));
            Assert.Equal("ACCESO_DENEGADO_PROGRAMAS", exRol.Codigo);
        }

        // HU-17.1 E6 / FA-4: coordinador de otro programa -> literal exacto
        var exOtro = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionProgramas.ExigirGestionCompromiso(new ActorSolicitudCatalogo(Guid.NewGuid(), "COORDINADOR", [p1]), p2));
        Assert.Equal("ACCESO_DENEGADO_PROGRAMAS", exOtro.Codigo);
        Assert.Equal("No tienes permiso para gestionar este programa.", exOtro.Message);
    }
}
