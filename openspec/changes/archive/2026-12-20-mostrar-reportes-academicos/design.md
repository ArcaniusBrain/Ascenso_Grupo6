# Design — `mostrar-reportes-academicos` (RF-24 · HU-24.1, HU-24.2, HU-24.3 · frontend)

## Context

- **Base:** este cambio depende de `preparar-base-frontend-becas`. Usa de ella:
  - tokens `rem` (`text-h1`, `text-cuerpo`, `p-4`, `rounded-md`, `max-w-contenido`) y la prohibición de `[Npx]` mayores de 2 px;
  - `TablaResponsive`, `CampoFecha` y `CampoArea`;
  - `/becas/[id]` con secciones declaradas en `lib/becas/secciones.ts`;
  - la sesión que envía `X-Actor-Universidad-Id` y `X-Actor-Programas`.
- **Molde:** `mostrar-reporte-institucional`, es decir:
  - página de servidor con `llamarBackendDesdeBff` y componente de cliente con `llamarApiBff`;
  - mensajes del backend tal cual y `403` sin datos;
  - lógica en `lib/`, probada con Vitest en `node`, sin `jsdom` (D7).
- **Dominio de S5 (DDD v3.3 §12):**
  - agregados `ReporteAcademico` (append-only, con `Tardio` calculado en UTC-4 según `R20`) y `PlazoReporte` (uno por programa y periodo);
  - el código de estudiante es una referencia de la persona por universidad (DDD-23, acuerdo 16 pendiente);
  - cada reporte deja un `RegistroDecision` `REPORTE_ACADEMICO` y publica `DecisionRegistrada.v1` y `ReporteAcademicoRegistrado.v1` en la misma transacción (`ADR-12`). Este cambio no los toca.
- **ADR que se aplican:**
  - `ADR-28`: BFF con cookie `HttpOnly`; sin token en el navegador.
  - `ADR-29`: estado de matrícula en texto libre, clasificado por S5.
  - `ADR-02`: sin llamadas síncronas nuevas entre servicios. El frontend combina S5 con S2 solo para mostrar nombres.
- **Identidad del becario en S5:**
  - S5 compara `X-Actor-Usuario-Id` con `PropietarioUsuarioId` de la beca, que es el `PostulanteId`.
  - S3 crea el `Postulante` con `Id == UsuarioId` (`ProcesadorEventosIntegracionS3`, `ADR-30`), así que el usuario de la sesión coincide.
  - El acuerdo pendiente con Daniel sobre este punto ya se cumple en el código. Se anota en `INTEGRACION_EQUIPO.md`.
- **Figma** (`O6cSuVpUirhAEekNpwsH72`):
  - **09 · Becario — Mi beca** (`26:642`): pestañas Mi beca, Desembolsos, **Reporte académico**, Renovación, Datos de pago y Consultas; franja de estado; filas de «Condiciones de permanencia» con el estado «Entregado».
  - **07 · Coordinador — Ranking** (`16:268`) y **08 · Coordinador — Programa: presupuesto y cupo** (`26:507`): referencia de las bandejas de coordinador (encabezado, filtros en una superficie, tabla con estados).
  - **10 · Finanzas — Confirmar desembolso con código** (`29:629`): referencia del panel lateral con resumen y acciones Cancelar y Confirmar. Se usa para registrar el reporte y asignar el código.
  - **Componentes** (`2:2`): Botón, Estado, Aviso, Campo, Modal y Franja.
  - No hay una pantalla propia para el contenido de la pestaña «Reporte académico», la bandeja del coordinador ni las pantallas del enlace. Se componen con los componentes y los principios (color que sube con el avance, ámbar y rojo solo para avisos, una superficie por idea, un botón primario por vista).
  - Al planificar se llegó al límite de llamadas del servidor de Figma, así que no se pudo listar de nuevo la página `16:2`. La tarea 4.6 confirma en el recorrido que no existe una pantalla propia; si aparece, manda Figma.
  - **Actualización (20-dic-2026):** se diseñaron **22 · Coordinador — Seguimiento académico** (`78:1584`) y **23 · Enlace — Mi universidad** (`78:1585`), con los componentes locales «Bloque/Fila de alerta» (`78:2145`) y «Bloque/Fila de becario» (`78:2154`). Mandan sobre lo dicho arriba; los ajustes están en D11.

