# Tasks — `mostrar-pausa` (RF-27 · HU-27.1, HU-27.2 · frontend)

> **Requisito previo: `preparar-base-frontend-becas`** implementado y fusionado. Esta rama se rebasa sobre `main` antes de empezar: usa los tokens en `rem`, `TablaResponsive`, `CampoArea`, la sesión con `X-Actor-Cedula` y `X-Actor-Programas`, `/becas/[id]` con `DetalleBeca` y `lib/becas/secciones.ts`, y el resumen `GET /api/v1/becas/{becaId}`.

## 1. Contratos y navegación

- [x] 1.1 Crear `frontend/src/lib/contratos/s4-pausas.ts` con los tipos del inventario (design D1), copiados de los DTO reales de `PausasBecaController` y de `ReporteAcademicoDto` de S5: `SolicitudPausaRequest`, `SolicitudPausaRegistrada`, `SolicitudPausa`, `PausasBeca`, `SolicitudPausaPendiente`, `BecaEnPausa`, `ResolverSolicitudPausaRequest`, `ReactivarTrasPausaRequest`, `OperacionBecaConfirmada` y `ReporteAcademico`. Verificación: `npm run typecheck` en verde.
- [x] 1.2 Agregar la entrada `pausas` («Pausas», `/pausas`, `rolesPermitidos: ["COORDINADOR"]`, `rf: "RF-27"`) en `lib/navegacion.ts`. Verificación: prueba de navegación: el `COORDINADOR` ve la entrada y `BECARIO`, `DIRECCION` y `FINANZAS` no (spec «Un becario no encuentra la sección»).
- [x] 1.3 Agregar la entrada `pausa` en `lib/becas/secciones.ts` (roles `BECARIO` y `COORDINADOR`, en «Mi beca»), con la acción de franja «Solicitar pausa» (design D2). Si la base no tiene `accionFranja`, agregar el campo opcional y pintarlo en `DetalleBeca`. Verificación: prueba de las secciones por rol: la sección no se declara para `DIRECCION` ni `FINANZAS`, y la acción de franja solo es visible para el becario con la beca *Activa*.
  - Hecho: `accionFranja` ya existía en la base (`lib/becas/secciones.tsx`, `DetalleBeca` la pinta); no se volvió a crear. Prueba: `lib/pausas/secciones-pausa.test.ts` y `puedeSolicitarPausa` en `lib/pausas/pausas.test.ts`.
- [x] 1.4 Casos nuevos en `router.test.ts`: `/api/v1/becas/pausas/pendientes` y `/api/v1/becas/{id}/reactivar-tras-pausa` resuelven a S4, y `/api/v1/reportes-academicos?becaId=` a S5, con la query intacta. Verificación: `npm test`.

## 2. Lógica en `lib/pausas/` con pruebas Vitest

- [x] 2.1 `etiquetas.ts` y `formularios.ts` (design D4). Verificación, pruebas nombradas por escenario:
  - HU-27.1 E9: un motivo vacío viaja como `null`.
  - D-3: una duración vacía viaja como `0`.
  - HU-27.1 E10 y HU-27.2 E2: una decisión o verificación sin elegir viaja como `null`.
  - Recorte de espacios en explicación y justificación.
- [x] 2.2 `vistaBecario.ts`. Verificación, pruebas nombradas:
  - HU-27.1 E1 y E7: beca *Activa* → puede solicitar; una solicitud pendiente se muestra como pendiente.
  - HU-27.1 E3 y E8: beca *Suspendida* (por otro motivo o por pausa) → no puede solicitar y ve «Solo puedes pedir una pausa con una beca activa.»; con pausa vigente, ve la fecha de vencimiento.
  - HU-27.1 E4 y E6: la solicitud aprobada o rechazada muestra su justificación.
  - Beca *Activa* sin solicitudes → el panel no se muestra.
- [x] 2.3 `bandeja.ts`. Verificación, pruebas nombradas:
  - Filas con el nombre del programa y, si S2 falló, con el identificador corto.
  - Orden de pendientes (de la más antigua a la más reciente) y de becas en pausa (por vencimiento).
  - HU-27.2 E8: «Vence hoy» solo cuando la fecha de vencimiento es hoy en UTC-4, con reloj inyectado. Se prueban los bordes de las 23:59 y las 00:00 UTC-4.
  - HU-27.2 E4, E5 y E7: la lista refleja tal cual lo que devuelve S4, sin agregar becas.
- [x] 2.4 `academico.ts` y `errores.ts`. Verificación, pruebas nombradas:
  - HU-27.2 E1: elige el reporte más reciente por fecha de entrega.
  - Lista vacía → estado vacío.
  - Los `detail` de S4 se devuelven tal cual: HU-27.1 E2 «La pausa no puede superar la duración máxima del programa (4 meses).», E10 «Justifica la decisión sobre la pausa.», E11 «La beca ya no está activa. No se puede aplicar la pausa.» y HU-27.2 E2 «Debes verificar el estatus académico antes de reactivar.».
  - Un `403` deja la vista sin datos.

## 3. Componentes y páginas

- [x] 3.1 `components/becas/secciones/SeccionPausa.tsx`:
  - parte de servidor: carga `GET /pausas` y, para el becario, la duración máxima de S2, y pasa al cliente solo `duracionMaxPausaMeses`;
  - paneles de cliente `PanelPausaBecario` y `PanelPausaCoordinador`;
  - formulario `FormularioSolicitudPausa` en el `PanelLateral` de la base, abierto con `?accion=solicitar-pausa` (design D2).

  Verificación: `npm run build` en verde y recorrido 6.1.
  - `npm run build` en verde. El recorrido se verifica en 6.1. La parte de servidor de la acción de franja es `accionSolicitarPausa` (mismo archivo); el formulario vive en `components/pausas/FormularioSolicitudPausa.tsx` y se abre en el `PanelLateral` de la base (`components/ui/PanelLateral.tsx`, molde de Figma 10; el panel propio del bloque se borró al rebasar sobre la base del 20-dic-2026).
