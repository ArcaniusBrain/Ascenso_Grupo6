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

- [x] 3.1 `components/renovacion/AvisoRenovacion.tsx` (Figma 09, `26:642`): un `Aviso` a todo el ancho con icono de reloj y el texto de Figma armado con las fechas de 2.1, y el único botón primario «Solicitar renovación». Solicita con `POST /api/v1/becas/{id}/renovaciones` y recarga la vista. Se monta con una línea en `DetalleBeca`, o en el hueco de avisos si la base lo ofrece (design §9). Verificación: `npm run build`, y capturas a 360 px y 1440 px contra Figma 09.

  Implementado en `components/renovacion/AvisoRenovacion.tsx`, montado con el hueco `aviso` de su entrada en `secciones.tsx` (sin tocar `DetalleBeca`), con `AvisoFranja` en tono `info`. Comparado con Figma 09 (`26:731`) con `get_design_context`. `npm run build` en verde.

  Verificado el 20-dic-2026: capturas a 1440 y 360 px y con letra de 24 px del aviso con la ventana abierta («La ventana de renovación está abierta hasta el 15 ene 2027, 23:59…») y su único primario, y de la solicitud de María desde el aviso, que recarga la vista y queda pendiente para 2027-1 (`Evidencias/mostrar-renovacion/Becaria Maria 50 …`, `Evidencias/mostrar-renovacion/Becaria Maria 51 …`; comparadas con Figma 09 al archivar en `Becaria 09 Aviso de renovacion`).

- [x] 3.2 `components/becas/secciones/Renovacion.tsx`: ventana con su estado, solicitud o motivo (design §3), «Solicitar renovación» para el becario y «Revisar solicitud» para el coordinador cuando hay una pendiente. Verificación: `npm run build` y recorrido de HU-26.1 E3, E4, E5 y E6 (tarea 6.1).

  Implementado en `components/becas/secciones/RenovacionSeccion.tsx`. Con la ventana abierta, el botón vive solo en el aviso (un primario por vista). `npm run build` en verde.

  Recorrido del 20-dic-2026 en `Evidencias/mostrar-renovacion/`: E4, solicitud dentro de la ventana, pendiente para 2027-1 (`Becaria Maria 51 …`, `Becaria Maria 52 …`); E6, beca suspendida: «Solo puedes solicitar la renovación con una beca activa.» y sin el botón (`Becario Pedro 56 …`); además, la solicitud rechazada de Gabriela (`Becaria Gabriela 57 …`) y la aprobada de José (`Becario Jose 54 …`). Segunda ronda del 20-dic-2026, con «Becas Salud» (programa nuevo creado por la API de S2) y la segunda beca de María en ese programa, en `Evidencias/mostrar-renovacion/ronda2/`: E3, sin ventana: «Aún no hay una ventana de renovación definida para tu programa.» (`Becaria Maria 63 Becas Salud sin ventana de renovacion E3 1440.png`, `… 360.png` y `… 1440-letra24.png`); E5, ventana cerrada (2026-2, del 01 al 15 dic 2026): «La ventana de renovación para 2026-2 no está abierta.», estado «Cerrada» y sin el botón (`Becaria Maria 68 Renovacion de Becas Salud con ventana cerrada …`); y la ventana próxima (2027-1, del 05 al 20 ene 2027): «La ventana de renovación para 2027-1 no está abierta.», estado «Próxima»; S4 rechaza la solicitud por la API con el mismo literal (422 `VENTANA_NO_ABIERTA`, `Becaria Maria 74 Renovacion de Becas Salud con ventana proxima …`). La ventana cerrada es la de 2026-2 porque cada programa admite una ventana por periodo y la de 2027-1 se usó para la próxima.

