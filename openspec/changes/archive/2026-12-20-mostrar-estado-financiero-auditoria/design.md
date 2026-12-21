# Design

## Context

Ver `proposal.md`. Hechos que condicionan el diseño:

- **Base común:** este cambio depende de `preparar-base-frontend-becas` (tokens `rem` de Tailwind 4, prohibido `[Npx]` con N > 2, `TablaResponsive`, `BarraNavegacion` plegable, sesión con alcance). Molde de un cambio de frontend: `mostrar-reporte-institucional` (página de servidor + componente cliente, `llamarBackendDesdeBff`, mensajes literales, `403` sin datos, lógica probada en `lib/` porque Vitest corre en `node` sin `jsdom`, D7).
- **Backend ya fusionado (PR #35, S6, Leonel):** `generar-reporte-financiero` (RF-23) y `exportar-auditoria-fondos-decisiones` (RF-36), ambos archivados el 19-dic-2026. Los requisitos de backend viven en `openspec/specs/reportes` (RF-23) y `openspec/specs/registro-decisiones` (RF-36); por eso el delta de presentación va a esas mismas dos capacidades.
- **Agregados y modelos del DDD que intervienen** (solo lectura, ninguno cambia): modelos de lectura `estado_financiero` (`IConsultaEstadoFinanciero`, DDD v3.3 §18.2) y `registro_decisiones` en S6 (D-14); productores `PresupuestoPrograma` y `Donante` (S2), `Oferta` y `Beca` (S4) y `RegistroDecision` transversal (D-6, ADR-12). Este cambio no publica ni consume eventos.
- **ADR aplicados:** ADR-28 (BFF con cookie `HttpOnly`, sin JWT en el navegador), ADR-02 (sin llamadas síncronas nuevas entre servicios), ADR-07 y D-14 (las cifras salen de MongoDB en S6; la pantalla no calcula), ADR-09 (2FA de sesión; exportar no lleva OTP, Anexo A HU-36.1).
- **Figma «ASCENSO — Diseño mejorado»** (archivo `O6cSuVpUirhAEekNpwsH72`):
  - **10 · Finanzas — Confirmar desembolso con código** (`29:629`): franja turquesa oscura y la navegación de Finanzas «Desembolsos · Estado financiero · Datos de pago». La pestaña «Estado financiero» **no tiene pantalla propia** en Figma.
  - **08 · Coordinador — Programa: presupuesto y cupo** (`26:507`): franja con la ecuación «Aportes recibidos − Otorgado − Ofertas pendientes − Renovaciones pendientes = Disponible» y paneles «Aportes por donante» y «Cupos» con filas etiqueta/valor. Es la referencia visual de las cifras.
  - **No existe pantalla de auditoría.** Se compone con los componentes y principios del sistema: una superficie por idea, un botón primario por vista, color que sube con el avance (azul → turquesa → verde) y ámbar/rojo solo para avisos.
  - **Actualización 20-dic-2026:** el diseñador agregó las pantallas propias **16 · Finanzas — Estado financiero** (`78:917`) y **17 · Dirección — Auditoría** (`78:918`), con el componente local `Bloque/Fila exportación` (`78:1189`). Mandan sobre la composición con 08 y 10 descrita abajo: el selector «Programa» va en la franja, a la derecha del título, con la etiqueta en `on-brand-muted`; en «Exportar» el formulario va a la izquierda (20 rem) y las exportaciones de la sesión a la derecha; el aviso de exportación lista usa el tono de éxito.

## Goals / Non-Goals

**Goals:**
- Que Finanzas y Dirección consulten y exporten el estado financiero de un programa, y Dirección exporte para auditoría, sin bloquear la plataforma.
- Que el archivo descargado sea idéntico al generado por S6 (nombre, tipo y bytes, incluida la marca UTF-8 del CSV).
- Todo responsive y en `rem`, usable desde 20 rem y con letra de 24 px.

**Non-Goals:**
- Calcular, redondear o corregir cifras en el cliente (las calcula `CalculadoraEstadoFinanciero` en S6).
- Aviso global en tiempo real fuera de la sección (SignalR es de RF-40; Anexo A HU-32.2/HU-40.1 pide un solo mecanismo).
- Historial persistente de exportaciones entre sesiones (depende de Anexo B HU-23.1 #3 y HU-36.1 #4; ver huecos).
- Consultar el registro de decisiones en pantalla (HU-35.2, Jesús).
- Cambios en S1–S6, gateway, contratos o Shared Kernel.

## Inventario de rutas (verificado en el código)

Todas las rutas de S6 están en `services/Ascenso.S6.ComunicacionesReporteria/Ascenso.S6.ComunicacionesReporteria.Api/Program.cs` (líneas 266–383). Su actor sale de `ResolverActor`: usuario por claim `sub` o `X-Actor-Usuario-Id`, rol por claim o `X-Actor-Rol`, y programas por `X-Actor-Programas`. **Ninguna usa `X-Actor-Cedula` ni `X-Actor-Universidad-Id`.** `X-Actor-Programas` solo influye en RF-23 para `FINANZAS` (vacío = todos los programas; informado = solo esos, provisional Anexo B HU-23.1 #2).

| # | Pantalla | Método y ruta | Rol que autoriza el servicio | Entrada | Salida (DTO del código) | Errores que se muestran tal cual |
|---|---|---|---|---|---|---|
| 1 | Ambas | `GET /api/v1/programas` (S2) | cualquier usuario autenticado (`PoliticaAutorizacionProgramas.ExigirLectura`) | — | `ProgramaResumenDto[]` (`id`, `nombre`, `moneda`…) ya tipado en `lib/contratos/s2.ts` | `401` |
| 2 | Estado financiero | `GET /api/v1/reportes/financiero/programas/{programaId}` | `FINANZAS`, `DIRECCION` | `programaId` (guid) | `EstadoFinancieroDto`: `snapshotId`, `programaId`, `moneda`, `presupuestoTotal`, `comprometido`, `comprometidoBecas`, `comprometidoOfertasPendientes`, `comprometidoRenovacionesPendientes`, `desembolsado`, `disponible`, `desgloseBecas` (`activas`, `suspendidas`, `inactivas`, `revocadas`, `ofertasPendientesCantidad`, `renovacionesPendientesCantidad`), `sinMovimientos`, `calculadoEnUtc` | `403 ACCESO_DENEGADO_REPORTES` («Solo el personal financiero o de Dirección puede consultar o exportar el estado financiero.» / «No tienes permiso para consultar el estado financiero de este programa.»), `503 LECTURA_NO_DISPONIBLE` |
| 3 | Estado financiero | `POST /api/v1/reportes/financiero/programas/{programaId}/exportaciones` | `FINANZAS`, `DIRECCION` | `{ snapshotId?, formato?: "CSV" \| "JSON" }` | `202` + `ExportacionEstadoFinancieroDto`: `exportacionId`, `programaId`, `snapshotId`, `formato`, `estado` (`PREPARANDO`/`LISTO`/`FALLIDO`), `mensaje`, `nombreArchivo`, `contentType`, `tamanoBytes`, `rutaDescarga`, `solicitadoEnUtc`, `completadoEnUtc` | `404 SNAPSHOT_NO_ENCONTRADO`, `422 FORMATO_EXPORTACION_INVALIDO`, `403`, `503` |
| 4 | Estado financiero | `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}` | `FINANZAS`, `DIRECCION` (+ alcance del programa) | — | `ExportacionEstadoFinancieroDto` | `404 EXPORTACION_NO_ENCONTRADA`, `403` |
| 5 | Estado financiero | `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}/archivo` | `FINANZAS`, `DIRECCION` (+ alcance) | — | archivo (`Results.File`: `text/csv; charset=utf-8` con BOM o `application/json; charset=utf-8`, `Content-Disposition: attachment`) | `409 EXPORTACION_NO_LISTA`, `404`, `403` |
| 6 | Auditoría | `POST /api/v1/reportes/auditoria/exportaciones` | solo `DIRECCION` | `{ tipo: "USO_FONDOS" \| "REGISTRO_DECISIONES", programaId?: string, formato?: "CSV" \| "JSON" }` | `202` + `ExportacionAuditoriaDto`: `exportacionId`, `tipo`, `programaId`, `formato`, `estado`, `mensajeEstado`, `nombreArchivo`, `contentType`, `tamanoBytes`, `enlaceDescarga`, `solicitadoEnUtc`, `completadoEnUtc` | `403 ACCESO_DENEGADO_AUDITORIA` («Solo Dirección puede exportar información de auditoría.»), `404 PROGRAMA_NO_ENCONTRADO` («El programa indicado no existe.»), `404 SIN_DECISIONES_PARA_EXPORTAR` («No hay decisiones registradas para exportar.»), `422 TIPO_EXPORTACION_INVALIDO` / `FORMATO_EXPORTACION_INVALIDO`, `503` |
| 7 | Auditoría | `GET /api/v1/reportes/auditoria/exportaciones/{exportacionId}` | solo `DIRECCION` | — | `ExportacionAuditoriaDto` | `404 EXPORTACION_NO_ENCONTRADA`, `403` |
| 8 | Auditoría | `GET /api/v1/reportes/auditoria/exportaciones/{exportacionId}/archivo` | solo `DIRECCION` | — | archivo (igual que la fila 5) | `409 EXPORTACION_NO_LISTA` («La exportación se está generando.»), `409 EXPORTACION_FALLIDA` («No se pudo generar la exportación. Intenta de nuevo.»), `404`, `403` |

Mensajes de estado que el sondeo muestra tal cual: RF-23 `mensaje` = «La exportación del estado financiero está en curso.», «La exportación del estado financiero está lista para descarga.», «No se pudo generar el archivo de exportación. Intenta nuevamente.»; RF-36 `mensajeEstado` = «La exportación se está generando.», «La exportación de auditoría está lista para descarga.», «No se pudo generar la exportación. Intenta de nuevo.».

**Notas de los DTO:** los nombres difieren entre las dos familias (`mensaje`/`rutaDescarga` en RF-23, `mensajeEstado`/`enlaceDescarga` en RF-36). Los tipos se copian tal cual de `contracts/openapi.yaml` (coinciden con el código) y la lógica los normaliza a un `EstadoExportacionVista` común (D5). En RF-36, `programaId` del cuerpo es texto, no guid.

**BFF y gateway:** el router del BFF ya envía `/api/v1/reportes` a S6 y `/api/v1/programas` a S2; YARP ya enruta `/api/v1/reportes/{**catch-all}` a `cluster-s6`. No se tocan.

## Pantallas por rol

| Rol | `/estado-financiero` | `/auditoria` |
|---|---|---|
| `FINANZAS` | Ve la entrada en la navegación. Elige programa, ve cifras, exporta y descarga. | No ve la entrada. Por dirección directa ve el formulario; al exportar, S6 responde `403` y se muestra «Solo Dirección puede exportar información de auditoría.» sin archivo (Anexo B HU-36.1 #2 abierto). |
| `DIRECCION` | Igual que Finanzas, para todos los programas. | Ve la entrada. Elige qué, alcance y formato, exporta y descarga. |
| Cualquier otro (`COORDINADOR`, `BECARIO`, `EVALUADOR`, `ENLACE_UNIVERSIDAD`…) | No ve la entrada (FA-4). Por dirección directa, al elegir un programa S6 responde `403`: aviso «Acceso denegado» con el mensaje tal cual y sin cifras ni botón «Exportar». | No ve la entrada. Por dirección directa, `403` al exportar con el mensaje tal cual (Escenario 8). |

### Vista «Estado financiero» (`/estado-financiero`)

Compuesta con Figma 10 (`29:629`, franja y navegación de Finanzas) y Figma 08 (`26:507`, ecuación y filas):

- **Franja** (`FranjaEstado`, tono `proceso`, como Figma 10): título «Estado financiero», selector «Programa» (`CampoSelect` con los programas de S2) y, cuando hay cifras, la ecuación de Figma 08 con las cuatro cifras de S6: «Presupuesto total − Comprometido − Desembolsado = Disponible», con «Disponible» en el tamaño mayor. Debajo, «Cifras calculadas el {fecha y hora en UTC-4}» desde `calculadoEnUtc`. En pantallas angostas la ecuación se apila (una cifra por fila, los signos se ocultan para lectores de pantalla con `aria-hidden`).
- **Panel «Comprometido»** (`SeccionPanel` + `FilaDato`): «Becas otorgadas sin desembolsar» (`comprometidoBecas`), «Ofertas pendientes» (`comprometidoOfertasPendientes` · `ofertasPendientesCantidad`), «Renovaciones pendientes» (`comprometidoRenovacionesPendientes` · `renovacionesPendientesCantidad`).
- **Panel «Becas por estado»**: Activas, Suspendidas, Inactivas y Revocadas (conteos de `desgloseBecas`).
- **Panel «Exportar»** (Figma 16, dos columnas desde `lg`): a la izquierda, selector «Formato» (CSV por defecto, JSON) y el **único botón primario «Exportar»**; a la derecha, la lista de exportaciones de este programa en la sesión (D6). Por debajo de `lg`, una columna.
- **Estados:**
  - Sin programa elegido: «Elige un programa para ver su estado financiero.» y sin botón «Exportar».
  - Cargando: la navegación a `?programa=` la hace el servidor; mientras tanto `loading.tsx` muestra un esqueleto de la franja.
  - `sinMovimientos = true`: cifras en 0 tal como llegan (FA-1) y la nota «Sin movimientos registrados en el programa.» (texto de interfaz, no regla).
  - `403`: `Aviso` peligro «Acceso denegado» + `detail` tal cual; sin cifras ni exportar.
  - `503` u otro error: `Aviso` alerta con el `detail` tal cual.
  - S2 no responde: `Aviso` alerta «No se pudieron cargar los programas.» y selector vacío.

### Vista «Exportación para auditoría» (`/auditoria`)

Sin pantalla en Figma; se compone con los mismos componentes:

- **Franja** (`FranjaEstado`, tono `inicio`): título «Exportación para auditoría», `Estado` «Solo Dirección (RF-36)» y el subtítulo «Uso de los fondos y registro de decisiones para entes reguladores o auditorías externas.».
- **Panel «Qué exportar»**: «Información» (`CampoSelect`: «Uso de los fondos» = `USO_FONDOS`, «Registro de decisiones» = `REGISTRO_DECISIONES`), «Programa» («Todos los programas» + programas de S2), «Formato» (CSV por defecto, JSON) y el **único botón primario «Exportar»**.
- **Panel «Exportaciones de esta sesión»** (`TablaResponsive`): Solicitada · Información · Programa · Formato · Estado · acción «Descargar» (botón secundario, solo con `LISTO`). Por debajo de `md`, una tarjeta por exportación.
- **Estados:**
  - Sin exportaciones: «Todavía no pediste exportaciones en esta sesión.».
  - `PREPARANDO`: `Estado` tono `info` y el mensaje tal cual («La exportación se está generando.»).
  - `LISTO`: `Estado` tono `exito`, `Aviso` éxito con «La exportación de auditoría está lista para descarga.» y «Descargar».
  - `FALLIDO`: `Estado` tono `peligro` y «No se pudo generar la exportación. Intenta de nuevo.»; sin «Descargar».
  - Error del `POST` (`403`, `404`, `422`, `503`): `Aviso` sobre el formulario con el `detail` tal cual; no se agrega fila (no hay archivo).

## Decisions

1. **Dos páginas propias, no secciones de `/becas/[id]`.** RF-23 y RF-36 son por programa o globales, no por beca, así que no usan `lib/becas/secciones.ts` ni `DetalleBeca`. Páginas `app/(app)/estado-financiero/page.tsx` y `app/(app)/auditoria/page.tsx`, con dos entradas en `lib/navegacion.ts`:
   - `estado-financiero` · «Estado financiero» · `rolesPermitidos: ["FINANZAS", "DIRECCION"]` · `rf: "RF-23"` (nombre de la pestaña de Figma 10).
   - `auditoria` · «Auditoría» · `rolesPermitidos: ["DIRECCION"]` · `rf: "RF-36"`.

   La autoridad es S6 (molde D2): ocultar el menú no basta y el `403` se muestra sin datos.
2. **Consulta en el servidor por `?programa=`.** `estado-financiero/page.tsx` (servidor) carga los programas de S2 y, si la URL trae `?programa=<id>`, pide el estado a S6 con `llamarBackendDesdeBff`. Elegir un programa hace `router.replace(?programa=…)`. Así la consulta es un enlace que se puede recargar y el componente cliente solo maneja la exportación.
   - Cada `GET` guarda una instantánea en S6 (`ef_snapshots`). Se acepta: es el contrato de RF-23 (Anexo A) y solo ocurre al elegir o recargar.
   - *Alternativa descartada:* consultar desde el cliente al cambiar el selector; duplica estados de carga y pierde el enlace.
3. **Exportar la instantánea mostrada.** El `POST` envía siempre `snapshotId` del DTO en pantalla (Anexo A HU-23.1, Escenario 5). Si S6 responde `404 SNAPSHOT_NO_ENCONTRADO`, se muestra el mensaje tal cual y se ofrece recargar la consulta; nunca se reintenta sin `snapshotId`, porque eso recalcularía.
4. **Formato.** Selector con «CSV (hoja de cálculo)» por defecto y «JSON». Es el valor provisional de Anexo B HU-23.1 #3 y HU-36.1 #1; la pantalla no fija otro.
5. **Seguimiento común de exportaciones** (`lib/fondos-auditoria/exportaciones.ts`):
   - `normalizarExportacion(dto, familia)` lleva los dos DTO a `EstadoExportacionVista` (`id`, `familia: "financiero" | "auditoria"`, `estado`, `mensaje`, `rutaArchivo`, `nombreArchivo`, `programaId`, `tipo?`, `formato`, `solicitadoEnUtc`).
   - `esperarExportacion` hace un sondeo corto, con tope de intentos y cancelable con `AbortSignal` al desmontar (mismo patrón que `esperarReporte` de RF-34, pero genérico y en archivo propio para no tocar `reporteInstitucional.ts`).
   - **Registro de la sesión en `sessionStorage`** (clave `ascenso.exportaciones.v1`): una lista de `{ familia, exportacionId, usuarioId, programaId?, tipo?, formato, solicitadoEnUtc }`. Solo guarda identificadores opacos (ningún token ni cifra; compatible con ADR-28). Al montar la vista se filtra por el `usuarioId` de la sesión y se retoma el sondeo de las que siguen `PREPARANDO`; así el aviso aparece al volver a la sección (HU-23.1 Escenario 8, HU-36.1 Escenario 9). Las de otro usuario en la misma pestaña se descartan.
   - *Alternativa descartada:* `?exportacion=` en la URL como RF-34; solo guarda una exportación y se pierde al cambiar de programa.
6. **Descarga por el BFF con `fetch` + `Blob`.** `lib/bff/client.ts` gana `descargarArchivoBff(ruta)`: hace `GET` a `/api/bff…/archivo`; si la respuesta no es `ok`, lanza `ErrorApiAscenso` con el `detail` tal cual (`409`, `403`, `404`); si es `ok`, devuelve `{ blob, nombreArchivo }` con el nombre leído de `Content-Disposition` (`filename*` RFC 5987 primero, luego `filename`, y si no hay, el `nombreArchivo` del DTO). El componente crea un `URL.createObjectURL`, simula el clic en un `<a download>` y libera la URL.
   - *Alternativa descartada:* un `<a href>` directo al BFF; un `409` o `403` dejaría al navegador en una página con JSON en lugar del mensaje en la vista.
7. **El BFF reenvía archivos sin alterarlos** (hueco H1):
   - Nuevo `lib/bff/respuestaProxy.ts` con dos funciones puras y probadas:
     - `leerRespuestaBackend(response: Response): Promise<RespuestaBackendBff>`: lee `arrayBuffer()` (no `text()`, que quita la marca UTF-8), guarda `bodyBytes`, deriva `bodyText` con `TextDecoder("utf-8")` para quienes leen JSON (igual que hoy, sin la marca), y copia `contentDisposition`.
     - `respuestaParaNavegador(resp: RespuestaBackendBff): Response`: devuelve los bytes tal cual con una lista blanca de cabeceras (`Content-Type`, `Content-Disposition`, `Cache-Control: no-store`); nunca reenvía `Set-Cookie` ni otras cabeceras del servicio.
   - `proxy.ts` usa `leerRespuestaBackend` (cambio de una línea; `RespuestaBackendBff` gana `bodyBytes` y `contentDisposition` opcionales, compatible con los que leen `bodyText`).
   - `api/bff/[...path]/route.ts` usa `respuestaParaNavegador` (el `204` se mantiene igual).
8. **Fechas en UTC-4.** `formatearFechaHora(iso)` de `lib/formato.ts` (base `preparar-base-frontend-becas`), que da «15 dic 2026, 09:40» en `America/Caracas` (UTC-4 sin horario de verano, R20). El formateador propio del bloque (`lib/fondos-auditoria/formato.ts`) se retiró al adoptar el de la base. Montos con `formatearMoneda` y la `moneda` del DTO.
9. **Responsive y accesibilidad.** Tokens `rem` de la base (`text-h1`, `text-display`, `p-4`, `max-w-contenido`), sin `[Npx]`. La ecuación pasa de fila (desde `lg`) a columna; los selectores de la auditoría pasan de tres columnas (`md`) a una. Los cambios de estado de las exportaciones se anuncian con `aria-live="polite"`. Usable desde 20 rem y con letra de 24 px.
10. **Estructura de archivos del bloque:** tipos en `lib/contratos/s6-fondos-auditoria.ts`; lógica en `lib/fondos-auditoria/` (`estadoFinanciero.ts`, `auditoria.ts`, `exportaciones.ts`, cada uno con su `*.test.ts`); componentes en `components/fondos-auditoria/` (`EstadoFinancieroVista.tsx`, `EcuacionFondos.tsx`, `AuditoriaVista.tsx`, `ExportacionesSesion.tsx`).

## Risks / Trade-offs

- [**Conflictos con otros bloques**] → `lib/navegacion.ts` (dos entradas; lo tocan los 9 bloques: conflicto trivial al rebasar), `lib/bff/proxy.ts` y `app/api/bff/[...path]/route.ts` (también los toca la base para las cabeceras `X-Actor-*`). Mitigación: la lógica nueva va en `lib/bff/respuestaProxy.ts` y en `proxy.ts` solo cambia la lectura de la respuesta. Este bloque **no** toca `lib/becas/secciones.ts` ni `DetalleBeca`. Si otro bloque necesita descargar archivos (por ejemplo, documentos), reutiliza `descargarArchivoBff`; avisarlo en el PR.
- [Cifras en 0 para un programa con aportes anteriores al despliegue de S6] → la proyección `ef_*` no se reconstruye sola (riesgo ya registrado en RF-23). La pantalla muestra lo que entrega S6 y la nota «Cifras calculadas el …»; no compara con S2.
- [`Disponible` se recorta en 0 en S6 (`max(0, …)`)] → con un sobrecompromiso la ecuación no cuadraría a la vista. Se muestran los valores de S6 tal cual; no se corrige en el cliente.
- [`X-Actor-Rol` lleva solo el primer rol de la sesión] → una persona con varios roles podría ser tratada por S6 con un rol distinto al esperado. Es comportamiento de la base, no de este bloque; se anota para la revisión de la base.
- [`sessionStorage` es por pestaña] → una exportación pedida en otra pestaña no aparece aquí. Se acepta mientras no exista un listado en S6 (H2).
- [Límite de 16 MB por documento en MongoDB para los archivos] → riesgo de S6 (RF-23 y RF-36); la pantalla muestra el `FALLIDO` tal cual.

## Open Questions

Preguntas abiertas del **Anexo B** que afectan a la pantalla (no se fijan en la spec):

1. **Anexo B HU-23.1 #2 (programas del rol financiero):** S6 da a `FINANZAS` todos los programas cuando la sesión no trae `X-Actor-Programas`. La base solo asigna programas al coordinador, así que hoy Finanzas ve todos. Si el cliente responde «solo los asignados», la lista del selector debe filtrarse con los programas de la sesión.
2. **Anexo B HU-23.1 #3 y HU-36.1 #1 (formato):** la pantalla ofrece CSV y JSON, el valor provisional del backend.
3. **Anexo B HU-23.1 #3 y HU-36.1 #4 (¿se conserva el archivo para re-entregarlo?):** si la respuesta es «sí», hace falta un listado de exportaciones en S6 y la lista de la sesión pasa a ser un historial (ver H2).
4. **Anexo B HU-36.1 #2 (¿puede Finanzas exportar el uso de los fondos?):** hoy es exclusivo de Dirección; si cambia, basta con agregar `FINANZAS` a `rolesPermitidos` de `auditoria` y ajustar S6.
5. **Anexo B HU-23.1 #4 (desglose por donante):** la pantalla no lo muestra; si el cliente lo pide, el dato debe venir de S6.
6. **Anexo B HU-23.1 #1 (umbral de rendimiento):** el sondeo usa un intervalo de 1 s y un tope de 120 intentos, como RF-34; no hay umbral que verificar.
7. **Aviso fuera de la sección (HU-23.1 Escenario 8):** el aviso aparece en la sección o al volver a ella durante la sesión. Un aviso en cualquier pantalla requiere el canal en tiempo real de RF-40 (Anexo A HU-32.2/HU-40.1: un solo mecanismo). Se deja para RF-40.

## Huecos del backend

| # | Hueco | Dueño | Qué impide | Resolución |
|---|---|---|---|---|
| H1 | El BFF (`api/bff/[...path]`) lee la respuesta como texto y solo reenvía `Content-Type`: pierde `Content-Disposition` y la marca UTF-8 del CSV (la decodificación de `Response.text()` la elimina). | Frontend (este bloque) | Descargar el archivo tal cual (HU-23.1 paso 7, HU-36.1 paso 6). | **Se resuelve en este cambio** (D7). |
| H2 | S6 no lista las exportaciones de una persona (solo se consultan por `exportacionId`). | S6, Leonel | Ver exportaciones de sesiones anteriores o de otra pestaña. | **No se implementa:** la HU no pide historial y depende de Anexo B HU-23.1 #3 y HU-36.1 #4. La pantalla usa el registro de la sesión (D5). Se anota en `INTEGRACION_EQUIPO.md` (sección RF-23/RF-36) como consulta mínima a agregar si el cliente decide conservar los archivos. |
| H3 | S2 no publica `ProgramaCreado.v1`: S6 no distingue un programa sin eventos de uno inexistente. | S2, Jesús (acuerdo ya registrado en `S6/INTEGRACION_EQUIPO.md`) | Un programa recién creado en S2, elegido del selector, aparece en «Estado financiero» con cifras en 0 y en «Auditoría» responde «El programa indicado no existe.». | **Acuerdo pendiente, no se implementa.** La pantalla degrada mostrando el mensaje de S6 tal cual; se agrega en el aviso de S6 que la pantalla ya lo expone. |
| H4 | Proyección sin reproyección histórica de eventos anteriores al despliegue de S6. | Todo el equipo (acuerdo de RF-23/RF-28/RF-34/RF-36) | Cifras incompletas en bases con datos previos. | **Acuerdo pendiente.** La pantalla muestra «Cifras calculadas el …» y no compara con S2. |

Ningún hueco del backend de Leonel o Sebas bloquea las pantallas, así que este cambio no agrega tareas de backend.
