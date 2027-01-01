## ADDED Requirements

### Requirement: Verificación criptográfica fail-closed y sincronización de programas en S4 (H-8, H-1)

El servicio de Becas MUST verificar criptográficamente la firma (`HS256` o `RS256`) y la vigencia (`exp`/`nbf`) de los tokens M2M en sus endpoints internos `/internal/v1/*` rechazando en modo *fail-closed* tokens sin firma o expirados, SHALL sincronizar `referencia_programas` desde `ProgramaActualizado.v1`, `CompromisoRequerido.v1`, `CondicionesPermanenciaConfiguradas.v1` y `AporteRegistrado.v1` vía Inbox, y MUST fallar al arrancar en `Production` si falta `Seguridad:DatosPagoClaveBase64`.

#### Scenario: Rechazo de token interno con firma inválida o expirado en S4
- **GIVEN** un endpoint interno de `S4` protegido con `SeguridadInterna`
- **WHEN** se invoca con un JWT firmado con otra clave o con `exp` vencido
- **THEN** `S4` responde `401 Unauthorized`

#### Scenario: Sincronización automática de referencia de programa en S4 y fail-fast AES en producción
- **GIVEN** que `S2` publica `ProgramaActualizado.v1`, `CompromisoRequerido.v1`, `CondicionesPermanenciaConfiguradas.v1` y `AporteRegistrado.v1`
- **WHEN** `S4` procesa dichos eventos por Inbox y se intenta instanciar `CifradorDatosPagoAesGcm` en `Production` sin clave
- **THEN** `referencia_programas` queda sincronizada con nombre, alcance, modalidad, monto, compromiso, permanencia y presupuesto, y el cifrador lanza `InvalidOperationException` en `Production`
