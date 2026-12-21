# Tasks — `mostrar-renovacion` (RF-26 · HU-26.1 y HU-26.2 · frontend)

> **Requisito previo: `preparar-base-frontend-becas`** fusionado en `main`. De ahí salen la sesión con `X-Actor-Cedula` y `X-Actor-Programas`, `/becas/[id]` con `secciones.ts` y `DetalleBeca`, el resumen `GET /api/v1/becas/{becaId}`, los tokens `rem`, `TablaResponsive`, `CampoArea` y `CampoFecha`. Rebasar `feat/mostrar-renovacion` sobre `main` antes de empezar.

## 1. Contratos y navegación

- [x] 1.1 Crear `frontend/src/lib/contratos/s4-renovacion.ts` con los tipos copiados de los DTO de S4 (design §2): `VentanaRenovacionDto`, `SolicitudRenovacionDto`, `RenovacionBecaDto`, `SolicitudRenovacionResumenDto`, `ListaSolicitudesRenovacionDto`, `UltimaEvaluacionDto`, `SolicitudRenovacionDetalleDto`, `ResolucionRenovacionDto`, `BecaSinSolicitudDto`, `BecasSinSolicitudDto`, `ExcepcionRenovacionDto` y los cuerpos de las peticiones. Verificación: `npm run typecheck` en verde.
- [x] 1.2 Agregar la entrada `renovaciones` («Renovaciones», `/renovaciones`, `rolesPermitidos: ["COORDINADOR"]`, `rf: "RF-26"`) en `lib/navegacion.ts` y la sección `renovacion` («Renovación», roles `BECARIO` y `COORDINADOR`) en `lib/becas/secciones.ts`, en el orden de Figma 09. Verificación: pruebas de navegación y de secciones. Un `BECARIO`, `DIRECCION` o `FINANZAS` no ve «Renovaciones»; `DIRECCION` y `FINANZAS` no ven la sección «Renovación» (HU-26.2 Escenario 9).
- [x] 1.3 Agregar a `lib/bff/router.test.ts` un caso que fije que `/api/v1/becas/renovaciones/solicitudes` y `/api/v1/becas/{id}/renovacion` resuelven a S4, no al prefijo `/api/v1/renovaciones` de S5 (design §2). Verificación: `npm test`.

## 2. Lógica en `lib/renovacion/` (Vitest, sin navegador)

- [x] 2.1 `fechas.ts`: formatear `DateOnly` («15 dic 2026» y «15 dic 2026, 23:59») sin pasar por la zona horaria del dispositivo, y formatear instantes en UTC-4 (design §4). Verificación: prueba «Dispositivo en otra zona horaria», con el mismo resultado con `TZ=UTC`, `America/Caracas` y `Asia/Tokyo`.

  Al rebasar sobre la base nueva, `fechas.ts` se borró: se usan `formatearFechaCorta` y `formatearFechaHora` de `lib/formato.ts` (con su prueba de zonas horarias) y `formatearCierre` en `vistaRenovacion.ts` agrega «, 23:59».
- [x] 2.2 `vistaRenovacion.ts`: de `RenovacionBecaDto` y el rol a un estado de vista (con solicitud, sin ventana, beca no activa, ventana no abierta, puede solicitar) y a `mostrarAviso`, en el orden del dominio (design §3). Verificación: una prueba por escenario:
  - HU-26.1 E3: sin ventana, mensaje de S4.
  - HU-26.1 E4: puede solicitar y hay aviso.
  - HU-26.1 E5 y E8: literal «La ventana de renovación para 2027-1 no está abierta.».
  - HU-26.1 E6: literal «Solo puedes solicitar la renovación con una beca activa.».
  - HU-26.2 E11: beca *Inactiva*, sin acción.
  - Ningún caso de coordinador ofrece «Solicitar renovación».
