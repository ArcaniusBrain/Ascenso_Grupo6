# Design — `mostrar-linea-tiempo` (RF-28 · HU-28.1 · frontend)

## Context

La motivación está en `proposal.md` y los requisitos en `specs/becas/spec.md`. Este plan parte de `main` (`b7f368f`) más el plan base `preparar-base-frontend-becas` (`cacef34`), del que depende.

### Lo que ya existe en el backend (verificado en el código)

- **S6 es el dueño técnico de la consulta; S4 lo es de RF-28.** La línea de tiempo es un modelo de lectura (DDD D-10, §18 `linea_tiempo_beca` / `IConsultaLineaTiempo`) en MongoDB (`D-14`, `ADR-07`), alimentado por `DecisionRegistradaV1` de S4 y S5 (`RegistroDecision`, `ADR-12`). No hay agregado ni `Version`: nada se escribe desde comandos.
- **Rutas** (`Api/Program.cs`, *minimal APIs*; handlers `ListarBecasConsultablesQuery`, `ObtenerLineaTiempoBecaQuery` y `ObtenerEventoLineaTiempoQuery` en `Application/CasosDeUso/LineaTiempo/LineaTiempoBeca.cs`):

  | Método y ruta | Roles | Entrada | Salida | Uso en este cambio |
  |---|---|---|---|---|
  | `GET /api/v1/lineas-tiempo/becas` | BECARIO (sus becas), COORDINADOR (sus programas); otros `403` | `programaId?`, `pagina` (≥ 1, por defecto 1), `tamanoPagina` (1–200, por defecto 50) | `BecasConsultablesResponse { actualizadoEnUtc, items[{ becaId, programaId, otorgadaEn, estadoActual, cantidadEventos }], total, pagina, tamanoPagina }` | **No se usa** (D2). |
  | `GET /api/v1/lineas-tiempo/becas/{becaId}` | Ídem | `pagina`, `tamanoPagina`; **nuevo:** `orden` (`asc` por defecto, `desc`; D3) | `LineaTiempoBecaResponse { actualizadoEnUtc, becaId, programaId, eventos[EventoLineaTiempoDto], total, pagina, tamanoPagina }` | Sección (con `orden=desc&tamanoPagina=4`) y vista completa. |
  | `GET /api/v1/lineas-tiempo/becas/{becaId}/eventos/{eventoId}` | Ídem | — | `EventoLineaTiempoResponse { actualizadoEnUtc, becaId, evento: EventoLineaTiempoDto }` | Detalle del evento. |

  `EventoLineaTiempoDto { eventoId, ocurridoEn (ISO con -04:00), tipo, etiqueta, categoria, estadoAnterior?, estadoNuevo?, justificacion?, actorRol?, detalle: Record<string, string | null> }`.

