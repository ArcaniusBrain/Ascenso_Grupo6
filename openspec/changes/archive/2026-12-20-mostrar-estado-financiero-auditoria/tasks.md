# Tasks

> **Requisito previo: `preparar-base-frontend-becas`** (tokens `rem`, `TablaResponsive`, `BarraNavegacion` plegable y sesión con alcance). Esta rama sale de `cacef34`; antes de implementar, rebasar sobre `main` cuando la base esté fusionada. Backend requerido ya en `main`: `generar-reporte-financiero` y `exportar-auditoria-fondos-decisiones` (PR #35).

## 1. Contratos y navegación

- [x] 1.1 Crear `frontend/src/lib/contratos/s6-fondos-auditoria.ts` con `EstadoFinancieroDto`, `DesgloseBecasFinancieroDto`, `SolicitarExportacionFinancieraRequest`, `ExportacionFinancieraDto`, `FormatoExportacion`, `TipoExportacionAuditoria`, `SolicitarExportacionAuditoriaRequest`, `ExportacionAuditoriaDto` y `EstadoExportacion`, copiados de `contracts/openapi.yaml` y cotejados con los DTO de `EstadoFinanciero.cs` y `ExportarAuditoria.cs` (design, inventario). Verificación: `npm run typecheck` en verde.
- [x] 1.2 Agregar en `frontend/src/lib/navegacion.ts` las entradas `estado-financiero` («Estado financiero», `["FINANZAS", "DIRECCION"]`, `RF-23`) y `auditoria` («Auditoría», `["DIRECCION"]`, `RF-36`) (design D1). Verificación: casos nuevos en `router.test.ts`: `/api/v1/reportes/financiero/...` y `/api/v1/reportes/auditoria/...` resuelven a S6; un `COORDINADOR` no ve ninguna de las dos (HU-23.1 FA-4, HU-36.1 Escenario 8); `FINANZAS` ve «Estado financiero» y no «Auditoría».

## 2. BFF: descarga de archivos sin alterarlos (hueco H1)

- [x] 2.1 Crear `frontend/src/lib/bff/respuestaProxy.ts` con `leerRespuestaBackend` y `respuestaParaNavegador` (design D7) y su `respuestaProxy.test.ts`. Verificación: pruebas que comprueban que un CSV que empieza con `EF BB BF` llega con esos tres bytes, que se reenvía `Content-Disposition`, que se agrega `Cache-Control: no-store`, que `Set-Cookie` del servicio no se reenvía y que un JSON sigue leyéndose en `bodyText`.
- [ ] 2.2 Usar esas funciones en `lib/bff/proxy.ts` (lectura de la respuesta) y en `app/api/bff/[...path]/route.ts` (respuesta al navegador), sin cambiar el `204` ni las cabeceras `X-Actor-*` de la base. Verificación: `npm test` (incluye `session.test.ts` y `router.test.ts`) y `npm run build` en verde; las pantallas existentes (programas, reporte institucional) siguen cargando en el recorrido 6.1.
- [x] 2.3 Agregar `descargarArchivoBff(ruta)` en `lib/bff/client.ts` y `extraerNombreArchivo(contentDisposition)` (design D6; ambas en `lib/bff/client.ts` para que otros bloques reutilicen la descarga sin depender de `fondos-auditoria`). Verificación: pruebas de `extraerNombreArchivo` con `filename*=UTF-8''estado-financiero-%C3%B1.csv`, con `filename="x.csv"`, sin cabecera (usa el nombre del DTO), y de que un `409` lanza `ErrorApiAscenso` con el `detail` tal cual.

## 3. Lógica en `lib/fondos-auditoria/` con pruebas

- [x] 3.1 `estadoFinanciero.ts`: términos de la ecuación (total, comprometido, desembolsado, disponible) y filas de «Comprometido» y «Becas por estado» a partir del DTO, sin calcular cifras; construcción del `POST` con el `snapshotId` mostrado; interpretación de errores (`403` acceso denegado sin cifras; resto con `detail` tal cual). Verificación: pruebas nombradas por escenario: HU-23.1 Escenario 1 (cuatro cifras y desglose), FA-1 (cifras en 0 con `sinMovimientos`), Escenario 5 (el `POST` lleva el `snapshotId` de la pantalla y nunca se envía sin él), FA-4 (`403` sin cifras ni «Exportar»).
- [x] 3.2 `exportaciones.ts`: `normalizarExportacion` para las dos familias, `esperarExportacion` cancelable y el registro de la sesión en `sessionStorage` filtrado por usuario (design D5), con el almacenamiento inyectable para probarlo en `node`. Verificación: pruebas de HU-23.1 Escenario 8 (en curso → lista con el mensaje tal cual y el sondeo retomado tras «volver»), HU-36.1 Escenario 9 («La exportación se está generando.» hasta `LISTO`), HU-36.1 Escenario 3 (`FALLIDO` sin ruta de descarga y con «No se pudo generar la exportación. Intenta de nuevo.»), cancelación sin temporizadores activos y descarte de entradas de otro usuario.
- [x] 3.3 `auditoria.ts`: opciones de «Información», «Programa» (con «Todos los programas» = sin `programaId`) y «Formato», construcción del `POST`, e interpretación de errores. Verificación: pruebas de HU-36.1 Escenario 5 («No hay decisiones registradas para exportar.»), Escenario 7 («El programa indicado no existe.»), Escenario 8 (`403` con «Solo Dirección puede exportar información de auditoría.» y sin fila nueva) y Escenario 1 (el `POST` de un programa lleva `tipo: "USO_FONDOS"` y su `programaId`).
- [x] 3.4 Fechas con hora en UTC-4 con `formatearFechaHora` de `lib/formato.ts` (design D8; el formateador propio se retiró al adoptar el de la base). Verificación: las pruebas de `formato.fecha.test.ts` de la base.

## 4. Componentes y páginas

- [x] 4.1 `components/fondos-auditoria/EcuacionFondos.tsx` y `ExportacionesSesion.tsx` (lista con `TablaResponsive`, estados con `Estado`, «Descargar» secundario, `aria-live`). Verificación: `npm run lint` y `npm run typecheck`; ninguna clase `[Npx]` (la prueba `unidades.test.ts` de la base pasa).
- [ ] 4.2 `app/(app)/estado-financiero/page.tsx` (servidor: programas de S2 y, con `?programa=`, el estado de S6), `loading.tsx` y `components/fondos-auditoria/EstadoFinancieroVista.tsx` con un único botón primario «Exportar» (design, vista «Estado financiero»). Verificación: `npm run build` en verde; capturas a 360 px y 1440 px comparadas con Figma 16 (`78:917`).
- [ ] 4.3 `app/(app)/auditoria/page.tsx` y `components/fondos-auditoria/AuditoriaVista.tsx` con un único botón primario «Exportar» (design, vista «Exportación para auditoría»). Verificación: `npm run build` en verde; capturas a 360 px y 1440 px comparadas con Figma 17 (`78:918`).

## 5. Backend mínimo

- [x] 5.1 Ninguna tarea de backend: los huecos de S6 (H2) y S2 (H3) no bloquean las pantallas (design, «Huecos del backend»). Verificación: revisión del diff (sin cambios en `services/`, `gateway/` ni `contracts/`).

## 6. Equipo, recorrido y cierre

- [ ] 6.1 `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`: en las secciones RF-23 y RF-36, que la pantalla consume las siete rutas, que exporta siempre con `snapshotId`, que H2 (listado de exportaciones) queda pendiente de Anexo B HU-23.1 #3 / HU-36.1 #4 (Leonel), y que H3 (`ProgramaCreado.v1`, Jesús) se ve en pantalla como «El programa indicado no existe.». Aviso en el PR de que `descargarArchivoBff` y el BFF binario quedan para otros bloques. Verificación: revisión del diff.
- [ ] 6.2 Recorrido manual con `deploy/docker-compose.yml` (S2, S6, MongoDB, RabbitMQ y frontend): como Finanzas, consultar un programa, exportar en CSV y en JSON, salir a «Programas» durante la exportación, volver y descargar; abrir el CSV en una hoja de cálculo y comprobar tildes y que las cifras coinciden con la pantalla. Como Dirección, exportar uso de los fondos de un programa y de todos, y registro de decisiones de un programa sin decisiones. Como coordinador, comprobar que no ve las entradas y que por dirección directa recibe el acceso denegado sin cifras ni archivo. Todo a 360 px y 1440 px y con letra de 24 px. Verificación: capturas para el PR.
- [x] 6.3 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test`, `npm run build` y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo, después de `preparar-base-frontend-becas`.

## Estado al archivar (20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR, con tareas sin marcar. Las que quedan abiertas arriba siguen abiertas; ninguna se marcó sin su verificación.
- Las verificaciones que piden captura de la pantalla tienen evidencia con datos de prueba sembrados en S2, S4, S5 y S6, a 360 y 1440 px, en `Evidencias/mostrar-estado-financiero-auditoria/`. Esas pantallas se compararon con su marco de Figma.
- Los recorridos interactivos (abrir paneles, enviar formularios, confirmar con código) no se ejecutaron: quedan para la revisión del PR.
- La integración local de la base con los 9 bloques pasó `dotnet test Ascenso.sln` (1549 pruebas), el frontend (385 pruebas, lint, tipos y compilación) y `openspec validate --all --strict`.
