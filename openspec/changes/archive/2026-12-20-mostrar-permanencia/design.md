# Design — `mostrar-permanencia` (RF-25 · HU-25.1 y HU-25.2 · frontend)

## Context

El motivo y el alcance están en `proposal.md`. Hechos que condicionan el diseño:

- **Base común** (`preparar-base-frontend-becas`, requisito previo):
  - Tokens `rem` de Tailwind 4; queda prohibido `[Npx]` con N > 2.
  - Sesión con `X-Actor-Programas`, `X-Actor-Cedula` y `X-Actor-Universidad-Id`.
  - `GET /api/v1/becas/{becaId}` (resumen) y `/becas/[id]`, con las secciones declaradas en `lib/becas/secciones.ts`.
  - Componentes `TablaResponsive`, `ConfirmacionConCodigo`, `CampoArea` y `CampoFecha`.
- **Molde de un cambio de frontend** (`2026-12-17-mostrar-reporte-institucional`):
  - Página de servidor con `llamarBackendDesdeBff` y componente cliente con `lib/bff/client.ts`.
  - Mensajes `detail` del backend tal cual.
  - `403` sin datos.
  - La lógica vive en `lib/` y se prueba con Vitest en `node`, sin jsdom (D7).
- **Backend de `RF-25`, ya en `main`** (cambios archivados el 17-dic-2026):
  - **S2:** la política de consecuencias es el value object `PoliticaConsecuencias` de `Programa`. Se publica con `PoliticaConsecuenciasConfigurada.v1`.
  - **S5:** el agregado `EvaluacionCumplimiento` publica `CumplimientoEvaluado.v1` y, si el resultado es «No cumple», también `IncumplimientoDetectado.v1`. Su `RegistrarConsecuencia` se alimenta de `ConsecuenciaPermanenciaAplicada.v1`.
  - **S4:** `Beca.AplicarConsecuenciaPermanencia`, con la entidad interna `ConsecuenciaPermanencia` (DDD-18). Reutiliza `Suspender` y `Revocar`, y deja un `RegistroDecision` `CONSECUENCIA_APLICADA` (`ADR-12`). La revocación consume el código de un solo uso de la operación `APLICAR_CONSECUENCIA_REVOCATORIA` contra S1 (`ADR-10`, lista cerrada `S4 → S1` del `ADR-02`).
  - Este cambio no toca agregados, eventos ni la lista de llamadas síncronas. Solo consume rutas públicas a través del BFF (`ADR-28`).
- **`R41`** es un orden de gravedad y no una secuencia obligatoria. Se permite la revocación directa por incumplimiento grave (`R19`, `HU-25.2` E11; `DDD-19`).
- **Figma «ASCENSO — Diseño mejorado»** (`O6cSuVpUirhAEekNpwsH72`):
  - **09 · Becario — Mi beca** (`26:642`): sección «Condiciones de permanencia», una fila por condición con su chip de estado («Cumple, 17,4», «Entregado», «12 de 20»), junto a «Línea de tiempo».
  - **10 · Finanzas — Confirmar desembolso con código** (`29:629`): panel lateral con resumen, seis casillas, «Reenviar código», Cancelar/Confirmar y la nota del registro de decisiones.
  - **08 · Coordinador — Programa: presupuesto y cupo** (`26:507`) y **07 · Coordinador — Ranking** (`16:268`): referencia de las bandejas del coordinador (franja, tabla y acciones por fila).
  - La bandeja «Permanencia», «Evaluar reporte» y «Aplicar consecuencia» **no existen en Figma**. Se componen con esos componentes y principios: una superficie por idea, un botón primario por vista, y ámbar o rojo solo para avisos y acciones irreversibles.

## Goals / Non-Goals

**Goals:**
- Que el coordinador recorra `HU-25.1` y `HU-25.2` completas desde la plataforma, y que el becario vea su resultado en «Mi beca».
- Que todo sea relativo (`rem`), usable desde 20 rem de ancho y con la letra a 24 px.

**Non-Goals:**
- La notificación al becario (`HU-29.1`, S6 de Daniel) y el aviso de la fecha de revisión (`HU-21.3`, ya implementado).
- Las acciones de suspender o revocar fuera de `RF-25` (`RF-21`, `RF-22`; bloque de Leonel).
- La línea de tiempo (`HU-28.1`, otro bloque). Las decisiones `CUMPLIMIENTO_EVALUADO` y `CONSECUENCIA_APLICADA` aparecen allí.
- Reescribir la vista de programa de Jesús.

