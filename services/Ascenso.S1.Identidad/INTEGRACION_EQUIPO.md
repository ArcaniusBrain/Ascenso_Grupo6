# Integración del Equipo — S1 · Identidad y Acceso (`Ascenso.S1.Identidad`)

Este documento registra los cambios que otros integrantes hicieron en S1 para conectar sus servicios, con los puntos exactos en el código. **S1 es de Jesús**: cualquier cambio aquí se le avisa antes de fusionar.

---

## Sesión con alcance y programas asignados (`preparar-base-frontend-becas`, `HU-37.1`, `HU-37.2`, Sebas)

- **Por qué:** S4 autoriza al becario por su cédula (`X-Actor-Cedula`), S5 al enlace por su universidad (`X-Actor-Universidad-Id`) y todos los servicios al coordinador por sus programas (`X-Actor-Programas`). La sesión no traía ninguno de los tres datos, así que nadie con esos roles podía operar desde la web.
- **Programas asignados:** `Usuario` ya tenía `ProgramasAsignados` en memoria (columna `programas_asignados_json`). Ahora es una parte del agregado, `ProgramaAsignado`, guardada en la tabla hija `s1_identidad.usuarios_programas` (`usuario_id`, `programa_id`, clave compuesta e índice por programa).
  - Migración `AgregarProgramasAsignados`: crea la tabla, copia lo que hubiera en la columna JSON y luego la elimina. El `Down` hace el camino inverso.
  - Método de dominio `Usuario.AsignarProgramas(programaIds, tipos)`: reemplaza la lista, quita duplicados, rechaza `Guid.Empty` (`PROGRAMA_ID_INVALIDO`, 422) y solo admite programas si el usuario tiene el rol **Coordinador** (`PROGRAMAS_SOLO_COORDINADOR`, 422). Sube `Version`. No cambia `SelloSeguridad`: el cambio se aplica en la siguiente sesión, como dice la spec.
  - El rol se reconoce por `TipoUsuario.NombreNormalizado == "COORDINADOR"` (`Usuario.NombreNormalizadoRolCoordinador`).
- **Ruta nueva:** `PUT /api/v1/usuarios/{usuarioId}/programas` con `{ "programaIds": [...] }`. Solo Dirección (`usuarios.gestionar`); otro rol → 403 `ACCESO_DENEGADO_IDENTIDAD` (`MotorAutorizacionS1.ValidarAsignacionDeProgramas`; un coordinador que intenta asignarse programas recibe «No puedes asignarte programas.»). S1 no valida los programas contra S2 (ADR-02).
- **Alta:** `POST /api/v1/usuarios` ya aceptaba `programasAsignados`; ahora aplica la misma validación del rol coordinador.
- **`UsuarioDto`:** agrega `programasAsignados` al final (listado, alta, cambio de roles y la ruta nueva).
- **Sesión:** `SesionAutenticadaDto` agrega al final `cedula` (normalizada), `universidadId` (la del enlace, o `null`) y `programasAsignados` (vacía si no tiene). Se llenan en `ServicioSesionAutenticadaJwt`, así que llegan en `POST /api/v1/auth/login` (roles sin segundo factor) y en `POST /api/v1/auth/2fa/verificar`. El JWT no cambia.
- **Enums como texto:** `ChallengeRequest` (`operacion`, `canal`), `OtpInternoCommandRequest.Operacion` y `CrearUsuarioInternoRequest.CanalPreferido` usan `JsonStringEnumConverter` **solo en la entrada**, con atributos en esos records. Aceptan `"REVOCAR_BECA"`/`"CORREO"` y siguen aceptando números. Las respuestas de S1 no cambian: `canalPreferido`, `estado` y `canalEnviado` siguen saliendo como número.
- **Pruebas:** `HU37_1_Direccion_Asigna_Programas_Al_Coordinador_Y_La_Sesion_Lleva_El_Alcance` (`IdentidadApiIntegracionTests.cs`), `Design12_Challenge_Acepta_Operacion_Y_Canal_Como_Texto_O_Numero` (`OtpOperacionApiIntegracionTests.cs`) y tres pruebas de dominio en `IdentidadDominioTests.cs`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | `ProgramasAsignados` como tabla hija `usuarios_programas` (parte `ProgramaAsignado`), método `Usuario.AsignarProgramas` y migración `AgregarProgramasAsignados` que reemplaza la columna `programas_asignados_json` | Jesús (dueño de S1) | Cambio de dominio y de esquema en un servicio de otro integrante (DDD v3.3: `Usuario` tiene `programasAsignados`). | **Pendiente** |
| 2 | Campos nuevos `cedula`, `universidadId` y `programasAsignados` al final de `SesionAutenticadaDto` y `programasAsignados` en `UsuarioDto` | Jesús (dueño de S1) | Cambia la respuesta de login y 2FA que consume el BFF; los campos son aditivos. | **Pendiente** |
| 3 | Ruta nueva `PUT /api/v1/usuarios/{usuarioId}/programas` (solo Dirección; 422 si el usuario no es coordinador) y la misma regla en el alta | Jesús (dueño de S1 y de la pantalla `/usuarios`, RF-37) | Ruta nueva en S1; la pantalla `/usuarios` agregará el selector de programas (tarea 2.3). | **Pendiente** |
| 4 | `JsonStringEnumConverter` solo en los cuerpos de entrada (`ChallengeRequest`, `OtpInternoCommandRequest`, `CrearUsuarioInternoRequest`); las respuestas siguen con números | Jesús (dueño de S1) | `openapi.yaml` ya declaraba `operacion` y `canal` como texto, pero S1 solo aceptaba números (design §12). | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo.