- [x] 2.3 `operacion.ts`: `operationId` por intento, reutilizado tras un fallo de red o un `503` y renovado tras el éxito; interpretación del `ProblemDetails` (el `detail` tal cual; `403` y `404` sin datos; `ventanaExistente` del `409`). Verificación: pruebas del reintento con el mismo `operationId`, de HU-26.1 E10 (se devuelve la ventana existente) y del `403` sin datos.
- [x] 2.4 `solicitudes.ts`: filas y tarjetas de `TablaResponsive` (becario, programa con nombre de S2, periodo, monto con `formatearMoneda`, fecha, evaluación y estado), filtros por programa y estado, y mensajes de vacío (design §6). Verificación: pruebas de las columnas, del filtro por estado (`PENDIENTE` por defecto) y del coordinador sin programas (sin filas y con su mensaje).
- [x] 2.5 `resolucion.ts`: armado de aprobar, rechazar y registrar la excepción (`justificacion`, `operationId`); etiquetas de la evaluación (Cumple, No cumple, Sin evaluación) y notas del compromiso según `excedeDuracionOriginal`. Verificación:
  - HU-26.2 E1: «Cumple», que habilita «Aprobar renovación».
  - HU-26.2 E2: el `detail` «El becario no tiene una evaluación de cumplimiento favorable.» se muestra tal cual.
  - HU-26.2 E12: «Justifica la excepción.».
  - HU-26.2 E13: estado «Rechazada».
- [x] 2.6 `becasSinSolicitud.ts`: filas con la acción «Registrar excepción» solo en las `Activa` sin excepción; nota del cierre mientras la ventana no cerró; el `mensaje` de S4 si no hay filas (design §7). Verificación:
  - HU-26.2 E4: fila *Inactiva* sin acción.
  - HU-26.2 E5: fila «Con excepción».
  - HU-26.2 E6: literal «Todas las becas activas del programa solicitaron la renovación.».

## 3. Componentes y páginas

- [ ] 3.1 `components/renovacion/AvisoRenovacion.tsx` (Figma 09, `26:642`): un `Aviso` a todo el ancho con icono de reloj y el texto de Figma armado con las fechas de 2.1, y el único botón primario «Solicitar renovación». Solicita con `POST /api/v1/becas/{id}/renovaciones` y recarga la vista. Se monta con una línea en `DetalleBeca`, o en el hueco de avisos si la base lo ofrece (design §9). Verificación: `npm run build`, y capturas a 360 px y 1440 px contra Figma 09.

  Implementado en `components/renovacion/AvisoRenovacion.tsx`, montado con el hueco `aviso` de su entrada en `secciones.tsx` (sin tocar `DetalleBeca`), con `AvisoFranja` en tono `info`. Comparado con Figma 09 (`26:731`) con `get_design_context`. `npm run build` en verde; **faltan las capturas** (tarea 6.1).

- [ ] 3.2 `components/becas/secciones/Renovacion.tsx`: ventana con su estado, solicitud o motivo (design §3), «Solicitar renovación» para el becario y «Revisar solicitud» para el coordinador cuando hay una pendiente. Verificación: `npm run build` y recorrido de HU-26.1 E3, E4, E5 y E6 (tarea 6.1).

  Implementado en `components/becas/secciones/RenovacionSeccion.tsx`. Con la ventana abierta, el botón vive solo en el aviso (un primario por vista). `npm run build` en verde; **falta el recorrido** (tarea 6.1).

- [ ] 3.3 `app/(app)/renovaciones/page.tsx` (servidor: sesión, programas de S2 y primera carga de solicitudes) y `components/renovacion/SolicitudesRenovacionVista.tsx` (cliente: filtros y `TablaResponsive` con «Revisar»). Enlace secundario a «Ventanas de renovación». Verificación: `npm run build` y recorrido de HU-26.2 E9 con una coordinadora de otro programa.

  Implementado con `components/renovacion/FiltrosSolicitudes.tsx` (cliente) en lugar de `SolicitudesRenovacionVista.tsx`: los filtros quedan en la dirección y la tabla la pinta el servidor. Comparado con Figma 26 (`78:807`) con `get_design_context`. `npm run build` en verde; **falta el recorrido** (tarea 6.1).

