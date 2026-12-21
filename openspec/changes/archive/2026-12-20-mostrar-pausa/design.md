# Design — `mostrar-pausa` (RF-27 · HU-27.1, HU-27.2 · frontend)

## Context

- **Backend ya implementado** (`pausar-y-reactivar-beca`, archivado el 17-dic-2026):
  - Agregado `Beca` (S4) con la entidad `SolicitudPausa`. La pausa aprobada es una `Suspension` de tipo `Pausa` con el motivo «Pausa» y la fecha de vencimiento como fecha de revisión (supuesto S5, DDD v3.3 §11b y §15.12).
  - Eventos que ya publica S4 y que esta interfaz no toca: `BecaSuspendida.v1`, `BecaActivada.v1`, `RevisionSuspensionAlcanzada.v1`, `BecaInactivada.v1` (`PAUSA_VENCIDA`) y `DecisionRegistrada.v1` (`PAUSA` con `fase`, `REACTIVACION` con `resultado`).
  - Cada decisión deja su `RegistroDecision` en la misma transacción (`ADR-12`). La versión en la raíz la controla S4 (`ADR-16`, `ADR-25`); la interfaz no la envía.
  - `VigilarPausasJob` avisa el día del vencimiento y, terminado ese día, deja la beca *Inactiva*.
- **Información académica:** el agregado `ReporteAcademico` vive en S5, y S4 no llama a S5 (`ADR-02`, lista cerrada). La interfaz la lee de S5 por el BFF, como ya indica `PausasBecaController`.
- **Frontend:** Next.js App Router con BFF (`ADR-28`). Esta rama depende de `preparar-base-frontend-becas`, que aporta:
  - tokens en `rem`, `TablaResponsive` y `CampoArea`;
  - la sesión con `X-Actor-Cedula` y `X-Actor-Programas`;
  - `/becas/[id]` con `DetalleBeca` y las secciones de `lib/becas/secciones.ts`;
  - el resumen `GET /api/v1/becas/{becaId}`.

  Pruebas en Vitest sin `jsdom`: la lógica vive en `lib/pausas/` y se prueba ahí (molde `mostrar-reporte-institucional`, D7).
- **Figma «ASCENSO — Diseño mejorado»** (`O6cSuVpUirhAEekNpwsH72`):
  - **09 · Becario — Mi beca** (nodo `26:642`, revisado el 20-dic-2026): franja verde con «Activa», el resumen y dos botones secundarios sobre color, «Hacer una consulta» y «Solicitar pausa». La única acción primaria es «Solicitar renovación», en el aviso a todo el ancho. Debajo van «Condiciones de permanencia» y «Línea de tiempo».
  - **10 · Finanzas — Confirmar desembolso con código** (nodo `29:629`): molde del panel lateral con resumen en filas y acciones Cancelar/Confirmar.
  - **08 · Coordinador — Programa: presupuesto y cupo** (`26:507`) y **07 · Coordinador — Ranking** (`16:268`): referencia de las bandejas del coordinador. No se pudieron abrir en esta planificación (límite de llamadas de Figma), así que se revisan al implementar.
  - **28 · Coordinador — Pausas** (nodo `78:809`, agregada el 20-dic-2026 y revisada con `get_design_context`): la bandeja con «Solicitudes pendientes» y «Becas en pausa» y el panel lateral «Resolver solicitud». Sus componentes locales son `Bloque/Fila de pausa pendiente` (`78:835`), `Bloque/Fila de beca en pausa` (`78:847`, con «Vence hoy») y `Bloque/Opción de decisión` (`78:872`). Desde entonces es la referencia de la bandeja y de los paneles, en lugar de 07 y 08.

## Goals / Non-Goals

**Goals:**
- Que el becario pida la pausa y siga su solicitud desde «Mi beca».
- Que el coordinador resuelva y reactive desde una bandeja y desde el detalle de la beca.
- Que todo funcione desde 20 rem de ancho y con letra de 24 px.