## Goals / Non-Goals

**Goals:**
- Las tres personas de RF-24 operan desde la web: el becario entrega, el enlace registra y asigna códigos, y el coordinador fija la fecha límite y ve las alertas.
- Pantallas usables desde 20 rem y con letra de 24 px.

**Non-Goals:**
- **Evaluar el cumplimiento** (RF-25, `HU-25.1`): es de otro bloque. Desde aquí solo se enlaza a `/becas/[id]`.
- **Pantalla para la recepción por API:** la usan sistemas externos (`HU-24.3` flujo 2 a 7).
- **Notificar al coordinador** de la entrega tardía (`RF-29`, S6, Daniel): aquí la alerta se consulta.
- **Recordatorios previos al vencimiento** (`RF-30`).
- **Editar o eliminar reportes:** no existe esa opción (`HU-24.2` E5, `HU-24.3` E7).
- **Mostrar el nombre del autor del reporte:** S5 solo devuelve su identificador (ver huecos, H4).

## Decisions

### D1. Inventario de rutas

Verificado en `SeguimientoController.cs`, `ReportesAcademicosController.cs`, sus handlers y `Program.cs` de S5, no solo en `openapi.yaml`.

**Actor:** `ResolutorActor` lee `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` y `X-Actor-Universidad-Id`. S5 no lee `X-Actor-Cedula`.

**Errores:** `Program.cs` traduce los códigos así:

| Estado | Códigos |
|---|---|
| `401` | `NO_AUTENTICADO` |
| `403` | `PROGRAMA_NO_ASIGNADO`, `ROL_NO_PERMITIDO`, `ENLACE_SIN_UNIVERSIDAD`, `CONVENIO_SIN_INTERCAMBIO` |
| `404` | `BECA_NO_ENCONTRADA`, `PLAZO_NO_ENCONTRADO` |
| `409` | `PLAZO_YA_REGISTRADO`, `CODIGO_ESTUDIANTE_EN_USO` |
| `422` | el resto |

**Rutas:**

