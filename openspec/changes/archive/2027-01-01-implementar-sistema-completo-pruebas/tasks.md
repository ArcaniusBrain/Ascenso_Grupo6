# Tasks

## 1. Cobertura transversal y corrección HTTP H-15 en S2

- [x] 1.1 Agregar referencia `coverlet.collector` (versión centralizada en `Directory.Packages.props`) en `Ascenso.S4.Becas.UnitTests`, `Ascenso.S4.Becas.IntegrationTests`, `Ascenso.S5.SeguimientoAcademico.UnitTests` y `Ascenso.S5.SeguimientoAcademico.IntegrationTests`.
- [x] 1.2 Mapear `BadHttpRequestException` a `400 Bad Request` (`SOLICITUD_INVALIDA`) en `CatalogoHttpHelpers.cs` de `S2.CatalogoFondos.Api` (`H-15`) y añadir prueba de integración de regresión en `PresupuestoCuposApiTests.cs`.

## 2. Orquestador maestro, stack E2E vivo y suites E2E (Full-Stack + UI)

- [x] 2.1 Implementar `tools/testing/coverlet.runsettings`, `tools/testing/generar-reporte-cobertura.mjs` y `tools/testing/ejecutar-pruebas.ps1` con perfiles `rapido`, `cobertura`, `docker`, `e2e`, `ui` y `todo`.
- [x] 2.2 Implementar `tools/testing/bootstrap-e2e.mjs` y `tools/testing/stack-e2e.ps1` para gestionar el ciclo de vida completo del stack local (`Docker` + migraciones + `S1`–`S6` + `Gateway` + `Frontend`).
- [x] 2.3 Implementar la suite E2E Full-Stack y Seguridad en `tests/e2e/` (`01-seguridad-fronteras.test.mjs`, `02-flujo-completo-beca.test.mjs`, `helpers.mjs`, `run-e2e.mjs`) y la suite E2E UI con Playwright + cobertura Vitest v8 en `frontend/` (`playwright.config.ts`, `e2e/auth-y-smoke.spec.ts`, `vitest.config.ts`, `package.json`).

## 3. Documentación y verificación integral

- [x] 3.1 Documentar `docs/testing/PLAN_DE_PRUEBAS.md` y `docs/testing/MATRIZ_TRAZABILIDAD_RF.md` (40 RFs + RNFs) y enlazarlos en `docs/README.md` y `tools/README.md`.
- [x] 3.2 Verificar compilación `Release` (0 errores, 0 advertencias), perfiles `cobertura`, `docker` y `ui` en verde, build de producción de `frontend` y validación estricta de OpenSpec.
- [x] 3.3 Alinear `/evaluaciones` e `/indicadores` con `FranjaEstado`, resolución de nombres de programas, sistema de diseño y limpieza de logging SignalR en `frontend/`.
