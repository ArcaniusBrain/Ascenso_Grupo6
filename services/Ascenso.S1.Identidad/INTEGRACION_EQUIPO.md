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

### Observaciones para Jesús (fuera de este cambio)

- `UsuariosVista.tsx` envía `canalPreferido: 2` para SMS y `1` para correo, pero el enum es `CORREO = 0`, `SMS = 1`. Con el texto ya aceptado, la pantalla puede enviar `"SMS"`/`"CORREO"`.
- Por la misma razón, `normalizarCanalCodigo` y `etiquetaCanalPreferido` del frontend leen `2` como SMS, pero S1 responde `canalEnviado: 1` para SMS, que hoy se muestra como correo.
- Los nombres de los tipos de usuario son «Dirección», «Coordinador», «Finanzas»… y la sesión los devuelve así en `roles`. S4 y el frontend comparan con `DIRECCION`, `COORDINADOR`, `FINANZAS` (sin tilde), así que «Dirección» no coincide con `DIRECCION`. Conviene acordar quién normaliza el rol (S1 en la sesión o el BFF al armar `X-Actor-Rol`).