| Pantalla | Método y ruta | Rol que admite S5 | Cabeceras que decide | Entrada | Salida |
|---|---|---|---|---|---|
| Todas las que piden periodo | `GET /api/v1/seguimiento/periodos` | Cualquier autenticado | Usuario y rol | — | `string[]` (periodos registrados en S5, `HU-24.1` FA-3) |
| Pestaña (becario y coordinador), detalle del enlace | `GET /api/v1/reportes-academicos?becaId=` | Becario dueño, enlace de la universidad de la beca o coordinador del programa; los demás reciben `404` | Usuario, rol, programas y universidad | `becaId` | `ReporteAcademicoDto[]`: `reporteId`, `becaId`, `codigoPeriodo`, `promedio`, `materiasAprobadas`, `materiasReprobadas`, `estadoMatricula`, `estadoMatriculaClasificado`, `origen`, `origenDescripcion`, `autorId`, `entregadoUtc`, `tardio` |
| Pestaña (becario), detalle del enlace | `POST /api/v1/reportes-academicos` | Becario dueño (origen `BECARIO`) o enlace de la universidad de la beca (origen `ENLACE_UNIVERSIDAD`); los demás reciben `404` | Usuario, rol y universidad | `{ becaId, codigoPeriodo, promedio, materiasAprobadas, materiasReprobadas, estadoMatricula }`, con los ausentes en `null` | `201` `ReporteRegistradoDto`: `reporteId`, `becaId`, `codigoPeriodo`, `origen`, `tardio`, `entregadoUtc` |
| Coordinador · fecha límite | `GET /api/v1/seguimiento/plazos-reporte?programaId=&codigoPeriodo=` | Coordinador del programa (`403` si no lo es) | Rol y programas | Programa y periodo | `PlazoReporteDto`: `plazoId`, `programaId`, `codigoPeriodo`, `fechaLimite` (fecha sin hora). `404` `PLAZO_NO_ENCONTRADO` si no hay |
| Coordinador · fecha límite | `POST /api/v1/seguimiento/plazos-reporte` | Coordinador del programa | Rol y programas | `{ programaId, codigoPeriodo, fechaLimite }` | `201` `PlazoReporteDto`; `409` si ya existe |
| Coordinador · alertas | `GET /api/v1/seguimiento/alertas-entrega-tardia?programaId=&periodo=` | Coordinador; `programaId` debe ser suyo | Rol y programas | Filtros opcionales | `AlertaEntregaTardiaDto[]`: `reporteId`, `becaId`, `programaId`, `codigoPeriodo`, `nombreBecario`, `entregadoUtc`, `mensaje` |
| Coordinador y enlace · alertas | `GET /api/v1/seguimiento/alertas-matricula-no-reconocida?periodo=` (+ `programaId`, D9) | Coordinador (sus programas) o enlace (su universidad) | Rol, programas y universidad | Filtros opcionales | `AlertaMatriculaNoReconocidaDto[]`: `reporteId`, `becaId`, `codigoPeriodo`, `nombreBecario`, `estadoMatricula`, `entregadoUtc`, `mensaje` (+ `programaId`, D9) |
| Enlace · lista | `GET /api/v1/seguimiento/universidad/becarios` | Enlace con universidad (`403` `ENLACE_SIN_UNIVERSIDAD` sin ella) | Rol y universidad | — | `BecaSeguimientoDto[]`: `becaId`, `programaId`, `codigoPeriodo`, `nombreBecario` (puede venir nulo), `codigoEstudiante` (puede venir nulo) |
| Enlace · código | `PUT /api/v1/seguimiento/universidad/becarios/{becaId}/codigo-estudiante` | Enlace de la universidad de la beca (`404` en otro caso) | Rol y universidad | `{ codigoEstudiante }` (máximo 50) | `200` `{ becaId, codigoEstudiante }`; `409` `CODIGO_ESTUDIANTE_EN_USO`; `422` «Indica el código de estudiante.» |
| Nombres de programa (coordinador y enlace) | `GET /api/v1/programas` (S2) | Cualquier autenticado | Usuario | — | `ProgramaResumenDto[]` (se usan `id` y `nombre`) |
| Nombre de la universidad (enlace) | `GET /api/v1/universidades/{id}` (S2) | Cualquier autenticado | Usuario | `universidadId` de la sesión | `UniversidadDetalleDto` (se usa `nombre`) |

**Rutas que no se usan:**
- `GET /api/v1/seguimiento/mis-becas`: la pestaña recibe el `becaId` de la ruta `/becas/[id]`, igual que en el flujo de `HU-24.1` («entra a su beca»). La autorización la aplica `GET /api/v1/reportes-academicos` (`404` para una beca ajena, E4).
- `POST /api/v1/universidades/{id}/reportes-academicos` y su consulta de lote: son de sistemas externos.

**Router del BFF:** `/api/v1/seguimiento` y `/api/v1/reportes-academicos` ya resuelven a S5, y `/api/v1/programas` y `/api/v1/universidades` a S2. YARP ya tiene `s5-seguimiento` y `s5-reportes-academicos`. No hace falta tocar el router.

### D2. Pantallas por rol