## Decisions

### 1. Inventario de rutas (verificado en el código de `services/`)

Todas pasan por `api/bff/[...path]` o por `llamarBackendDesdeBff`. El router del BFF ya envía `/api/v1/programas` a S2, `/api/v1/becas` a S4, `/api/v1/seguimiento` y `/api/v1/reportes-academicos` a S5, y `/api/v1/otp` a S1.

| # | Método y ruta | Servicio (archivo) | Rol | Entrada | Salida y errores | Cabeceras de actor que lee |
|---|---|---|---|---|---|---|
| 1 | `GET /api/v1/programas/{programaId}/politica-consecuencias` | S2 (`Api/Program.cs`, `ConsultarPoliticaConsecuenciasQuery`) | Coordinador del programa o `DIRECCION` (`ExigirGestionPoliticaConsecuencias`) | — | 200 `PoliticaConsecuenciasDto {programaId, tieneCondicionesPermanencia, mensajeSinCondiciones?, rutaConfiguracionPrograma, contempladas[], descripcion?}`; 403 `ACCESO_DENEGADO_PROGRAMAS`; 404 `PROGRAMA_NO_ENCONTRADO` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` (`ResolverActor`) |
| 2 | `PUT /api/v1/programas/{programaId}/politica-consecuencias` | S2 (`ConfigurarPoliticaConsecuenciasCommand`) | Ídem | `{contempladas: string[], descripcion?}` | 200 el mismo DTO; 403; 404; 422 `POLITICA_SIN_CONSECUENCIAS` («Marca al menos una consecuencia de la política del programa.»), `PROGRAMA_SIN_CONDICIONES`, `CONSECUENCIA_DESCONOCIDA` o `DESCRIPCION_POLITICA_EXCEDIDA` | Ídem, más `X-Correlation-Id` |
| 3 | `GET /api/v1/programas/{programaId}` y `GET /api/v1/programas` | S2 | Cualquier persona autenticada | — | Detalle (con `condiciones`) y lista. Dan los nombres de los programas en las bandejas | Ídem |
| 4 | `GET /api/v1/seguimiento/evaluaciones-cumplimiento/pendientes?programaId&codigoPeriodo` | S5 (`SeguimientoController`, `ListarPendientesEvaluacionQuery`) | `COORDINADOR`; con `programaId`, solo si lo tiene asignado | — | 200 `{items: [{reporteId, becaId, programaId, codigoPeriodo, nombreBecario, origen, tardio, entregadoUtc}], mensaje?}`. Con la lista vacía, `mensaje` = «No hay reportes académicos pendientes de evaluar.». 403 `ROL_NO_PERMITIDO` o `PROGRAMA_NO_ASIGNADO` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas`, `X-Actor-Universidad-Id` (`ResolutorActor`) |
| 5 | `GET /api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento` | S5 (`ReportesAcademicosController`, `ConsultarReporteParaEvaluarQuery`) | Coordinador del programa de la beca | — | 200 `{reporte: ReporteAcademicoDto (promedio, materias, matrícula, origen, origenDescripcion, entregadoUtc, tardio), programaId, condiciones: string[], mensajeSinCondiciones?, evaluacion?}`. 404 `REPORTE_NO_ENCONTRADO` para un programa ajeno | Ídem |
| 6 | `POST /api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento` | S5 (`RegistrarEvaluacionCumplimientoCommand`) | Ídem | `{resultados: [{condicion, cumple: bool \| null}]}` | 201 `EvaluacionCumplimientoDto {evaluacionId, resultado (CUMPLE o NO_CUMPLE), resultados[], condicionesIncumplidas[], …}`. 404. 409 `EVALUACION_YA_REGISTRADA`. 422 `CONDICION_SIN_MARCAR` («Indica si se cumple cada condición de permanencia.»), `CONDICIONES_DESACTUALIZADAS` o programa sin condiciones | Ídem, más `X-Correlation-Id` |
| 7 | `GET /api/v1/seguimiento/mis-evaluaciones-permanencia?becaId` | S5 (`ListarMisEvaluacionesPermanenciaQuery`) | `BECARIO` dueño (`EsBecarioDueno`: `UsuarioId` = propietario de la beca) | — | 200 `[{evaluacionId, codigoPeriodo, resultado, condicionesIncumplidas[], consecuencia?, siguientePaso?, mensaje?, evaluadoUtc}]`, de la más reciente a la más antigua. **Se agrega `resultados[]`** (decisión 7). 404 `BECA_NO_ENCONTRADA` para cualquier otra persona | `X-Actor-Usuario-Id`, `X-Actor-Rol` |
| 8 | `GET /api/v1/becas/consecuencias/pendientes?programaId` | S4 (`ConsecuenciasPermanenciaController`, `ListarCasosPendientesConsecuenciaQuery`) | Coordinador; cada programa pedido debe estar asignado | — | 200 `[{evaluacionCumplimientoId, becaId, programaId, postulanteId, nombreBecario?, estadoBeca, codigoPeriodo, condicionesIncumplidas[], detectadoUtc}]`, **sin mensaje de lista vacía**. 403 si no tiene programas asignados o si pide uno ajeno | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas`, `X-Actor-Cedula`, `X-Actor-Nombre` (`ActorHttpHelper`) |
| 9 | `GET /api/v1/becas/{becaId}/consecuencias/opciones?evaluacionCumplimientoId` | S4 (`ConsultarOpcionesConsecuenciaQuery`) | Coordinador del programa de la beca | — | 200 `{becaId, evaluacionCumplimientoId, estadoBeca, codigoPeriodo, condicionesIncumplidas[], consecuenciasDisponibles[], consecuenciaAplicada?}`. 403 `ACCESO_DENEGADO_BECA`. 404 `BECA_NO_ENCONTRADA` o `CASO_INCUMPLIMIENTO_NO_ENCONTRADO` | Ídem |
| 10 | `POST /api/v1/becas/{becaId}/consecuencias/validar` | S4 (`ValidarConsecuenciaQuery`) | Ídem | `{evaluacionCumplimientoId, consecuencia, siguientePaso, justificacion, fechaRevision?}` | 204. 400, 403, 404, 409 o 422 con el `detail` del dominio | Ídem |
| 11 | `POST /api/v1/becas/{becaId}/consecuencias` | S4 (`AplicarConsecuenciaCommand`) | Ídem | `{evaluacionCumplimientoId, consecuencia, siguientePaso, justificacion, fechaRevision?, otp?: {challengeId, codigo}, operationId}`. `otp` solo para `REVOCACION`; con `fechaRevision` nula, la suspensión queda indefinida | 200 `{becaId, estado, consecuencia, operationId, version}`. 409 `CONSECUENCIA_YA_APLICADA` o `BECA_EN_ESTADO_FINAL`. 422 (`SIGUIENTE_PASO_OBLIGATORIO`, `CONSECUENCIA_NO_CONTEMPLADA`, transición o `OTP_INVALIDO` «El código no es válido. Solicita uno nuevo.»). 429 `OTP_BLOQUEADO`. 503 `OTP_NO_DISPONIBLE` o `REVOCACION_NO_CONFIRMADA` | Ídem |
| 12 | `POST /api/v1/otp/challenges` | S1 (`Program.cs`) | Persona autenticada | `{operacion: "APLICAR_CONSECUENCIA_REVOCATORIA", resourceId: becaId, canal}` | 200 `{challengeId, expiraEnUtc}`. Lo encapsula `ConfirmacionConCodigo` | `X-Actor-Usuario-Id` |
| 13 | `GET /api/v1/becas/{becaId}` (resumen, de la base) | S4 | Titular, coordinador del programa, `DIRECCION` y `FINANZAS` | — | Nombre del titular, programa, periodo y estado. Encabeza «Evaluar reporte» y «Aplicar consecuencia» | Ídem |

### 2. Pantallas por rol

| Rol | Pantalla | Qué ve | Qué puede hacer | Único botón primario |
|---|---|---|---|---|
| Coordinador del programa o Dirección | `/programas/[id]`, sección «Política de consecuencias» | Chips de las consecuencias contempladas (en orden de gravedad) y la descripción. Si no hay política: «Aún no se ha definido la política de consecuencias.» (texto técnico) | «Configurar política» (terciario) abre un modal con tres casillas (Llamado de atención, Suspensión, Revocación) y `CampoArea` «Descripción de la política» | En el modal: **«Guardar política»**. En la página no agrega ningún primario, para no competir con el de Jesús |
| Ídem, programa sin condiciones | Ídem | «Este programa no tiene condiciones de permanencia definidas.» (literal de E9), con el enlace «Ir a las condiciones de permanencia» al ancla `#condiciones-permanencia` | No se ofrece «Configurar política» | — |
| Coordinador ajeno, `FINANZAS` o `ADMINISTRADOR` | Ídem | La sección no se pinta: el `GET` responde 403 (E7) | — | — |
| `COORDINADOR` | `/permanencia` (navegación «Permanencia», `RF-25`) | Franja de estado «Permanencia» con el filtro «Programa» (sus programas asignados, con los nombres de S2). Dos superficies con `TablaResponsive`: **«Reportes por evaluar»** (Becario, Programa, Periodo, Vía, Entregado y chip «Entrega tardía») y **«Consecuencias por aplicar»** (Becario, Programa, Periodo, Condición incumplida y Estado de la beca) | «Evaluar» y «Aplicar consecuencia» por fila (secundarios) | Ninguno: es una bandeja sin acción global |
| `COORDINADOR` | `/permanencia/reportes/[reporteId]` | Becario, programa y periodo (resumen de S4). Datos del reporte: promedio, materias aprobadas y reprobadas, matrícula, vía y entrega tardía. Condiciones vigentes | Marcar cada condición «Cumple» o «No cumple» (pareja de radios sin valor inicial) | **«Registrar evaluación»** |
| Ídem, reporte ya evaluado | Ídem | La evaluación registrada (resultado, condición por condición, fecha) en solo lectura. Si es «No cumple», el aviso «Queda pendiente aplicar la consecuencia.» (texto técnico) con el enlace a «Aplicar consecuencia» | — | — |
| `COORDINADOR` | `/permanencia/consecuencias/[becaId]?evaluacion=…` | Becario, programa, estado de la beca, periodo y condiciones incumplidas | Radios con las `consecuenciasDisponibles` en orden de gravedad. `CampoArea` «Siguiente paso para el becario» y «Motivo». En la suspensión, `CampoFecha` «Fecha de revisión» o la casilla «Suspensión indefinida» | **«Aplicar consecuencia»**. Con la revocación, el mismo botón valida y abre `ConfirmacionConCodigo`, cuyo «Confirmar» es el primario del panel (Figma 10) |
| `BECARIO` titular | `/becas/[id]`, sección «Condiciones de permanencia» (Figma 09) | Una fila por condición de la última evaluación, con el chip «Cumple» (verde) o «No cumple» (ámbar), y el periodo. Con «Cumple», el `mensaje` de S5. Con «No cumple», las filas «Condición incumplida», «Consecuencia» y «Siguiente paso». Con revocación, `Aviso` con el `mensaje` de S5. Debajo, «Evaluaciones anteriores» (periodo y resultado) | Solo lectura | Ninguno: el primario de la vista es «Solicitar renovación» (Figma 09) |

