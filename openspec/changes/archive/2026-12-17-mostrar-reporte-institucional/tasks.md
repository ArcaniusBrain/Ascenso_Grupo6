# Tasks — `mostrar-reporte-institucional` (RF-34 · HU-34.1 · frontend)

> Requisito previo: `generar-reporte-institucional` implementado (rutas de S6 y `contracts/openapi.yaml` actualizados).

## 1. Contratos y navegación

- [x] 1.1 Agregar en `frontend/src/lib/contratos/s6.ts` los tipos `SolicitarReporteInstitucionalRequest`, `TipoDesgloseInstitucional` y `ReporteInstitucionalDto`, copiados de `contracts/openapi.yaml`. Verificación: `npm run typecheck` en verde.
- [x] 1.2 Agregar la entrada `reporte-institucional` («Institucional», `rolesPermitidos: ["DIRECCION"]`, `rf: "RF-34"`) en `frontend/src/lib/navegacion.ts`. El router del BFF ya envía `/api/v1/reportes` a S6. Verificación: un caso nuevo en `router.test.ts` comprueba que `/api/v1/reportes/institucional` resuelve a S6, y una prueba de navegación comprueba que un `COORDINADOR` no ve la entrada (Escenario 7).

## 2. Vista

- [x] 2.1 Crear `frontend/src/app/(app)/reporte-institucional/page.tsx`: valida la sesión (si no hay, redirige a `/login`) y carga en paralelo los periodos y las universidades con sus carreras desde S2. Verificación: `npm run build` en verde.
- [x] 2.2 Crear `frontend/src/components/reportes/ReporteInstitucionalVista.tsx`:
  - Selectores «Desglosar por» y valor (design D4) y un solo botón primario «Generar reporte».
  - Cuatro tarjetas de cifras (D5).
  - Sondeo no bloqueante que se cancela al desmontar y retoma `?solicitud=` (D3).
  - Mensajes literales de S6 (D6) y acceso denegado sin cifras ante `403`.

  Verificación: pruebas `vitest` nombradas por escenario:
  - Escenario 4: «80 postulantes».
  - Escenarios 6 y 8: mensajes literales.
  - Escenario 7: `403` sin cifras.
  - Escenario 10: «El reporte se está preparando.» y desmontaje sin fugas del temporizador.
- [x] 2.3 Revisar la vista contra Figma (`ASCENSO — Diseño mejorado`: paleta azul → turquesa → verde, Bricolage Grotesque + Inter, una superficie por idea, un botón primario). Verificación: captura de la vista adjunta al PR. Hecho el 17-dic-2026: revisión aprobada por el usuario; se corrigió la nota de presupuesto no desglosado (commit `2c81f28`). Capturas en la carpeta local `Evidencias/` para adjuntar al PR.

## 3. Verificación integral

- [x] 3.1 Con `deploy/docker-compose.yml` y S2, S6 y el frontend en marcha, recorrer como Dirección: vista general, desglose por periodo, por universidad y por carrera sin datos; como coordinador, comprobar el acceso denegado. Verificación: el recorrido funciona y las capturas van al PR. Hecho el 17-dic-2026 en local: acceso denegado de la coordinadora, y vista general, periodo, universidad y carrera como Dirección. Capturas en la carpeta local `Evidencias/` para adjuntar al PR.
- [x] 3.2 `npm run lint`, `npm run typecheck`, `npm test` y `openspec validate --all --strict` en verde. Verificación: salida de los comandos.

## Workflow follow-up

- Archivar este cambio después de `generar-reporte-institucional`, en la misma rama y antes de fusionar el PR de `RF-34`.
