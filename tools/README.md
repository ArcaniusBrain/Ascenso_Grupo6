# Herramientas

| Script | Para qué |
|---|---|
| [`testing/ejecutar-pruebas.ps1`](testing/ejecutar-pruebas.ps1) | Orquestador maestro del sistema completo de pruebas (`rapido`, `cobertura`, `docker`, `e2e`, `ui`, `todo`). |
| [`testing/stack-e2e.ps1`](testing/stack-e2e.ps1) | Arranca, verifica y detiene el stack vivo completo (Docker + migraciones + S1..S6 + Gateway + Frontend). |
| [`testing/generar-reporte-cobertura.mjs`](testing/generar-reporte-cobertura.mjs) | Consolida reportes TRX y Cobertura XML (.NET Coverlet) + Vitest v8 (Frontend) en `artifacts/test-reports/`. |
| [`mermaid/generar_diagramas.py`](mermaid/generar_diagramas.py) | Extrae los diagramas Mermaid de un `.md` del DDD a `docs/dominio/diagramas/` y genera la página de enlaces a mermaid.live. Solo usa Python estándar. |

Aquí también irán los scripts del ETL de datos históricos (ADR-21) cuando se conozca el formato de las planillas de la Fundación.
