# Delta for reportes-impacto-donantes

## ADDED Requirements

### Requirement: Proyección CQRS en MongoDB e incidencias de pago en reportes de impacto (ADR-07, RF-33)

Cuando `LecturaMongo` esté configurado, `S6` MUST persistir y consultar las proyecciones de lectura de reportes de impacto en MongoDB sin almacenar datos socioeconómicos sensibles. El proyector MUST consumir `PeriodoAbierto.v1`, `PagoFallido.v1` y `PagoDevuelto.v1` de forma idempotente, descontando pagos fallidos o devueltos incluso si llegan fuera de orden.

#### Scenario: Pago confirmado marcado posteriormente o previamente como fallido o devuelto se excluye del monto ejecutado
- **GIVEN** un donante con aporte proyectado en el periodo "2026-1" y pagos confirmados para su programa
- **WHEN** `S6` consume `PagoFallido.v1` o `PagoDevuelto.v1` antes o después del correspondiente `PagoConfirmado.v1`
- **THEN** el desembolso proyectado queda en estado `FALLIDO` o `DEVUELTO` y nunca vuelve a `CONFIRMADO` por mensajes tardíos o duplicados
- **AND** el reporte de impacto solo contabiliza los desembolsos en estado `CONFIRMADO`

#### Scenario: Selección de MongoDB cuando LecturaMongo está habilitado y apertura de periodo sin marcar actual
- **GIVEN** que `S6` inicia con `LecturaMongo:ConnectionString` configurado y recibe `PeriodoAbierto.v1` para "2026-1"
- **WHEN** se consulta el calendario proyectado y se generan reportes de impacto para "2026-1"
- **THEN** `S6` resuelve la proyección contra las colecciones `imp_*` de MongoDB reconociendo el periodo "2026-1"
- **AND** ningún documento proyectado de becarios en MongoDB almacena ingreso ni composición familiar
