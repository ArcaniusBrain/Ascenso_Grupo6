# Plan Maestro de Pruebas — Plataforma ASCENSO (Grupo 6)

> **Proyecto:** ASCENSO · Plataforma de Becas y Ayudas Estudiantiles (UCAB · Desarrollo de Software · Grupo 6)  
> **Arquitectura:** 6 microservicios `.NET 10` (`S1`–`S6`) + `Ascenso.Gateway` (YARP) + `building-blocks` + `frontend` (Next.js 15 App Router BFF) + PostgreSQL 16 + MongoDB 7 + RabbitMQ 3 + Keycloak 26 + Mailpit.

---

## 1. Objetivo y Alcance

Establecer un **sistema completo, automatizado y reproducible de pruebas** que verifique la calidad funcional, arquitectónica, de seguridad y de integración de extremo a extremo de los **40 requerimientos funcionales (73 historias de usuario)** y los requerimientos no funcionales transversales (`ADR-01`–`ADR-29`, `SEGURIDAD_INTERSERVICIOS_V1.1`, `RF-35` inmutabilidad append-only).

---

## 2. Pirámide de Pruebas (6 Capas)

| Capa | Qué verifica | Herramientas | Ubicación |
|---|---|---|---|
| **1. Unitarias + Cobertura** | Agregados DDD, reglas de negocio, value objects, handlers, validadores y utilidades BFF/UI | `xUnit` + `coverlet.collector` (.NET), `Vitest` + `@vitest/coverage-v8` (Frontend) | `services/*/tests/*Unit*`, `building-blocks/tests/`, `frontend/src/**/*.test.ts` |
| **2. Arquitectura** | Reglas de Clean Architecture / Hexagonal (Domain sin dependencias externas, Application sin EF/Npgsql, puertos en `Application.Puertos`) | `xUnit` (reflexión sobre ensamblados) | `services/*/tests/*Architecture*`, `ArquitecturaBuildingBlocksTests.cs` |
| **3. Integración por Servicio + BDs Reales** | APIs HTTP con `WebApplicationFactory`, EF Core SQLite/PostgreSQL, concurrencia, migraciones (`HU-39`), proyecciones CQRS MongoDB (`Testcontainers.MongoDb`), Gateway YARP | `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.MongoDb`, `Npgsql` | `services/*/tests/*Integration*`, `gateway/tests/Ascenso.Gateway.Tests` |
| **4. Contratos y Seguridad Inter-servicios** | Validación estricta de OpenSpec (`--strict` y `--archived`), bloqueo `/internal/*`, rechazo JWT de usuario final, scopes M2M, OTP replay, idempotencia de reservas y triggers `RF-35` | `OpenSpec CLI`, `tests/e2e/01-seguridad-fronteras.test.mjs` | `openspec/specs/`, `contracts/`, `tests/e2e/` |
| **5. E2E Full-Stack en Vivo** | Sistema real sin mocks internos (`Gateway` + `S1`–`S6` + `PostgreSQL` + `MongoDB` + `RabbitMQ` + `Keycloak` + `Mailpit`): login 2FA real, catálogo, rúbrica, postulación, doble beneficio, OTP, proyecciones CQRS | `node --test` + `tools/testing/stack-e2e.ps1` | `tests/e2e/02-flujo-completo-beca.test.mjs` |
| **6. E2E UI en Navegador** | Flujos visuales reales sobre `Next.js` (`:3000`): redirección de rutas protegidas, login + 2FA leyendo Mailpit, bloqueo BFF `/internal/*`, smoke de módulos sin errores 5xx ni excepciones JS | `Playwright` (Chromium) | `frontend/e2e/auth-y-smoke.spec.ts` |

---

## 3. Prerrequisitos de Entorno

| Herramienta | Versión mínima | Requerida para |
|---|---|---|
| `.NET SDK` | `10.0.x` | Capas 1, 2, 3, 5 |
| `Node.js` / `npm` | `22.x` / `24+` | Frontend, OpenSpec, Capas 4, 5, 6 |
| `OpenSpec CLI` | `2.0.0` | Capa 4 (`openspec validate`) |
| `Docker Desktop` (engine Linux activo) | `24+` | Capa 3 con Docker (S6 MongoDB + S3 Postgres `HU-39`), Capas 5 y 6 |
| `Playwright Chromium` | Instalado vía `npm run test:e2e:install` en `frontend/` | Capa 6 |

---

## 4. Guía de Ejecución (Un Solo Comando)

Todos los perfiles se ejecutan desde la raíz del repositorio con [`tools/testing/ejecutar-pruebas.ps1`](../../tools/testing/ejecutar-pruebas.ps1):

