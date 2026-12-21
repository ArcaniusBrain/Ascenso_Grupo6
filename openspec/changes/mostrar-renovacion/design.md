# Design — `mostrar-renovacion` (RF-26 · HU-26.1 y HU-26.2 · frontend)

## Context

- **Requisito previo:** `preparar-base-frontend-becas`. De la base se usan:
  - la sesión con `X-Actor-Cedula` (becario) y `X-Actor-Programas` (coordinador);
  - `/becas/[id]` con `DetalleBeca` y las secciones de `lib/becas/secciones.ts`;
  - el resumen `GET /api/v1/becas/{becaId}`;
  - los tokens `rem`;
  - `TablaResponsive`, `CampoArea`, `CampoFecha`, `Boton`, `Aviso`, `AvisoFranja`, `Estado`, `SeccionPanel`/`FilaDato`, `PanelLateral` y `CampoSelect`;
  - `formatearFechaCorta` y `formatearFechaHora` de `lib/formato.ts` (UTC-4, sin desplazar los `DateOnly`).
- **Molde:** `archive/2026-12-17-mostrar-reporte-institucional`:
  - página de servidor y componente de cliente;
  - `llamarBackendDesdeBff` en el servidor y `llamarApiBff` en el cliente;
  - `ProblemDetails.detail` mostrado tal cual;
  - `403` y `404` sin datos;
  - la lógica en `lib/` con Vitest en `node` (D7).
- **Dominio (DDD v3.3) que se muestra:**
  - el agregado `VentanaRenovacion` (S4);
  - las entidades `SolicitudRenovacion` y `ExcepcionRenovacion` dentro de `Beca` (DDD-20 a DDD-22);
  - la transición `Activa → Renovada` y `Activa → Inactiva` por el cierre de la ventana (DDD-08, R38).

  Las decisiones (`RENOVACION_SOLICITADA`, `RENOVACION_APROBADA`, `RENOVACION_RECHAZADA`, `EXCEPCION_RENOVACION` e `INACTIVACION`) ya dejan su `RegistroDecision` en S4 (ADR-12). Este cambio no agrega eventos ni toca el dominio.
- **ADR aplicados:**
  - ADR-28: BFF con cookie `HttpOnly`, sin JWT en el navegador;
  - ADR-02: el frontend solo usa rutas públicas `/api/v1/*` a través de YARP;
  - ADR-16/25: los `409` de concurrencia se muestran y se recarga;
  - R20: UTC-4 y día de cierre hasta las 23:59, calculado en S4.
- **Figma «ASCENSO — Diseño mejorado»** (`O6cSuVpUirhAEekNpwsH72`), nodos revisados:
  - **`26:642` · 09 Becario — Mi beca:** aviso a todo el ancho, en superficie turquesa clara con icono de reloj. Texto: «La ventana de renovación está abierta hasta el 15 dic 2026, 23:59. La renovación no es automática: debes solicitarla.». Botón primario azul «Solicitar renovación», el único de la vista. Pestaña «Renovación».
  - **`26:507` · 08 Coordinador — Programa: presupuesto y cupo:** franja verde con cifras grandes («Renovaciones pendientes», «Disponible») y listas con filas separadas por línea. Es la referencia del detalle de la solicitud y de las bandejas.
  - **`78:807` · 26 Coordinador — Renovaciones:** franja azul con «Ventanas de renovación» como botón secundario sobre color; filtros «Programa» y «Estado»; sección «Solicitudes» con la tabla (componente `78:815` «Bloque/Fila de renovación») y «Revisar» como botón terciario.
  - **`78:808` · 27 Coordinador — Resolver renovación:** franja turquesa (`proceso`) con el nombre del becario, el estado de la solicitud, «Volver a renovaciones» y las cifras «Disponible» y «Renovaciones pendientes»; dos columnas: a la izquierda «Solicitud» y «Última evaluación» (filas con estado, componente `78:861`), a la derecha «Decisión» con la justificación, «Aprobar renovación» (primario) y «Rechazar» (secundario).
  - **Sin pantalla en Figma:** `/renovaciones/ventanas` se compone con los componentes y principios de la base. «Registrar excepción» es un formulario: va en el `PanelLateral` (decisión de Sebas, 20-dic-2026).