### 3. Estados comunes de cada vista

- **Cargando:** las páginas de servidor cargan antes de pintar. En las acciones del cliente, `Boton cargando`, y en la bandeja, al cambiar de programa, un texto «Cargando…» en la superficie.
- **Vacío:**
  - «Reportes por evaluar»: el `mensaje` de S5 (E6).
  - «Consecuencias por aplicar»: «No hay consecuencias pendientes de aplicar.». Es un **texto técnico**, porque S4 no lo envía y la HU no lo fija.
  - El becario sin evaluaciones: «Aún no hay evaluaciones de permanencia de esta beca.» (texto técnico).
- **Errores:** `ProblemDetails.detail` tal cual, en `Aviso tono="error"` junto al formulario.
  - 403: «acceso denegado» sin datos, como en el molde.
  - 404: `notFound()`; el reporte o el caso de un programa ajeno no existe (E10).
  - 409 `EVALUACION_YA_REGISTRADA` (E8): muestra el `detail` y recarga para pintar la evaluación válida.
  - 422 `CONDICIONES_DESACTUALIZADAS`: muestra el `detail` y recarga las condiciones.
  - 409 o 422 al aplicar (E10, FA-6): muestra el `detail` y recarga las opciones, que traen el estado vigente.
- **Fechas:** con `formato.ts`, en UTC-4 (R20).

