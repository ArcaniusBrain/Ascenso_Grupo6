# Proposal

## Why

La prueba de integración `SolicitudesConcurrentesPorElMismoSaldo` (S4, `RF-26`, `HU-26.1`) falla de forma intermitente con `500` en lugar de `409`. Puso en rojo la CI de `main` después de #30 y la de #31. La prueba atiende dos solicitudes a la vez, pero todos los contextos comparten una sola `SqliteConnection` en memoria, que no admite uso simultáneo: `SQLite Error 5: unable to delete/modify user-function due to active statements`.

Es un defecto de la prueba. En producción, con PostgreSQL, cada solicitud usa su propia conexión. El error salta al crear la sesión, antes de ejecutar la regla de renovación.

## What Changes

- `RenovacionesApiTests` usa una base SQLite en un archivo temporal, con una conexión por contexto, en lugar de una conexión compartida en memoria. Es el mismo patrón de `PresupuestoCuposApiTests` (S2).
- No cambian los escenarios ni las aserciones, ni el código de producción.

## Capabilities

### New Capabilities

<!-- Ninguna: solo se corrige una prueba (skip_specs). -->

### Modified Capabilities

<!-- Ninguna. -->

## Impact

- **S4:** solo `tests/Integration/RenovacionesApiTests.cs`.
- Sin cambios en contratos, Shared Kernel, migraciones ni rutas.