## Goals / Non-Goals

**Goals:**
- Que el becario vea y pida su renovación desde «Mi beca» con la única acción primaria de Figma 09.
- Que el coordinador recorra todo HU-26.1 y HU-26.2 (ventana, solicitudes, resolución y excepción) sin salir de la plataforma.
- Todo usable desde 20 rem y con letra de 24 px.

**Non-Goals:**
- Cambiar el monto de la renovación: decisión R31, Anexo B HU-26.2 #4.
- Confirmar una por una las becas que no se renuevan: la inactivación es automática al cierre (R38). La pantalla solo muestra el resultado.
- Reactivar una beca *Inactiva*: el flujo no es de HU-26.2.
- Notificar la decisión al becario: es RF-29 (S6).
- Pintar la renovación en la línea de tiempo: es el bloque `mostrar-linea-tiempo`.

## Decisions

### 1. Pantallas por rol

| Rol | Dónde | Qué ve | Qué puede hacer | Único botón primario |
|---|---|---|---|---|
| `BECARIO` (titular) | `/becas/[id]`, vista «Mi beca» | `AvisoRenovacion`, solo si la ventana está `ABIERTA`, la beca está `Activa` y no hay solicitud para ese periodo | Solicitar la renovación | «Solicitar renovación» |
| `BECARIO` (titular) | `/becas/[id]`, sección «Renovación» | Ventana del programa (periodo, apertura, cierre «hasta las 23:59» y estado) y su solicitud (estado, monto, fecha) o el motivo por el que no puede pedirla | Solicitar, si aplica | «Solicitar renovación», solo si aplica; si no, ninguno |
| `COORDINADOR` (del programa) | `/becas/[id]`, sección «Renovación» | Lo mismo que el becario, sin la acción de solicitar | Ir a la solicitud pendiente | «Revisar solicitud», si hay una pendiente |
| `COORDINADOR` | `/renovaciones` | Solicitudes de sus programas (`TablaResponsive`): becario, programa, periodo, monto, solicitada, evaluación y estado. Filtros por programa y por estado (Pendientes, Aprobadas, Rechazadas, Todas) | Abrir cada solicitud («Revisar», en la fila) | Ninguno: la acción va en la fila |
| `COORDINADOR` | `/renovaciones/[becaId]/[solicitudId]` | Becario y beca (resumen de la base); solicitud (periodo, monto fijado, «excede la duración original» o «cubierta por la oferta», fecha); última evaluación o «Sin evaluación»; presupuesto del programa (disponible y renovaciones pendientes, de S2); justificación y fecha si ya está resuelta | Aprobar o rechazar con justificación (`CampoArea`) | «Aprobar renovación». «Rechazar» es secundario |
| `COORDINADOR` | `/renovaciones/ventanas` | Selector de programa (sus asignados, con nombre de S2) y de periodo (calendario de S2). Muestra la ventana definida o el formulario para definirla; debajo, las becas sin solicitud de esa ventana | Definir la ventana; registrar la excepción (en la fila, abre el `PanelLateral` con `CampoArea`) | «Guardar ventana» si no hay ventana; si la hay, ninguno. En el `PanelLateral`, «Registrar excepción» |
| `DIRECCION`, `FINANZAS` y otros | — | La sección «Renovación» no se declara para ellos: S4 responde `404` en `GET /renovacion` | — | — |

- La sección «Renovación» se declara en `secciones.ts` con los roles `BECARIO` y `COORDINADOR`.
- La entrada `renovaciones` de `navegacion.ts` («Renovaciones», `rolesPermitidos: ["COORDINADOR"]`, `rf: "RF-26"`) lleva a `/renovaciones`. Desde ahí, un enlace secundario lleva a «Ventanas de renovación».
- La autoridad es siempre S4. Si otro rol abre la dirección, ve el `detail` del `403` o `404` sin datos.

### 2. Inventario de rutas (verificado en `RenovacionesController.cs`, `ActorHttpHelper.cs`, los handlers y `Program.cs` de S2)