### 4. Política en la vista de programa (sección propia; acuerdo con Jesús)

- `programas/[id]/page.tsx` agrega una sexta llamada en paralelo, `GET …/politica-consecuencias`:
  - Con 200, pasa `<PoliticaConsecuenciasSeccion programaId politicaInicial />`.
  - Con 403 o 404, no pasa nada (E7).
- `ProgramaDetalleVista` recibe una sola prop nueva, `seccionesAdicionales?: ReactNode`. La pinta en la columna principal, después de «Compromiso del becario», y envuelve el panel «Condiciones de permanencia» en un `div id="condiciones-permanencia"`. No cambia nada más de su vista.
- `PoliticaConsecuenciasSeccion` es un componente cliente propio, con su modal (patrón «Configurar condiciones» de Jesús) y `router.refresh()` al guardar.
- La ruta API que devuelve S2 (`rutaConfiguracionPrograma`) no es una ruta de la interfaz. Por eso la remisión de E9 usa el ancla de la misma página.
- *Alternativa descartada:* una página aparte, `/programas/[id]/politica`. La HU ubica la política «en la configuración de uno de sus programas» (paso 1), y una página suelta duplicaría la franja del programa.

### 5. Bandeja y filtro

- `page.tsx` de servidor carga en paralelo los pendientes de S5 y de S4 y la lista de programas de S2, que da el mapa `id → nombre`. Solo ofrece en el filtro los programas de `sesion.programas`.
- El filtro pasa `programaId` a las dos rutas desde el cliente.
- Etiquetas de la vía de entrega: `BECARIO` → «Becario», `ENLACE_UNIVERSIDAD` → «Enlace de universidad», `API_UNIVERSIDAD` → «API de la universidad». Son las tres vías de `HU-25.1`.
- Los dos 403 (sin programas asignados) se muestran como acceso denegado de toda la bandeja.

