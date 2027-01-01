## Why

Antes de iniciar las pruebas E2E integradas del sistema completo quedaban cuatro mejoras puntuales de sincronización y hardening:

1. **Sincronización automática de programas (`S2 → S4`):** al crear o actualizar un programa en `S2` no se publicaba un evento base hacia `S4` para poblar automáticamente `s4_becas.referencia_programas` junto con `CompromisoRequerido.v1`, `CondicionesPermanenciaConfiguradas.v1` y `AporteRegistrado.v1`.
2. **Verificación criptográfica en la frontera privada de `S4` (`H-8`):** `ValidadorScopeInternoS4` aún no verificaba firma JWT (`HS256`/`RS256`) ni `exp`/`nbf` en modo *fail-closed* como ya hacen `S1` y `S2`.
3. **Fail-fast de clave AES en producción (`H-1`):** `CifradorDatosPagoAesGcm` generaba clave efímera si faltaba `Seguridad:DatosPagoClaveBase64` incluso en producción.
4. **Unicidad de postulación activa por ciclo (`H-3`):** `CrearPostulacionHandler` en `S3` permitía crear más de una postulación activa del mismo postulante en el mismo ciclo.

## What Changes

- **`Ascenso.Contracts` y `S2`:** Se añade el contrato `ProgramaActualizadoV1` (`ProgramaActualizado.v1`) y se publica en el Outbox de `S2` al crear o actualizar la configuración base de un programa.
- **`S4`:** Se amplía `ProcesadorReferenciasExternasS4` y `ConsumidorEventosBecaRabbitMqWorker` para proyectar `ProgramaActualizado.v1`, `CompromisoRequerido.v1`, `CondicionesPermanenciaConfiguradas.v1` y `AporteRegistrado.v1` sobre `s4_becas.referencia_programas` (sin colisionar con `ProcesadorCondicionesPrograma`); se añade verificación criptográfica HS256/RS256 *fail-closed* en `ValidadorScopeInternoS4`; y se aplica *fail-fast* en `CifradorDatosPagoAesGcm` cuando `IHostEnvironment.IsProduction()` carece de `Seguridad:DatosPagoClaveBase64`.
- **`S3`:** Se impide registrar una segunda postulación activa del mismo postulante en el mismo `CicloId` (`409 Conflict` · `POSTULACION_DUPLICADA_CICLO`), permitiendo volver a postular únicamente si la anterior fue retirada.

## Capabilities

### Modified Capabilities

- `ofertas`: Proyección Inbox de programas en `S4` y verificación criptográfica *fail-closed* en la frontera privada `/internal/v1/*` de `S4`.
- `postulaciones`: Bloqueo de doble postulación activa de un mismo postulante al mismo ciclo (`H-3`).