- [ ] 3.4 `app/(app)/renovaciones/[becaId]/[solicitudId]/page.tsx` y `components/renovacion/ResolverRenovacionVista.tsx`:
  - resumen de la base y detalle de la solicitud;
  - presupuesto de S2, degradado si falla;
  - `CampoArea` de justificación;
  - «Aprobar renovación» como botón primario y «Rechazar» como secundario;
  - recarga tras decidir.

  Verificación: `npm run build` y recorrido de HU-26.2 E1, E2, E8 y E13.

  Implementado (`ResolverRenovacionVista` recarga con `router.refresh()`). Comparado con Figma 27 (`78:808`) con `get_design_context`. `npm run build` en verde; **falta el recorrido** (tarea 6.1).

- [ ] 3.5 `app/(app)/renovaciones/ventanas/page.tsx` y `components/renovacion/VentanasRenovacionVista.tsx`:
  - selectores de programa (los asignados) y periodo (S2);
  - consulta de la ventana; si no existe (`404`), formulario con `CampoFecha` y «Guardar ventana»;
  - debajo, las becas sin solicitud con `PanelLateral` y `CampoArea` para «Registrar excepción» (antes `Modal`; toda acción con formulario va en el panel).

  Verificación: `npm run build` y recorrido de HU-26.1 E1, E2 y E10 y HU-26.2 E5, E6, E12 y E14.

  Implementado en `components/renovacion/VentanasRenovacionVista.tsx`. `npm run build` en verde; **falta el recorrido** (tarea 6.1).

- [x] 3.6 Comprobar las unidades: ningún `[Npx]` mayor de 2 en los archivos nuevos. Verificación: `unidades.test.ts` de la base en verde.

## 4. Backend mínimo

- [ ] 4.1 Ninguna tarea: design.md «Huecos del backend» no encontró rutas faltantes en S4 ni en S2. Si la revisión pide el listado de ventanas por programa (H1), se planifica en otro cambio. Verificación: revisión del PR.

## 5. Integración con el equipo

- [x] 5.1 En `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`, agregar una subsección «Frontend de RF-26» con:
  - las 10 rutas de S4 que usa la pantalla;
  - el uso de lectura de `GET /api/v1/periodos`, `/api/v1/programas` y `/api/v1/programas/{id}/presupuesto` de S2 (Jesús, sin cambios);
  - el recordatorio de que el prefijo `/api/v1/renovaciones` del BFF y de YARP apunta a S5 y no se usa (acuerdo 6);
  - las observaciones H1 a H3.

  Verificación: revisión del diff.

## 6. Recorrido manual

- [ ] 6.1 Con `deploy/docker-compose.yml`, S1, S2, S4 y el frontend en marcha:
  - **Como becario:** sin ventana; con ventana próxima, abierta (aviso y solicitud) y cerrada; con beca suspendida.
  - **Como coordinador:**
    - definir la ventana, con fechas incoherentes y con la ventana ya definida;
    - revisar, aprobar y rechazar;
    - registrar la excepción con y sin justificación.
  - **Como coordinadora de otro programa:** comprobar el acceso denegado.

  Capturas a 360 px y a 1440 px, y con letra de 24 px, comparadas con Figma 09 (`26:642`), 26 (`78:807`) y 27 (`78:808`). Verificación: capturas en la carpeta local `Evidencias/` para el PR.

## 7. Verificación

- [x] 7.1 `npm run lint`, `npm run typecheck`, `npm test` y `npm run build` en `frontend/`, y `openspec validate mostrar-renovacion --strict` y `openspec validate --all --strict`. Verificación: salida de los comandos en verde.

## Workflow follow-up

- Archivar este cambio en su propio PR, antes de fusionarlo, después de `preparar-base-frontend-becas`.

## Estado al archivar (20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR, con tareas sin marcar. Las que quedan abiertas arriba siguen abiertas; ninguna se marcó sin su verificación.
- Las verificaciones que piden captura de la pantalla tienen evidencia con datos de prueba sembrados en S2, S4, S5 y S6, a 360 y 1440 px, en `Evidencias/mostrar-renovacion/`. Esas pantallas se compararon con su marco de Figma.
- Los recorridos interactivos (abrir paneles, enviar formularios, confirmar con código) no se ejecutaron: quedan para la revisión del PR.
- La integración local de la base con los 9 bloques pasó `dotnet test Ascenso.sln` (1549 pruebas), el frontend (385 pruebas, lint, tipos y compilación) y `openspec validate --all --strict`.