- [x] 3.3 `app/(app)/renovaciones/page.tsx` (servidor: sesión, programas de S2 y primera carga de solicitudes) y `components/renovacion/SolicitudesRenovacionVista.tsx` (cliente: filtros y `TablaResponsive` con «Revisar»). Enlace secundario a «Ventanas de renovación». Verificación: `npm run build` y recorrido de HU-26.2 E9 con una coordinadora de otro programa.

  Implementado con `components/renovacion/FiltrosSolicitudes.tsx` (cliente) en lugar de `SolicitudesRenovacionVista.tsx`: los filtros quedan en la dirección y la tabla la pinta el servidor. Comparado con Figma 26 (`78:807`) con `get_design_context`. `npm run build` en verde.

  Recorrido del 20-dic-2026: la bandeja con filtros, evaluación de cada solicitud y «Revisar», y su estado tras decidir (`Evidencias/mostrar-renovacion/Coordinadora 30 …`, `Coordinadora 37 Bandeja tras decidir`, `Coordinadora 47 …`). HU-26.2 E9, segunda ronda del 20-dic-2026, con Sofía, coordinadora de «Becas Salud» creada por la API de S1: su bandeja dice «No hay solicitudes de renovación pendientes en tus programas.» y no muestra la solicitud pendiente de María en «Becas Ingeniería»; por dirección directa, esa solicitud muestra «La beca no existe.», y aprobarla por la API responde 403 «Solo el coordinador del programa de esta beca puede gestionarla.» (`Evidencias/mostrar-renovacion/ronda2/Coordinadora Salud 60 Solicitudes sin las de Becas Ingenieria E9 …`, `Coordinadora Salud 61 Solicitud de Maria en Becas Ingenieria E9 …`).

- [x] 3.4 `app/(app)/renovaciones/[becaId]/[solicitudId]/page.tsx` y `components/renovacion/ResolverRenovacionVista.tsx`:
  - resumen de la base y detalle de la solicitud;
  - presupuesto de S2, degradado si falla;
  - `CampoArea` de justificación;
  - «Aprobar renovación» como botón primario y «Rechazar» como secundario;
  - recarga tras decidir.

  Verificación: `npm run build` y recorrido de HU-26.2 E1, E2, E8 y E13.

  Implementado (`ResolverRenovacionVista` recarga con `router.refresh()`). Comparado con Figma 27 (`78:808`) con `get_design_context`. `npm run build` en verde.

  Recorrido del 20-dic-2026 en `Evidencias/mostrar-renovacion/`:
  - E2: Gabriela, con «No cumple» de 2026-2, no se aprueba: «El becario no tiene una evaluación de cumplimiento favorable.» (`Coordinadora 31 …`, `Coordinadora 33 …`); sin justificación, «La justificación es obligatoria y debe tener al menos 3 caracteres.» (`Coordinadora 32 …`);
  - E13: Gabriela rechazada con «El becario concluye su carrera en 2026-2» y la beca sigue *Activa* (`Coordinadora 34 …`);
  - E1: José aprobado con «Cumple condiciones y hay fondos», la solicitud *Aprobada* y la beca *Renovada* (`Coordinadora 35 Solicitud de Jose con evaluacion Cumple`, `Coordinadora 36 Renovacion de Jose aprobada …`, `Becario Jose 53 …`). La siembra lo dejó sin evaluación de cumplimiento y el primer intento dio el mismo mensaje de E2 (`Coordinadora 36a …`); se evaluó su reporte de 2026-2 (promedio 15,20, inscrito) desde «Permanencia» y se aprobó (`Coordinadora 38 …`, `Coordinadora 39 …`).
  - E8, segunda ronda del 20-dic-2026: con la solicitud de María para 2027-1 pendiente (`Evidencias/mostrar-renovacion/ronda2/Coordinadora 80 Solicitud de Maria pendiente con la beca Activa 1440.png`, ya con el ajuste de las cifras), la coordinadora revocó su beca de «Becas Ingeniería» con motivo, incumplimiento grave y código de un solo uso (`Coordinadora 81 …`, `Coordinadora 82 Beca de Maria revocada 1440.png`). Al aprobar la solicitud, S4 responde 409 «La beca ya no está activa; no se puede renovar.» y la vista lo muestra tal cual (`Coordinadora 83 Solicitud pendiente de una beca revocada E8 …`, `Coordinadora 84 Aprobar renovacion de beca revocada E8 1440.png` y `… 360.png`).

