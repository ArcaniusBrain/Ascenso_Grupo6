# Design — `mostrar-ofertas-compromiso-historial` (RF-15, RF-16, RF-17, RF-18 · frontend)

## Context

Ver `proposal.md`. Este cambio **depende** de `preparar-base-frontend-becas` y usa sus decisiones tal cual:

- Tokens `rem` de Tailwind 4 (`text-h1`, `text-cuerpo`, `p-4`, `rounded-md`, `max-w-contenido`…); prohibido `[Npx]` con N > 2. Mobile-first, usable desde 20 rem; tablas con `TablaResponsive` (tarjetas por debajo de `md`).
- Sesión con `X-Actor-Cedula`, `X-Actor-Universidad-Id` y `X-Actor-Programas`, enviadas por `llamarBackendDesdeBff`.
- `/becas/[id]` con secciones declaradas en `lib/becas/secciones.ts`; cada bloque agrega `components/becas/secciones/<Seccion>.tsx`, sus tipos en `lib/contratos/<servicio>-<bloque>.ts` y su lógica en `lib/<bloque>/`.
- Componentes: `TablaResponsive`, `CampoArea`, `CampoFecha`, `Boton`, `Estado`, `SeccionPanel`/`FilaDato`, `Aviso`, `PanelLateral`, `CampoSelect`, `Campo`, `FranjaEstado`.
- Molde: `archive/2026-12-17-mostrar-reporte-institucional` (página de servidor + componente de cliente, mensajes literales del backend, `403` sin datos, lógica probada en `lib/` porque Vitest corre en `node` sin `jsdom`).

Agregados y servicios de dominio del DDD v3.3 que intervienen (todos en S4, sin cambios): `Oferta` (emisión, expiración, aceptación, rechazo), `Beca` (creada en *Otorgada* al aceptar; `Activar` al firmar o si no hay compromiso, `S10`), `BeneficiosPersona` y `ServicioAceptacionOferta` (única excepción `D-3`: la aceptación toca `Oferta` y `BeneficiosPersona` en una transacción y la beca se crea después, de forma idempotente, en `CrearBecaAlAceptar`). Eventos existentes que no cambian: `OfertaEmitida.v1`, `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1`, `BecaActivada.v1`, `DecisionRegistrada.v1`. ADR que se aplican: `ADR-02` (sin llamadas síncronas nuevas), `ADR-06` (carta en Firebase), `ADR-12` (registro de decisiones, ya en el backend), `ADR-16`/`ADR-25` (versión), `ADR-28` (BFF), `R20` (23:59 `UTC-4`).

## Goals / Non-Goals

**Goals:**
- Que el coordinador genere y siga las ofertas de sus programas, que el postulante responda la suya, que el becario firme su compromiso y que coordinador y Dirección consulten el historial, todo desde la web y fiel a Figma.
- Cerrar en S4 los cuatro huecos de lectura que lo impiden, sin tocar el dominio.

**Non-Goals:**
- La configuración del compromiso del programa (`HU-17.1`): ya existe en `/programas/[id]` (`ProgramaDetalleVista`, `PUT /api/v1/programas/{id}/compromiso` de S2). Solo se recorre al final.
- La lista de espera y «el siguiente a considerar» (`HU-15.2` Escenarios 2, 3 y 7, `HU-16.2` Escenario 2): son de S3.
- El correo de la oferta (`HU-15.1` Escenario 5, `RF-29`): es de S6.
- La descarga de la carta: depende del adaptador real de Firebase (ver hueco H8).
- La línea de tiempo de la beca (`RF-28`) y el resumen de beca: son de otro bloque y de la base.

## Inventario de rutas (verificado en el código)

Todas pasan por el BFF (`/api/bff/...` desde el cliente o `llamarBackendDesdeBff` desde el servidor). El router del BFF ya envía `/api/v1/ofertas`, `/api/v1/becas` y `/api/v1/programas` a su servicio; YARP ya tiene `s4-ofertas` (`/api/v1/ofertas/{**catch-all}`).

