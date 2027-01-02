# Proposal

## Why

Con los 40 requerimientos funcionales (`RF-01` a `RF-40`, 73 HU del Plan B) y los módulos de `frontend` integrados en `main`, la plataforma necesitaba una infraestructura unificada, automatizada y reproducible para ejecutar las **6 capas de la pirámide de pruebas** (unitarias + cobertura, arquitectura, integración con bases reales MongoDB/PostgreSQL, contratos y fronteras de seguridad `SEGURIDAD_INTERSERVICIOS_V1.1`, E2E Full-Stack en vivo con `Docker` + `S1`–`S6` + `Gateway YARP` + `Frontend` + `RabbitMQ` + `Keycloak` + `Mailpit`, y E2E UI en navegador con Playwright), además de una Matriz de Trazabilidad formal para los 40 RFs (`ADR-02`, `ADR-09`, `ADR-10`, `ADR-12`, `ADR-13`, `ADR-23`, `ADR-28`).

Durante la auditoría E2E en vivo también se detectaron dos ajustes menores:
1. Los proyectos de prueba de `S4` (`UnitTests`, `IntegrationTests`) y `S5` (`UnitTests`, `IntegrationTests`) aún no referenciaban `coverlet.collector` (ya fijado en `Directory.Packages.props`), impidiendo consolidar cobertura en los 6 servicios.
2. En `S2.CatalogoFondos` (`H-15`), `CatalogoHttpHelpers` convertía `BadHttpRequestException` (cuerpo JSON malformado o valor de enum inválido) en `500 ERROR_INTERNO` en lugar de `400 SOLICITUD_INVALIDA`, a diferencia de `S3`, `S4` y `S5`.

## What Changes

- **Orquestador maestro y cobertura consolidada (`tools/testing/`):** añadir `ejecutar-pruebas.ps1` (perfiles `rapido`, `cobertura`, `docker`, `e2e`, `ui`, `todo`), `coverlet.runsettings` y `generar-reporte-cobertura.mjs` para consolidar resultados `.trx`, cobertura `.NET` (`Coverlet`) y cobertura `Frontend` (`Vitest v8`) en `artifacts/test-reports/`.
- **Gestor del stack E2E vivo (`tools/testing/`):** añadir `stack-e2e.ps1` y `bootstrap-e2e.mjs` para levantar/detener de forma determinista `deploy/docker-compose.yml`, migraciones `deploy/migrar-bd.ps1`, usuarios semilla en Keycloak + `S1`, claves compartidas (`SesionToken`, `SeguridadInterna`, `ASCENSO_COMITE_BFF_KEY`, `DatosPagoClaveBase64`), `S1`–`S6`, `Ascenso.Gateway` y `frontend`.
- **Suite E2E Full-Stack y Seguridad (`tests/e2e/`):** añadir `01-seguridad-fronteras.test.mjs` (salud, Gateway anti-spoofing/bloqueo `/internal/*`, fronteras privadas M2M `S1`/`S2`/`S4`, triggers append-only `RF-35` en los 6 schemas PostgreSQL) y `02-flujo-completo-beca.test.mjs` (login 2FA real vía Mailpit, catálogo/fondos/rúbrica `HU-07.1`, idempotencia de reservas/liberaciones, `S3 ↔ S2 ↔ S4` con `HU-01.2`/`H-3`/`RF-05`, OTP + anti-replay, y proyecciones CQRS `S6` en MongoDB).
- **Suite E2E UI con Playwright y cobertura Frontend (`frontend/`):** configurar `@playwright/test` (`playwright.config.ts`, `e2e/auth-y-smoke.spec.ts`) y `@vitest/coverage-v8` (`vitest.config.ts`, scripts en `package.json`).
- **Cobertura en `S4` y `S5` + corrección `H-15` en `S2`:** referenciar `coverlet.collector` en los 4 proyectos de prueba de `S4` y `S5`; mapear `BadHttpRequestException` a `400 Bad Request` (`SOLICITUD_INVALIDA`) en `CatalogoHttpHelpers` (`S2`) con prueba de regresión en `PresupuestoCuposApiTests`.
- **Alineación visual en `frontend` (`/evaluaciones` e `/indicadores`):** integrar `FranjaEstado` y `BarraNavegacion`, resolución de nombres reales de programas desde `/api/v1/programas`, componentes del sistema de diseño (`Boton`, `Estado`, `Aviso`), `LogLevel.None` en SignalR y `allowedDevOrigins` en `next.config.ts`.
- **Documentación de calidad (`docs/testing/`):** añadir `PLAN_DE_PRUEBAS.md` y `MATRIZ_TRAZABILIDAD_RF.md` cubriendo los 40 RFs y RNFs transversales.

## Capabilities

### New Capabilities

<!-- Ninguna: infraestructura transversal de pruebas, documentación de calidad y corrección menor HTTP H-15 sin cambios de contrato ni modelo de dominio (skip_specs: true). -->

### Modified Capabilities

<!-- Ninguna: se preservan todos los contratos públicos/internos, eventos y esquemas de persistencia. -->

## Impact

- **Servicios y módulos tocados:** `S2.CatalogoFondos.Api` + `S2.IntegrationTests` (corrección `H-15` `BadHttpRequestException => 400`), `.csproj` de pruebas en `S4` y `S5` (solo referencia `coverlet.collector`), `frontend/` (configuración Vitest coverage + Playwright E2E), `tools/testing/`, `tests/e2e/` y `docs/testing/`.
- Sin cambios en reglas de dominio, `building-blocks/`, `contracts/`, `Directory.Packages.props` ni migraciones EF Core.