- **Cabeceras de actor que lee S6** (`ResolverActor` en `Program.cs`): `X-Actor-Usuario-Id` (o el *claim* `sub`), `X-Actor-Rol` (o el *claim* de rol) y `X-Actor-Programas` (lista separada por comas). **S6 no usa `X-Actor-Cedula` ni `X-Actor-Universidad-Id`:** identifica al becario por `UsuarioId` (= `PropietarioUsuarioId` = `PostulanteId`, DDD-11). El BFF ya envía las tres cabeceras (`lib/bff/proxy.ts`); la base corrige que `X-Actor-Programas` llegue vacío.
- **Autorización** (`PoliticaAccesoLineaTiempo`, filtro en la consulta a MongoDB, `ADR-11`): becario, solo sus becas; coordinador, las de `X-Actor-Programas` (sin programas, ninguna). DIRECCION, FINANZAS, ENLACE_UNIVERSIDAD, COMITE_EVALUADOR y POSTULANTE reciben `403` «No tienes permiso para consultar la línea de tiempo de becas.» (provisional, Anexo B HU-28.1 #2).
- **Mensajes de S6** (`ProblemDetails.detail`, se muestran tal cual):

  | Estado | Código | `detail` |
  |---|---|---|
  | `400` | `PAGINACION_INVALIDA` | «La página debe ser mayor o igual a 1.» / «El tamaño de página debe estar entre 1 y 200.» |
  | `401` | — / `NO_AUTENTICADO` | «Se requiere usuario autenticado.» |
  | `403` | `ACCESO_DENEGADO_LINEA_TIEMPO` | «No tienes permiso para consultar la línea de tiempo de becas.» |
  | `404` (línea de tiempo) | `LINEA_TIEMPO_NO_ENCONTRADA` | «La beca no existe o no tienes acceso a su línea de tiempo.» |
  | `404` (evento) | `LINEA_TIEMPO_NO_ENCONTRADA` | «El evento no existe o no tienes acceso a él.» |
  | `503` | `LECTURA_NO_DISPONIBLE` | «La información no está disponible en este momento. Intenta más tarde.» |

- **Orden:** `OrdenLineaTiempo` ordena por `OcurridoEnUtc` ascendente, con el otorgamiento primero si empata, y después por `RegistroDecisionId`. El adaptador pagina con el mismo orden (`{ ocurridoEnUtc: 1, rangoCategoria: 1, _id: 1 }`). **No existe orden descendente.**
- **Texto visible:** `etiqueta`, calculada por `CatalogoEventosLineaTiempo.Etiqueta` («Otorgamiento», «Desembolso confirmado», «Pausa rechazada», «Verificación académica no favorable», «Paso a Inactiva»…). `categoria` se guarda al proyectar y no distingue las fases de la pausa: no se usa como texto (`distinguir-fases-pausa-linea-tiempo`, decisión 4).
- **Detalle por audiencia** (`PoliticaDetalleEventoLineaTiempo`, lista blanca, provisional por Anexo B HU-28.1 #1):
  - coordinador (audiencia INTERNA): `estadoAnterior`, `estadoNuevo`, `justificacion`, `actorRol` («Sistema» si fue automático) y los campos de la lista blanca;
  - becario: `estadoNuevo` y su lista blanca; `justificacion` solo en `SUSPENSION` (HU-21.1); sin `estadoAnterior` ni `actorRol`.

  | Tipo | Campos para el coordinador | Campos para el becario |
  |---|---|---|
  | `OFERTA_ACEPTADA` | `periodo`, `exigeCompromiso` | `periodo` |
  | `COMPROMISO_FIRMADO` | `codigoPeriodo`, `firmadoEnUtc` | ídem |
  | `PAGO_REGISTRADO` | `monto`, `moneda`, `metodo`, `fecha`, `destinatario` | `monto`, `moneda`, `fecha` |
  | `PAGO_CONFIRMADO` | los de pago más `resolucionIncidencia`, `descripcionResolucion` | `monto`, `moneda`, `fecha`, `resolucionIncidencia` |
  | `PAGO_FALLIDO`, `PAGO_DEVUELTO` | `tipoIncidencia`, `fechaIncidenciaUtc` | ídem |
  | `REPORTE_ACADEMICO` | `codigoPeriodo`, `origen`, `tardio` | `codigoPeriodo` |
  | `CUMPLIMIENTO_EVALUADO` | `codigoPeriodo`, `resultado`, `condicionesIncumplidas` | ídem |
  | `SUSPENSION` | `accionRequerida`, `fechaRevision`, `indefinida` | ídem |
  | `REVOCACION` | `incumplimientoGrave`, `montoNoDesembolsado`, `moneda` | — |
  | `INACTIVACION` | `motivo` | `motivo` |
  | Resto (`CONSECUENCIA_APLICADA`, `RENOVACION_*`, `PAUSA`, `REACTIVACION`, `ACTIVACION`…) | — | — |

- **Valores que llegan en `detalle`** (verificados en los productores de S4 y S5): números y booleanos como texto JSON (`"500"`, `"true"`), fechas ISO, `condicionesIncumplidas` como arreglo JSON, `motivo` de `INACTIVACION` con `SIN_SOLICITUD`, `RENOVACION_RECHAZADA` (`CierreVentanasRenovacion`) o `PAUSA_VENCIDA` (`VigilarPausasJob`), `resultado` con `CUMPLE`/`NO_CUMPLE` y `origen` con `BECARIO`, `ENLACE_UNIVERSIDAD` o `API_UNIVERSIDAD`.
- **En los desembolsos, `estadoAnterior` y `estadoNuevo` son el estado del pago** (`Registrado`, `Confirmado`), no el de la beca (`RegistrarPago`, `ConfirmarPago`).

### Lo que aporta la base (`preparar-base-frontend-becas`)

`/becas` (lista por rol con `TablaResponsive`, desde el historial de S4 de HU-18.1), `/becas/[id]` con `DetalleBeca` y las secciones de `lib/becas/secciones.ts`, el resumen `GET /api/v1/becas/{becaId}` (programa, universidad, periodo, estado, montos y titular), la sesión con `X-Actor-Programas`, los tokens `rem` (`text-h1`, `text-cuerpo`, `p-4`, `rounded-md`, `max-w-contenido`), el router del BFF con `/api/v1/lineas-tiempo` → S6 y los componentes `SeccionPanel`, `FilaDato`, `Estado`, `Aviso`, `Boton` y `TablaResponsive`.

### Figma («ASCENSO — Diseño mejorado», `O6cSuVpUirhAEekNpwsH72`)

- `09 · Becario — Mi beca` (`26:642`), columna «Línea de tiempo» (`26:768`): encabezado H1 con borde inferior (`26:769`), cuatro filas `Fila/Actividad` (`26:772`, `26:778`, `26:783`, `26:788`) con el texto del evento a la izquierda y la fecha corta a la derecha («Desembolso confirmado, $ 500 · 15 nov 2026», «Reporte académico entregado · 10 nov 2026»…), y el enlace «Ver todo» (`26:794`) alineado a la derecha. La columna mide 360 de 1312 junto a «Condiciones de permanencia» (`26:746`).
- **No hay pantalla en Figma** para la vista completa ni para el detalle del evento. Se componen con `SeccionPanel`, `Fila/Actividad` y `FilaDato`, con los principios del archivo: una superficie por idea, color solo para el estado, ámbar y rojo solo para avisos, y un botón primario por vista como máximo.

## Goals / Non-Goals

**Goals:**
- Que el becario y el coordinador vean, desde la beca, los últimos eventos, la línea de tiempo completa por páginas y el detalle de cada evento, en unidades relativas y usable desde 20 rem.
- Que la vista no pueda editar ni eliminar nada y no revele becas ajenas.

**Non-Goals:**
- Cambiar qué roles acceden o qué campos ve cada uno (Anexo B HU-28.1 #1 y #2): la vista muestra lo que devuelve S6.
- Una entrada propia en la navegación o una bandeja de líneas de tiempo: se llega desde la beca (flujo de HU-28.1, pasos 1 y 5).
- Tiempo real por SignalR (`RF-40`): la vista se lee al cargar.
- Reproyectar decisiones publicadas antes de desplegar el consumidor de S6 (riesgo heredado de `consultar-linea-tiempo-beca`).

## Decisions

### D1. Tres vistas bajo la beca, de servidor y sin estado de cliente

- **Sección** `components/becas/secciones/LineaTiempo.tsx`, declarada en `lib/becas/secciones.ts` con `id: "linea-tiempo"`, etiqueta «Línea de tiempo» y roles `["BECARIO", "COORDINADOR"]`, los dos que S6 admite. Para DIRECCION y FINANZAS, que sí ven el resumen de S4, la sección no se declara: S6 les respondería `403`.
- **Vista completa** `app/(app)/becas/[id]/linea-tiempo/page.tsx?pagina=N`.
- **Detalle** `app/(app)/becas/[id]/linea-tiempo/[eventoId]/page.tsx`. El enlace de regreso conserva `?pagina=`.
- La vista completa y el detalle piden en paralelo la línea de tiempo a S6 y el resumen de la beca a S4 (`GET /api/v1/becas/{becaId}` de la base, que identifica al becario con `X-Actor-Cedula` y al coordinador con `X-Actor-Programas`). El resumen solo da el subtítulo («Becas Ingeniería, periodo 2026-2»). Si falla y S6 responde, la vista se muestra sin subtítulo. La autoridad sobre lo que se ve es S6.
- Son páginas de servidor que llaman a `llamarBackendDesdeBff`, como el molde `mostrar-reporte-institucional` (D1). No hay formularios ni sondeo, así que no hace falta un componente de cliente: la paginación y la apertura del detalle son enlaces normales (`<Link>`), que funcionan sin JavaScript y con el botón «Atrás».
- *Alternativa descartada:* abrir el detalle en un panel lateral como `ConfirmacionConCodigo` (Figma 10). Exige estado de cliente y gestión de foco para una vista de solo lectura, y la dirección del evento no se podría compartir ni recargar.
- Si `DetalleBeca` de la base resulta ser de cliente, la sección carga por `api/bff/[...path]` con `llamarApiBff`. La lógica de `lib/linea-tiempo/` no cambia.

### D2. La elección de la beca es la lista `/becas` de la base

- HU-28.1 FA-2 remite a HU-18.1 para elegir la beca, y el flujo empieza «el becario entra a su beca y elige "Línea de tiempo"». La lista `/becas` de la base ya muestra al becario solo sus becas y al coordinador solo las de sus programas, con programa, periodo y estado. Con dos becas, Pedro elige una y entonces ve su línea de tiempo (Escenario 7). Con una sola, `/becas` la muestra igual y Pedro la abre.
- **No se usa `GET /api/v1/lineas-tiempo/becas`.** Duplicaría la lista de la base con otra fuente que no trae el nombre del programa ni el periodo, y su `estadoActual` puede ser el estado de un pago (hueco H3). Si el equipo prefiere usarla, sirve para la misma elección sin cambios de backend.
- Una beca que aparece en `/becas` pero que S6 aún no proyectó responde `404`, y la sección muestra el mensaje de S6 tal cual (D6).

### D3. Backend mínimo en S6: orden descendente para los últimos eventos

- **Problema:** la sección muestra los cuatro eventos más recientes (Figma `26:771`). Con el orden ascendente y la paginación por `skip`/`limit` no se pueden pedir los últimos N sin conocer el total y recorrer páginas, y el Anexo A de HU-28.1 pide no recorrer el histórico.
- **Decisión:** `GET /api/v1/lineas-tiempo/becas/{becaId}` acepta `orden=asc|desc`, con `asc` por defecto para no cambiar a nadie. Con `desc` se invierte el mismo orden total (fecha, rango de categoría e id), así que en un empate el otorgamiento queda después de la activación, que es lo coherente al leerlo al revés.
  - `Domain`: `OrdenLineaTiempo.Ordenar(eventos, descendente)` con su prueba unitaria.
  - `Application`: `ObtenerLineaTiempoBecaQuery` recibe `Descendente`; un valor distinto de `asc` o `desc` lanza `ExcepcionDeDominio` con `PAGINACION_INVALIDA` y el mensaje «El orden debe ser asc o desc.», que `Program.cs` ya traduce a `400`.
  - `Infrastructure`: `IConsultaLineaTiempo.ObtenerLineaTiempoAsync` recibe el sentido y `ConsultaLineaTiempoMongo` invierte el `sort`, con el mismo índice compuesto (MongoDB lo recorre en los dos sentidos).
  - `Api` y `contracts/openapi.yaml`: el parámetro `orden` (`enum: [asc, desc]`, por defecto `asc`).
- **La sección vuelve a ordenar los cuatro eventos en orden cronológico** (el más reciente abajo). Figma los pinta del más reciente al más antiguo, pero la HU manda: la línea de tiempo se muestra «en orden cronológico» (flujo, pasos 2 y 6).
- *Alternativas descartadas:* pedir hasta 200 eventos y cortar en el BFF (recorre el histórico y crece con la beca); calcular la última página con dos llamadas (no da exactamente los últimos cuatro); mostrar los cuatro primeros (siempre el otorgamiento y el compromiso, sin valor para la persona).
- No toca agregados, eventos, colecciones ni proyectores, y no crea `RegistroDecision`: consultar no es una decisión.

### D4. Contenido de cada fila

- **Texto:** `etiqueta`, más un complemento corto si el detalle lo trae: el monto formateado en los desembolsos con `monto` («Desembolso confirmado, $ 500», como en Figma) o el periodo en los eventos con `codigoPeriodo` o `periodo` («Reporte académico, periodo 2026-2»). Sin complemento, solo la etiqueta.
- **Fecha:** `ocurridoEn`, que ya viene con `-04:00` (R20). Se formatea en `America/Caracas` para no depender de la zona del navegador ni del servidor: fecha corta en la fila («15 nov 2026») y fecha con hora en la vista completa y el detalle («15 nov 2026, 10:32»). Se usan `formatearFechaCorta` y `formatearFechaHora` de `lib/formato.ts`, que la base agregó con los meses de Figma (ajuste del 20-dic-2026: se borró `lib/linea-tiempo/fechas.ts`).
- **Sin color por categoría.** El color de la plataforma sube con el avance y no distingue tipos de evento; un tono por categoría pintaría una pausa rechazada como una suspensión. Solo `Estado` lleva color en el detalle.
- Cada fila es un enlace a su detalle, con un nombre accesible completo («Desembolso confirmado, $ 500, 15 nov 2026. Ver detalle»).
- La vista completa es una lista ordenada (`<ol>`): no es una tabla y no necesita `TablaResponsive`. Por debajo de `md`, la fecha pasa debajo del texto.

### D5. Detalle del evento

Orden, con `FilaDato` y una sola superficie:

1. Título: `etiqueta` (H1) y debajo la fecha con hora.
2. **Cambio de estado**, si llega `estadoNuevo`: «Estado de la beca» con `Estado` («Activa» → verde, «Suspendida» → ámbar, «Revocada» → rojo, el resto neutro). En la categoría `DESEMBOLSO` la fila se llama «Estado del pago», porque S4 manda ahí el estado del pago. El coordinador ve además el estado anterior.
3. **Motivo o justificación**, si llega `justificacion`: se titula «Motivo» en `SUSPENSION` e `INACTIVACION` y «Justificación» en el resto.
4. **Registrado por** (solo si llega `actorRol`): el rol con nombre legible, o «Sistema».
5. **Campos de `detalle`**, en el orden de la tabla de nombres de `lib/linea-tiempo/campos.ts`:

   | Clave | Nombre visible | Formato |
   |---|---|---|
   | `monto` + `moneda` | Monto | `formatearMoneda` |
   | `montoNoDesembolsado` + `moneda` | Monto no desembolsado | `formatearMoneda` |
   | `periodo`, `codigoPeriodo` | Periodo | tal cual |
   | `fecha` | Fecha del pago | fecha |
   | `metodo` | Método de pago | tal cual |
   | `destinatario` | Destinatario | tal cual |
   | `tipoIncidencia` / `fechaIncidenciaUtc` | Incidencia / Fecha de la incidencia | tal cual / fecha |
   | `resolucionIncidencia` / `descripcionResolucion` | Resuelve una incidencia / Resolución | Sí o No / tal cual |
   | `exigeCompromiso` | Exige compromiso | Sí o No |
   | `firmadoEnUtc` | Firmado el | fecha con hora |
   | `origen` | Origen del reporte | `BECARIO` → «Becario», `ENLACE_UNIVERSIDAD` → «Enlace de universidad», `API_UNIVERSIDAD` → «Sistema de la universidad» |
   | `tardio` | Entregado fuera de plazo | Sí o No |
   | `resultado` | Resultado | `CUMPLE` → «Cumple», `NO_CUMPLE` → «No cumple» (los textos de S5) |
   | `condicionesIncumplidas` | Condiciones incumplidas | lista |
   | `accionRequerida` | Acción requerida | tal cual |
   | `fechaRevision` | Fecha de revisión | fecha |
   | `indefinida` | Suspensión indefinida | Sí o No |
   | `incumplimientoGrave` | Incumplimiento grave | Sí o No |
   | `motivo` | Motivo | `SIN_SOLICITUD` → «Beca no renovada: no se solicitó la renovación», `RENOVACION_RECHAZADA` → «Beca no renovada: renovación rechazada», `PAUSA_VENCIDA` → «Pausa vencida sin reactivar» (las palabras de la regla de HU-28.1) |

   - Una clave sin nombre en la tabla se muestra con la clave separada en palabras, y un código desconocido se muestra tal cual. La vista nunca oculta lo que S6 decidió mostrar ni muestra algo que S6 no envió.
   - Un valor `null` no se muestra.
6. **Sin acciones**: ni editar, ni eliminar, ni botón primario (Escenario 3). Solo el enlace secundario «Volver a la línea de tiempo».

### D6. Estados de carga, vacío y error

- **Cargando:** `loading.tsx` en cada ruta y `Suspense` en la sección, con filas esqueleto del mismo alto y `aria-busy="true"`, sin texto inventado.
- **Vacío:** no existe. Toda beca proyectada tiene al menos su otorgamiento o el evento que creó la cabecera (FA-1, Escenario 2: «solo el otorgamiento»). Una beca no proyectada responde `404`.
- **Errores**, con `interpretarRespuestaLineaTiempo` en `lib/linea-tiempo/errores.ts`:
  - `401` → `redirect("/login")`;
  - `400`, `403`, `404` y `503` → `Aviso` con `ProblemDetails.detail` tal cual, **sin ningún evento** (Escenarios 6 y 8). Tono informativo para `404` y `503`, y de alerta para `403`;
  - error de red o respuesta sin `detail` → `Aviso` con el texto de `503`, porque es el mensaje genérico de lectura de S6.
  - En la sección, el aviso ocupa el lugar de la lista y no se muestra «Ver todo». El resto de «Mi beca» se pinta igual: un fallo de S6 no tumba la pantalla.
- **`pagina` fuera de rango** en la dirección (por ejemplo `?pagina=999`): S6 devuelve una página vacía; la vista muestra «No hay eventos en esta página.» y el enlace a la primera página. Un valor no numérico o menor que 1 se trata como 1 antes de llamar a S6.
- **Consistencia eventual:** la vista completa y el detalle muestran «Actualizado: {fecha con hora}» con `actualizadoEnUtc` en texto pequeño (v1.3 §7.2).

### D7. Paginación de la vista completa

- 50 eventos por página, el valor por defecto de S6. Enlaces «Anterior» y «Siguiente» (`Boton` secundario como `Link`), «Página X de Y» y «N eventos» con `total`. Sin `pagina` en la dirección, la vista abre la **primera** página: el orden cronológico empieza en el otorgamiento.
- Una sola página: no se muestra el control.

### D8. Pantallas por rol

| Rol | Sección en `/becas/[id]` | Vista completa y detalle | Primario de la vista |
|---|---|---|---|
| **BECARIO** titular | Últimos 4 eventos y «Ver todo» | Sus eventos; detalle sin justificaciones internas ni rol del actor, salvo el motivo de la suspensión | En «Mi beca», el de la base («Solicitar renovación» cuando aplica); en la línea de tiempo, ninguno |
| **COORDINADOR** del programa | Igual | Mismos eventos, con estado anterior, justificación y quién registró | Ninguno en la línea de tiempo |
| BECARIO ajeno o COORDINADOR de otro programa | La base ya responde «no existe» al resumen (`404` de S4) | Por dirección directa: aviso «La beca no existe o no tienes acceso a su línea de tiempo.» y ningún evento | — |
| DIRECCION, FINANZAS | No se declara la sección | Por dirección directa: aviso del `403` de S6, sin eventos | — |
| ENLACE_UNIVERSIDAD, COMITE_EVALUADOR, POSTULANTE | No llegan a `/becas/[id]` (la base) | `403` de S6 por dirección directa | — |

### D9. Backend opcional: lista blanca de la consecuencia y de la renovación

- **Hueco:** `CONSECUENCIA_APLICADA` y `RENOVACION_*` no tienen lista blanca, así que el detalle no trae campos. El coordinador ve la justificación, pero el becario solo ve la etiqueta y la fecha, aunque HU-28.1 pide «fecha, tipo y detalle» en cada evento.
- **Propuesta**, del mismo criterio provisional que la decisión 7 de `consultar-linea-tiempo-beca` (el becario ve lo que ya se le comunica):
  - `CONSECUENCIA_APLICADA`, para las dos audiencias: `tipo`, `codigoPeriodo`, `condicionesIncumplidas` y `siguientePaso`. HU-25.2 ya le informa al becario la condición incumplida, la consecuencia y el siguiente paso, y el propio Anexo B HU-28.1 #1 lo pone como ejemplo de información dirigida a él.
  - `RENOVACION_SOLICITADA`, `RENOVACION_APROBADA` y `RENOVACION_RECHAZADA`: `codigoPeriodo`, `monto` y `moneda` para el coordinador, y `codigoPeriodo` para el becario.
- **Se aplica solo si el usuario lo aprueba al revisar este plan** (pregunta abierta 3). Si no, la tarea 4.2 se omite y la vista muestra esos eventos solo con su etiqueta.

### D10. Unidades y responsive

- Solo tokens de la base: `text-h1`, `text-h3`, `text-cuerpo`, `text-pequeno`, `gap-2`, `py-2`, `rounded-md`, `max-w-contenido`. Ningún `[Npx]` mayor que 2 (lo comprueba `unidades.test.ts` de la base).
- Mobile-first: por debajo de `md`, la fila del evento apila el texto y la fecha, y la paginación ocupa el ancho. La sección ocupa todo el ancho por debajo de `lg` y desde `lg` la columna estrecha de Figma (360 de 1312), según el *grid* que defina `DetalleBeca` en la base: la entrada lleva `columna: "lateral"` (22,5 rem desde `lg`).
- Con letra de 24 px, el texto de la fila se ajusta en varias líneas y la fecha nunca se corta (`whitespace-nowrap` solo en la fecha).

### D11. Lógica en `lib/linea-tiempo/` y pruebas sin navegador

Como el molde (D7 de `mostrar-reporte-institucional`), Vitest corre en `node` sin `jsdom`. Toda decisión de la vista vive en funciones puras:

- `consulta.ts`: `leerPagina(searchParams)` y `armarRutaLineaTiempo(becaId, { pagina, tamanoPagina, orden })`.
- `presentacion.ts`: `textoFila(evento)`, `ordenCronologico(eventos)` (para la sección), `filaEstado(evento)` y `tituloJustificacion(evento)`.
- `campos.ts`: `camposDetalle(detalle)`.
- Fechas: `formatearFechaCorta(iso)` y `formatearFechaHora(iso)` de `lib/formato.ts` (base), en `America/Caracas`.
- `paginacion.ts`: `armarPaginacion(total, pagina, tamanoPagina, hrefBase)`.
- `errores.ts`: `interpretarRespuestaLineaTiempo(respuesta)`.

Los componentes solo pintan lo que devuelven esas funciones. Ningún componente tiene `onClick` de edición ni de borrado (lo comprueba una prueba que busca esas palabras en `components/linea-tiempo/`).

## Risks / Trade-offs

- **[La base cambia la forma de `secciones.ts` o de `DetalleBeca` al implementarse]** → este bloque se rebasa sobre la base ya fusionada y ajusta su única entrada. Las páginas propias no dependen de `DetalleBeca`.
- **[Conflictos con otros bloques]**:
  - `lib/becas/secciones.ts`: una línea por bloque; se resuelve al rebasar;
  - `lib/navegacion.ts`: este bloque no lo toca;
  - `DetalleBeca`: no se toca; el *grid* que pone la línea de tiempo junto a «Condiciones de permanencia» (bloque de RF-25) lo decide la base con el orden de `secciones.ts`;
  - `lib/formato.ts`: no se toca; se usan sus formateadores de fecha;
  - `lib/contratos/s6.ts`: no se toca; los tipos van en `lib/contratos/s6-linea-tiempo.ts`;
  - S6 `Program.cs`, `contracts/openapi.yaml` e `INTEGRACION_EQUIPO.md` de S6: los puede tocar otro bloque de S6 (RF-23 o RF-36); los cambios aquí son locales a la ruta de línea de tiempo y se resuelven al rebasar.
- **[El becario de S4 se identifica por cédula y el de S6 por `UsuarioId`]** → la beca debe tener el mismo titular en las dos fuentes. Si S6 aún no completó el titular de la cabecera (suspensión que llega antes del otorgamiento), el becario recibe `404` (*fail closed*) hasta que llegue el evento con titular. Se acepta: es la decisión 6 del backend.
- **[Decisiones anteriores al consumidor de S6 no aparecen]** → la línea de tiempo puede empezar después del otorgamiento en datos viejos. Es el riesgo ya registrado en `consultar-linea-tiempo-beca`; en desarrollo se reconstruye el entorno.
- **[Figma pinta la vista previa del más reciente al más antiguo]** → manda la HU (orden cronológico, D3). Se avisa en el PR con la captura.
- **[`detalle` es un diccionario de textos sin tipar]** → los nombres y formatos de D5 se prueban con valores reales de los productores, y lo desconocido se muestra tal cual en vez de fallar.

## Migration Plan

No hay migraciones. Orden: base fusionada → S6 con el parámetro `orden` (compatible: sin el parámetro todo sigue igual) → frontend. **Rollback:** retirar las páginas y la entrada de `secciones.ts`. El parámetro `orden` puede quedarse.

## Open Questions

1. **Anexo B HU-28.1 #1** (depende de la pregunta 2 de permisos por rol): ¿el becario ve las justificaciones internas? La vista muestra lo que devuelve S6 con el valor provisional aceptado por el usuario el 17-dic-2026 (decisión 7 del backend). Si el cliente responde otra cosa, cambia la lista blanca de S6, no la vista.
2. **Anexo B HU-28.1 #2**: ¿acceden el enlace de universidad, Finanzas y Dirección, y ven montos? Provisional: `403` en S6 y sección no declarada para esos roles. Si se habilitan, basta con agregar el rol en `secciones.ts`.
3. **Equipo (decisión del usuario al revisar este plan):** ¿se amplía la lista blanca con la consecuencia por incumplimiento y la renovación (D9)? Sin respuesta, la tarea 4.2 no se aplica.
   - *Estado al implementar (20-dic-2026):* **sigue abierta.** La lista blanca de S6 no se amplió; la decisión es de Sebas. Mientras tanto, esos eventos muestran su etiqueta, su fecha y, para el coordinador, la justificación. Registrada como acuerdo 9 en `INTEGRACION_EQUIPO.md` de S6.
4. **Anexo B HU-28.1, interpretación 5 del backend** (cada paso de pago es un evento): la vista muestra los pasos que S6 devuelve. Si el cliente prefiere solo el confirmado, se cambia el catálogo de S6.

## Huecos del backend

| # | Hueco | Servicio y dueño | Impide | Resolución |
|---|---|---|---|---|
| H1 | No se pueden pedir los últimos N eventos (solo orden ascendente) | S6, Sebas | La vista previa de «Mi beca» (Figma `26:771`) | **En este cambio** (D3, tareas 1.1 a 1.4 y 4.3) |
| H2 | `CONSECUENCIA_APLICADA` y `RENOVACION_*` sin campos en el detalle | S6, Sebas | El detalle de esos eventos para el becario | **En este cambio si el usuario lo aprueba** (D9, tarea 4.2); si no, queda como pregunta abierta 3 |
| H3 | `estadoActual` de `GET /api/v1/lineas-tiempo/becas` toma el último `estadoNuevo`, que en los desembolsos es el estado del pago | S6, Sebas | Nada en este cambio (no se usa esa ruta, D2) | Se registra en `INTEGRACION_EQUIPO.md` de S6 para un cambio aparte (`fix/`) |
| H4 | `SUSPENSION`, `REANUDACION` y `REVOCACION` no llevan `PropietarioUsuarioId` | S4, Leonel | Nada mientras el otorgamiento llegue: él completa el titular | Ya registrado en `consultar-linea-tiempo-beca`; sin acción nueva |
| H5 | Sin roles distintos de becario y coordinador | S6 (pendiente del cliente) | La línea de tiempo para Dirección y Finanzas | Pregunta abierta 2; sin acción |

Ninguno es de S1, S2 o S3: no hay acuerdos nuevos con otros integrantes.

## Decisión sobre la pregunta abierta 3 (H2)

- **Sebas, 20-dic-2026:** no se amplía la lista blanca de la línea de tiempo. `CONSECUENCIA_APLICADA` y `RENOVACION_*` siguen mostrando solo etiqueta y fecha (y la justificación para el coordinador). Por eso la tarea 4.2 («solo si se aprueba») no se aplica.