| Pantalla | Método y ruta | Rol | Entrada | Salida | Cabeceras de actor que lee el controlador |
|---|---|---|---|---|---|
| Bandeja del coordinador | `GET /api/v1/ofertas/candidatas?programaId=` **(nueva, H2)** | `COORDINADOR` del programa | `programaId` | `PostulacionCandidataDto[]` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` |
| Bandeja del coordinador | `GET /api/v1/programas` (S2) | autenticado | — | `ProgramaResumenDto[]` (nombre de cada programa de la sesión) | S2: `X-Actor-Usuario-Id`, `X-Actor-Rol` |
| Generar oferta (revisión previa) | `GET /api/v1/programas/{programaId}` (S2) | autenticado | — | `ProgramaDetalleDto` (`montoPorPeriodo`, `moneda`, `duracionPeriodos`, `condiciones`, `exigeCompromiso`) | S2 igual |
| Generar oferta | `POST /api/v1/ofertas` (`OfertasController.Emitir`) | `COORDINADOR` del programa | `{ postulacionId, fechaLimite (date), operationId }` | `201` `{ ofertaId, reservaId, estado }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula`, `X-Actor-Programas` |
| Mis ofertas | `GET /api/v1/ofertas/mias` **(nueva, H1)** | `POSTULANTE` o `BECARIO` titular | — | `OfertaPropiaDto[]` | `X-Actor-Usuario-Id`, `X-Actor-Rol` |
| Detalle de oferta | `GET /api/v1/ofertas/{ofertaId}` (`Consultar`) | titular o `COORDINADOR` del programa | — | `DetalleOfertaDto` (+ `nombrePrograma`, **H4**) | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` |
| Aceptar | `POST /api/v1/ofertas/{ofertaId}/aceptar` | titular (`POSTULANTE`/`BECARIO`) | `{ operationId }` | `200` `OfertaAceptadaRespuesta` `{ id, estado, correlationId, version, becaId, estadoBeca, siguientePaso }` **(ampliada, H3)** | `X-Actor-Usuario-Id`, `X-Actor-Rol` |
| Rechazar | `POST /api/v1/ofertas/{ofertaId}/rechazar` | titular | `{ justificacion }` (≥ 3 caracteres) | `200` `OperacionConfirmada` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Correlation-Id` |
| Sección Compromiso | `GET /api/v1/becas/{becaId}/compromiso` (`CompromisoBecaController.Consultar`) | titular o `COORDINADOR` del programa | — | `EstadoCompromisoBecaDto` `{ becaId, postulanteId, programaId, estadoBeca, estadoCompromiso: NoExigido/Pendiente/Firmado, exigeCompromiso, pendiente, firmado, condiciones, firmadoEnUtc, puedeFirmar, version }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` (también claim `programas`) |
| Sección Compromiso | `POST /api/v1/becas/{becaId}/compromiso/firmar` (`Firmar`) | titular | sin cuerpo | `200` `CompromisoFirmadoDto` `{ becaId, estadoBeca, condiciones, firmadoEnUtc, correlationId, version }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Correlation-Id` |
| Historial | `GET /api/v1/becas/historial?cedula=` \| `?programaId=` \| `?periodo=` (`HistorialBecasController`) | `COORDINADOR`, `DIRECCION` (y `BECARIO` solo su cédula, desde la base) | exactamente un criterio | `{ items: BecaHistorialItemDto[], mensaje }` con `{ becaId, postulanteId, nombrePostulante, cedulaPostulante, programaId, nombrePrograma, alcance, periodo, montoPeriodo, moneda, estado, cuentaComoActiva }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula` (no lee programas) |
| Historial (selectores) | `GET /api/v1/programas` y `GET /api/v1/periodos` (S2) | autenticado | — | programas y periodos, incluidos los anteriores | S2 |

Hechos del código que condicionan las pantallas:

- **Titularidad de la oferta y del compromiso:** S4 compara `X-Actor-Usuario-Id` con `PostulanteId` y exige rol `POSTULANTE` o `BECARIO` (`OfertasComun.ExigirTitular`, `CompromisoAutorizacion.EsTitularBecario`). S3 usa el mismo `UsuarioId` como `PostulanteId`. No depende de la cédula.
- **Mapeo de errores de S4** (`Program.cs`, `MapearExcepcionDeDominio`): `ACCESO_DENEGADO_OFERTA` y `PROGRAMA_NO_ASIGNADO` → `403`; `OFERTA_NO_ENCONTRADA` → `404`; `OFERTA_YA_ACEPTADA`, `OFERTA_YA_RECHAZADA`, `OFERTA_NO_DISPONIBLE`, `DOBLE_BENEFICIO_*`, `CONCURRENCIA_OFERTA`, `OFERTA_DUPLICADA_PENDIENTE`, `POSTULACION_ESTADO_INVALIDO`, `PRESUPUESTO_O_CUPO_INSUFICIENTE`, `COMPROMISO_YA_FIRMADO`, `COMPROMISO_BECA_NO_OTORGADA` → `409`; `CARTA_NO_GUARDADA`, `RESERVA_S2_NO_DISPONIBLE` → `503`; el resto de reglas → `422`. Siempre con `ProblemDetails.detail` literal.
- **La consulta de una oferta ajena** devuelve `403` «No tienes permiso para consultar esta oferta.» (no `404`).
- **La expiración visible** se calcula al consultar (`EstaExpirada(ahora)`) además del job Hangfire; los listados nuevos usan la misma regla.
- **El historial** no filtra al coordinador por programas asignados (coherente con `HU-18.1` Escenario 5) y une las becas con la proyección local de personas: una beca sin persona proyectada no aparece (H9).

## Pantallas por rol

Figma «ASCENSO — Diseño mejorado» (`O6cSuVpUirhAEekNpwsH72`) **no tiene pantallas de oferta, compromiso ni historial**. Se componen con los componentes y principios del archivo y se citan los nodos de referencia:

- **05 · Postulante — Detalle de mi postulación** (`16:108`): franja con título del programa y periodo, chip de estado, acciones secundarias sobre color, escalera de pasos y panel lateral «Qué sigue» con `FilaDato` (monto, cierre, periodo). Molde del detalle de la oferta.
- **07 · Coordinador — Ranking del ciclo** (`16:268`): tabla con postulante, universidad y situación en chips, acciones de fila «Ver detalle»/«Resolver» y botón «Generar ofertas (2)» en la franja. Molde de la bandeja.
- **08 · Coordinador — Programa: presupuesto y cupo** (`26:507`): cifra «Ofertas pendientes» y panel «Cupos». Referencia para las cifras de la bandeja.
- **09 · Becario — Mi beca** (`26:642`): franja verde, aviso a todo el ancho con la única acción primaria. Molde de la sección Compromiso.

Principios: el color sube con el avance (azul → turquesa → verde): la oferta pendiente usa la franja turquesa (entre «En evaluación» y «Recibes tu beca»); la oferta aceptada y la beca, verde. Ámbar y rojo solo para avisos y acciones irreversibles (rechazar). Una superficie por idea. **Un botón primario por vista.**

### Coordinador — bandeja «Ofertas» (`/ofertas`)

- **Ve:** franja azul con el título «Ofertas» y un `CampoSelect` con sus programas (los de `X-Actor-Programas`, con el nombre que da S2). Con un solo programa, se elige solo. Cifras de la franja: postulaciones seleccionadas, ofertas pendientes, aceptadas (calculadas en `lib/ofertas/` a partir del listado). `TablaResponsive` con: Postulante (nombre o «—» si la proyección de personas no lo tiene, H9), Periodo, Situación (`Estado`: «Sin oferta», «Pendiente hasta 15 oct 2026», «Aceptada», «Rechazada», «Expirada»), Acción.
- **Puede:** «Generar oferta» (acción de fila, secundaria) en las filas sin oferta pendiente ni aceptada; «Ver oferta» en las demás → `/ofertas/[id]`.
- **Panel lateral «Generar oferta»** (Figma 12; toda acción con formulario va en `PanelLateral`, decisión del 20-dic-2026): `FilaDato` de programa, monto fijo por periodo, duración en periodos, monto total (monto × duración), condiciones de permanencia (promedio mínimo, horas de servicio, reportes exigidos) y si exige compromiso, tomados de `GET /api/v1/programas/{id}`; `CampoFecha` «Fecha límite de aceptación» (obligatoria, no anterior a hoy en `UTC-4`), con la nota «La oferta vence a las 23:59 (hora de Venezuela, UTC-4) de ese día.». Botones «Cancelar» y **«Generar oferta» (único primario de la vista)**. Un `operationId` (UUID) se crea al abrir el panel y se reutiliza en los reintentos, para que un doble clic no emita dos ofertas.
- **Vacío:** «No hay postulaciones seleccionadas en este programa.» (texto de interfaz). Mientras S3 no publique las selecciones (H5), la bandeja estará vacía en entornos reales; se acompaña de un `Aviso` informativo: «Las postulaciones seleccionadas llegan desde Postulación y Evaluación. La lista de espera (HU-15.2) se mostrará allí cuando esté disponible.».
- **Sin programas asignados:** `Aviso` «No tienes programas asignados.» y ninguna tabla (base: alcance vacío).
- **Cargando:** filas esqueleto con `aria-busy`. **Errores:** `ProblemDetails.detail` tal cual en un `Aviso` (p. ej. «No tienes permiso para gestionar este programa.», «El programa no tiene condiciones de permanencia definidas.», «No se pudo guardar la carta de otorgamiento. Intenta de nuevo.», «Esta postulación ya tiene una oferta pendiente.», «La postulación no admite oferta porque su estado actual es Retirada.», el motivo de S2 al reservar). Tras un error, el panel queda abierto con los datos; tras el éxito, se cierra y la fila pasa a «Pendiente hasta …».

### Postulante o becario — «Mis ofertas» (`/ofertas`) y detalle (`/ofertas/[id]`)

- **Listado:** `TablaResponsive` con Programa, Periodo, Situación y Fecha límite; cada fila abre el detalle. Vacío: «No tienes ofertas.» (texto de interfaz). Sin acción primaria (lista de navegación).
- **Detalle — franja** (molde `16:108`): título «{Programa} {periodo}», chip de estado y resumen «Responde antes del 15 oct 2026, 23:59» si está vigente.
- **Detalle — cuerpo:** `SeccionPanel` «Tu oferta» con `FilaDato`: Monto por periodo, Duración, Monto total, Exige compromiso (Sí/No); `SeccionPanel` «Condiciones de permanencia» (promedio mínimo, horas de servicio, reportes exigidos); `FilaDato` «Carta de otorgamiento»: «Guardada» si hay referencia, sin enlace (H8). Panel lateral «Qué sigue» con el texto según el estado.
- **Puede (solo si `puedeResponder`):** **«Aceptar» (único primario)** y «Rechazar» (secundario). «Aceptar» no pide confirmación ni código (`HU-16.1` flujo paso 1; Anexo B HU-16.1 #1) y usa un `operationId` guardado en `sessionStorage` por oferta, para que el reintento sea idempotente (`HU-16.1` Escenario 7).
- **Rechazar:** `PanelLateral` «Rechazar la oferta» con `CampoArea` «Justificación» y botones «Cancelar» y «Confirmar rechazo» (variante de peligro, irreversible). Si la justificación tiene menos de 3 caracteres, el panel muestra el `detail` de S4 («La justificación del rechazo debe tener al menos 3 caracteres.»). Cancelar cierra sin llamar al backend (`HU-16.2` Escenario 3).
- **Tras aceptar** (respuesta ampliada, H3): la franja pasa a verde y un `Aviso` a todo el ancho muestra el siguiente paso:
  - con compromiso: «Tu beca está Otorgada. El siguiente paso es firmar el compromiso.» y el enlace primario «Firmar compromiso» → `/becas/{becaId}#compromiso`;
  - sin compromiso: «Tu beca está Activa.» y el enlace «Ver mi beca» → `/becas/{becaId}`.