**Non-Goals:**
- Cambiar reglas o rutas de S4, S5 o S2.
- El aviso del vencimiento (S6, RF-29) y la línea de tiempo (RF-28, otro bloque). Las fases de la pausa ya aparecen en la línea de tiempo por `distinguir-fases-pausa-linea-tiempo`.
- Mostrar los desembolsos aplazados por la pausa: es del bloque de desembolsos (RF-19/RF-20) y depende del Anexo B #12.

## Decisions

### D1. Inventario de rutas (verificado en los controladores, no solo en `openapi.yaml`)

| Pantalla | Método y ruta | Servicio | Rol que autoriza el backend | Entrada | Salida | Cabeceras de actor que lee |
|---|---|---|---|---|---|---|
| «Mi beca» (becario) y detalle (coordinador) | `GET /api/v1/becas/{becaId}` | S4 (base) | titular, coordinador del programa, `DIRECCION`, `FINANZAS` | — | resumen de la base (estado, `programaId`…) | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula`, `X-Actor-Programas` |
| Panel «Pausa» | `GET /api/v1/becas/{becaId}/pausas` | S4 `PausasBecaController.Consultar` | titular (otro becario: `404` «La beca no existe.») o coordinador del programa | — | `PausasBecaDto { becaId, estado, pausaVigente: { suspensionId, inicioUtc, fechaVencimiento } \| null, solicitudes: SolicitudPausaDto[] }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula`, `X-Actor-Programas` |
| Formulario «Solicitar pausa» | `POST /api/v1/becas/{becaId}/pausas` | S4 `PausasBecaController.Solicitar` | solo el titular | `SolicitudPausaRequest { motivo: "LICENCIA_MEDICA" \| "RETIRO_TEMPORAL" \| null, duracionMeses: int, explicacion?: string }` | `201 SolicitudPausaRegistradaDto { solicitudId, becaId, estado, motivo, duracionMeses, solicitadaUtc, estadoBeca, version }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula`, `X-Correlation-Id` |
| Bandeja: solicitudes pendientes | `GET /api/v1/becas/pausas/pendientes` | S4 `PausasBecaController.Pendientes` | `COORDINADOR` con programas asignados (otro rol: `403`) | — | `SolicitudPausaPendienteDto[] { solicitudId, becaId, programaId, postulanteId, nombreBecario?, cedula?, motivo, duracionMeses, explicacion, solicitadaUtc }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` |
| Bandeja: becas en pausa | `GET /api/v1/becas/pausas/vigentes` | S4 `PausasBecaController.Vigentes` | igual que la anterior | — | `BecaEnPausaDto[] { becaId, programaId, postulanteId, nombreBecario?, cedula?, suspensionId, inicioUtc, fechaVencimiento }` | igual que la anterior |
| Panel «Resolver solicitud» | `POST /api/v1/becas/{becaId}/pausas/{solicitudId}/resolver` | S4 `PausasBecaController.Resolver` | coordinador del programa de la beca | `{ decision: "APROBAR" \| "RECHAZAR" \| null, justificacion?: string }` | `OperacionBecaConfirmada { id, estado, correlationId, version }` | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas`, `X-Correlation-Id` |
| Panel «Reactivar» | `POST /api/v1/becas/{becaId}/reactivar-tras-pausa` | S4 `PausasBecaController.Reactivar` | coordinador del programa de la beca | `{ verificacion: "FAVORABLE" \| "NO_FAVORABLE" \| null, justificacion?: string }` | `OperacionBecaConfirmada` | igual que la anterior |
| Panel «Reactivar»: información académica | `GET /api/v1/reportes-academicos?becaId={id}` | S5 `ReportesAcademicosController.Listar` | titular, enlace de su universidad o coordinador del programa (otro: `404`) | — | `ReporteAcademicoDto[] { reporteId, becaId, codigoPeriodo, promedio, materiasAprobadas, materiasReprobadas, estadoMatricula, estadoMatriculaClasificado, origen, origenDescripcion, autorId, entregadoUtc, tardio }`, ordenados por entrega | `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas`, `X-Actor-Universidad-Id` |
| Bandeja: nombre del programa | `GET /api/v1/programas` | S2 | cualquier usuario autenticado | — | `ProgramaResumenDto[] { id, nombre, … }` | `X-Actor-Usuario-Id` |
| Formulario: duración máxima informativa | `GET /api/v1/programas/{programaId}` | S2 | cualquier usuario autenticado | — | `ProgramaDetalleDto { condiciones: { duracionMaxPausaMeses } \| null, … }` | `X-Actor-Usuario-Id` |