- [x] 3.5 `app/(app)/renovaciones/ventanas/page.tsx` y `components/renovacion/VentanasRenovacionVista.tsx`:
  - selectores de programa (los asignados) y periodo (S2);
  - consulta de la ventana; si no existe (`404`), formulario con `CampoFecha` y «Guardar ventana»;
  - debajo, las becas sin solicitud con `PanelLateral` y `CampoArea` para «Registrar excepción» (antes `Modal`; toda acción con formulario va en el panel).

  Verificación: `npm run build` y recorrido de HU-26.1 E1, E2 y E10 y HU-26.2 E5, E6, E12 y E14.

  Implementado en `components/renovacion/VentanasRenovacionVista.tsx`. `npm run build` en verde.

  Recorrido del 20-dic-2026 en `Evidencias/mostrar-renovacion/`: E10, ventana ya definida para 2027-1 en vez del formulario (`Coordinadora 40 …`); E2, fechas incoherentes en 2026-2: «La fecha de cierre debe ser posterior a la de apertura.» y no se guarda (`Coordinadora 44 …` a `Coordinadora 46 …`); E12, excepción sin justificación: «Justifica la excepción.» (`Coordinadora 42 …`); E5, excepción de Pedro con su justificación: *Activa* y «Con excepción» (`Coordinadora 41 …`, `Coordinadora 43 …`). Segunda ronda del 20-dic-2026, con «Becas Salud» y su coordinadora Sofía, en `Evidencias/mostrar-renovacion/ronda2/`:
  - E1, ventana nueva: Sofía guardó la de 2026-2 (01 al 15 dic 2026, «Cerrada») y la de 2027-1 (05 al 20 ene 2027, «Próxima»); S4 respondió 201 y la vista muestra cada ventana en lugar del formulario (`Coordinadora Salud 64 …` a `Coordinadora Salud 67 …` y `Coordinadora Salud 70 …` a `Coordinadora Salud 73 …`, a 1440, 360 y 24 px). La ventana de «Becas Ingeniería» para 2027-1 sigue igual (abierta del 15 dic 2026 al 15 ene 2027). Ninguna de las dos inactiva becas: la beca de María en «Becas Salud» ya tiene el tramo de 2026-2 y la ventana de 2027-1 aún no cierra.
  - E6, sin casos pendientes: con la ventana de 2026-2 cerrada, «Becas sin solicitud» muestra «Todas las becas activas del programa solicitaron la renovación.» (`Coordinadora Salud 66 Ventana 2026-2 guardada E1 1440.png`, `Coordinadora Salud 67 …`). Lo que deja la lista vacía es que la única beca activa del programa ya tiene su tramo de 2026-2; S4 la trata como un caso resuelto.
  - E14: Sofía, por dirección directa, pide la ventana de «Becas Ingeniería»; la vista solo ofrece su programa («Becas Salud») y S4 responde 403 «No tienes permiso para gestionar este programa.» a la ventana y a las becas sin solicitud de «Becas Ingeniería» (`Coordinadora Salud 62 Ventanas pidiendo Becas Ingenieria E14 …`).

- [x] 3.6 Comprobar las unidades: ningún `[Npx]` mayor de 2 en los archivos nuevos. Verificación: `unidades.test.ts` de la base en verde.

## 4. Backend mínimo

- [x] 4.1 Ninguna tarea: design.md «Huecos del backend» no encontró rutas faltantes en S4 ni en S2. Si la revisión pide el listado de ventanas por programa (H1), se planifica en otro cambio. Verificación: revisión del PR.
  - Verificado el 20-dic-2026: el recorrido usó las rutas de S4 y S2 de la pantalla sin encontrar ninguna faltante. El único bloqueo, la aprobación de José, venía de la siembra (sin evaluación de cumplimiento), no de una ruta.

