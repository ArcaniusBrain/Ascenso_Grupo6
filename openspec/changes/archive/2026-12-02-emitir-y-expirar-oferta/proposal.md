# Proposal

## Why

El ciclo de becas en `S4` ya permite aceptar y rechazar ofertas (`RF-16`), pero aún falta la primera mitad del ciclo de vida de `Oferta`: emitir formalmente una oferta tras seleccionar a un postulante (`RF-15`, `HU-15.1`), consultar su detalle vigente o expirado (`HU-15.1`), expirarla automáticamente cuando vence su fecha límite a las `23:59` (`UTC-4`) (`HU-15.2`) y responder a la conciliación segura de reservas iniciada por `S2` (`ADR-26`).

Este incremento cierra `RF-15` aplicando las reglas de monto fijo por periodo (`C1`), compromiso de presupuesto por toda la duración de la beca (`R11`, `R32`, `RF-12` / `HU-12.1`), límite horario `UTC-4` (`R20`), guardado de la carta de otorgamiento con atomicidad de negocio y compensación (`ADR-06`, `DDD_v3.3 §16.4a`), trazabilidad inmutable con actor humano o `Sistema` (`RF-35` / `HU-35.1`, `ADR-12`), permisos estrictos por programa (`RF-37`), consistencia bajo concurrencia (`ADR-16`), comunicaciones internas `S4 <-> S2` (`ADR-02`, `ADR-26`) y mensajería transaccional (`ADR-13`), apoyándose en el esqueleto de `Oferta` y en el alojamiento de `Hangfire` ya disponibles en `S4` (`DDD_v3.3 §11a, §15.3, §17`).

## What Changes

- **Emisión formal de oferta (`HU-15.1`, `RF-15`)**:
  - Exponer `POST /api/v1/ofertas` restringido al coordinador responsable del programa (sin OTP ni código de verificación adicional), validando postulación seleccionada *En evaluación*, condiciones de permanencia definidas en el programa y ausencia de otra oferta pendiente para la misma postulación.
  - Invocar de forma síncrona la reserva autoritativa en `S2` (`POST /internal/v1/fondos/reservas`, `R32`) para comprometer cupo y monto total de toda la duración, guardar la carta mediante puerto de almacenamiento privado (`ReferenciaArchivo`, compensando con `POST /internal/v1/fondos/reservas/{reservaId}/liberar` ante fallo), persistir `Oferta` (`OfertaFactory.Emitir`), registrar `RegistroDecision` (`OFERTA_EMITIDA`) y publicar `OfertaEmitidaV1`.
- **Consulta de detalle de oferta (`HU-15.1` Escenarios 5 y 6)**:
  - Agregar `GET /api/v1/ofertas/{ofertaId}` para el postulante titular y el coordinador responsable del programa, exponiendo monto por periodo, duración, monto total, condiciones de permanencia, fecha límite, referencia privada de carta y estado vigente o expirado (`"Esta oferta expiró el dd/MM/yyyy."`).
- **Expiración automática de ofertas vencidas (`HU-15.2`, `RF-15`)**:
  - Implementar tarea programada idempotente en `Hangfire` (schema `s4_becas`) que detecta ofertas `Pendiente` vencidas después de las `23:59` (`UTC-4`), ejecuta `Oferta.Expirar` con control de concurrencia optimista (`Version`) frente a respuestas simultáneas, registra `RegistroDecision.CrearAutomatica` (`OFERTA_EXPIRADA`, actor `Sistema`, motivo `"oferta expirada"`), publica `OfertaExpiradaV1` (para que `S3` pase la postulación a *Retirada* y evalúe al siguiente candidato en lista de espera según `HU-10.2`) y libera la reserva en `S2` (`EXPIRACION`).
- **Conciliación segura `S2 -> S4` (`ADR-26`)**:
  - Exponer `GET /internal/v1/reservas/{reservaId}/vinculo` protegido por frontera privada (`ofertas.consultar-vinculo`) para responder al reconciliador de reservas huérfanas ya implementado en `S2`.

## Capabilities

### New Capabilities

### Modified Capabilities
- `ofertas`: se incorporan los requisitos de emisión formal de ofertas con reserva presupuestaria y compensación (`HU-15.1`), consulta del detalle de la oferta vigente o expirada (`HU-15.1`), expiración automática al vencer la fecha límite `23:59 UTC-4` con liberación de reserva (`HU-15.2`) y trazabilidad inmutable de emisión y expiración (`RF-35`).

## Impact

- **Servicios afectados**: únicamente `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/` en `Domain`, `Application`, `Infrastructure`, `Api`, pruebas `Unit`/`Integration` y documentación en `INTEGRACION_EQUIPO.md`).
- **Integraciones directas ya existentes en el repositorio**:
  - `S2` (`Ascenso.S2.CatalogoFondos`): ya expone `POST /internal/v1/fondos/reservas`, `POST /internal/v1/fondos/reservas/{reservaId}/liberar` y consume `GET /internal/v1/reservas/{reservaId}/vinculo` (`ConsultorVinculoReservaS4Http`).
  - `Ascenso.Contracts` (`EventosBecasV1.cs`) y `Ascenso.SharedKernel` (`ReferenciaArchivo`, `FechaLimite`): ya contienen `OfertaEmitidaV1`, `OfertaExpiradaV1` y los value objects necesarios; **no se modifican**.
  - `S1`, `S3`, `S5` y `S6`: **no se modifican**. Los módulos externos aún ausentes (`Firebase Storage`, proyección entrante de `PostulacionSeleccionadaV1` / lista de espera en `S3`, condiciones de permanencia desde `S2` y consumo de `S6`) quedan detrás de puertos e infraestructura desacoplada y documentados en `INTEGRACION_EQUIPO.md`.
- **Contratos**: se documentará `GET /api/v1/ofertas/{ofertaId}` en `contracts/openapi.yaml` (`POST /api/v1/ofertas` y `GET /internal/v1/reservas/{reservaId}/vinculo` ya existen en `contracts/openapi.yaml` y `contracts/openapi-interno.yaml`).
