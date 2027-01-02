# Design

## Arquitectura de 6 capas de pruebas

El sistema de pruebas cubre de extremo a extremo la arquitectura v1.3 (`ADR-02`, `ADR-04`, `ADR-05`, `ADR-07`, `ADR-09`, `ADR-10`, `ADR-11`, `ADR-12`, `ADR-13`, `ADR-23`, `ADR-26`, `ADR-28`):

1. **Capa 1 — Unitarias y Cobertura:** `xUnit` + `coverlet.collector` en `.NET 10` (`tools/testing/coverlet.runsettings`, excluyendo migraciones EF Core y boilerplate) y `Vitest` + `@vitest/coverage-v8` en `frontend`, consolidados por `tools/testing/generar-reporte-cobertura.mjs` en `artifacts/test-reports/` (ignorado en Git).
2. **Capa 2 — Arquitectura:** suites `*ArchitectureTests` existentes en `S1`–`S6` y `BuildingBlocks`.
3. **Capa 3 — Integración por servicio y BDs reales:** suites `WebApplicationFactory`/SQLite, más el perfil `docker` en `ejecutar-pruebas.ps1` que ejecuta las 133 pruebas de `S6.IntegrationTests` sobre `Testcontainers.MongoDb` y aprovisiona una base PostgreSQL temporal con `deploy/postgres/init-schemas.sql` para ejecutar `HU39_1_E3_E8_HU06_2_E5_E6_MigracionHistoricaYConflictoSimultaneo` en `S3` sin dejarla omitida.
4. **Capa 4 — Contratos y Fronteras de Seguridad:** `openspec validate --all --strict` y `--archived`, más `tests/e2e/01-seguridad-fronteras.test.mjs` verificando anti-spoofing `X-Actor-*`, bloqueo `/internal/*` en Gateway YARP y BFF, rechazo de JWT de usuario final y scopes insuficientes en `/internal/v1/*` (`S1`, `S2`, `S4`), y triggers `public.impedir_modificacion_registro_decisiones()` en los 6 schemas PostgreSQL (`RF-35`).
5. **Capa 5 — E2E Full-Stack en Vivo:** `tools/testing/stack-e2e.ps1` levanta `deploy/docker-compose.yml`, aplica `deploy/migrar-bd.ps1` con roles `*_migrator`, sincroniza usuarios semilla en Keycloak + `S1` (`bootstrap-e2e.mjs`), inyecta claves efímeras consistentes (`SesionToken__SigningKey` en Gateway/S1/S3/S6, `SeguridadInterna__SigningKey` y tokens M2M HS256 por scope en S1/S2/S3/S4, `ASCENSO_COMITE_BFF_KEY` en BFF/S1/S3/S6, `DatosPagoClaveBase64` en S4) y ejecuta `tests/e2e/02-flujo-completo-beca.test.mjs` sin mocks internos.
6. **Capa 6 — E2E UI en Navegador:** `frontend/e2e/auth-y-smoke.spec.ts` (Playwright Chromium) verifica redirección de rutas protegidas, validaciones de `/login`, bloqueo BFF `/internal/*`, login 2FA real extrayendo el código desde la API de Mailpit (`:8025`) y navegación por 13 módulos de la aplicación verificando cero respuestas `5xx` y cero errores JS no controlados.

## Corrección `H-15` en `S2.CatalogoFondos`

En Minimal APIs de ASP.NET Core, `RequestDelegateFactory` lanza `BadHttpRequestException` cuando el cuerpo JSON está malformado o contiene un valor fuera de un enum tipado. `CatalogoHttpHelpers.UsarManejadorExcepcionesCatalogo` caía en la rama por defecto (`500 ERROR_INTERNO`). Se añade la rama explícita `BadHttpRequestException => (400 Bad Request, "Solicitud inválida", "SOLICITUD_INVALIDA", ex.Message)`, alineada con `S3`, `S4` y `S5`, sin alterar contratos ni agregados de dominio.