### 6. Aplicar la consecuencia (`lib/permanencia/consecuencia.ts`)

- **Orden de gravedad:** `LLAMADO_ATENCION` → «Llamado de atención», `SUSPENSION` → «Suspensión», `REVOCACION` → «Revocación». Solo se muestran las que trae `consecuenciasDisponibles` (E8, FA-3). Sin secuencia (`R41`).
- **Validación local**, antes de llamar, con los literales de la HU:
  - Siguiente paso vacío → «Indica el siguiente paso para el becario.» (E3).
  - Suspensión sin fecha y sin la marca «indefinida» → «Indica una fecha de revisión o marca la suspensión como indefinida.» (`HU-21.1` FA-2). Es necesario porque el backend toma `fechaRevision` nula como indefinida.
  - El resto lo decide el backend y se muestra su `detail`.
- **`operationId`:** un UUID por intento de aplicación. Se conserva al reintentar el mismo envío (idempotencia de S4) y se renueva al cambiar los datos.
- **Llamado de atención y suspensión:** `POST …/consecuencias` directo.
- **Revocación:**
  1. `POST …/consecuencias/validar`. Si no responde 204, muestra el `detail`, por ejemplo «Debes documentar el motivo de la revocación.», y no pide el código.
  2. Abre `ConfirmacionConCodigo` (`operacion: APLICAR_CONSECUENCIA_REVOCATORIA`, `resourceId: becaId`).
  3. Ejecuta `POST …/consecuencias` con `otp`.
  4. Si el error es `OTP_INVALIDO`, `OTP_BLOQUEADO` u `OTP_NO_DISPONIBLE`, se muestra dentro del panel. Si es `REVOCACION_NO_CONFIRMADA`, se muestra el `detail` y se pide un código nuevo (R42).
- **Éxito:**
  - Aviso «Consecuencia aplicada. Estado de la beca: {estado}.» (texto técnico) y la nota del registro de decisiones de Figma 10.
  - Enlace «Volver a Permanencia».
  - El formulario se cierra, porque `consecuenciaAplicada` ya tiene valor.

### 7. Hueco de S5 resuelto en este cambio: `resultados` en la vista del becario