- **Enrutamiento:**
  - El router del BFF envía `/api/v1/becas` a S4, `/api/v1/reportes-academicos` a S5 y `/api/v1/programas` a S2.
  - YARP tiene `s4-becas` (`/api/v1/becas/{**catch-all}`) y `s5-reportes-academicos` (`/api/v1/reportes-academicos/{**catch-all}`).
  - No se toca ninguno de los dos.
- **Errores** (`application/problem+json` con `detail` literal, `Program.cs` de S4):
  - `422`: motivo, duración mínima, duración máxima, justificación, verificación y decisión.
  - `409`: beca no activa, beca que ya no está activa, solicitud ya resuelta, beca que no está en pausa y concurrencia.
  - `404`: beca o solicitud inexistente.
  - `403`: acceso denegado.
  - `503`: duración máxima no proyectada (D-5).

### D2. El becario: franja, formulario y panel «Pausa»

- **Entrada en `secciones.ts`:** `{ id: "pausa", etiqueta: "Pausa", roles: ["BECARIO", "COORDINADOR"], componente: SeccionPausa }`. Va dentro de la pestaña «Mi beca», después de «Condiciones de permanencia».
- **Acción de la franja:** «Solicitar pausa» es `Boton variante="secundarioSobreColor"`, como en Figma 09.
  - Solo aparece si el rol es `BECARIO`, la sesión es la del titular (el resumen se cargó por su cédula) y la beca está *Activa*.
  - Abre el formulario con `?accion=solicitar-pausa`, para que el enlace se pueda compartir y el botón Atrás lo cierre.
  - La base no define cómo una sección pone una acción en la franja. Se propone un campo opcional `accionFranja` (`etiqueta`, `accion`, `visible(resumen, sesion)`) en la entrada de `secciones.ts`, que `DetalleBeca` pinta en la franja. Lo necesita también «Hacer una consulta» (RF-32). Ver Riesgos.
- **Formulario** (`PanelLateral` de la base: 35 rem a la derecha desde `md`, pantalla completa por debajo; decisión del 20-dic-2026, toda acción con formulario va en este panel):
  - motivo con `CampoSelect`: «Licencia médica» o «Retiro temporal autorizado por la universidad», sin opción por defecto;
  - duración en meses con `Campo type="number"`, `min=1` y paso 1;
  - explicación con `CampoArea`, opcional porque S4 no la exige.

  Encima va la nota «La duración máxima de pausa de tu programa es de N meses.», con N tomado del detalle del programa en S2. Si S2 no responde o el programa no tiene condiciones, la nota no aparece; la regla la aplica S4 de todos modos.

  La única acción primaria es «Enviar solicitud». Cancelar es terciaria.
- **Sin validación de negocio en el cliente:** se envía lo escrito y se muestra el `detail` de S4 tal cual. Así los mensajes y su orden (motivo, beca activa, duración mínima, máxima) salen de un solo lugar, el dominio.
  - Un motivo sin elegir viaja como `null`, para que S4 responda «Selecciona el motivo de la pausa.».
  - Una duración vacía viaja como `0`, para que S4 responda el mensaje de D-3.
  - Ante un error, el formulario sigue abierto con lo escrito.
- **Panel «Pausa»** (`SeccionPanel` + `FilaDato`; no se muestra si la beca no tiene solicitudes ni pausa vigente y está *Activa*):
  - **Pausa vigente:** `Estado` tono `alerta` «En pausa», y «Hasta el {fechaVencimiento}, 23:59» (R20).
  - **Beca no *Activa* y sin pausa vigente:** `Aviso` informativo con «Solo puedes pedir una pausa con una beca activa.» (HU-27.1 FA-2).
  - **Solicitudes**, de la más reciente a la más antigua: motivo, duración, fecha, `Estado` (Pendiente `info`, Aprobada `exito`, Rechazada `neutro`) y, si existe, la justificación.

