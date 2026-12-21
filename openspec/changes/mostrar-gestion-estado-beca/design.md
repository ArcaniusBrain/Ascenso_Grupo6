# Design — `mostrar-gestion-estado-beca` (RF-21 · RF-22 · frontend)

## Context

- **Requisito previo:** `preparar-base-frontend-becas`. De ahí salen la sesión con `X-Actor-Cedula` y `X-Actor-Programas`, la página `/becas/[id]` con `DetalleBeca` y las secciones de `lib/becas/secciones.ts`, el resumen de beca (`GET /api/v1/becas/{becaId}`), los tokens `rem` y los componentes `TablaResponsive`, `ConfirmacionConCodigo`, `CampoArea` y `CampoFecha`. Este cambio no repite nada de eso.
- **Molde:** `mostrar-reporte-institucional` (archivado el 2026-12-17). Página de servidor con `llamarBackendDesdeBff`, componente de cliente con `lib/bff/client.ts`, mensajes literales del backend y lógica probada en `lib/` (D7: Vitest en `node`, sin `jsdom`).
- **Backend ya en `main` (S4, Sebas):** `suspender-beca`, `revocar-beca` y `excluir-beca-revocada-del-doble-beneficio`. Agregados y piezas del DDD que intervienen, sin cambios:
  - `Beca` (S4) con su entidad `Suspension` (tipo `SUSPENSION` o `PAUSA`, motivo, acción requerida, fecha de revisión o indefinida, marca de aviso enviado). Métodos `Suspender`, `Reanudar`, `ValidarRevocacion`, `Revocar` y `AccionesDisponibles` (máquina de estados de `DDD_v3.3 §15.2`).
  - `RegistroDecision` (`SUSPENSION`, `REANUDACION`, `REVOCACION`) en la misma transacción que la beca (ADR-12, D-6).
  - Eventos ya publicados: `BecaSuspendida.v1`, `BecaActivada.v1`, `BecaRevocada.v1` y `RevisionSuspensionAlcanzada.v1`. Este cambio no agrega ni modifica eventos.
  - Código de un solo uso en S1 (ADR-10, R4a–R4c, R42); S4 lo consume por la llamada privada `S4 → S1` de la lista cerrada (ADR-02 §3.1, punto 3).
- **Figma** «ASCENSO — Diseño mejorado» (archivo `O6cSuVpUirhAEekNpwsH72`):
  - **09 · Becario — Mi beca** (`26:642`): franja de estado, aviso a todo el ancho y secciones en superficies propias. De aquí salen la sección del becario y el lugar de la sección del coordinador.
  - **10 · Finanzas — Confirmar desembolso con código** (`29:629`): panel lateral con resumen, seis casillas, «Reenviar código», Cancelar y Confirmar, y la nota del registro de decisiones. Es el molde de la revocación (ya lo implementa `ConfirmacionConCodigo`).
  - **07 · Coordinador — Ranking** (`16:268`) y **08 · Coordinador — Programa: presupuesto y cupo** (`26:507`): referencia de la bandeja `/suspensiones`.
  - **No hay pantalla en Figma** para las acciones del coordinador sobre una beca ni para la bandeja de suspensiones. Se componen con los componentes de la base y los principios del sistema (una superficie por idea, un botón primario por vista, ámbar y rojo solo para avisos y acciones irreversibles). Al planificar no se pudieron tomar capturas: el MCP de Figma llegó a su límite de llamadas. Se revisan contra Figma al implementar (tarea 5.2).

## Goals / Non-Goals

**Goals:**
- El coordinador suspende, reanuda y revoca desde el detalle de la beca, y ve solo las acciones que proceden.
- El becario ve su suspensión con el motivo, lo que debe resolver y la fecha de revisión.
- El coordinador ve en una bandeja las suspensiones de sus programas que llegaron a su fecha de revisión.
- Todo usable desde 20 rem de ancho y con letra de 24 px.

**Non-Goals:**
- Reactivar tras pausa (RF-27, bloque de pausas) y aplicar una consecuencia de permanencia (RF-25, bloque de permanencia), aunque usen las mismas rutas de acciones y de suspensión.
- El correo de suspensión y el aviso de revisión (RF-29, S6, Daniel).
- La liberación de presupuesto y cupo (HU-22.2): es de S2 y se ve en `/programas/[id]`, que ya existe.
- La exclusión del doble beneficio: solo backend, ya en `main`.
- Validar en el cliente las reglas de negocio: la autoridad es S4 y sus mensajes se muestran tal cual.