- **Expirada:** `Aviso` con `mensajeEstado` literal («Esta oferta expiró el 15/10/2026.»), sin botones. **Aceptada/Rechazada:** chip de estado y, si es aceptada, el enlace a la beca (si la respuesta no está a mano, el detalle no trae `becaId`: se muestra «Ver mis becas» → `/becas`).
- **Errores:** `403` → `Aviso` con el `detail` y ningún dato de la oferta; `404` → «La oferta no existe.» (literal de S4); `409`/`422` → `detail` tal cual (`OFERTA_YA_ACEPTADA`, `OFERTA_NO_DISPONIBLE`, doble beneficio, concurrencia) y se recarga el detalle.

### Coordinador — detalle de oferta (`/ofertas/[id]`)

Mismo detalle en solo lectura: `puedeResponder` es `false`, no hay botones de respuesta ni acción primaria (`HU-16.1` Escenario 6). Ve la situación y la fecha límite.

### Becario titular y coordinador — sección «Compromiso» en `/becas/[id]`

- Declarada en `lib/becas/secciones.ts`: `{ id: "compromiso", etiqueta: "Compromiso", roles: ["BECARIO", "POSTULANTE", "COORDINADOR"], componente: CompromisoBeca }`. Se incluye `POSTULANTE` porque S1 no cambia el rol al aceptar (H7) y S4 admite ambos como titular.
- **Pendiente y `puedeFirmar`:** `Aviso` a todo el ancho (molde `26:642`) «Tu compromiso está pendiente de firma. Tus desembolsos no inician hasta que lo firmes.» con las condiciones del programa en un bloque de lectura y **«Acepto y firmo» (literal de `HU-17.2`, único primario de la vista)**. Mientras la beca está *Otorgada*, la base no muestra la acción de renovación, así que no hay dos primarios (ver Riesgos).
- **Firmado:** `FilaDato` «Compromiso: Firmado el 20 oct 2026» y las condiciones firmadas.
- **No exigido:** «Tu programa no exige compromiso.» (texto de interfaz; S4 devuelve `estadoCompromiso = NoExigido`).
- **Coordinador:** las mismas filas, sin el botón (`puedeFirmar = false`).
- **Errores:** `409` «El compromiso de esta beca ya fue firmado.» o «Solo se puede firmar el compromiso cuando la beca está en estado otorgada (estado actual: Revocada).» tal cual, y se recarga el estado; `403` → la sección muestra el `detail` sin condiciones.
- **Tras firmar:** se recarga la página de la beca para que la franja de la base muestre *Activa* (`router.refresh()`).