### D3. El coordinador: bandeja `/pausas` y panel en el detalle de la beca

- **Navegación:** entrada `{ id: "pausas", etiqueta: "Pausas", href: "/pausas", rolesPermitidos: ["COORDINADOR"], rf: "RF-27" }`. Solo el coordinador, porque S4 solo autoriza ese rol (`ExigirProgramasCoordinados`). Cómo opera Dirección sigue abierto en el Anexo B #2.
- **Página de servidor** `app/(app)/pausas/page.tsx`:
  - Valida la sesión; sin sesión, redirige a `/login`.
  - Carga en paralelo pendientes, vigentes y la lista de programas de S2.
  - Si S4 responde `403`, muestra su `detail` sin datos.
  - Si S2 falla, la columna Programa muestra el identificador corto y la bandeja sigue funcionando.
- **`BandejaPausas` (cliente)**, con dos `SeccionPanel` (una superficie por idea), cada una con `TablaResponsive`:
  - **«Solicitudes pendientes»:** columnas Becario (nombre y cédula), Programa, Motivo, Duración, Solicitada y la acción secundaria «Resolver». Ordenadas de la más antigua a la más reciente.
  - **«Becas en pausa»:** columnas Becario, Programa, Inicio, Vence y la acción secundaria «Reactivar».
    - Ordenadas por fecha de vencimiento.
    - La fila que vence hoy (UTC-4) lleva `Estado` tono `alerta` «Vence hoy» (HU-27.2 E8). La calcula `lib/pausas` con la fecha de hoy inyectada, sin `Date.now()` dentro de la lógica.
  - Cada fila enlaza también al detalle `/becas/[id]`.
  - La bandeja no tiene botón primario propio: el único primario está dentro del panel abierto.
- **Panel «Resolver solicitud»** (`PanelLateral` de la base, Figma 28):
  - Muestra el resumen en `FilaDato`: becario, programa, motivo, duración, fecha y explicación.
  - Pide «Aprobar» o «Rechazar» con dos tarjetas seleccionables (`Bloque/Opción de decisión`, radio sin opción por defecto) y la justificación con `CampoArea`. «Cancelar» es terciario.
  - La única primaria es «Registrar decisión». Una decisión sin elegir viaja como `null` (S4 responde «Indica si apruebas o rechazas la solicitud de pausa.»).
  - **Al confirmar:** cierra el panel, muestra la confirmación y recarga las dos listas (`router.refresh()`).
  - **Ante un error:** muestra el `detail` y la solicitud sigue en la lista.
- **Panel «Reactivar»** (`PanelLateral` de la base; sin pantalla propia en Figma, sigue el molde de «Resolver solicitud»):
  1. Al abrirse, trae de S5 los reportes de la beca y muestra el más reciente: periodo, promedio, materias aprobadas y reprobadas, estado de matrícula, origen, fecha de entrega y, si aplica, «Entregado tarde».
     - Si no hay reportes, lo dice («No hay reportes académicos registrados para esta beca.») y deja registrar la verificación: la HU no exige que exista un reporte.
     - Si S5 falla, muestra su `detail` y el botón «Reintentar», y deshabilita «Registrar verificación» hasta que la información cargue. El paso 2 de HU-27.2 manda mostrarla antes de decidir.
  2. Pide «Favorable» o «No favorable» sin opción por defecto y la justificación. La única primaria es «Registrar verificación».
  3. **Al confirmar:**
     - Si S4 devuelve `estado = "Activa"`: «La beca quedó activa.».
     - Si no: «La verificación quedó registrada. La beca sigue suspendida.».
- **Detalle de la beca (coordinador):** el mismo panel «Pausa» lista las solicitudes con «Resolver» en las pendientes. Si hay una pausa vigente, ofrece «Reactivar», que abre los mismos paneles que la bandeja. El becario no ve esas acciones.

### D4. Lógica sin navegador (`lib/pausas/`)

