# Spec Delta

## ADDED Requirements

### Requirement: Consulta del periodo actual por cualquier persona autenticada (RF-38)

El sistema SHALL permitir que cualquier usuario autenticado (incluidos `BECARIO`, `POSTULANTE` y `ENLACE_UNIVERSIDAD`) consulte únicamente el código del periodo académico actual mediante `GET /api/v1/periodos/actual`, manteniendo el listado completo y detalle del calendario restringidos al personal interno autorizado (`HU-38.1 E8`).

#### Scenario: Becario consulta el periodo actual pero no la lista completa del calendario
- **GIVEN** que `2026-2` está marcado como periodo actual
- **WHEN** un usuario con rol `BECARIO` consulta `GET /api/v1/periodos/actual` y `GET /api/v1/periodos`
- **THEN** `GET /api/v1/periodos/actual` responde `200 OK` con `codigoPeriodoActual = "2026-2"` y `GET /api/v1/periodos` responde `403 Forbidden`