## Decisions

### D1. Inventario de rutas (verificado en el código, no solo en `openapi.yaml`)

Todas pasan por el BFF (`api/bff/[...path]`), que agrega `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula`, `X-Actor-Programas` y `X-Correlation-Id`. Los errores son `application/problem+json` con `detail` y la extensión `code` (`Program.cs` de S4).

| Pantalla | Método y ruta | Servicio · controlador | Rol que autoriza | Entrada | Salida |
|---|---|---|---|---|---|
| Detalle (ambas secciones) | `GET /api/v1/becas/{becaId}` | S4 (base) | titular, coordinador del programa, `DIRECCION`, `FINANZAS` | — | resumen de la base (estado incluido) |
| Estado de la beca | `GET /api/v1/becas/{becaId}/acciones` | S4 · `GestionBecaController.Acciones` | `COORDINADOR` con el programa en `X-Actor-Programas` (`ExigirCoordinadorDePrograma`); otro, `403` | — | `AccionesBecaDto { becaId, estado, acciones[{ accion: Suspender\|Reanudar\|Revocar\|ReactivarTrasPausa, disponible, motivoNoDisponible }] }` |
| Estado de la beca y Tu suspensión | `GET /api/v1/becas/{becaId}/suspension` | S4 · `GestionBecaController.SuspensionVigente` | coordinador del programa o `BECARIO` cuya `X-Actor-Cedula` es la del titular (`ExigirCoordinadorOBecarioDueno`); otro, `403` | — | `SuspensionVigenteDto { becaId, suspensionId, tipo: SUSPENSION\|PAUSA, motivo, accionRequerida, fechaRevision?, indefinida, inicioUtc }`; sin suspensión, `404` con `code: SUSPENSION_NO_VIGENTE` |
| Suspender | `POST /api/v1/becas/{becaId}/suspender` | S4 · `Suspender` | coordinador del programa | `{ motivo, accionRequerida, fechaRevision: "aaaa-mm-dd" \| null, indefinida }` | `OperacionBecaConfirmada { id, estado, correlationId, version }` |
| Reanudar | `POST /api/v1/becas/{becaId}/reanudar` | S4 · `Reanudar` | coordinador del programa | `{ justificacion }` | `OperacionBecaConfirmada` |
| Revocar, paso 1 | `POST /api/v1/becas/{becaId}/revocacion/validar` | S4 · `ValidarRevocacion` | coordinador del programa | `{ motivo, incumplimientoGrave }` | `204` |
| Revocar, paso 2 | `POST /api/v1/otp/challenges` | S1 · `Program.cs` (minimal API) | cualquier usuario autenticado (`X-Actor-Usuario-Id`) | `{ operacion: REVOCAR_BECA, resourceId: becaId, canal: CORREO\|SMS }` | `{ challengeId, expiraEnUtc }` |
| Revocar, paso 3 | `POST /api/v1/becas/{becaId}/revocar` | S4 · `Revocar` | coordinador del programa | `{ justificacion, incumplimientoGrave, operationId, otp: { challengeId, codigo } }` | `OperacionBecaConfirmada` |
| Bandeja `/suspensiones` | `GET /api/v1/becas/suspensiones/vigentes` (**nueva**, D7) | S4 · `GestionBecaController` | `COORDINADOR` con programas asignados; otro, `403` | — | lista de `SuspensionVigenteProgramaDto` (D7) |

Cabeceras de actor que lee cada controlador: `GestionBecaController.ResolverActor` usa `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula` y `X-Actor-Programas`, más `X-Correlation-Id` en suspender. S1 solo usa `X-Actor-Usuario-Id`. Ninguna ruta usa `X-Actor-Universidad-Id`.

Códigos de estado que la interfaz distingue: `403` (sin datos), `404` (beca inexistente o sin suspensión), `409` (estado cambió, concurrencia o `REVOCACION_NO_CONFIRMADA`), `422` (reglas y código inválido), `429` (`OTP_BLOQUEADO`) y `503` (`OTP_NO_DISPONIBLE`).