- Figma 09 pinta una fila por condición con su estado, y el Escenario 5 de `HU-25.2` pide ver que se cumplen las condiciones. Hoy `EvaluacionPermanenciaBecarioDto` solo trae `condicionesIncumplidas`.
- **Cambio:** agregar `Resultados: IReadOnlyList<ResultadoCondicionDto>` (el record `(Condicion, Cumple)` que ya existe) al DTO y al mapeo de `ListarMisEvaluacionesPermanenciaHandler`.
  - El agregado ya carga los resultados: no hay migración, ni cambio de dominio, ni eventos.
  - No incluye la justificación (Anexo B `HU-25.2` #2).
  - Se agrega `resultados` a `EvaluacionPermanenciaBecario` en `contracts/openapi.yaml`, como campo aditivo.
- **Diferencias con Figma 09 que se aceptan:**
  - El chip de Figma muestra valores («17,4», «12 de 20»), pero ninguna fuente los asocia a la evaluación: S5 no registra horas de servicio y la evaluación no guarda el promedio. El chip muestra el resultado («Cumple» o «No cumple») y la etiqueta de la condición ya trae el umbral («Promedio mínimo 14»).
  - El promedio del periodo lo muestra la pestaña «Reporte académico» (bloque de `RF-24`).

### 8. Sección del becario (`lib/becas/secciones.ts`)

Se agrega una entrada `{ id: "permanencia", etiqueta: "Condiciones de permanencia", roles: ["BECARIO"], componente: CondicionesPermanencia }`.

- **Solo `BECARIO`:** la ruta 7 responde 404 a cualquier otro rol. El coordinador trabaja desde `/permanencia`, y su historial está en la línea de tiempo (`HU-28.1`).
- **Datos:** `lib/permanencia/becario.ts` arma el modelo de vista: última evaluación, filas, consecuencia en texto, aviso de revocación y anteriores.
- **Consistencia eventual S4 → S5** (riesgo del cambio `aplicar-consecuencia-incumplimiento`): con «No cumple» y sin consecuencia todavía, se muestran la condición incumplida y el periodo, y en «Consecuencia», «Pendiente de definir por el coordinador» (texto técnico; pregunta abierta 4).

### 9. Archivos

| Tipo | Archivos |
|---|---|
| Contratos | `lib/contratos/s2-permanencia.ts`, `s4-permanencia.ts` y `s5-permanencia.ts`, copiados del código y de `openapi.yaml` |
| Lógica y pruebas | `lib/permanencia/{etiquetas,politica,evaluacion,bandeja,consecuencia,becario}.ts` con sus `.test.ts` |
| Componentes | `components/permanencia/{BandejaPermanenciaVista,EvaluarReporteVista,AplicarConsecuenciaVista}.tsx`, `components/programas/PoliticaConsecuenciasSeccion.tsx` y `components/becas/secciones/CondicionesPermanencia.tsx` |
| Páginas | `app/(app)/permanencia/page.tsx`, `app/(app)/permanencia/reportes/[reporteId]/page.tsx` y `app/(app)/permanencia/consecuencias/[becaId]/page.tsx` |
| Compartidos (una línea cada uno) | `lib/navegacion.ts` (`permanencia`, `["COORDINADOR"]`, `RF-25`) y `lib/becas/secciones.ts` |
| De Jesús (acuerdo) | `app/(app)/programas/[id]/page.tsx` y `components/programas/ProgramaDetalleVista.tsx` |

### 10. Casillas sin componente compartido

La base no tiene un componente de casilla. Se usan `input type="checkbox"` y `type="radio"` nativos dentro de `label`, con clases de la escala `rem`, igual que la vista de programa. Así no se crea un componente compartido que choque con otros bloques.

## Risks / Trade-offs

- **[Archivos compartidos con otros bloques]:**
  - `lib/navegacion.ts` y `lib/becas/secciones.ts`: una línea por bloque; los conflictos al rebasar son triviales.
  - `DetalleBeca` no se toca: la sección entra por `secciones.ts`.
  - `/programas/[id]`: si otro bloque (por ejemplo, la ventana de renovación de `RF-26`) también agrega secciones, comparte la prop `seccionesAdicionales` y pasa un fragmento. Se acuerda en `INTEGRACION_EQUIPO.md` de S2 que el primero que la cree la deja genérica.
- **[Vista de Jesús]:** dos cambios mínimos, una prop y un `id`. Sin cambios de estado ni de estilos. Si Jesús prefiere hacerlo él, la sección queda lista y solo falta conectarla.
- **[Bloque de Leonel `RF-21` y `RF-22`]:** también suspende y revoca desde `/becas/[id]`. Las acciones de `RF-25` viven solo en `/permanencia`, para no duplicar botones en «Mi beca». Las dos usan `ConfirmacionConCodigo` con operaciones distintas.
- **[Bloque `RF-26` (renovación)]:** lee el resultado de la última evaluación, pero no toca estas pantallas.
- **[Caso que todavía no llega a S4]:** justo después de registrar «No cumple», el caso puede tardar unos segundos en aparecer en «Consecuencias por aplicar». La pantalla de evaluación no enlaza directo al caso: remite a la bandeja.
- **[Sesión sin `X-Actor-Programas`]:** sin la base, el coordinador recibe 403 en todo. Por eso es requisito previo.

## Huecos del backend

| # | Hueco | Servicio (dueño) | Resolución |
|---|---|---|---|
| 1 | La vista del becario no trae el resultado de cada condición (Figma 09, `HU-25.2` E5) | S5 (Sebas) | **Se resuelve en este cambio** (decisión 7, tareas del grupo 4) |
| 2 | La lista de consecuencias pendientes no trae un mensaje para la lista vacía | S4 (Leonel y Sebas) | No se toca el backend: la HU no fija el literal. Texto técnico en la interfaz (decisión 3) |
| 3 | `rutaConfiguracionPrograma` de S2 es una ruta de API y no de la interfaz | S2 (Jesús) | No se implementa. La interfaz usa el ancla `#condiciones-permanencia`. **Acuerdo pendiente con Jesús**: el `id` en su panel |
| 4 | La política no se puede mostrar sin tocar la vista de programa | Frontend de S2 (Jesús) | **Acuerdo pendiente con Jesús**: la prop `seccionesAdicionales` (decisión 4). Hasta que se acuerde, la sección no se ve; no hay pantalla degradada porque es la misma página |
| 5 | Las pantallas «Evaluar reporte» y «Aplicar consecuencia» no traen el nombre del becario ni el programa | S5 y S4 | No hace falta cambiar el backend: se usa el resumen de beca de la base (ruta 13) y la lista de programas de S2 |
| 6 | Valores del chip de Figma («17,4», «12 de 20») | S5 | No se resuelve: ninguna fuente los asocia a la evaluación, y S5 no registra horas. Diferencia con Figma aceptada (decisión 7) |

## Open Questions

Se registran sin especificarlas, por la regla de no invención:

1. **Anexo B `HU-25.2` #1:** ¿más de una consecuencia sobre el mismo incumplimiento? La interfaz sigue al backend (una sola) y cierra el formulario cuando `consecuenciaAplicada` tiene valor.
2. **Anexo B `HU-25.2` #2 y `HU-28.1` #1:** ¿qué parte de la justificación ve el becario? Provisional: ninguna. El campo se rotula «Motivo» y la sección del becario no lo muestra.
3. **Anexo B `HU-25.2` #3 (`R4d`):** ¿el reenvío invalida el código anterior? Lo resuelve S1. La interfaz solo ofrece «Reenviar código» (`ConfirmacionConCodigo`).
4. **Nueva, para el cliente:** ¿debe ver el becario un «No cumple» antes de que el coordinador aplique la consecuencia? La HU solo describe la vista después de aplicarla (paso 7). Provisional: se muestra con «Pendiente de definir por el coordinador».
5. **Anexo B `HU-25.1` #1 y #2:** modificar la política con casos pendientes. La interfaz no bloquea el guardado, y el caso solo ofrece las consecuencias vigentes (E8).
6. **Anexo B `HU-25.1` #3:** estructura de la política (por condición, gravedad o reincidencia). Fuera de alcance: la sección solo marca qué consecuencias se contemplan y la descripción.
7. **Pregunta abierta 2 de `definir-politica-consecuencias`:** ¿la descripción es obligatoria? Provisional: opcional, como en el backend.
8. **Textos técnicos** (la HU no fija el literal): las listas vacías de consecuencias y de evaluaciones del becario, la política sin definir, «Queda pendiente aplicar la consecuencia.» y el aviso de éxito al aplicar. Se revisan con el cliente junto con el resto de los mensajes técnicos.