- [x] 3.2 `components/pausas/PanelResolverPausa.tsx` y `components/pausas/PanelReactivarPausa.tsx` (design D3): un solo primario por panel, opciones sin valor por defecto, `detail` literal y recarga al confirmar. El panel de reactivación trae los reportes de S5, con «Reintentar» si falla. Verificación: `npm run build` y recorrido 6.2.
  - `npm run build` en verde. El recorrido se verifica en 6.2.
- [x] 3.3 `app/(app)/pausas/page.tsx` y `components/pausas/BandejaPausas.tsx`:
  - dos `SeccionPanel` con `TablaResponsive`;
  - estados vacíos, carga y `403` sin datos;
  - enlace de cada fila al detalle de la beca.

  Verificación: `npm run build` y recorrido 6.2 y 6.3.
  - `npm run build` en verde. El recorrido se verifica en 6.2 y 6.3.
- [x] 3.4 Revisar contra Figma: franja de 09 (`26:642`) con «Solicitar pausa» secundario sobre color y un solo primario en la vista; bandeja según 07 (`16:268`) y 08 (`26:507`); sin `[Npx]` mayores de 2 px. Verificación: `unidades.test.ts` en verde y capturas para el PR.
  - Comparado con `get_design_context` contra 09 (`26:642`) y contra la pantalla propia del bloque, 28 «Coordinador — Pausas» (`78:809`), que reemplaza a 07 y 08 como referencia de la bandeja y del panel «Resolver solicitud» (componentes `78:835`, `78:847` y `78:872`). `unidades.test.ts` en verde. Las capturas de la plataforma para el PR quedan en el recorrido de Sebas (6.1 a 6.3).

## 4. Backend mínimo

- [ ] 4.1 Ninguno: no hay huecos que impidan las pantallas (design, «Huecos del backend»). Si el recorrido 6.2 muestra que YARP no enruta `/api/v1/reportes-academicos?becaId=`, se anota como acuerdo pendiente con el equipo; no se corrige en esta rama sin ese acuerdo. Verificación: resultado del recorrido anotado en el PR.
  - Pendiente del recorrido: la configuración de YARP (`s5-reportes-academicos`, `/api/v1/reportes-academicos/{**catch-all}`) admite el resto vacío, así que `?becaId=` debería enrutarse; falta comprobarlo en el recorrido 6.2.

## 5. Acuerdos del equipo

- [x] 5.1 `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`, sección RF-27: la interfaz consume las seis rutas de pausa y no debe cambiar sus `detail` sin avisar. Anotar la observación del `403` de `GET /pausas` para Dirección y Finanzas (hueco 3). Verificación: revisión del diff.
- [x] 5.2 Avisar en el PR al bloque de consultas (RF-32) sobre `accionFranja` en `secciones.ts`, si este bloque lo agrega. Verificación: comentario enlazado en el PR.
  - No aplica: la base ya trae `accionFranja`; este bloque no lo agrega.

## 6. Recorrido manual

Con `deploy/docker-compose.yml`, S2, S4, S5 y el frontend en marcha. Capturas a 360 px y 1440 px de ancho y con letra de 24 px en el navegador.

- [ ] 6.1 Como becario con beca *Activa*:
  - solicitar sin motivo (E9), con 6 meses (E2), con 4 meses (E7) y con 3 meses (E1);
  - ver la solicitud pendiente;
  - con la beca *Suspendida*, comprobar que no aparece «Solicitar pausa» y se ve el mensaje (E3, E8).

  Verificación: capturas.
- [ ] 6.2 Como coordinador:
  - en `/pausas`, rechazar sin justificación (E10) y rechazar con justificación (E6);
  - aprobar (E4) y ver la beca en «Becas en pausa»;
  - reactivar sin verificación (HU-27.2 E2), no favorable (E3) y favorable tras ver el reporte de S5 (E1);
  - aprobar una solicitud cuya beca ya se suspendió por otro motivo (E11).

  Verificación: capturas y el resultado del enrutamiento de S5 por YARP.
- [ ] 6.3 Como Dirección y como becario, abrir `/pausas` por dirección directa: acceso denegado sin datos. Verificación: capturas.

## 7. Verificación

- [x] 7.1 `npm run lint`, `npm run typecheck`, `npm test`, `npm run build` y `openspec validate --all --strict` en verde. Verificación: salida de los comandos en el PR.

## Workflow follow-up

- Archivar este cambio en el mismo PR, antes de fusionarlo, después de `preparar-base-frontend-becas`.

## Estado al archivar (20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR, con tareas sin marcar. Las que quedan abiertas arriba siguen abiertas; ninguna se marcó sin su verificación.
- Las verificaciones que piden captura de la pantalla tienen evidencia con datos de prueba sembrados en S2, S4, S5 y S6, a 360 y 1440 px, en `Evidencias/mostrar-pausa/`. Esas pantallas se compararon con su marco de Figma.
- Los recorridos interactivos (abrir paneles, enviar formularios, confirmar con código) no se ejecutaron: quedan para la revisión del PR.
- La integración local de la base con los 9 bloques pasó `dotnet test Ascenso.sln` (1549 pruebas), el frontend (385 pruebas, lint, tipos y compilación) y `openspec validate --all --strict`.