```powershell
# 1. Validación rápida (sin Docker): compilación Release + pruebas .NET sin Docker + Frontend + OpenSpec
.\tools\testing\ejecutar-pruebas.ps1 -Perfil rapido

# 2. Cobertura unificada (.NET Coverlet + Frontend Vitest v8 -> artifacts/test-reports/resumen-cobertura.md)
.\tools\testing\ejecutar-pruebas.ps1 -Perfil cobertura

# 3. Pruebas que requieren Docker (74 pruebas Testcontainers MongoDB en S6 + prueba aislada Postgres HU-39 en S3)
.\tools\testing\ejecutar-pruebas.ps1 -Perfil docker

# 4. E2E Full-Stack en vivo (levanta Docker + migraciones + S1..S6 + Gateway + Frontend, ejecuta tests/e2e y apaga)
.\tools\testing\ejecutar-pruebas.ps1 -Perfil e2e

# 5. E2E Full-Stack + UI en navegador (Playwright Chromium)
.\tools\testing\ejecutar-pruebas.ps1 -Perfil ui

# 6. Pipeline completo (capas 1 a 6 + cobertura consolidada)
.\tools\testing\ejecutar-pruebas.ps1 -Perfil todo
```

### Control manual del stack E2E para pruebas exploratorias o demostración

```powershell
# Levantar toda la plataforma local en 1 comando (puertos: Frontend :3000, Gateway :5000, S1..S6 :5101..:5106, Mailpit :8025, Keycloak :8085)
.\tools\testing\stack-e2e.ps1 -Accion iniciar

# Verificar salud de los 10 componentes
.\tools\testing\stack-e2e.ps1 -Accion estado

# Apagar los procesos locales (añadir -BajarDocker para detener también los contenedores)
.\tools\testing\stack-e2e.ps1 -Accion detener
```

**Usuarios semilla creados automáticamente por `tools/testing/bootstrap-e2e.mjs`:**
- **Dirección (2FA vía Mailpit `:8025`):** `direccion.e2e@ascenso.org` / `AscensoE2E2026!`
- **Coordinadora (2FA vía Mailpit `:8025`):** `laura.coordinadora@ascenso.org` / `AscensoDev2026!`

---

## 5. Artefactos y Reportes Generados

Toda salida generada se guarda bajo `artifacts/test-reports/` (excluido de Git en `.gitignore`):

| Archivo / Carpeta | Contenido |
|---|---|
| `artifacts/test-reports/resumen-ejecucion.md` | Tabla de pasos ejecutados, estado (`PASS`/`FAIL`) y duración |
| `artifacts/test-reports/resumen-cobertura.md` | Cobertura consolidada `.NET` (por módulo y ensamblado) + `Frontend` + tabla TRX |
| `artifacts/test-reports/resumen-cobertura.json` | Datos estructurados de cobertura y resultados TRX |
| `artifacts/test-reports/frontend-coverage/index.html` | Reporte navegable HTML de cobertura Vitest v8 |
| `artifacts/test-reports/e2e-resultado.md` | Resultado de la suite E2E Full-Stack y Seguridad |
| `artifacts/test-reports/playwright-html/index.html` | Reporte interactivo HTML de Playwright (con capturas y trazas ante fallos) |
| `artifacts/test-reports/logs/*.log` | Logs stdout/stderr individuales de `S1`–`S6`, `Gateway` y `Frontend` durante E2E |

---

## 6. Criterios de Salida (Definition of Done de Calidad)

1. **Compilación limpia:** `dotnet build Ascenso.sln --configuration Release` con **0 errores y 0 advertencias** (`TreatWarningsAsErrors=true`).
2. **Suite unitaria y arquitectura:** **100% en verde** en los 6 servicios, `Gateway` y `BuildingBlocks`.
3. **Integración completa:** **100% en verde** incluyendo `Testcontainers.MongoDb` (`S6`) y la prueba aislada PostgreSQL `HU-39` (`S3`).
4. **Frontend:** `eslint` = 0 errores, `tsc --noEmit` = 0 errores, `vitest` = 100% en verde, `next build` exitoso.
5. **Contratos y especificaciones:** `openspec validate --all --strict` y `--archived` con **0 fallos**.
6. **Seguridad y E2E:** 100% en verde en `01-seguridad-fronteras.test.mjs`, `02-flujo-completo-beca.test.mjs` y `frontend/e2e/auth-y-smoke.spec.ts`.
7. **Higiene de repositorio:** cero secretos reales ni archivos `.env` rastreados; todos los guardrails de `.github/workflows/pr-guardrails.yml` en verde.
