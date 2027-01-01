## ADDED Requirements

### Requirement: Unicidad de postulación activa por postulante y ciclo (H-3)

El servicio de Postulación y Evaluación MUST impedir que un postulante registre más de una postulación activa para el mismo ciclo de convocatoria, respondiendo conflicto `POSTULACION_DUPLICADA_CICLO`, y SHALL permitir una nueva postulación al mismo ciclo únicamente cuando la anterior haya sido retirada.

#### Scenario: Bloqueo de segunda postulación activa al mismo ciclo y permiso tras retiro
- **GIVEN** un postulante que ya tiene una postulación en estado `Recibida` para un ciclo abierto
- **WHEN** intenta enviar una segunda postulación al mismo ciclo, y posteriormente retira la primera y vuelve a postular
- **THEN** el segundo intento activo es rechazado con `409 Conflict` (`POSTULACION_DUPLICADA_CICLO`), mientras que la nueva postulación tras el retiro se crea correctamente