### Coordinador y Dirección — «Historial de becas» (`/historial-becas`)

- **Ve:** franja azul «Historial de becas»; un control segmentado «Buscar por» (Cédula · Programa · Periodo) y el campo correspondiente (`Campo` de cédula, `CampoSelect` de programas o de periodos de S2, incluidos los anteriores). **«Buscar» (único primario).** «Quitar filtro» (secundario) vuelve a «Cédula» y limpia resultados (`HU-18.1` flujo paso 7).
- **Resultados por cédula:** `TablaResponsive` con Programa, Periodo, Monto del periodo, Marca («Completo»/«Parcial»), Estado y la señal «Cuenta como activa» (chip verde solo si `cuentaComoActiva`). Encabezado con nombre y cédula de la persona.
- **Resultados por programa o periodo:** Persona (nombre y cédula), Programa, Periodo y Estado.
- **Abrir beca:** cada fila enlaza a `/becas/{becaId}` (`HU-18.1` flujo paso 4) cuando el actor puede abrirla: Dirección siempre; el coordinador solo si la beca es de uno de sus programas (la base devuelve `404` en otro caso). En las demás filas no hay enlace.
- **Vacíos y errores:** `mensaje` de la respuesta `200` sin filas («María Gómez no tiene becas registradas.», «No hay becas para el periodo 2025-1.», «No hay becas en el programa Becas Música.») y `detail` de `404`/`400`/`403` tal cual («No se encontró a una persona con la identificación V-12345678.»). La URL guarda el criterio (`?cedula=`, `?programaId=`, `?periodo=`) para volver atrás.
- Sin datos socioeconómicos: el DTO no los trae y la vista no los pide (`HU-18.1` Escenario 7).
- **Becario, postulante y otros roles:** sin entrada en la navegación. Si abren la URL, la página de servidor no muestra el buscador ni consulta, y presenta el acceso denegado de la plataforma sin becas (como el `403` de la base). Si alguien llama a S4 directamente por programa o periodo, S4 responde `403` «No tienes permiso para consultar el historial agregado por programa o por periodo.». El becario ve su propio historial en `/becas` (base).

