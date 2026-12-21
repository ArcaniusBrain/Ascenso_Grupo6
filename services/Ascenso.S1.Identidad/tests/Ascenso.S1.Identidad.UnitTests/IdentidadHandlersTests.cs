using Ascenso.S1.Identidad.Application.CasosDeUso.Autenticacion;
using Ascenso.S1.Identidad.Application.CasosDeUso.Otp;
using Ascenso.S1.Identidad.Application.CasosDeUso.TiposUsuario;
using Ascenso.S1.Identidad.Application.CasosDeUso.Usuarios;
using Ascenso.S1.Identidad.Application.Puertos;
using Ascenso.S1.Identidad.Domain.Agregados;
using Ascenso.S1.Identidad.Domain.Servicios;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S1.Identidad.UnitTests;

public sealed class IdentidadHandlersTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);

    private static (TipoUsuario Direccion, TipoUsuario Asistente, Usuario Admin, Usuario Basico) CrearEscenarioBase(
        UsuarioRepositoryEnMemoria usuariosRepo,
        TipoUsuarioRepositoryEnMemoria tiposRepo)
    {
        var tipoDireccion = TipoUsuario.Crear(
            "Dirección",
            new[]
            {
                CatalogoPermisos.TiposUsuarioGestionar,
                CatalogoPermisos.UsuariosGestionar,
                CatalogoPermisos.FinanzasConsultar
            },
            accesoFinancieroODecision: true,
            esPredefinido: true);

        var tipoAsistente = TipoUsuario.Crear(
            "Asistente de comunicaciones",
            new[] { CatalogoPermisos.ConsultasResponder },
            accesoFinancieroODecision: false);

        tiposRepo.Items.Add(tipoDireccion);
        tiposRepo.Items.Add(tipoAsistente);

        var admin = Usuario.Crear(
            new Cedula("V-15000001"),
            "María Directora",
            new Contacto("directora@ascenso.org", "+584120000001"),
            new[] { tipoDireccion.Id },
            canalPreferido: CanalCodigo.SMS,
            keycloakUserId: "kc-admin");

        var basico = Usuario.Crear(
            new Cedula("V-25000002"),
            "Pedro Asistente",
            new Contacto("asistente@ascenso.org", "+584120000002"),
            new[] { tipoAsistente.Id },
            canalPreferido: CanalCodigo.CORREO,
            keycloakUserId: "kc-basico");

        usuariosRepo.Items.Add(admin);
        usuariosRepo.Items.Add(basico);
        return (tipoDireccion, tipoAsistente, admin, basico);
    }

    // ── Autenticación 2FA ──────────────────────────────────────────────────────

    [Fact]
    public async Task LoginPaso1_ConCredencialesVacias_LanzaCredencialesInvalidasSinLlamarKeycloak()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var desafios = new Desafio2FaRepositoryEnMemoria();
        var keycloak = new KeycloakFalso();
        var canal = new CanalEnvioCodigoFalso();
        var sesion = new ServicioSesionFalso();
        var handler = new IniciarSesionPaso1Handler(
            usuarios, tipos, desafios, keycloak, canal, new GeneradorCodigoFijo(), sesion,
            new RelojPruebaS1(BaseUtc), new ConfiguracionAutenticacion2Fa(), new UnidadTrabajoIdentidadFalsa());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new IniciarSesionPaso1Command("   ", ""), CancellationToken.None));

        Assert.Equal("CREDENCIALES_INVALIDAS", ex.Codigo);
        Assert.Empty(canal.Envios);
    }

    [Fact]
    public async Task LoginPaso1_KeycloakRechaza_NoEnviaCodigo2FaNiEmiteSesion()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        CrearEscenarioBase(usuarios, tipos);

        var keycloak = new KeycloakFalso { CredencialesValidas = false };
        var canal = new CanalEnvioCodigoFalso();
        var sesion = new ServicioSesionFalso();
        var handler = new IniciarSesionPaso1Handler(
            usuarios, tipos, new Desafio2FaRepositoryEnMemoria(), keycloak, canal, new GeneradorCodigoFijo(), sesion,
            new RelojPruebaS1(BaseUtc), new ConfiguracionAutenticacion2Fa(), new UnidadTrabajoIdentidadFalsa());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new IniciarSesionPaso1Command("directora@ascenso.org", "mala"), CancellationToken.None));

        Assert.Equal("CREDENCIALES_INVALIDAS", ex.Codigo);
        Assert.Empty(canal.Envios);
        Assert.Equal(0, sesion.SesionesEmitidas);
    }

    [Fact]
    public async Task LoginPaso1_RolExentoDe2Fa_EmiteSesionDirectaSinDesafio()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        CrearEscenarioBase(usuarios, tipos);

        var canal = new CanalEnvioCodigoFalso();
        var sesion = new ServicioSesionFalso();
        var handler = new IniciarSesionPaso1Handler(
            usuarios, tipos, new Desafio2FaRepositoryEnMemoria(), new KeycloakFalso(), canal, new GeneradorCodigoFijo(), sesion,
            new RelojPruebaS1(BaseUtc), new ConfiguracionAutenticacion2Fa(), new UnidadTrabajoIdentidadFalsa());

        var res = await handler.Handle(new IniciarSesionPaso1Command("asistente@ascenso.org", "clave"), CancellationToken.None);

        Assert.False(res.RequiereSegundoFactor);
        Assert.NotNull(res.Sesion);
        Assert.False(res.Sesion.SegundoFactorVerificado);
        Assert.Empty(canal.Envios);
    }

    [Fact]
    public async Task LoginPaso1_RolCon2Fa_EmiteDesafioInvalidaPreviosYNoEmiteSesion()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (_, _, admin, _) = CrearEscenarioBase(usuarios, tipos);

        var desafios = new Desafio2FaRepositoryEnMemoria();
        var previo = DesafioSegundoFactor.Crear(admin.Id, CanalCodigo.SMS, "111111", BaseUtc.AddMinutes(-2), 10, false);
        desafios.Items.Add(previo);

        var canal = new CanalEnvioCodigoFalso();
        var sesion = new ServicioSesionFalso();
        var uow = new UnidadTrabajoIdentidadFalsa();
        var handler = new IniciarSesionPaso1Handler(
            usuarios, tipos, desafios, new KeycloakFalso(), canal, new GeneradorCodigoFijo("654321"), sesion,
            new RelojPruebaS1(BaseUtc), new ConfiguracionAutenticacion2Fa(), uow);

        var res = await handler.Handle(new IniciarSesionPaso1Command("directora@ascenso.org", "clave"), CancellationToken.None);

        Assert.True(res.RequiereSegundoFactor);
        Assert.Null(res.Sesion);
        Assert.Equal(CanalCodigo.SMS, res.CanalEnviado);
        Assert.NotNull(previo.InvalidadoEnUtc);
        Assert.Single(canal.Envios);
        Assert.Equal("654321", canal.Envios[0].Codigo);
        Assert.Equal(0, sesion.SesionesEmitidas);
        Assert.Equal(1, uow.Guardados);
    }

    [Fact]
    public async Task LoginPaso1_FalloEnCanalEnvio_NoPersisteDesafioNiAbreSesion()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        CrearEscenarioBase(usuarios, tipos);

        var desafios = new Desafio2FaRepositoryEnMemoria();
        var canal = new CanalEnvioCodigoFalso { FallarEnvio = true };
        var uow = new UnidadTrabajoIdentidadFalsa();
        var handler = new IniciarSesionPaso1Handler(
            usuarios, tipos, desafios, new KeycloakFalso(), canal, new GeneradorCodigoFijo(), new ServicioSesionFalso(),
            new RelojPruebaS1(BaseUtc), new ConfiguracionAutenticacion2Fa(), uow);

        await Assert.ThrowsAsync<ExcepcionEnvioCodigo>(() =>
            handler.Handle(new IniciarSesionPaso1Command("directora@ascenso.org", "clave"), CancellationToken.None));

        Assert.Empty(desafios.Items);
        Assert.Equal(0, uow.Guardados);
    }

    [Fact]
    public async Task Verificar2Fa_CodigoValido_EmiteSesionVerificadaYReusoFalla()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (_, _, admin, _) = CrearEscenarioBase(usuarios, tipos);

        var desafios = new Desafio2FaRepositoryEnMemoria();
        var desafio = DesafioSegundoFactor.Crear(admin.Id, CanalCodigo.SMS, "777888", BaseUtc, 10, false);
        desafios.Items.Add(desafio);

        var reloj = new RelojPruebaS1(BaseUtc.AddMinutes(1));
        var handler = new VerificarSegundoFactorHandler(
            usuarios, tipos, desafios, new ServicioSesionFalso(), reloj, new ConfiguracionAutenticacion2Fa(), new UnidadTrabajoIdentidadFalsa());

        var sesion = await handler.Handle(new VerificarSegundoFactorCommand(desafio.Id, "777888"), CancellationToken.None);
        Assert.True(sesion.SegundoFactorVerificado);

        var exReuso = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new VerificarSegundoFactorCommand(desafio.Id, "777888"), CancellationToken.None));
        Assert.Equal("SEGUNDO_FACTOR_YA_USADO", exReuso.Codigo);
    }

    [Fact]
    public async Task Verificar2Fa_TresFallosActivanBloqueoDeUnaHora_YReenvioSeBloquea()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (_, _, admin, _) = CrearEscenarioBase(usuarios, tipos);

        var desafios = new Desafio2FaRepositoryEnMemoria();
        var desafio = DesafioSegundoFactor.Crear(admin.Id, CanalCodigo.SMS, "123456", BaseUtc, 10, false);
        desafios.Items.Add(desafio);

        var reloj = new RelojPruebaS1(BaseUtc.AddMinutes(1));
        var config = new ConfiguracionAutenticacion2Fa();
        var uow = new UnidadTrabajoIdentidadFalsa();
        var verificar = new VerificarSegundoFactorHandler(
            usuarios, tipos, desafios, new ServicioSesionFalso(), reloj, config, uow);

        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            verificar.Handle(new VerificarSegundoFactorCommand(desafio.Id, "000001"), CancellationToken.None));
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            verificar.Handle(new VerificarSegundoFactorCommand(desafio.Id, "000002"), CancellationToken.None));
        var ex3 = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            verificar.Handle(new VerificarSegundoFactorCommand(desafio.Id, "000003"), CancellationToken.None));

        Assert.Equal("BLOQUEO_2FA_ACTIVO", ex3.Codigo);
        Assert.True(admin.EstaBloqueado2Fa(reloj.AhoraUtc));

        var reenviar = new ReenviarSegundoFactorHandler(
            usuarios, desafios, new CanalEnvioCodigoFalso(), new GeneradorCodigoFijo(), reloj, config, uow);
        var exReenvio = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            reenviar.Handle(new ReenviarSegundoFactorCommand(admin.Id), CancellationToken.None));
        Assert.Equal("BLOQUEO_2FA_ACTIVO", exReenvio.Codigo);
    }

    [Fact]
    public async Task Recuperar2Fa_SiempreEnviaPorCorreoEInvalidaDesafiosPrevios()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (_, _, admin, _) = CrearEscenarioBase(usuarios, tipos);

        var desafios = new Desafio2FaRepositoryEnMemoria();
        var previo = DesafioSegundoFactor.Crear(admin.Id, CanalCodigo.SMS, "999999", BaseUtc.AddMinutes(-1), 10, false);
        desafios.Items.Add(previo);

        var canal = new CanalEnvioCodigoFalso();
        var handler = new RecuperarSegundoFactorHandler(
            usuarios, desafios, canal, new GeneradorCodigoFijo("444555"), new RelojPruebaS1(BaseUtc),
            new ConfiguracionAutenticacion2Fa(), new UnidadTrabajoIdentidadFalsa());

        var res = await handler.Handle(new RecuperarSegundoFactorCommand("directora@ascenso.org"), CancellationToken.None);

        Assert.Equal(CanalCodigo.CORREO, res.CanalEnviado);
        Assert.NotNull(previo.InvalidadoEnUtc);
        Assert.Single(canal.Envios);
        Assert.True(canal.Envios[0].EsRecuperacion);
        Assert.Equal("directora@ascenso.org", canal.Envios[0].Destino);
    }

    // ── OTP vinculado a operación sensible ────────────────────────────────────

    [Fact]
    public async Task OtpOperacion_SolicitarValidarIdempotenteYRechazarReusoConOtroOperationId()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (_, _, admin, _) = CrearEscenarioBase(usuarios, tipos);

        var desafios = new DesafioOtpRepositoryEnMemoria();
        var bloqueos = new BloqueoOtpRepositoryEnMemoria();
        var reloj = new RelojPruebaS1(BaseUtc);
        var config = new ConfiguracionAutenticacion2Fa();
        var uow = new UnidadTrabajoIdentidadFalsa();

        var solicitar = new SolicitarDesafioOtpHandler(
            usuarios, desafios, bloqueos, new CanalEnvioCodigoFalso(), new GeneradorCodigoFijo("321654"), reloj, config, uow);
        var validar = new ValidarYConsumirOtpHandler(desafios, bloqueos, reloj, config, uow);

        var emitido = await solicitar.Handle(
            new SolicitarDesafioOtpCommand(admin.Id, TipoOperacionSensible.CONFIRMAR_PAGO, "pago-42", CanalCodigo.CORREO),
            CancellationToken.None);

        var opId = Guid.NewGuid();
        var ok1 = await validar.Handle(
            new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.CONFIRMAR_PAGO, "pago-42", emitido.ChallengeId, "321654", opId),
            CancellationToken.None);
        var okIdempotente = await validar.Handle(
            new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.CONFIRMAR_PAGO, "pago-42", emitido.ChallengeId, "321654", opId),
            CancellationToken.None);

        Assert.True(ok1.Consumido);
        Assert.True(okIdempotente.Consumido);

        var exReuso = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            validar.Handle(
                new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.CONFIRMAR_PAGO, "pago-42", emitido.ChallengeId, "321654", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("OTP_REUTILIZADO", exReuso.Codigo);
    }

    [Fact]
    public async Task OtpOperacion_VinculoDistintoYExpiradoYBloqueoPorTresIntentos()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (_, _, admin, _) = CrearEscenarioBase(usuarios, tipos);

        var desafios = new DesafioOtpRepositoryEnMemoria();
        var bloqueos = new BloqueoOtpRepositoryEnMemoria();
        var reloj = new RelojPruebaS1(BaseUtc);
        var config = new ConfiguracionAutenticacion2Fa();
        var uow = new UnidadTrabajoIdentidadFalsa();

        var solicitar = new SolicitarDesafioOtpHandler(
            usuarios, desafios, bloqueos, new CanalEnvioCodigoFalso(), new GeneradorCodigoFijo("555666"), reloj, config, uow);
        var validar = new ValidarYConsumirOtpHandler(desafios, bloqueos, reloj, config, uow);

        var desafio1 = await solicitar.Handle(
            new SolicitarDesafioOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-1", CanalCodigo.CORREO),
            CancellationToken.None);

        // Vínculo distinto (otro recurso) -> OTP_VINCULO_INVALIDO
        var exVinculo = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            validar.Handle(
                new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-otra", desafio1.ChallengeId, "555666", Guid.NewGuid()),
                CancellationToken.None));
        Assert.Equal("OTP_VINCULO_INVALIDO", exVinculo.Codigo);

        // Tres códigos incorrectos -> OTP_BLOQUEADO y nueva solicitud bloqueada
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            validar.Handle(new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-1", desafio1.ChallengeId, "000001", Guid.NewGuid()), CancellationToken.None));
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            validar.Handle(new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-1", desafio1.ChallengeId, "000002", Guid.NewGuid()), CancellationToken.None));
        var exBloqueo = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            validar.Handle(new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-1", desafio1.ChallengeId, "000003", Guid.NewGuid()), CancellationToken.None));
        Assert.Equal("OTP_BLOQUEADO", exBloqueo.Codigo);

        var exNuevaSolicitud = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            solicitar.Handle(new SolicitarDesafioOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-1", CanalCodigo.CORREO), CancellationToken.None));
        Assert.Equal("OTP_BLOQUEADO", exNuevaSolicitud.Codigo);

        // Tras vencer el bloqueo y emitir otro código, expiración tras superar los 15 minutos -> OTP_EXPIRADO
        reloj.AhoraUtc = BaseUtc.AddHours(2);
        var desafio2 = await solicitar.Handle(
            new SolicitarDesafioOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-1", CanalCodigo.CORREO),
            CancellationToken.None);
        reloj.AhoraUtc = reloj.AhoraUtc.AddMinutes(16);

        var exExpirado = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            validar.Handle(new ValidarYConsumirOtpCommand(admin.Id, TipoOperacionSensible.REVOCAR_BECA, "beca-1", desafio2.ChallengeId, "555666", Guid.NewGuid()), CancellationToken.None));
        Assert.Equal("OTP_EXPIRADO", exExpirado.Codigo);
    }

    // ── Gestión de tipos de usuario y usuarios internos ───────────────────────

    [Fact]
    public async Task TiposUsuario_CrearDuplicadoActualizarPermisosCierraSesionesYEliminarProtegido()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (tipoDireccion, tipoAsistente, admin, basico) = CrearEscenarioBase(usuarios, tipos);

        var keycloak = new KeycloakFalso();
        var uow = new UnidadTrabajoIdentidadFalsa();

        var crear = new CrearTipoUsuarioHandler(usuarios, tipos, uow);
        var creado = await crear.Handle(
            new CrearTipoUsuarioCommand(admin.Id, "Auditoría Externa", new[] { CatalogoPermisos.ConsultasResponder }),
            CancellationToken.None);
        Assert.Equal("Auditoría Externa", creado.Nombre);

        var exDup = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            crear.Handle(new CrearTipoUsuarioCommand(admin.Id, "Auditoría Externa", new[] { CatalogoPermisos.ConsultasResponder }), CancellationToken.None));
        Assert.Equal("TIPO_USUARIO_DUPLICADO", exDup.Codigo);

        // Actualizar permisos del rol de Pedro invalida sus sesiones en Keycloak
        var selloAnterior = basico.SelloSeguridad;
        var actualizar = new ActualizarPermisosTipoUsuarioHandler(usuarios, tipos, keycloak, uow);
        await actualizar.Handle(
            new ActualizarPermisosTipoUsuarioCommand(admin.Id, tipoAsistente.Id, new[] { CatalogoPermisos.FinanzasConsultar }, true),
            CancellationToken.None);

        Assert.NotEqual(selloAnterior, basico.SelloSeguridad);
        Assert.Contains("kc-basico", keycloak.SesionesCerradas);

        // Eliminar predefinido o en uso falla; eliminar el sin usuarios funciona
        var eliminar = new EliminarTipoUsuarioHandler(usuarios, tipos, uow);
        var exPredef = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            eliminar.Handle(new EliminarTipoUsuarioCommand(admin.Id, tipoDireccion.Id), CancellationToken.None));
        Assert.Equal("TIPO_PREDEFINIDO_PROTEGIDO", exPredef.Codigo);

        var exEnUso = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            eliminar.Handle(new EliminarTipoUsuarioCommand(admin.Id, tipoAsistente.Id), CancellationToken.None));
        Assert.Equal("TIPO_USUARIO_EN_USO", exEnUso.Codigo);

        await eliminar.Handle(new EliminarTipoUsuarioCommand(admin.Id, creado.Id), CancellationToken.None);
        Assert.DoesNotContain(tipos.Items, t => t.Id == creado.Id);
    }

    [Fact]
    public async Task UsuariosInternos_CrearValidarDuplicadosYCambiarRolesCierraSesionYBloqueaAutoEscalamiento()
    {
        var usuarios = new UsuarioRepositoryEnMemoria();
        var tipos = new TipoUsuarioRepositoryEnMemoria();
        var (tipoDireccion, tipoAsistente, admin, basico) = CrearEscenarioBase(usuarios, tipos);

        var keycloak = new KeycloakFalso();
        var uow = new UnidadTrabajoIdentidadFalsa();

        var crear = new CrearUsuarioInternoHandler(usuarios, tipos, keycloak, uow);
        var nuevo = await crear.Handle(
            new CrearUsuarioInternoCommand(
                admin.Id,
                "V-28999000",
                "Sofía Enlace",
                "sofia@ucab.edu.ve",
                "+584141112233",
                new[] { tipoAsistente.Id }),
            CancellationToken.None);
        Assert.Equal("Sofía Enlace", nuevo.NombreCompleto);
        Assert.Contains("sofia@ucab.edu.ve", keycloak.UsuariosCreados);

        var exCedula = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            crear.Handle(new CrearUsuarioInternoCommand(admin.Id, "V-28999000", "Otra", "otra@ucab.edu.ve", "+584141112234", new[] { tipoAsistente.Id }), CancellationToken.None));
        Assert.Equal("CEDULA_DUPLICADA", exCedula.Codigo);

        var exCorreo = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            crear.Handle(new CrearUsuarioInternoCommand(admin.Id, "V-28999001", "Otra", "sofia@ucab.edu.ve", "+584141112234", new[] { tipoAsistente.Id }), CancellationToken.None));
        Assert.Equal("CORREO_DUPLICADO", exCorreo.Codigo);

        // Cambiar roles cierra sesión en Keycloak; auto-escalamiento de un no-dirección es bloqueado
        var cambiar = new CambiarRolesUsuarioHandler(usuarios, tipos, keycloak, uow);
        var actualizado = await cambiar.Handle(
            new CambiarRolesUsuarioCommand(admin.Id, basico.Id, new[] { tipoDireccion.Id }),
            CancellationToken.None);
        Assert.True(actualizado.RequiereSegundoFactor);
        Assert.Contains("kc-basico", keycloak.SesionesCerradas);

        var exAuto = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cambiar.Handle(new CambiarRolesUsuarioCommand(nuevo.Id, nuevo.Id, new[] { tipoDireccion.Id }), CancellationToken.None));
        Assert.Equal("AUTO_ESCALAMIENTO_BLOQUEADO", exAuto.Codigo);

        var listar = new ListarUsuariosHandler(usuarios, tipos);
        var todos = await listar.Handle(new ListarUsuariosQuery(admin.Id), CancellationToken.None);
        Assert.Equal(3, todos.Count);
    }
}
