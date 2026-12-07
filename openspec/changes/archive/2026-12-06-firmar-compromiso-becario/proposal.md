# Proposal

## Why

Cuando un programa de becas exige la firma de un compromiso (`RF-17`), la beca creada tras aceptar la oferta (`HU-16.1`) permanece en estado *Otorgada* y requiere la aceptación electrónica del becario titular antes de activarse y habilitar los desembolsos (`HU-17.2`, `HU-20.1`). Actualmente `S4` solo contempla la activación directa cuando el programa no exige compromiso (`S10`), pero aún no modela ni expone la consulta ni la firma del compromiso del becario.

Este incremento implementa `HU-17.2` dentro de `S4` (respetando que `HU-17.1` pertenece a `Programa` en `S2`, según el reparto oficial del equipo y `MATRIZ_73_HU_ARQUITECTURA.csv`), aplicando la aceptación electrónica en plataforma sin proveedor externo de firma ni OTP/2FA (`S7`), la transición única `Otorgada -> Activa` (`S10`, `DDD_v3.3 §11b, §15.2, §17`), la inmutabilidad del registro de decisión (`RF-35`, `HU-35.1`, `ADR-12`), la titularidad exclusiva (`RF-37`), la estructura interna reorganizada de `S4` (`ADR-04`), el aislamiento de esquema (`ADR-05`), la máquina de estados en dominio (`ADR-08`), la mensajería transaccional (`ADR-13`) y el control de concurrencia optimista (`ADR-16`, `ADR-25`).

## What Changes

- **Dominio de `Beca` (`DDD_v3.3 §11b`):**
  - Incorporar el Value Object inmutable `Compromiso` (condiciones firmadas y fecha/hora de firma) y las propiedades `ExigeCompromiso` y `CompromisoPendiente` dentro del agregado `Beca`, manteniendo la firma opcional del constructor compatible con `UniversidadId` (`PR #19`).
  - Implementar `Beca.FirmarCompromiso(condiciones, ahoraUtc)`, que valida exigencia, ausencia de firma previa y estado *Otorgada*, registra `CompromisoFirmado` y ejecuta la transición única `Beca.Activar(ahoraUtc)` (`Otorgada -> Activa`, `S10`).
  - Reforzar `Beca.ExigirDesembolsosPermitidos()` para impedir desembolsos mientras exista `CompromisoPendiente` (preparando `RF-19`/`RF-20`), sin bloquear programas que no exigen compromiso.
- **Consulta y firma electrónica (`Api` / `Application`):**
  - Exponer `GET /api/v1/becas/{becaId}/compromiso` (accesible para el becario titular y el coordinador responsable del programa) mostrando si exige compromiso, su estado (`NoExigido`, `Pendiente` o `Firmado`), las condiciones y los datos de firma.
  - Exponer `POST /api/v1/becas/{becaId}/compromiso/firmar` restringido exclusivamente al becario titular, sin exigir OTP ni verificación en dos pasos.
- **Persistencia y proyección local (`s4_becas`):**
  - Persistir `exige_compromiso` y el objeto de valor `Compromiso` en `s4_becas.becas` mediante migración EF Core (`AgregarCompromisoBeca`), además de `condiciones_compromiso` en `s4_becas.referencia_programas` separado de las condiciones de permanencia (`HU-17.1`).
- **Trazabilidad e integración:**
  - Registrar `RegistroDecision` (`COMPROMISO_FIRMADO`, `RF-35`) y publicar `BecaActivadaV1` (con `UniversidadId` para `S5`) + `DecisionRegistradaV1` en la misma transacción (`Outbox`).
  - Documentar el contrato de `CompromisoRequerido` (`HU-17.1`) y los puntos de integración en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.

## Capabilities

### New Capabilities

### Modified Capabilities
- `becas`: se incorporan los requisitos de firma electrónica del compromiso del becario y transición *Otorgada* → *Activa*, consulta del compromiso pendiente o firmado, titularidad exclusiva del becario titular y trazabilidad inmutable (`RF-17`, `HU-17.2`, `RF-35`).

## Impact

- **Servicios afectados:** únicamente `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/` en `Domain`, `Application`, `Infrastructure`, `Api`, pruebas `Unit`/`Integration`/`Architecture` y `INTEGRACION_EQUIPO.md`).
- **Contratos y catálogos:** se documentarán `GET /api/v1/becas/{becaId}/compromiso` y `POST /api/v1/becas/{becaId}/compromiso/firmar` en `contracts/openapi.yaml`.
- **Servicios y bloques compartidos sin modificaciones:** `S1`, `S2` (donde Jesús implementará `HU-17.1` sobre `Programa`), `S3`, `S5` (ya consume `BecaActivadaV1` con `UniversidadId`), `S6`, `Ascenso.Contracts` (`BecaActivadaV1` ya existe) y `Ascenso.SharedKernel` (`TipoDecision.COMPROMISO_FIRMADO` ya existe).
