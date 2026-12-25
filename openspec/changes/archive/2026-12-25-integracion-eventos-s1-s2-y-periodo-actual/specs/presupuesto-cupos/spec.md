# Spec Delta

## ADDED Requirements

### Requirement: Sincronización asíncrona idempotente de presupuesto y cupos en S2 (RF-12, RF-26, ADR-13)

El sistema SHALL consumir de forma idempotente mediante Inbox (`s2.presupuesto-eventos`) los eventos `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1`, `BecaRevocada.v1`, `PagoConfirmado.v1`, `CicloPublicado.v1`, `RenovacionSolicitada.v1`, `RenovacionAprobada.v1` y `RenovacionRechazada.v1`, actualizando `PresupuestoPrograma` y emitiendo `CupoLiberado.v1` en el Outbox dentro de la misma transacción cuando corresponda.

#### Scenario: Ciclo completo de presupuesto sincronizado por eventos de integración
- **GIVEN** un programa con aportes disponibles y cupos configurados en S2
- **WHEN** S2 consume `CicloPublicado.v1`, `OfertaAceptada.v1`, `PagoConfirmado.v1` y `BecaRevocada.v1` (incluyendo reintentos duplicados con el mismo `EventId`)
- **THEN** cada evento se aplica una única vez sobre `PresupuestoPrograma` (cupo de ciclo, paso de oferta pendiente a otorgado, desembolso y liberación con `CupoLiberado.v1`) sin doble contabilización