## Decisions

- **D1. Páginas de servidor + componentes de cliente** (molde `mostrar-reporte-institucional` D1). `ofertas/page.tsx` decide por rol: `COORDINADOR` → `BandejaOfertasCoordinador`; `POSTULANTE`/`BECARIO` → `MisOfertas`; otro rol → `403` de la plataforma sin datos. `ofertas/[id]/page.tsx` carga el detalle en el servidor; `historial-becas/page.tsx` carga programas y periodos de S2.
- **D2. Lógica en `lib/` probada con Vitest** (molde D7): `lib/ofertas/situacion.ts` (situación visible de cada fila y cifras), `lib/ofertas/respuesta.ts` (qué botones se ofrecen, siguiente paso tras aceptar, `operationId` por oferta), `lib/ofertas/emision.ts` (validación de la fecha límite en `UTC-4` y monto total), `lib/ofertas/compromiso.ts` (estado visible y si se ofrece firmar) y `lib/historial-becas/busqueda.ts` (un solo criterio, parámetros de URL, columnas por modo, enlace por rol). Los componentes solo conectan esa lógica con React.
- **D3. Mensajes literales.** Los textos de las HU y de S4 se muestran tal cual desde `detail` o `mensaje`. Los textos de interfaz que no vienen de las HU (títulos, vacíos, avisos de dependencia) se marcan en el código como «texto de interfaz» y se revisan con el equipo en el PR.
- **D4. Backend mínimo en S4 (Leonel), sin cambios de dominio:**
  - `GET /api/v1/ofertas/mias` → `ListarMisOfertasQuery`: ofertas cuyo `PostulanteId` es el actor (`POSTULANTE` o `BECARIO`), con `ofertaId`, `programaId`, `nombrePrograma` (proyección local `referencia_programas`), `codigoPeriodo`, `fechaLimite`, `estado` visible (*Expirada* si venció, igual que `ConsultarOferta`) y `puedeResponder`. Otro rol → `403`. Orden: pendientes primero, luego por fecha límite descendente.
  - `GET /api/v1/ofertas/candidatas?programaId=` → `ListarPostulacionesCandidatasQuery`: postulaciones de `s4_becas.postulaciones_seleccionadas` del programa, unidas a su oferta pendiente o, si no hay, a la de fecha límite más reciente, y a `referencia_personas` (nombre y cédula, nulos si no están). Campos: `postulacionId`, `postulanteId`, `nombrePostulante?`, `cedula?`, `cicloId`, `codigoPeriodo`, `estadoPostulacion`, `origenSeleccion`, `oferta?` `{ ofertaId, estado visible, fechaLimite }` y `puedeGenerarOferta` (postulación *En evaluación* sin oferta pendiente ni aceptada). Autorización con `OfertasComun.ExigirCoordinadorDePrograma` (`403` «No tienes permiso para gestionar este programa.»).
  - «Aceptar»: el controlador devuelve `OfertaAceptadaRespuesta` con `becaId`, `estadoBeca` y `siguientePaso`, que `ResultadoOperacionOferta` ya trae y hoy se descartan.
  - `DetalleOfertaDto` agrega `NombrePrograma` (de `IReferenciaProgramaOferta`, ya inyectable). Campo aditivo.
  - Mismo patrón de resolución de actor que `OfertasController`; las consultas son de solo lectura (sin `RegistroDecision`, sin Outbox). Rutas en `contracts/openapi.yaml`; no cambian eventos ni `Ascenso.Contracts`, así que no hay versión nueva de contrato.
