# Proposal

## Why

Tras la actualización de `main` (`5c6bf80`, que incorporó `S6`, `gateway` YARP, `frontend`, mensajería Outbox/RabbitMQ y migraciones iniciales), la integración de **S4 (`RF-18`, `HU-18.1`)** dejó marcadores de conflicto de merge en `Ascenso.sln` y `contracts/openapi.yaml`. Para cumplir con **ADR-23** y mantener una base limpia sin modificar ni revertir código de otros integrantes, se resuelve la integración partiendo del estado oficial de `main` y extendiendo únicamente `Ascenso.sln` y `contracts/openapi.yaml` con los artefactos propios de S4.

## What Changes

- Restaurar `Ascenso.sln` limpio desde `origin/main` (`5c6bf80`) y registrar únicamente los 7 proyectos de `services/Ascenso.S4.Becas/` sin alterar `building-blocks`, `S1`, `S2`, `S6` ni `gateway`.
- Restaurar `contracts/openapi.yaml` limpio desde `origin/main` (`5c6bf80`) y agregar aditivamente únicamente los esquemas `BecaHistorialItem` y `HistorialBecasResponse` (`type: ['string', 'null']`, OpenAPI 3.1) y la ruta `GET /api/v1/becas/historial`.
- Confirmar la integridad completa de `services/Ascenso.S4.Becas/`, `openspec/specs/becas/spec.md` y ambos cambios archivados (`2026-11-25-consultar-historial-becas` y `2026-11-25-corregir-integracion-historial-becas`), y validar toda la solución en configuración `Release` tal como ejecuta CI (`.github/workflows/dotnet.yml`).

## Capabilities

### New Capabilities
<!-- Ninguna: este cambio es puramente de integración técnica y resolución de conflictos sin cambios funcionales ni de requisitos (`skip_specs: true`). -->

### Modified Capabilities
<!-- Ninguna: `openspec/specs/becas/spec.md` ya contiene los requisitos aprobados y archivados de RF-18 / HU-18.1. -->

## Impact

- **Servicios afectados:** ninguno en lógica de negocio; únicamente verificación sobre `services/Ascenso.S4.Becas/` ya implementado. No se modifican `S1`, `S2`, `S3`, `S5`, `S6`, `gateway` ni `frontend`.
- **Bloques compartidos:** **no** se modifican `Ascenso.SharedKernel`, `Ascenso.Contracts` ni `Ascenso.Messaging.Outbox`.
- **Solución y contratos:** extensión aditiva sobre `Ascenso.sln` y `contracts/openapi.yaml` partiendo de `main` (`5c6bf80`).