### D2. Dos secciones en `/becas/[id]`, declaradas en `lib/becas/secciones.ts`

| Sección | Archivo | Roles | Cuándo se pinta |
|---|---|---|---|
| «Estado de la beca» | `components/becas/secciones/GestionEstadoBeca.tsx` | `COORDINADOR` | siempre (S4 decide qué acciones hay) |
| «Tu suspensión» (aviso bajo la franja, ajuste de Figma 21) | `components/becas/secciones/AvisoSuspensionBecario.tsx` | `BECARIO` | solo si el resumen dice *Suspendida* y la suspensión es de tipo `SUSPENSION` |

- Con tipo `PAUSA`, «Tu suspensión» no se pinta: la pausa la muestra el bloque de RF-27.
- `DIRECCION` y `FINANZAS` no ven ninguna de las dos. S4 no les deja consultar acciones ni suspensiones, y si Dirección puede suspender o revocar es la pregunta abierta HU-21.1 #3 y HU-22.1 #4. Ven el estado en la franja de la base.

### D3. Qué ve y hace cada rol

**Coordinador del programa: sección «Estado de la beca»** (una superficie, `SeccionPanel`):
- **Suspensión vigente** (si la hay y es de tipo `SUSPENSION`), con `FilaDato`: Motivo, Lo que el becario debe resolver, Fecha de revisión (`15/11/2026`) o «Indefinida: se resolverá de forma manual», y Suspendida desde.
- **Acciones:** un botón por acción de RF-21 y RF-22 que S4 marca disponible:
  - «Suspender» y «Reanudar»: `secundario`.
  - «Revocar»: `peligro` (rojo), siempre al final.
  - No hay botón primario en la sección. El primario de la página es de la franja o de otro bloque, y cada ventana tiene el suyo.
- **Motivos de lo no disponible** (`lib/gestion-estado-beca/acciones.ts`, D6):
  - Si no hay ninguna de las tres acciones disponible, se muestran los `motivoNoDisponible` de S4, sin repetir (HU-21.1 E4, HU-21.2 E4 y E5, HU-22.1 E5, E8 y E9).
  - Si la beca está *Suspendida* y «Reanudar» no está disponible (pausa), se muestra su motivo junto a las acciones que sí hay (HU-21.2 E3).
  - En cualquier otro caso solo se muestran botones.
  - `ReactivarTrasPausa` se ignora en esta sección: es del bloque de pausas.
- **Estados:**
  - Cargando: esqueleto de la superficie.
  - `403`: «Solo el coordinador del programa de esta beca puede gestionarla.» (el `detail` de S4, tal cual), sin datos.
  - Otro error: el `detail` en un `Aviso` de peligro, con «Reintentar».

**Ventana «Suspender beca»** (`Modal`, una vista):
- Campos:
  - `CampoArea` «Motivo de la suspensión».
  - `CampoArea` «Lo que el becario debe resolver».
  - `CampoFecha` «Fecha de revisión».
  - Casilla «Suspensión indefinida (sin fecha de revisión)». Al marcarla, la fecha se vacía y se deshabilita. Así nunca se envían las dos.
- Primario: «Confirmar suspensión». Secundario: «Cancelar».
- Envía tal cual lo escrito. Los errores (`422`, `409`) se muestran en la ventana con el `detail` literal, sin cerrarla:
  - «Debes indicar el motivo de la suspensión.» (HU-21.1 E9).
  - «Indica una fecha de revisión o marca la suspensión como indefinida.» (HU-21.1 E2).
  - «Indica lo que el becario debe resolver para reanudar.» (texto propuesto de S4).
- Con éxito: cierra, refresca la página (`router.refresh()`) y la franja muestra *Suspendida*.

**Ventana «Reanudar beca»:**
- `CampoArea` «Justificación». Primario «Confirmar reanudación».
- Errores literales: «Debes justificar la reanudación.» (HU-21.2 E2).
- Si otro coordinador reanudó antes, S4 responde `409` con «La beca ya no está suspendida.» o con «La beca fue modificada por otro usuario. Recarga e intenta nuevamente.». Se muestra ese texto y se recargan las acciones (HU-21.2 E6).

