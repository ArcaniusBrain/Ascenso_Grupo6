## 1. Sincronización de programas S2 -> S4

- [x] 1.1 Añadir `ProgramaActualizadoV1` en `Ascenso.Contracts` y publicarlo desde `CrearProgramaHandler` y `ActualizarConfiguracionBaseProgramaHandler` en `S2`.
- [x] 1.2 Proyectar `ProgramaActualizado.v1`, `CompromisoRequerido.v1`, `CondicionesPermanenciaConfiguradas.v1` y `AporteRegistrado.v1` en `ProcesadorReferenciasExternasS4` y enlazar el worker RabbitMQ de `S4`.

## 2. Hardening E2E en S4 y S3

- [x] 2.1 Incorporar verificación criptográfica HS256/RS256 y `exp`/`nbf` *fail-closed* en `ValidadorScopeInternoS4` (`H-8`).
- [x] 2.2 Aplicar *fail-fast* en `CifradorDatosPagoAesGcm` en entorno `Production` sin `Seguridad:DatosPagoClaveBase64` (`H-1`).
- [x] 2.3 Bloquear doble postulación activa del mismo postulante al mismo ciclo en `CrearPostulacionHandler` (`H-3`, `409 Conflict`).

## 3. Verificación

- [x] 3.1 Actualizar y ampliar pruebas de integración en `S2`, `S3` y `S4`, compilar solución en `Release` y validar OpenSpec.