Todas las rutas de S4 leen el actor con `ActorHttpHelper.Resolver`, que toma `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula`, `X-Actor-Nombre` y `X-Actor-Programas`. La autorización usa:
- **Becario:** `EsBecarioDueno`, por **cédula**.
- **Coordinador:** `EsCoordinadorDePrograma`, por **programas**.

| # | Método y ruta | Rol que la usa | Entrada | Salida | Errores que muestra la pantalla |
|---|---|---|---|---|---|
| 1 | `GET /api/v1/becas/{becaId}/renovacion` | Becario titular, coordinador del programa | — | `RenovacionBecaDto`:<br>• `becaId`, `estadoBeca` (por ejemplo `"Activa"`);<br>• `ventana`: `VentanaRenovacionDto` o `null`;<br>• `solicitud`: `SolicitudRenovacionDto` o `null`;<br>• `mensaje` (sin ventana: «Aún no hay una ventana de renovación definida para tu programa.») | `404` «La beca no existe.» (ajena u otro rol) |
| 2 | `POST /api/v1/becas/{becaId}/renovaciones` | Becario titular | `{ codigoPeriodo, operationId }` | `201` `SolicitudRenovacionDto`:<br>• `solicitudId`, `becaId`, `codigoPeriodo`;<br>• `estado`: `PENDIENTE`;<br>• `montoComprometido`, `moneda`, `excedeDuracionOriginal`, `solicitadaUtc` | `409`:<br>• «Solo puedes solicitar la renovación con una beca activa.»;<br>• «Ya solicitaste la renovación para {periodo}.»;<br>• «El programa no tiene presupuesto disponible para renovar.»<br>`422`:<br>• «La ventana de renovación para {periodo} no está abierta.»<br>`503` `RESERVA_S2_NO_DISPONIBLE` («El servicio de presupuesto y cupos no está disponible en este momento. Intenta de nuevo.»)<br>`404` |
| 3 | `GET /api/v1/becas/renovaciones/ventanas?programaId&codigoPeriodo` | Coordinador del programa | query | `VentanaRenovacionDto`:<br>• `ventanaId`, `programaId`, `codigoPeriodo`;<br>• `apertura` y `cierre` (`DateOnly`, `"yyyy-MM-dd"`);<br>• `estadoVentana`: `PROXIMA`, `ABIERTA` o `CERRADA`;<br>• `definidaUtc` | `404` «Este programa no tiene una ventana de renovación para ese periodo.» (se muestra el formulario)<br>`403` `PROGRAMA_NO_ASIGNADO` |
| 4 | `POST /api/v1/becas/renovaciones/ventanas` | Coordinador del programa | `{ programaId, codigoPeriodo, apertura, cierre }` | `201` `VentanaRenovacionDto` | `409` `VENTANA_YA_DEFINIDA`, con `ventanaExistente` en el `ProblemDetails`: se muestra la existente (E10)<br>`422` «La fecha de cierre debe ser posterior a la de apertura.»<br>`403` |
| 5 | `GET /api/v1/becas/renovaciones/ventanas/{ventanaId}/becas-sin-solicitud` | Coordinador del programa | — | `BecasSinSolicitudDto`:<br>• `ventanaId`, `codigoPeriodo`, `estadoVentana`;<br>• `items`: `becaId`, `nombreBecario`, `estado` y `tieneExcepcion`;<br>• `mensaje` | `403`, `404` |
| 6 | `POST /api/v1/becas/{becaId}/renovaciones/excepciones` | Coordinador del programa | `{ codigoPeriodo, justificacion, operationId }` | `201` `ExcepcionRenovacionDto`:<br>• `excepcionId`, `becaId`, `codigoPeriodo`;<br>• `justificacion`, `registradaUtc`, `estadoBeca` | `422` «Justifica la excepción.»<br>`409`:<br>• «Solo una beca activa sin solicitud de renovación admite la excepción.»;<br>• «La beca ya tiene una solicitud o una excepción de renovación para {periodo}.»<br>`403` `ACCESO_DENEGADO_BECA` |
| 7 | `GET /api/v1/becas/renovaciones/solicitudes?programaId&estado` | Coordinador (cualquier otro rol: `403`) | `estado` = `PENDIENTE` (por defecto), `APROBADA`, `RECHAZADA` o `TODAS` | `ListaSolicitudesRenovacionDto { items }` con `SolicitudRenovacionResumenDto`:<br>• `solicitudId`, `becaId`, `programaId`, `nombreBecario`, `codigoPeriodo`, `estado`;<br>• `montoComprometido`, `moneda`, `excedeDuracionOriginal`, `solicitadaUtc`;<br>• `resultadoCumplimiento`, `periodoCumplimiento` | `403`. Un coordinador sin programas recibe `items: []` |
| 8 | `GET /api/v1/becas/{becaId}/renovaciones/{solicitudId}` | Coordinador del programa | — | `SolicitudRenovacionDetalleDto`:<br>• `solicitud`, `estadoBeca`;<br>• `ultimaEvaluacion`: `{ resultado: CUMPLE o NO_CUMPLE, codigoPeriodo, evaluadoUtc }` o `null`;<br>• `justificacionResolucion`, `resueltaUtc` | `404` (beca ajena o solicitud inexistente) |
| 9 | `POST /api/v1/becas/{becaId}/renovaciones/{solicitudId}/aprobar` | Coordinador del programa | `{ justificacion, operationId }` | `ResolucionRenovacionDto`:<br>• `solicitudId`, `becaId`;<br>• `estadoSolicitud`: `APROBADA`;<br>• `estadoBeca`: `Renovada`;<br>• `operationId`, `version` | `422`:<br>• «El becario no tiene una evaluación de cumplimiento favorable.»;<br>• «La justificación es obligatoria y debe tener al menos 3 caracteres.»<br>`409`:<br>• «La beca ya no está activa; no se puede renovar.»;<br>• «La solicitud de renovación ya fue resuelta.»;<br>• concurrencia<br>`403` |
| 10 | `POST …/{solicitudId}/rechazar` | Coordinador del programa | `{ justificacion, operationId }` | `ResolucionRenovacionDto` (`RECHAZADA`; la beca no cambia) | Los mismos que la ruta 9, salvo la evaluación |
| 11 | `GET /api/v1/becas/{becaId}` (base) | Coordinador | — | Resumen: nombre del titular, programa y estado | `404` |
| 12 | `GET /api/v1/programas` (S2) | Coordinador | — | `ProgramaResumenDto[]`. Se filtra por los programas de la sesión para el selector y los nombres | `ExigirLectura`: cualquier usuario autenticado |
| 13 | `GET /api/v1/periodos` (S2) | Coordinador | — | `ListaPeriodosDto` | Rol interno: `COORDINADOR` está permitido |
| 14 | `GET /api/v1/programas/{programaId}/presupuesto` (S2) | Coordinador | — | `PresupuestoProgramaDto`: `presupuestoDisponible`, `comprometidoRenovacionesPendientes` y `moneda` | Si falla, la vista sigue sin la cifra (§6) |