**Revocación** (D5).

**Becario titular: sección «Tu suspensión»:**
- Un `Aviso` ámbar a todo el ancho, como el aviso de Figma 09, sin botón.
- Título: «Tu beca está suspendida».
- `FilaDato` para «Motivo», «Lo que debes resolver» y «Fecha de revisión» (`15/11/2026`), o la frase «Sin fecha de revisión: la suspensión se resolverá de forma manual.» (HU-21.1 FA-4, paso 8).
- La acción para hablar con la Fundación es «Hacer una consulta», de la franja de la base; esta sección no agrega otra.
- Estados:
  - Cargando: esqueleto.
  - `404` con `SUSPENSION_NO_VIGENTE`: no se pinta (la beca cambió entre el resumen y la consulta).
  - Otro error: `Aviso` con el `detail`.

**Coordinador: bandeja `/suspensiones`** (página propia; D7):
- `TablaResponsive` (tarjetas por debajo de `md`), con columnas Becario (nombre y cédula), Programa, Motivo, Fecha de revisión, Revisión y la acción «Abrir beca» (`terciario`, enlace a `/becas/{id}`).
- La columna Revisión usa `Estado`:
  - «Revisión pendiente» en ámbar, si la fecha llegó en UTC-4.
  - «Programada» en neutro.
  - «Indefinida» en neutro.
- Orden: primero las de revisión pendiente, por fecha ascendente; luego las programadas, por fecha; al final las indefinidas.
- Sin botón primario: la vista solo consulta. La decisión se toma en el detalle (HU-21.3 paso 6).
- Estados:
  - Vacío: «No hay becas suspendidas en tus programas.».
  - `403`: el `detail` de S4, sin filas.
  - Cargando: esqueleto de la tabla.

Los textos que no salen de una HU (títulos, etiquetas, vacíos y la frase de indefinida) son **propuestos** y se confirman en la revisión del PR.

### D4. Fechas

`fechaRevision` es `DateOnly` (`aaaa-mm-dd`, UTC-4). Se muestra como `dd/mm/aaaa` partiendo el texto, **sin** `new Date()`, para que la zona del navegador no la corra un día. `inicioUtc` se muestra con `formatearFechaCorta` de `lib/formato.ts`. Al suspender, `CampoFecha` entrega el mismo `aaaa-mm-dd`.

> **Ajuste (20-dic-2026, decisión de Sebas):** el formato `dd/mm/aaaa` se reemplaza por el formato único de la base, `formatearFechaCorta` de `lib/formato.ts` («15 nov 2026»), en la sección «Estado de la beca», en el aviso del becario y en la bandeja. `formatearFechaCorta` toma un `aaaa-mm-dd` tal cual, sin `new Date()`, así que la zona del navegador sigue sin correr el día. Se borró `formatearFechaRevision`. Donde este documento dice `15/11/2026`, hoy se muestra «15 nov 2026».

### D5. Revocación en tres pasos (HU-22.1, R4a–R4c, R42)

1. **Ventana «Revocar beca»:**
   - `CampoArea` «Motivo de la revocación» y la casilla «La revocación se debe a un incumplimiento grave».
   - Debajo, la nota fija: «La revocación es definitiva: la beca no vuelve a activarse.» (texto propuesto; regla de HU-22.1).
   - Primario: «Continuar». Llama a `revocacion/validar`.
   - Si responde `422` o `409`, el `detail` se muestra en la ventana y **no se pide código** (HU-22.1 E4 y E7).
2. **Con `204`, se abre `ConfirmacionConCodigo`** con:
   - el resumen en `FilaDato`: Becario, Programa, Estado actual, Motivo, e Incumplimiento grave Sí/No;
   - la operación `REVOCAR_BECA` y el recurso `becaId`;
   - el canal que elige la persona (correo o SMS, R4a), como lo resuelva la base;
   - el botón de confirmar «Revocar beca» con variante `peligro`.