### Corregido en el frontend de este cambio (para que Jesús lo revise)

| # | Qué se corrigió | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 5 | `UsuariosVista.tsx` envía `canalPreferido` como texto (`"CORREO"`/`"SMS"`), y `normalizarCanalCodigo` y `etiquetaCanalPreferido` leen `1` como SMS | Jesús (dueño de `/usuarios` y del flujo de acceso) | El enum es `CORREO = 0`, `SMS = 1`: la pantalla guardaba SMS al elegir correo, mandaba `2` (que no existe) al elegir SMS y mostraba como correo un `canalEnviado: 1`. | **Pendiente** |
| 6 | El BFF guarda en la sesión el código del rol: mayúsculas, sin tildes y con `_` en lugar de espacios (`normalizarRol`) | Jesús (dueño de S1) | S1 arma `roles` con `TipoUsuario.Nombre`. El sembrador de desarrollo usa `DIRECCION`, pero un tipo creado como «Dirección» no coincidiría con `DIRECCION`, que es lo que comparan S2, S4, S6 y la navegación. Queda por decidir si S1 también debe devolver `NombreNormalizado`. | **Pendiente** |


---

## Rol de becario al aceptar la oferta y proyección de personas en S4 (`mostrar-ofertas-compromiso-historial`, RF-16 y RF-18)

Sin cambios de código en S1. Las pantallas de ofertas y del historial dependen de dos datos que hoy S1 no entrega (detalle en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`, sección del mismo cambio).

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Al aceptar la oferta (`OfertaAceptada.v1`), S1 cambia el tipo de usuario de `POSTULANTE` a `BECARIO` (H7) | Jesús (S1) y Leonel (S4) | La barra del becario («Becas») no aparece a quien acaba de aceptar. Mientras tanto, S4 y el frontend admiten `POSTULANTE` como titular. | **Pendiente** |
| 2 | S1 publica o expone la cédula y el nombre de la persona para la proyección `referencia_personas` de S4 (`UsuarioRegistrado.v1` no trae el nombre, H9) | Jesús (S1) y Leonel (consumidor en S4) | El historial de becas omite becas sin persona proyectada y la bandeja de ofertas muestra «—» como nombre. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** aquí y en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.