- **BFF:** el router ya envía `/api/v1/becas` a S4 y `/api/v1/programas` y `/api/v1/periodos` a S2. YARP ya tiene `s4-becas`.
- El prefijo `/api/v1/renovaciones` del router apunta a S5 (acuerdo 6 de RF-26 en S4) y este cambio **no** lo usa. Una prueba nueva en `router.test.ts` fija que `/api/v1/becas/renovaciones/solicitudes` resuelve a S4.
- Los tipos se copian del código de S4 a `lib/contratos/s4-renovacion.ts`, porque los DTO de S4 mandan sobre `openapi.yaml`.

### 3. Qué ve el becario: una sola función que decide la vista

`lib/renovacion/vistaRenovacion.ts` recibe `RenovacionBecaDto` y el rol, y devuelve un estado de vista. Así el aviso y la sección no repiten lógica. El orden copia el del dominio (`Beca.ValidarSolicitudRenovacion`):

1. **Hay solicitud:** «Solicitud {estado}» para {periodo}, con su monto y su fecha. Sin acción.
2. **Sin ventana:** el `mensaje` de S4, tal cual. Sin acción.
3. **Beca no `Activa`:** «Solo puedes solicitar la renovación con una beca activa.» (literal de HU-26.1 FA-4; cubre E6 y HU-26.2 E11). Sin acción.
4. **Ventana `PROXIMA` o `CERRADA`:** «La ventana de renovación para {periodo} no está abierta.» (literal de FA-3), con sus fechas. Sin acción.
5. **Ventana `ABIERTA`:** se ofrece la acción. El aviso de «Mi beca» solo se pinta en este caso.