| Archivo | Responsabilidad |
|---|---|
| `etiquetas.ts` | Textos de motivo, estado de solicitud y tono de cada `Estado`. |
| `formularios.ts` | `armarSolicitudPausa`, `armarResolucion` y `armarReactivacion`: del formulario al cuerpo de la petición (vacío → `null` o `0`, recorte de espacios). |
| `vistaBecario.ts` | Decide qué ve el becario a partir del resumen, `PausasBecaDto` y la sesión: si puede solicitar, qué aviso ve, la pausa vigente y las solicitudes ordenadas. |
| `bandeja.ts` | Filas de las dos listas con el nombre del programa, el orden y la marca «Vence hoy» según la fecha de hoy inyectada. |
| `academico.ts` | El reporte más reciente y sus filas. |
| `errores.ts` | `detail` literal; un `403` deja la vista sin datos. |

Los tipos se copian de los DTO reales en `lib/contratos/s4-pausas.ts`, incluido el subconjunto de `ReporteAcademicoDto` de S5 que se usa.

### D5. Textos de interfaz que no fija la HU (propuestos; confirmar en la revisión)

- Etiquetas: «Pausa», «Solicitar pausa», «Enviar solicitud», «Resolver», «Registrar decisión», «Reactivar», «Registrar verificación», «Solicitudes pendientes», «Becas en pausa», «En pausa», «Vence hoy».
- Notas y confirmaciones:
  - «La duración máxima de pausa de tu programa es de N meses.»
  - «Tu solicitud de pausa quedó pendiente. La beca sigue activa hasta que el coordinador la apruebe.»
  - «La decisión quedó registrada.»
  - «La beca quedó activa.»
  - «La verificación quedó registrada. La beca sigue suspendida.»
- Estados vacíos:
  - «No hay solicitudes de pausa pendientes.»
  - «No hay becas en pausa.»
  - «No hay reportes académicos registrados para esta beca.»
- Mientras carga: «Cargando…» en cada panel, con los botones deshabilitados mientras se envía.

Los mensajes de error no se redactan aquí: son el `detail` de S4 y S5. Entre ellos están los literales de la HU y los de D-3, D-5 y D-7 aceptados el 17-dic-2026.

## Pantallas por rol

| Rol | Dónde | Ve | Puede | Único primario |
|---|---|---|---|---|
| Becario titular | `/becas/[id]` («Mi beca») | franja con «Solicitar pausa» si la beca está *Activa*; panel «Pausa» con la pausa vigente, las solicitudes y su justificación; aviso literal si la beca no está *Activa* | abrir el formulario y enviar la solicitud | el de la vista sigue siendo «Solicitar renovación» (otro bloque); dentro del formulario, «Enviar solicitud» |
| Otro becario | `/becas/[id]` ajeno | «La beca no existe.» (base y S4 `404`) | nada | — |
| Coordinador del programa | `/pausas` | pendientes y becas en pausa de sus programas, «Vence hoy» | Resolver y Reactivar | dentro de cada panel: «Registrar decisión» o «Registrar verificación» |
| Coordinador del programa | `/becas/[id]` | panel «Pausa» con solicitudes y pausa vigente | Resolver y Reactivar (mismos paneles) | igual |
| Coordinador de otro programa | `/becas/[id]` ajeno o `/pausas` | lo que la base muestre para la beca ajena; en `/pausas`, solo sus programas | — | — |
| Dirección, Finanzas, enlace, postulante | `/pausas` por dirección directa | acceso denegado de S4, sin datos | — | — |
| Dirección, Finanzas | `/becas/[id]` | la sección «Pausa» no se declara para estos roles (S4 les respondería `403`) | — | — |

## Risks / Trade-offs