| Rol | Dónde | Qué ve | Qué puede hacer | Único botón primario |
|---|---|---|---|---|
| `BECARIO` | `/becas/[id]` → pestaña «Reporte académico» | Sus reportes de esa beca | Entregar un reporte | «Entregar reporte académico» |
| `COORDINADOR` | `/becas/[id]` → pestaña «Reporte académico» | Los reportes de las becas de sus programas, en solo lectura | — | Ninguno |
| `COORDINADOR` | `/seguimiento-academico` («Seguimiento» en la navegación) | Fecha límite por programa y periodo, alertas de entrega tardía y alertas de matrícula no reconocida de sus programas | Registrar la fecha límite si no existe | «Registrar fecha límite» |
| `ENLACE_UNIVERSIDAD` | `/mi-universidad` («Mi universidad») | Becarios de su universidad (nombre, programa, periodo de la beca y código de estudiante) y alertas de matrícula no reconocida | Asignar o corregir el código (acción secundaria por fila, en un panel); abrir el detalle | Ninguno en la lista; «Guardar código» dentro del panel |
| `ENLACE_UNIVERSIDAD` | `/mi-universidad/[becaId]` | Datos de la beca, código de estudiante y reportes de la beca | Registrar un reporte | «Registrar reporte académico» |

`DIRECCION` y `FINANZAS` no ven la pestaña ni las páginas: S5 no les da lectura (`ExigirLecturaDeBeca`) y las HU no lo piden (Anexo B general #2).

### D3. Pestaña «Reporte académico»

- **Archivos:**
  - `components/becas/secciones/ReporteAcademico.tsx`, componente de cliente que recibe `becaId` y el rol.
  - Entrada en `lib/becas/secciones.ts`: `{ id: "reporte-academico", etiqueta: "Reporte académico", roles: ["BECARIO", "COORDINADOR"] }`.
- **Superficie «Reportes entregados»:** una `TablaResponsive` con estas columnas:
  - Periodo.
  - Entregado: fecha y hora en UTC-4.
  - Origen: `origenDescripcion` tal cual. Se lee «Becario», «Universidad del Norte» o «Universidad del Norte (integración)».
  - Promedio, aprobadas, reprobadas y estado de matrícula.
  - Estado: `Estado` en tono `alerta` con «Entrega tardía» si `tardio`; si no, `Estado` en tono `exito` con «A tiempo».
  - Sin acciones de fila: no hay editar ni eliminar (`HU-24.2` E5).
- **Botón y panel (solo el becario):** el botón «Entregar reporte académico» abre un panel lateral en `md` y pantalla completa por debajo, con el mismo patrón de `ConfirmacionConCodigo`:
  - `CampoSelect` «Periodo académico», con los periodos de S5.
  - «Promedio»: texto con `inputMode="decimal"`; acepta coma o punto.
  - «Materias aprobadas» y «Materias reprobadas»: enteros.
  - «Estado de matrícula»: texto libre con `datalist` de los cuatro estados del catálogo de `ADR-29` (Inscrito, Retirado, Congelado y Egresado). Sugiere, pero no restringe, porque S5 acepta texto libre.
  - Botones Cancelar y «Enviar reporte».
- **Cómo se resuelve cada escenario:**
  - `HU-24.1` E2 y FA-1: si falta un dato o no se puede leer, la lógica no envía y muestra «Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.». Si S5 responde `422`, se muestra su `detail` tal cual (por ejemplo, «Las materias aprobadas y reprobadas no pueden ser negativas.»).
  - Al registrarse: aviso de éxito «Reporte académico registrado.» (texto técnico; la HU no fija uno). La lista se vuelve a cargar.
- **El coordinador** ve la misma tabla, sin botón.
- **Estados de la vista:**
  - Cargando: esqueleto de la tabla.
  - Vacío: «Todavía no hay reportes académicos de esta beca.» (texto técnico).
  - `404`: el `detail` de S5 («No se encontró la beca indicada.») sin datos. Cubre la beca ajena (`HU-24.1` E4) y la beca que S5 todavía no conoce.
  - `401`: redirige a `/login`.

### D4. Página del coordinador `/seguimiento-academico`

- **`page.tsx` (servidor):**
  - Valida la sesión y el rol.
  - Carga en paralelo los periodos de S5 y los programas de S2, y filtra estos últimos con `programasAsignados` de la sesión. Es solo presentación: S5 vuelve a autorizar cada consulta.
- **Superficie 1 · «Fecha límite de reportes»:**
  - Selectores Programa y Periodo.
  - Con la fecha registrada (`200`): `FilaDato` «Fecha límite: 20 feb 2027, 23:59 (UTC-4)», en solo lectura. S5 no ofrece modificarla (`409` al repetir).
  - Con `404` `PLAZO_NO_ENCONTRADO`: el `detail` tal cual como aviso informativo, `CampoFecha` y el único primario «Registrar fecha límite» (`HU-24.1` E7). Al registrarse, se muestra la fecha.
  - Un `409` se muestra tal cual y se vuelve a consultar.
- **Superficie 2 · «Alertas de entrega tardía»:**
  - Filtros Programa y Periodo (opcionales).
  - `TablaResponsive`: el `mensaje` tal cual («Reporte académico de Pedro Gómez entregado tarde (2026-2)», `HU-24.1` E3), el programa, la fecha de entrega y la acción secundaria «Ver beca», que lleva a `/becas/{becaId}`.
  - Vacío: «No hay entregas tardías.» (texto técnico).
- **Superficie 3 · «Matrícula no reconocida»:** igual que la 2, con el `mensaje` de S5 y el programa (D9).
- **Coordinador sin programas asignados:** S5 devuelve listas vacías. La vista muestra un aviso informativo «No tienes programas asignados.» (texto técnico, coherente con la base) y no muestra el formulario de fecha límite.

### D5. Páginas del enlace `/mi-universidad` y `/mi-universidad/[becaId]`

- **`page.tsx` de la lista:**
  - Carga los becarios de S5, los programas de S2 (para el nombre) y el nombre de la universidad de S2 con el `universidadId` de la sesión.
  - Si S2 no responde, la página se muestra sin esos nombres y no falla.
  - Un `403` de S5 («Tu cuenta de enlace no tiene una universidad aliada asignada.») se muestra tal cual, sin datos.
- **Encabezado:** «Becarios de {universidad}».
- **Superficie «Becarios»:** `TablaResponsive` con Becario, Programa, Periodo de la beca, Código de estudiante («Sin código» si falta) y acciones:
  - «Abrir» (secundaria) → `/mi-universidad/{becaId}`.
  - «Asignar código» o «Corregir código» (secundaria) → panel con un `Campo` y «Guardar código».
- **Resultados del panel de código:**
  - `409`: muestra «Ese código de estudiante ya está asignado a otro becario de la universidad.» y conserva el código anterior.
  - `422`: muestra «Indica el código de estudiante.».
  - Éxito: el código vale para todas las becas de esa persona en la universidad (DDD-23), así que se vuelve a cargar la lista completa y no solo la fila.
- **Aviso «Matrícula no reconocida»:** `AvisoFranja` ámbar a todo el ancho bajo la franja, con un `mensaje` de S5 por línea, sin título ni botón (Figma 23, D11). Solo aparece si hay alertas.
- **Página `[becaId]`:**
  - Busca la beca en la lista de S5. Si no está, muestra `notFound()`; cubre `HU-24.2` E3 por dirección directa.
  - Muestra `FilaDato` con el becario, el programa, el periodo y el código.
  - Muestra la misma tabla de reportes de D3 (componente compartido `TablaReportesAcademicos`).
  - Su único primario es «Registrar reporte académico», que abre el mismo panel de D3 y envía el registro (`HU-24.2` E1, E6).
  - El origen que se ve después es el nombre de la universidad que devuelve S5.
- **Nombre nulo:** se muestra «becario sin nombre registrado» (el mismo texto de S5 para las alertas), con un aviso informativo arriba de la lista (hueco H2).

### D6. Fechas y números

- Se usan los formateadores de la base (`lib/formato.ts`): `formatearFechaHora` para las fechas con hora (`entregadoUtc`), en `America/Caracas` (UTC-4 fijo, sin horario de verano, `R20`), y `formatearFechaCorta` para la fecha límite (`DateOnly`), que se arma desde sus partes y no se corre un día en navegadores con otro huso. El formateador propio `fechas.ts` se retiró al adoptar la base.
- Se muestra siempre «, 23:59 (UTC-4)» después de la fecha límite.
- El promedio se muestra con coma decimal. Al enviarlo se convierte a número; `16,5` pasa a `16.5`.

### D7. Lógica en `lib/reportes-academicos/` (probada sin navegador)

| Archivo | Qué hace |
|---|---|
| `formulario.ts` | Lee y valida los cuatro datos, arma el cuerpo con `null` en los ausentes y devuelve el mensaje literal de `HU-24.1` FA-1 |
| `presentacion.ts` | Filas de la tabla de reportes (origen, estado tardío, fecha en UTC-4), filas de alertas y de becarios (nombre de programa o identificador corto si S2 no respondió; «Sin código»; nombre nulo) |
| `plazos.ts` | Muestra la fecha límite con «, 23:59 (UTC-4)» (D6) e interpreta su consulta: `200` muestra la fecha, `404` muestra el formulario, `403` y otros errores muestran el `detail` |
| `respuestas.ts` | Traduce `ProblemDetails` a lo que muestra la vista: `401` redirige, `403` y `404` sin datos y con el `detail`, `409` y `422` con el `detail` en el formulario |

Los componentes solo conectan esta lógica con el estado de React.

### D8. Navegación

En `lib/navegacion.ts` se agregan dos entradas:
- `{ id: "seguimiento-academico", etiqueta: "Seguimiento", href: "/seguimiento-academico", rolesPermitidos: ["COORDINADOR"], rf: "RF-24" }`
- `{ id: "mi-universidad", etiqueta: "Mi universidad", href: "/mi-universidad", rolesPermitidos: ["ENLACE_UNIVERSIDAD"], rf: "RF-24" }`

La autoridad sigue siendo S5: si otro rol entra por dirección directa, la página muestra el `403` sin datos (mismo criterio que D2 de `mostrar-reporte-institucional`).

### D9. Backend mínimo en S5: programa en la alerta de matrícula no reconocida

- `AlertaMatriculaNoReconocidaDto` agrega `ProgramaId`. El dato ya existe en `ReporteMatriculaNoReconocida`.
- `GET /api/v1/seguimiento/alertas-matricula-no-reconocida` admite `programaId` opcional:
  - con el coordinador, exige que el programa sea suyo (`ExigirCoordinadorDePrograma`, `403`), igual que `alertas-entrega-tardia`;
  - con el enlace, filtra dentro de su universidad.
- Es aditivo: no cambia el dominio, la persistencia, la migración ni los eventos.
- Se actualiza `contracts/openapi.yaml` con el campo requerido `programaId` y el parámetro opcional.
- *Alternativa descartada:* que el frontend cruce `becaId` con otra consulta para deducir el programa. Exigiría una ruta por cada alerta.

### D10. Ajustes al implementar (sobre la base real de `preparar-base-frontend-becas`)

- **Registro de secciones:** la entrada va en `lib/becas/secciones.tsx` (no `.ts`) con `pestana: "reporte-academico"`, `orden` y `roles: ["BECARIO", "COORDINADOR"]`, como define la base.
- **«Entregar reporte académico» es secundario en la pestaña.** En la base, el `aviso` de la franja lleva la única acción primaria de «Mi beca» y se muestra en todas las pestañas (por ejemplo, «Solicitar renovación»). Se aplica la salida prevista en Riesgos («pasa a botón secundario») para no tener nunca dos primarios. En `/mi-universidad/[becaId]` «Registrar reporte académico» sí es el único primario. **Decisión de Sebas (20-dic-2026): secundario siempre**, haya o no aviso en la franja.
- **La pestaña es un Server Component:** carga los reportes y los periodos en el servidor y, al registrar, vuelve a pedirlos con `router.refresh()`. No hay esqueleto de carga propio: la página llega ya con los datos.
- **Coordinador sin programas:** se reutiliza el texto de la base (`SIN_PROGRAMAS`: «No tienes programas asignados. Pide a Dirección que te asigne los programas que coordinas.»).
- **Panel lateral:** el reporte y el código de estudiante usan el `PanelLateral` de la base (`components/ui/PanelLateral.tsx`, Figma 10). El panel propio del bloque se retiró al adoptar la base.
- **Figma:** al implementar, la página `16:2` solo tenía las pantallas 01 a 11. Después se diseñaron la 22 y la 23 (D11).

### D11. Ajustes a Figma 22 y 23 (20-dic-2026)

- **Franja:** `/seguimiento-academico`, `/mi-universidad` y `/mi-universidad/[becaId]` usan la franja turquesa (`tono="proceso"`). El detalle del becario no tiene el estado de la beca en S5, así que no usa `tonoFranjaBeca`.
- **Pantalla 22:**
  - Dos columnas desde `lg`: las alertas en la ancha y «Fecha límite de reportes» en la lateral de 22,5 rem. Por debajo de `lg`, la fecha límite va después de las alertas.
  - La fecha límite apila Programa, Periodo académico, el aviso, la fecha y «Registrar fecha límite» a todo el ancho.
  - Los filtros de cada tabla van a la derecha de su título (`accion` de `SeccionPanel`) y bajan a la línea siguiente cuando no caben. Desde 84 rem, la columna lateral baja lo que miden los filtros para alinear los tres encabezados como en Figma.
  - Anchos de columna de Figma: Programa 10,5 rem y Entregado 9,5 rem.
- **Pantalla 23:** el aviso de matrícula no reconocida va con `AvisoFranja tono="alerta"` en el hueco `aviso` de `FranjaEstado`: un mensaje por línea, sin título y sin botón.
- **Botones:** «Ver beca» y «Abrir» son enlaces con el aspecto del botón secundario (`EnlaceBoton`); «Volver a los becarios», con el del terciario. «Asignar código» y «Corregir código» son `Boton` secundarios.
- **`SeccionPanel`:** su encabezado admite salto de línea (`flex-wrap`) para que los filtros no aprieten el título en pantallas estrechas.

## Risks / Trade-offs

- **Archivos que tocan varios bloques:**
  - `lib/becas/secciones.ts` y `lib/navegacion.ts`: una entrada por bloque. Los conflictos son triviales y se resuelven al rebasar.
  - `DetalleBeca`: no se modifica.
- **Bloque de RF-25 (evaluación de permanencia, también de S5):**
  - Puede declarar en `lib/contratos/` el mismo `ReporteAcademicoDto`. Este bloque lo define en `lib/contratos/s5-reportes-academicos.ts`; el de RF-25 lo importa de ahí en lugar de duplicarlo.
  - Si RF-25 agrega una pestaña con la fila «Entregado» de «Condiciones de permanencia» (Figma 09), lee estos mismos reportes. Se avisa en `INTEGRACION_EQUIPO.md`.
  - `INTEGRACION_EQUIPO.md` de S5 y `contracts/openapi.yaml` también los edita ese bloque. Cada uno escribe su propia sección.
- **La pestaña depende de cómo la base pinte las secciones.** Se asume una pestaña por sección, como en Figma 09; entonces el primario de la pestaña no compite con «Solicitar renovación» de la pestaña «Mi beca». Si la base mostrara varias secciones a la vez, «Entregar reporte académico» pasa a botón secundario.
- **El enlace sin nombre de becarios (H2)** no distingue bien a las personas mientras S3 no publique los nombres. Mitigación: se muestran el periodo, el programa y el código; el aviso lo explica.
- **Cabeceras falsificables** (acuerdo 17 de S5): este cambio no lo empeora ni lo resuelve.

## Migration Plan

Sin migraciones. El cambio de S5 es aditivo en un DTO y en una consulta, y el frontend se despliega junto con S5.

## Open Questions

Del Anexo B, ninguna se resuelve con un valor inventado:

- **`HU-24.1` #1. ¿El becario puede corregir o reenviar su reporte del mismo periodo?**
  - Provisional (backend): los reportes coexisten y son append-only.
  - La vista no ofrece editar y sigue ofreciendo «Entregar reporte académico» para ese periodo. Si el cliente decide que la entrega es definitiva, se oculta el botón para los periodos ya entregados.
- **`HU-24.1` #2. ¿Entrega un becario con la beca no *Activa*?** S5 no filtra por estado y la vista tampoco.
- **`HU-24.1` #3, `HU-24.3` #5, general #13 y `R13`. ¿Quién registra a mano las notas del estudiante?** No se crea pantalla para ese actor.
- **`HU-24.2` #1 y general #3. ¿Quién crea la cuenta del enlace?** Afecta a S1 y `/usuarios`, no a esta vista. Sin `universidadId` en la sesión, la página muestra el `403` de S5.
- **`HU-24.2` #2 y `HU-24.3` #4. ¿Qué fuente prevalece?** La vista muestra todos los reportes con su origen y no marca ninguno como vigente.
- **`HU-24.3` #3. ¿Reportes de personas que no son becarias activas?** No afecta a la vista.
- **General #2. ¿Qué ve cada rol?** Dirección y Finanzas no ven los reportes porque S5 no se los da. Si el cliente lo pide, es un cambio de S5.
- **Conflicto de `HU-24.2` Escenario 2 / FA-1** (`INTEGRACION_EQUIPO.md` de S5, fila de Jesús, punto 3):
  - La HU pide ocultar la opción y mostrar «El convenio con esta universidad no incluye intercambio de datos académicos.».
  - El DDD v3.3 (cambio #9) quitó `NINGUNA` de `ViaDatosAcademicos` y S5 no bloquea.
  - La vista ofrece siempre el registro. Si S5 respondiera `403` `CONVENIO_SIN_INTERCAMBIO`, se muestra el `detail` tal cual sin datos.
  - El conflicto sigue abierto con Jesús y el equipo; este cambio no lo resuelve.

## Huecos del backend

| # | Hueco | Servicio y dueño | Qué impide | Resolución |
|---|---|---|---|---|
| H1 | La alerta de matrícula no reconocida no trae el programa ni admite filtrar por él | S5 (Sebas) | Que el coordinador con varios programas sepa de cuál es cada alerta y filtre como en la entrega tardía | **Se resuelve en este cambio** (D9, tareas 1.x) |
| H2 | `nombreBecario` llega nulo en producción: `referencia_personas` solo se siembra en desarrollo | S3 (Daniel), acuerdo ya registrado en S5 («qué evento publicará el nombre») | Que el enlace identifique a cada becario | **Acuerdo pendiente con Daniel.** Pantalla degradada: «becario sin nombre registrado» y aviso informativo |
| H3 | La fecha límite solo se consulta por programa y periodo, no hay listado | S5 (Sebas) | Nada: la vista elige programa y periodo | No se cambia |
| H4 | `ReporteAcademicoDto` trae `autorId`, no el nombre del autor | S5 / S1 (Jesús) | Mostrar el nombre del autor (no lo pide ninguna HU para la vista) | No se cambia. La vista muestra el origen y la fecha |
| H5 | La sesión no lleva `universidadId` ni programas | S1 (Jesús) y BFF | Todas las vistas del enlace y del coordinador | **Lo resuelve `preparar-base-frontend-becas`** (requisito previo) |
| H6 | `HU-24.2` E2: S5 no sabe si el convenio excluye el intercambio | S2 (Jesús) y DDD | Mostrar el mensaje de E2 | **Conflicto abierto** (ver Open Questions) |