El cliente **no** calcula si la ventana está abierta: usa `estadoVentana` de S4, calculado en UTC-4 (Anexo A HU-26.1). Si el estado local quedó viejo y S4 rechaza la solicitud, se muestra el `detail` y se recarga la renovación.

### 4. Fechas `DateOnly` sin desplazamiento

`apertura` y `cierre` llegan como `"yyyy-MM-dd"`.
- **Problema:** con `new Date(iso)` se interpretan como medianoche UTC. En un dispositivo en UTC-4, «2026-12-15» se vería como el 14.
- **Solución:** `formatearFechaCorta` de la base (`lib/formato.ts`) toma un `DateOnly` tal cual, sin pasar por la zona horaria del dispositivo («15 dic 2026»). El cierre se muestra con «, 23:59» (`formatearCierre` en `lib/renovacion/vistaRenovacion.ts`), como en Figma («15 dic 2026, 23:59»).
- `solicitadaUtc`, `evaluadoUtc` y `resueltaUtc` sí son instantes. Se muestran en UTC-4 con `formatearFechaHora` de la base («15 dic 2026, 09:40»).
- Prueba: la de la base (`lib/formato.fecha.test.ts`), con el mismo resultado en varias zonas horarias del dispositivo.

### 5. Acciones e idempotencia

- **`operationId`:** cada intento de acción (solicitar, aprobar, rechazar, registrar la excepción) genera un `crypto.randomUUID()` al abrir el formulario o al pulsar el botón. Se reutiliza si la llamada falla por red o con `503`, para que S4 deduplique; se descarta al terminar bien. Vive en `lib/renovacion/operacion.ts`, con pruebas.
- **Sin código de un solo uso:** ninguna operación de RF-26 lo exige (R4 a R6 no la incluyen).
- **Justificación:** `CampoArea` obligatorio en la interfaz, pero sin validar el largo en el cliente. El mensaje es el de S4, tal cual: «La justificación es obligatoria y debe tener al menos 3 caracteres.» o «Justifica la excepción.» (HU-26.2 FA-4).
- **Tras una acción correcta** se recarga la ruta de lectura: `GET /renovacion`, el detalle o las becas sin solicitud. Así se pinta el estado que confirma S4, sin optimismo local.
- **`409` de concurrencia (ADR-16):** se muestra el `detail` y se recarga.
- **`ventanaExistente` del `409` al definir la ventana (E10):** se pinta como la ventana del programa, sin otro viaje.

### 6. Estados de cada vista

- **Cargando:** esqueleto de la superficie (franja de texto gris 100), sin spinner global. La navegación no espera.
- **Vacío:**
  - Bandeja sin solicitudes: «No hay solicitudes de renovación pendientes en tus programas.» *(propuesto)*.
  - Con otro filtro: «No hay solicitudes con este filtro.» *(propuesto)*.
  - Coordinador sin programas asignados: «No tienes programas asignados.» *(propuesto; misma conducta que la base)*.
  - Becas sin solicitud vacías: el `mensaje` de S4, «Todas las becas activas del programa solicitaron la renovación.» (HU-26.2 E6).
- **Errores:** el `ProblemDetails.detail` de S4 o S2, tal cual, en un `Aviso` de error dentro de la superficie de la acción.
  - Un `403` o `404` de lectura reemplaza el contenido por el `detail`, sin datos.
  - Un `503` de la reserva en S2 se muestra con el `detail` de S4 y deja el botón disponible para reintentar con el mismo `operationId`.