- [**`lib/becas/secciones.ts`, `lib/navegacion.ts` y `DetalleBeca` los tocan los 9 bloques**] → una entrada por bloque; los conflictos se resuelven al rebasar sobre `main`.
- [**La base no prevé acciones de franja**] → se propone el campo opcional `accionFranja` (D2). Si la base ya lo resolvió de otro modo al implementarse, este bloque se adapta. Hay que coordinarlo con el bloque de consultas (RF-32), que pone «Hacer una consulta» en la misma franja.
- [**La base podría pintar cada sección como pestaña**] → la pausa no tiene pestaña en Figma 09 y va como panel en «Mi beca». Si hace falta, se pide un campo `pestana` en la entrada de la sección.
- [**Tipos de S5 duplicados con el bloque de reporte académico (RF-24)**] → este bloque define solo el subconjunto que usa, en su propio archivo. Si RF-24 se fusiona antes con `lib/contratos/s5-*.ts`, se importa de ahí.
- [**Duración máxima de S2 y la proyección de S4 pueden diferir un momento**] → la nota es solo informativa y la decide S4.
- [**El detalle del programa de S2 trae más datos (donantes y aportes)**] → se lee en la página de servidor y al navegador solo pasa `duracionMaxPausaMeses`.
- [**Varias solicitudes pendientes de la misma beca (D-2)**] → la bandeja las muestra todas. Al aprobar una, las demás responden con el mensaje de FA-6 y el coordinador las rechaza.
- [**Un 409 por concurrencia al resolver o reactivar**] → se muestra el `detail` y se recargan las listas.

## Huecos del backend

Ninguno impide las pantallas. **No hay tareas de backend en este cambio.** Lo encontrado:

1. **No hay nombre del programa en las listas de pausa:** se resuelve en la interfaz con `GET /api/v1/programas` de S2, que ya existe y lee cualquier usuario autenticado. No hace falta acuerdo con Jesús.
2. **S4 no expone la duración máxima de pausa:** la nota informativa la toma de `GET /api/v1/programas/{id}` de S2 (D2). La regla la aplica S4.
3. **`GET /api/v1/becas/{id}/pausas` con Dirección o Finanzas** responde `403` con el texto «Solo el becario titular puede solicitar la pausa de su beca.», que no corresponde a una consulta.
   - No afecta, porque la sección no se declara para esos roles.
   - Si en el futuro se abre a ellos (Anexo B #2), corregir el mensaje en `ConsultarPausasBecaHandler` (S4, Sebas).
4. **Pausas ya cerradas:** `SolicitudPausaDto` no lleva la fecha de vencimiento ni el desenlace (reactivada o vencida) de las pausas cerradas. Basta con el estado de la beca y con la línea de tiempo (RF-28), que ya distingue esas fases. No se pide nada.
5. **Verificar en el recorrido manual** que YARP enruta `/api/v1/reportes-academicos?becaId=` (ruta sin segmento extra) con `s5-reportes-academicos`. Si no lo hace, es un ajuste de una línea en `gateway/Ascenso.Gateway/appsettings.json`, que se acuerda con el equipo.
6. **Dependencias de la base:** el resumen `GET /api/v1/becas/{becaId}` debe incluir `programaId` y el estado, y la sesión debe llevar `X-Actor-Cedula` y `X-Actor-Programas`. Sin ellos, S4 responde `403` o `404` y la sección muestra ese `detail`.

## Open Questions

- **Anexo B #12** (HU-27.1, HU-27.2): ¿los desembolsos con fecha durante la pausa se pagan al reactivar? Hoy siguen *Aplazado*. Esta interfaz no los muestra (Non-Goals), y el bloque de desembolsos debe mostrar «Aplazado» sin prometer el pago.
- **Anexo B, HU-11.2** (duración máxima de pausa): ¿qué significan el `0` o «sin límite»? La nota informativa muestra el número tal cual. Con `0`, S4 responde el mensaje de FA-1 con «(0 meses)» (D-4); la interfaz no oculta la acción por eso.
- **Anexo B, HU-27.2:** ¿hay reactivación para becas *Suspendida* por otro motivo? Este flujo no las ofrece (FA-3).
- **Anexo B, HU-21.2 #3 y HU-26.2:** la beca *Inactiva* por pausa vencida vuelve a *Activa* cuando el becario sube los datos que faltan y lo decide el coordinador, pero el mecanismo no es de esta HU. La interfaz solo muestra el estado *Inactiva*.
- **Anexo B #18c** (aplicado a la pausa): ¿se avisa también al becario cuando vence la pausa? Lo resuelve S6 (RF-29). La interfaz no agrega aviso propio.
- **Anexo B #2** (permisos por rol): Dirección y Finanzas no ven la pausa porque S4 no las autoriza; se revisa cuando el cliente responda.