3. **Confirmar** llama a `revocar` con `operationId`. La interfaz genera ese `operationId` (`crypto.randomUUID()`) por cada código pedido y lo reutiliza si se reintenta el envío del mismo código.
   - `200`: cierra y refresca la página. La franja muestra *Revocada* y la sección ya no ofrece acciones.
   - `422 OTP_INVALIDO`: «El código no es válido. Solicita uno nuevo.» (HU-22.1 E3 y FA-1). El panel sigue abierto y ofrece «Reenviar código».
   - `429 OTP_BLOQUEADO`: el `detail` de S1 o S4 («Superaste los 3 intentos fallidos…»). Se deshabilitan Confirmar y Reenviar (FA-7).
   - `503 OTP_NO_DISPONIBLE`: «No se pudo verificar el código. Intenta de nuevo en unos minutos.».
   - `409 REVOCACION_NO_CONFIRMADA` (el código ya se consumió, R42): «No se pudo completar la revocación. Solicita un código nuevo e inténtalo otra vez.». Se descarta el código y se genera un `operationId` nuevo al pedir otro.
   - `409` de estado: el `detail` y se recargan las acciones.

La máquina de pasos (`formulario → validando → codigo → confirmando → hecha | error`) vive en `lib/gestion-estado-beca/revocacion.ts` y se prueba ahí. El panel solo la conecta.

### D6. Lógica en `lib/gestion-estado-beca/` (molde D7 de `mostrar-reporte-institucional`)

- `acciones.ts`: `armarAccionesGestion(acciones, estado)` devuelve los botones de RF-21 y RF-22 (con su variante) y las notas de lo no disponible, según la regla de D3.
- `suspension.ts`: `armarSolicitudSuspension(formulario)` (fecha nula si es indefinida), `textoRevision(suspension)` (fecha con `formatearFechaCorta`, ajuste de D4) y `debeMostrarSuspensionBecario(estado, suspension)`.
- `revocacion.ts`: la máquina de D5 y la interpretación de cada respuesta por `status` y `code`.
- `bandeja.ts`: orden de la bandeja y etiqueta y tono de la columna Revisión.
- `errores.ts`: extrae `detail` y `code` de un `ProblemDetails` y decide si se muestran datos (`403` sin datos).

Tipos en `lib/contratos/s4-gestion-estado.ts`, copiados de `contracts/openapi.yaml` (`AccionesBecaResponse`, `SuspensionVigenteResponse`, `SuspensionRequest`, `ReanudacionRequest`, `RevocacionValidacionRequest`, `RevocacionRequest`, `OperacionConfirmada` y el DTO nuevo de D7).

### D7. Hueco propio en S4: lista de suspensiones vigentes del coordinador (HU-21.3)

S4 no tiene cómo listar las suspensiones de los programas del coordinador (solo `pausas/vigentes`, que excluye las suspensiones). Sin eso, la bandeja no existe. Se agrega con el mismo molde que `ListarBecasEnPausa` (RF-27):

- **Application:**
  - `ListarSuspensionesVigentesQuery(ActorActual?)` y su handler delgado. Autoriza con `PoliticaAutorizacionGestionBeca.ExigirProgramasCoordinados` y pasa los programas y `IRelojNegocio.HoyCaracas` al puerto.
  - Puerto `IConsultaSuspensionesBeca.ListarSuspensionesVigentesAsync(programas, hoyCaracas)`.
  - DTO `SuspensionVigenteProgramaDto(BecaId, ProgramaId, NombrePrograma?, PostulanteId, NombreBecario?, Cedula?, SuspensionId, Motivo, AccionRequerida, FechaRevision?, Indefinida, InicioUtc, RevisionAlcanzada, AvisoRevisionEnviadoUtc?)`.
- **Infrastructure:** `ConsultasSuspensionesEfCore`. Une las suspensiones abiertas (`FinUtc == null`) de tipo `Suspension` con las becas *Suspendida* de esos programas, más `referencia_personas` y `referencia_programas`, de lectura y sin cargar el agregado.
  - `RevisionAlcanzada = FechaRevision <= hoyCaracas`: el mismo criterio de `ListarIdsConRevisionAlcanzadaAsync` y de `Suspension.RevisionAlcanzada` (día completo en UTC-4, R20).
  - El orden de D3 lo aplica la interfaz.