- **Degradado:** si falla el presupuesto de S2 en el detalle, la fila muestra «No se pudo cargar el presupuesto del programa.» *(propuesto)* y la decisión sigue disponible. S4 no depende de esa cifra: el presupuesto ya se comprometió al solicitar (R31 + R32).
- **Éxito:**
  - Al solicitar: «Tu solicitud de renovación para {periodo} quedó registrada como pendiente.» *(propuesto; HU-26.1 paso 7 dice «registra la solicitud como pendiente»)*.
  - Al decidir o al registrar la excepción, el nuevo estado se ve en la superficie y no hace falta un mensaje aparte.
- **Etiquetas de estado (`Estado`):**
  - Solicitud: Pendiente (azul), Aprobada (verde), Rechazada (gris).
  - Ventana: Próxima (gris), Abierta (turquesa), Cerrada (gris).
  - Evaluación: Cumple (verde), No cumple (ámbar, porque es un aviso para quien decide), Sin evaluación (gris).
  - Beca: la etiqueta de la base.
- **Notas sobre el monto:**
  - Detalle: «Monto fijado al solicitar: el del último periodo de la beca.» *(propuesto, R31)*.
  - Compromiso, si `excedeDuracionOriginal`: «Comprometido en el presupuesto al solicitar (excede la duración original).»; si no: «Cubierto por la reserva de la oferta.» *(propuestos, R32)*.
- **Nota sobre el cierre, en las becas sin solicitud con la ventana `PROXIMA` o `ABIERTA`:** «Al cerrar la ventana, las becas activas sin solicitud ni excepción quedan Inactiva.» *(propuesto; R38, DDD-08)*.

Los textos *propuestos* son de interfaz y no fijan reglas. Se listan para revisarlos en el PR y se aceptan como provisionales, igual que los del backend (`MensajesBeca`).

### 7. La excepción se registra antes del cierre

S4 inactiva en automático, cada 5 minutos después de las 23:59 del día de cierre (`CronCierreVentanasRenovacion`), las becas `Activa` sin solicitud ni excepción. Después, `RegistrarExcepcionRenovacion` ya no aplica, porque la beca no está `Activa`.

Por eso, la lista de becas sin solicitud:
- se ofrece desde que la ventana existe, en cualquier estado;
- lleva la acción «Registrar excepción» solo en las filas `Activa` sin excepción;
- muestra la nota del §6 mientras la ventana no cerró.

Con la ventana cerrada, las filas `Inactiva` se muestran sin acción (HU-26.2 E4). Es la conducta de R38: ninguna regla nueva en el cliente.

### 8. Responsive y unidades

- Todo con tokens `rem` de la base, sin `[Npx]`.
- **Aviso (Figma 09):** por debajo de `md`, el texto arriba y el botón a todo el ancho debajo; desde `md`, en línea.
- **Detalle de la solicitud:**
  - desde `lg`, dos columnas: datos a la izquierda y decisión a la derecha;
  - por debajo, una columna con la decisión al final.
- **Tablas:** `TablaResponsive`, con las mismas acciones en las tarjetas.
- **Selectores de programa y periodo:** apilados por debajo de `md`.
- **Fechas:** `CampoFecha` (base), que entrega `"yyyy-MM-dd"` sin convertirlo.

### 9. Riesgos de conflicto con otros bloques

| Archivo compartido | Qué toca este bloque | Mitigación |
|---|---|---|
| `lib/becas/secciones.ts` | Una entrada `renovacion` («Renovación», roles `BECARIO` y `COORDINADOR`, componente `Renovacion`), en el orden de Figma: después de «Reporte académico» y antes de «Datos de pago» | Una línea. Conflicto trivial al rebasar |
| `lib/navegacion.ts` | Entrada `renovaciones` (`COORDINADOR`, RF-26) | Una entrada. Coordinar el orden con `mostrar-pausa` (`/pausas`) y `mostrar-permanencia` (`/permanencia`) |
| `DetalleBeca` (base) | Una línea que pinta `<AvisoRenovacion becaId rol />` entre la escalera y el contenido de «Mi beca», como en Figma 09 | Es el **único botón primario** de «Mi beca». Los demás bloques (pausa, consultas, permanencia) usan acciones secundarias en la franja, como en Figma («Hacer una consulta», «Solicitar pausa»). Si la base ofrece un hueco de avisos en `secciones.ts`, se usa ese hueco en vez de editar `DetalleBeca` |
| `lib/bff/router.test.ts` | Un caso nuevo | Sin conflicto lógico |
| `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` | Subsección «Frontend» en RF-26 | Párrafo propio |