## 5. Integración con el equipo

- [x] 5.1 En `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`, agregar una subsección «Frontend de RF-26» con:
  - las 10 rutas de S4 que usa la pantalla;
  - el uso de lectura de `GET /api/v1/periodos`, `/api/v1/programas` y `/api/v1/programas/{id}/presupuesto` de S2 (Jesús, sin cambios);
  - el recordatorio de que el prefijo `/api/v1/renovaciones` del BFF y de YARP apunta a S5 y no se usa (acuerdo 6);
  - las observaciones H1 a H3.

  Verificación: revisión del diff.

## 6. Recorrido manual

- [x] 6.1 Con `deploy/docker-compose.yml`, S1, S2, S4 y el frontend en marcha:
  - **Como becario:** sin ventana; con ventana próxima, abierta (aviso y solicitud) y cerrada; con beca suspendida.
  - **Como coordinador:**
    - definir la ventana, con fechas incoherentes y con la ventana ya definida;
    - revisar, aprobar y rechazar;
    - registrar la excepción con y sin justificación.
  - **Como coordinadora de otro programa:** comprobar el acceso denegado.

  Capturas a 360 px y a 1440 px, y con letra de 24 px, comparadas con Figma 09 (`26:642`), 26 (`78:807`) y 27 (`78:808`). Verificación: capturas en la carpeta local `Evidencias/` para el PR.

  Recorrido del 20-dic-2026 con los contenedores `ascenso-*`, S1 a S6 locales y el frontend, a 1440 y 360 px y con letra de 24 px, en `Evidencias/mostrar-renovacion/` (detalle en 3.1 a 3.5):
  - hecho: becario con la ventana abierta (aviso y solicitud) y con beca suspendida; coordinador con fechas incoherentes y con la ventana ya definida, revisar, aprobar y rechazar, y la excepción con y sin justificación;
  - segunda ronda del 20-dic-2026, en `Evidencias/mostrar-renovacion/ronda2/`: becario sin ventana, con ventana próxima y con ventana cerrada (ver 3.2); definir una ventana nueva (ver 3.5, E1); coordinadora de otro programa con el acceso denegado (ver 3.3 y 3.5, E9 y E14); beca revocada con la solicitud pendiente (ver 3.4, E8).
  - Las capturas de «Resolver renovación» a 1440 px con la solicitud ya decidida (`Coordinadora 34 …`, `Coordinadora 36 Renovacion de Jose aprobada …`) se repitieron después de quitar el `md:pb-12` de las cifras; las del estado pendiente (`Coordinadora 31 …` a `Coordinadora 33 …`, `Coordinadora 35 …`) son anteriores a ese ajuste y muestran 96 px bajo las cifras en lugar de 48. El estado pendiente con el ajuste está en `ronda2/Coordinadora 80 Solicitud de Maria pendiente con la beca Activa 1440.png`.

## 7. Verificación

- [x] 7.1 `npm run lint`, `npm run typecheck`, `npm test` y `npm run build` en `frontend/`, y `openspec validate mostrar-renovacion --strict` y `openspec validate --all --strict`. Verificación: salida de los comandos en verde.

## Workflow follow-up

- Archivar este cambio en su propio PR, antes de fusionarlo, después de `preparar-base-frontend-becas`.

## Estado al archivar (actualizado el 20-dic-2026, segunda ronda)

- Archivado a pedido de Sebas, en el mismo PR. Los recorridos se hicieron el 20-dic-2026; las capturas están en `Evidencias/mostrar-renovacion/` y las de la segunda ronda, con el programa «Becas Salud» y su coordinadora, en `Evidencias/mostrar-renovacion/ronda2/`.
- Todas las tareas quedaron verificadas.