- **Api:** `GET /api/v1/becas/suspensiones/vigentes` en `GestionBecaController`. La ruta queda fuera de `{becaId:guid}`, así que se agrega como acción con ruta absoluta (`[HttpGet("/api/v1/becas/suspensiones/vigentes")]`) o en un controlador hermano. Responde `200`, `401` o `403`.
- **Contrato:** la ruta y su esquema en `contracts/openapi.yaml`. No hay catálogo CSV de rutas en `04_MATRICES/`.
- **Respeta:** sin cambios de dominio ni de esquema (no hay migración), ningún schema ajeno, ninguna llamada síncrona nueva y ninguna decisión (es una consulta). Por eso no hay `RegistroDecision`.

### D8. Navegación

Una entrada en `lib/navegacion.ts`: `suspensiones`, «Suspensiones», `rolesPermitidos: ["COORDINADOR"]`, `rf: "RF-21"`. La autoridad sigue siendo S4 (`403`).

## Huecos del backend

| # | Hueco | Dueño | Cómo queda en este cambio |
|---|---|---|---|
| H1 | No hay lista de las suspensiones vigentes de los programas del coordinador con la marca de revisión alcanzada (HU-21.3). | S4 · Sebas | **Se resuelve aquí** (D7, tareas del grupo 1). |
| H2 | La ruta pública `POST /api/v1/otp/challenges` de S1 no registra `JsonStringEnumConverter`. `operacion` y `canal` solo se aceptan como número, pero `contracts/openapi.yaml` los define como texto (`REVOCAR_BECA`, `CORREO`). La prueba de S1 los envía como número. | S1 · Jesús | **Acuerdo pendiente.** Afecta a `ConfirmacionConCodigo` de la base y a todos los bloques que la usan. Hasta que se corrija, la revocación no puede pedir el código: la interfaz muestra el `detail` del error. Se anota en `INTEGRACION_EQUIPO.md` y se avisa a la base. |
| H3 | S6 no consume `BecaSuspendida.v1` ni `RevisionSuspensionAlcanzada.v1`: no hay correo al becario (HU-21.1 E1 y E5) ni aviso al coordinador (HU-21.3 E1). | S6 · Daniel (RF-29) | **Acuerdo pendiente** (ya anotado en `INTEGRACION_EQUIPO.md` de S4). Mientras tanto, la bandeja `/suspensiones` muestra la revisión pendiente en la plataforma. Se pide que el enlace del aviso apunte a `/becas/{id}`. |
| H4 | S2 no consume `BecaRevocada.v1`: no se liberan el presupuesto ni el cupo (HU-22.2 E1 y E4). | S2 · Jesús | **Acuerdo pendiente** (ya anotado). No hay pantalla nueva: el disponible se ve en `/programas/[id]` cuando exista el consumidor. |
| H5 | El resumen de beca (`GET /api/v1/becas/{becaId}`) lo agrega la base. | S4 · base | Requisito previo, no hueco de este bloque. |

## Risks / Trade-offs

- [`lib/becas/secciones.ts` y `lib/navegacion.ts` los tocan los 9 bloques] → dos líneas en `secciones.ts` y una en `navegacion.ts`. Los conflictos son triviales y se resuelven al rebasar.
- [`DetalleBeca`] → este bloque no lo toca: solo declara secciones.
- [Los bloques de pausas (RF-27) y de permanencia (RF-25) también leen `acciones` y `suspension`] → los tipos viven en `lib/contratos/s4-gestion-estado.ts` y esos bloques los importan en vez de duplicarlos. Quien se fusione después rebasa.
- [`ConfirmacionConCodigo` puede no admitir un botón de peligro ni el selector de canal] → si la base no los trae, este bloque agrega una propiedad opcional `varianteConfirmar` (por defecto `primario`) sin cambiar a los demás usuarios. Se avisa en el PR de la base. Si falta el selector de canal (R4a), es un cambio de la base.
- [Dos coordinadores actúan a la vez] → S4 responde `409` y la interfaz recarga las acciones; no decide nada por su cuenta.
- [Sin capturas de Figma al planificar] → la revisión visual queda en la tarea 5.2.

## Open Questions

Del Anexo B, sin especificar en `specs/`:

- **HU-21.1 #1:** ¿se rechaza una fecha de revisión anterior a hoy? `CampoFecha` no pone mínimo y S4 hoy la acepta.
- **HU-21.1 #3 y HU-22.1 #4** (dependen de la pregunta general 2): ¿Dirección puede suspender o revocar una beca de un programa que no coordina? Hoy no ve las acciones.
- **HU-21.2 #1:** ¿se puede reanudar antes de la fecha de revisión? La interfaz ofrece «Reanudar» cuando S4 la marca disponible, que hoy es siempre que la beca está *Suspendida* sin pausa.
- **HU-21.3 #1 y #18c:** ¿el aviso de revisión llega también al becario? Hoy no se le muestra nada.
- **HU-21.3 #3:** ¿el aviso se repite? La bandeja muestra la revisión pendiente mientras la beca siga *Suspendida*, sin reenviar nada.
- **HU-21.3 #4:** ¿puede el coordinador fijar una nueva fecha de revisión? No hay acción para eso.
- **HU-22.1 #1 y #2:** alcance de «cualquier estado activo» y si el retiro o la información falsa cuentan como incumplimiento grave. La interfaz deja la casilla a criterio del coordinador y S4 decide.
- **HU-22.1 #3 y general 4d:** ¿el reenvío invalida el código anterior? Lo resuelve S1. La interfaz siempre envía el último `challengeId`.

Del equipo: confirmar los textos propuestos de D3 y D5.

## Notas de implementación

- **H2 ya resuelto en la base:** `preparar-base-frontend-becas` hizo que S1 acepte `operacion` y `canal` como texto (acuerdo #4 de `services/Ascenso.S1.Identidad/INTEGRACION_EQUIPO.md`). La revocación pide el código con `REVOCAR_BECA` sin depender de este cambio.
- **Prueba de persistencia (tarea 1.2):** se hizo sobre SQLite en memoria, como el resto de pruebas de persistencia de S4 (`PersistenciaPausaTests`, `PersistenciaSuspensionTests`), no sobre PostgreSQL.
- **Bloqueo por intentos (FA-7):** `ConfirmacionConCodigo` de la base no tiene una propiedad para deshabilitar Confirmar y Reenviar. Ante `429` la revocación cierra el panel y vuelve a la ventana del motivo con el mensaje del sistema y «Continuar» deshabilitado; si se reabre, S1 sigue rechazando con su mensaje.
- **Cargando:** cada sección envuelve su consulta en `Suspense` con un esqueleto; la bandeja `/suspensiones` no tiene esqueleto propio (la página se pinta en el servidor).
- **Cifras de la bandeja:** la franja muestra «Revisiones pendientes» y «Becas suspendidas», con el molde de las cifras de Figma 07.
- **Ajustes a la base nueva y a Figma 18 a 21 (20-dic-2026):**
  - **Paneles:** «Suspender beca», «Reanudar beca» y el paso del motivo de la revocación pasan del `Modal` al `PanelLateral` de la base (decisión de Sebas: toda acción con formulario va en panel lateral). Donde este documento dice «ventana», hoy es ese panel.
  - **Revocación (Figma 20):** el paso del motivo lleva el antetítulo «Paso 1 de 2 · Motivo» (texto propuesto) y el del código usa `ConfirmacionConCodigo` con `paso="Paso 2 de 2 · Código"` y la advertencia «La revocación es definitiva: la beca no vuelve a activarse.» repetida junto al código.
  - **Becario (Figma 21):** «Tu suspensión» deja de ser una sección de contenido. Es el hueco `aviso` de su entrada en `SECCIONES_BECA`: `AvisoFranja` ámbar a todo el ancho bajo la franja, con el título «Tu beca está suspendida» y Motivo, «Lo que debes resolver» y «Fecha de revisión» en tres columnas desde `md` (etiquetas en `--color-text-warning`). Sin suspensión devuelve `null`, así no tapa el aviso de otro bloque. Ya no tiene esqueleto: la página espera el aviso junto con los de los demás bloques.
  - **Coordinador (Figma 19):** «Estado de la beca» va en la columna principal y «Datos de la beca» (resumen de la base) en la lateral. «Reanudar» y «Suspender» en secundario y «Revocar» en peligro, sin primario.
  - **Bandeja (Figma 18):** las cifras de la franja usan «Dato/Héroe» (4,5 rem) y «Abrir beca» es un enlace con el aspecto del botón terciario.