## Risks / Trade-offs

- [El cliente repite el orden de mensajes del dominio (§3)] → es solo presentación y S4 es la autoridad. Si el dominio cambia el orden, la prueba de `vistaRenovacion` lo nombra con el escenario y el `detail` de S4 se sigue mostrando.
- [`RenovacionBecaDto.mensaje` dice «tu programa» también al coordinador] → es cosmético. Se muestra tal cual y se anota en INTEGRACION (§Huecos, H3).
- [Las rutas de la base todavía no existen] → este cambio se implementa después de fusionar `preparar-base-frontend-becas`.
- [La excepción solo puede registrarse antes de las 23:59 del día de cierre (§7)] → se dice en la pantalla. La decisión de fondo sigue abierta en el Anexo B HU-26.2 #1 y #2.

## Open Questions (Anexo B)

- **HU-26.1 #1:** ¿más de una solicitud por periodo? Provisional en S4: una sola por beca y periodo, en cualquier estado («Ya solicitaste la renovación para {periodo}.»). La pantalla no ofrece una segunda.
- **HU-26.1 #2:** ¿ventana por universidad? Provisional: una por programa y periodo. La pantalla elige solo programa y periodo.
- **HU-26.1 #3:** ¿con qué monto se compromete la solicitud? Decidido (R31): el del último tramo. La pantalla lo muestra fijado.
- **HU-26.2 #1:** ¿en qué consiste la «excepción definida por el programa»? La pantalla solo pide la justificación.
- **HU-26.2 #2 y #3:** ¿cuándo queda *Inactiva* la beca sin solicitud y por qué hay asimetría? Provisional (R38): al cierre de la ventana, en automático. La pantalla lo avisa (§7).
- **HU-26.2 #4:** ¿quién asigna el monto? Provisional: nadie lo cambia al aprobar. HU-26.2 Escenario 15 (el coordinador asigna 2.500 $) **no se implementa** en la pantalla hasta que responda el cliente.
- **HU-26.2 #5:** ¿qué texto se muestra al intentar renovar una beca *Inactiva*? La pantalla usa el literal de HU-26.1 FA-4, como indica el Anexo B.

## Huecos del backend

No hay huecos que impidan las pantallas: las 10 rutas de S4 y las 3 de S2 existen, autorizan con las cabeceras de la base y devuelven lo que la pantalla necesita. Este cambio **no agrega tareas de backend**. Se dejan anotadas estas observaciones:

- **H1 (S4, Sebas · no bloquea):** no hay un listado de las ventanas de un programa. El coordinador elige programa y periodo y consulta la ventana (rutas 3 y 5), que es el flujo de HU-26.1 (pasos 1 y 2, FA-2). Si en la revisión se pide ver todas las ventanas de un vistazo, se agrega en otro cambio una consulta `GET` de solo lectura por programa.
- **H2 (S4, Sebas · no bloquea):** el detalle de la solicitud (ruta 8) no trae el nombre del becario. Se toma del resumen de la base (ruta 11) o de la fila de la bandeja.
- **H3 (S4, Sebas · cosmético):** `RenovacionBecaDto.mensaje` sin ventana está redactado para el becario («tu programa») y el coordinador lo ve igual. Se deja como está.
- **H4 (dependencia de la base, S1 · Jesús):** sin `X-Actor-Cedula` ni `X-Actor-Programas` en la sesión, S4 responde `404` o `403` a todo. Lo resuelve `preparar-base-frontend-becas` (tarea 2.1, acuerdo con Jesús). Este bloque no puede probarse de punta a punta antes de que se fusione.
- **H5 (S2, Jesús · sin cambios):** se usan `GET /api/v1/periodos`, `GET /api/v1/programas` y `GET /api/v1/programas/{id}/presupuesto` tal como están. Solo se anota el uso en `INTEGRACION_EQUIPO.md` de S4. Si S2 falla, la vista degrada como dice el §6.