- **D5. Idempotencia en el cliente.** «Generar oferta» y «Aceptar» crean un `operationId` (UUID v4 con `crypto.randomUUID`) por intento lógico y lo reutilizan si la respuesta falla por red; S4 ya es idempotente por `operationId`. «Rechazar» no lleva `operationId` (S4 responde `409` «Esta oferta ya fue rechazada.» a la segunda).
- **D6. Fecha límite.** El coordinador la escribe oferta por oferta, como hoy exige S4 (`fechaLimite` obligatoria). La plataforma no propone un valor por defecto (Anexo B HU-15.1 #1 abierta). Validación en el cliente: no anterior a la fecha actual en `UTC-4` (la autoridad es S4: «La fecha límite de aceptación de la oferta ya está vencida.»).
- **D7. Navegación.** Dos entradas nuevas en `navegacion.ts`:
  - `ofertas` «Ofertas», `rolesPermitidos: ["POSTULANTE", "BECARIO", "COORDINADOR"]`, `rf: "RF-15 / RF-16"`;
  - `historial-becas` «Historial», `href: "/historial-becas"`, `rolesPermitidos: ["COORDINADOR", "DIRECCION"]`, `rf: "RF-18"`.

  El `rf` de `convocatorias` deja de mencionar `RF-15`.
- **D8. Montos y fechas** con `lib/formato.ts` (miles venezolanos) y la moneda del DTO; fechas con `formatearFechaCorta` de la base («15 dic 2026», Figma; las fechas límite con «, 23:59», R20). Los literales de S4 (`detail`, `mensaje`) se muestran tal cual, con su formato.
- **D9. Ruta del historial (20-dic-2026).** La página vive en `/historial-becas` y no en `/becas/historial`: `esSeccionActiva` compara prefijos y en `/becas/historial` marcaba activas «Becas» e «Historial» a la vez. Con la ruta propia no se toca la barra de la base y la ruta deja de convivir con `/becas/[id]`.

## Huecos del backend

| # | Hueco | Dueño | Qué impide | Resolución |
|---|---|---|---|---|
| H1 | No hay listado de las ofertas del postulante | S4 (Leonel) | Que el postulante llegue a su oferta sin conocer su id (y sin correo, H6) | **Se resuelve aquí:** `GET /api/v1/ofertas/mias` (D4) |
| H2 | No hay listado de postulaciones seleccionadas por programa con su oferta | S4 (Leonel) | Que el coordinador elija a quién ofertar y siga las ofertas | **Se resuelve aquí:** `GET /api/v1/ofertas/candidatas` (D4) |
| H3 | «Aceptar» descarta `becaId`, `estadoBeca` y `siguientePaso` | S4 (Leonel) | Mostrar el siguiente paso de `HU-16.1` Escenarios 1 y 2 | **Se resuelve aquí:** `OfertaAceptadaRespuesta` (D4) |
| H4 | El detalle de la oferta no trae el nombre del programa | S4 (Leonel) | Título del detalle | **Se resuelve aquí:** `nombrePrograma` (D4) |
| H5 | S3 no publica `PostulacionSeleccionada.v1` ni el paso a *Retirada*, y no hay ranking ni lista de espera | S3 (Diego y Daniel) | La bandeja queda vacía en entornos reales; `HU-15.2` E2, E3 y E7 | **Acuerdo pendiente** (ya registrado en `INTEGRACION_EQUIPO.md` de S4, RF-15). Bandeja degradada con el aviso de dependencia |
| H6 | S6 no consume `OfertaEmitida.v1` para el correo | S6 (Daniel) | `HU-15.1` Escenario 5 («abre el correo y entra a la oferta») | **Acuerdo pendiente.** Se pide que el correo enlace a `/ofertas/{ofertaId}`; «Mis ofertas» lo mitiga |
| H7 | S1 no cambia el tipo de usuario de postulante a becario al aceptar | S1 (Jesús) | La entrada «Becas» (solo `BECARIO`) no aparece al recién becado | **Acuerdo pendiente.** Mitigación: enlace directo desde la oferta, sección Compromiso admite `POSTULANTE`, y se pide a la base que el resumen de beca acepte al titular con cualquiera de los dos roles |
| H8 | No hay enlace firmado para descargar la carta, y el adaptador de Firebase está simulado | S4 / transversal (`ADR-06`) | Ver la carta (`HU-15.1` flujo paso 9) | **No se resuelve:** la pantalla muestra «Carta de otorgamiento: Guardada» sin enlace. Se resolverá con el adaptador real |
| H9 | Nadie alimenta en S4 `referencia_personas` ni `referencia_programas` (`UsuarioRegistrado.v1` no trae el nombre) | S1 y S3 (con consumidor en S4) | El historial omite becas sin persona proyectada y la bandeja muestra «—» como nombre | **Acuerdo pendiente** (ya registrado en `INTEGRACION_EQUIPO.md` de S4, RF-18 y RF-15). Pantallas degradadas |

## Risks / Trade-offs

- **Archivos compartidos con otros bloques:**
  - `lib/becas/secciones.ts`: una línea (`compromiso`). Conflicto trivial al rebasar.
  - `lib/navegacion.ts`: dos entradas y el `rf` de `convocatorias`. Conflicto trivial.
  - `DetalleBeca` (base): no se toca; la sección se monta por `secciones.ts`. Si la base fija la acción primaria de renovación en la franja, debe ocultarla cuando la beca está *Otorgada* (no hay renovación posible) para que «Acepto y firmo» sea el único primario. Se acuerda con el bloque de renovación (`mostrar-renovacion`).
  - `OfertasController.cs` y `contracts/openapi.yaml`: los toca solo este bloque en la parte de ofertas.
- **[Proyecciones vacías en entornos reales (H5, H9)]** → los avisos lo dicen; las pruebas de integración de S4 siembran la proyección como hoy.
- **[El resumen de beca de la base podría exigir rol `BECARIO`]** → se verifica en el recorrido como postulante recién aceptado; si falla, se ajusta la consulta de la base (S4, mismo equipo) antes de fusionar.
- **[Una pestaña vieja ofrece responder una oferta ya respondida]** → S4 manda (`409` literal) y la vista recarga el detalle.

## Open Questions (Anexo B)

- **HU-15.1 #1:** nivel y cálculo de la fecha límite. Provisional: la escribe el coordinador por oferta (lo que hoy exige S4), sin valor por defecto.
- **HU-15.1 #2:** si las condiciones de permanencia son obligatorias en el programa. Sin efecto en la pantalla: se muestra el mensaje de S4.
- **HU-15.1 #3:** resuelta por la respuesta 32 del cliente (toda la duración); la revisión previa muestra el monto total.
- **HU-15.1 #4:** dos ofertas pendientes de programas «completos» para la misma persona. Sin efecto en la pantalla: S4 no lo bloquea al emitir.
- **HU-15.2 #1:** mecanismo de expiración (S4 usa Hangfire y además evalúa al consultar). Sin efecto en la pantalla.
- **HU-15.2 #2:** omitir al siguiente con beca «completa». Es de S3 (H5).
- **HU-15.2 #3:** expiración manual. No se ofrece ninguna acción de expirar.
- **HU-16.1 #1 y #2:** OTP o segundo factor al aceptar. Provisional: no se piden, como hoy en S4 y en la spec vigente.
- **HU-16.1 #3:** exclusión de becas del mismo programa con acumulación. Sin efecto en la pantalla.
- **HU-16.1 #4:** texto exacto del bloqueo por doble beneficio. Se muestra tal cual el `detail` de S4.
- **HU-17.1 #1 y #2, HU-17.2 #1 y #2:** efecto de editar el compromiso tras firmas. La sección muestra las condiciones que devuelve S4 (las firmadas si hay firma).
- **HU-17.2 #3:** OTP al firmar. Provisional: no se pide, como hoy en S4.
- **HU-18.1 #1:** acceso de Dirección y Finanzas. Dirección ya tiene acceso por la spec vigente de `becas`; Finanzas no tiene entrada.
- **HU-18.1 #2:** acceso del evaluador. Sin entrada.
- **HU-18.1 #3:** dividir la HU. Se mantiene una sola pantalla con tres modos.
