# Proposal

## Why

Los servicios `S1.Identidad`, `S2.CatalogoFondos` y `S6.ComunicacionesReporteria` concentraban múltiples endpoints Minimal API, manejo de excepciones y helpers repetidos en `Program.cs` (hasta 1,044 líneas en `S2`), además de tener todas las configuraciones EF Core inline en `CatalogoFondosDbContext` (512 líneas) y bloques duplicados en `FlujoAutenticacion2Fa`, `ComandosPrograma` y `ComandosPresupuesto`.

Adicionalmente, las suites `*UnitTests` de `S1`, `S2` y `S6 (RF-33)` probaban únicamente agregados de `Domain`, dejando los handlers de `Application` con cobertura unitaria de 0% en `S1`, 5.6% en `S2` y 0% en `RF-33` de `S6`, y `ProyectorEventosImpacto` solo deserializaba JSON plano sin soportar el envoltorio `IntegrationEventEnvelope` emitido por `S4`.

## What Changes

- **Refactorización `S2.CatalogoFondos`:** modularizar `Program.cs` (1,044 → 37 líneas) en `Endpoints/` con helper `ConActorAsync` y corregir el mensaje fijo de `DbUpdateConcurrencyException`; extraer configuraciones Fluent API de `CatalogoFondosDbContext` (512 → 51 líneas) a clases `IEntityTypeConfiguration<T>`; separar `ComandosPrograma` y `ComandosPresupuesto` eliminando duplicación (`ObtenerOCrearPresupuestoAsync`).
- **Refactorización `S1.Identidad`:** modularizar `Program.cs` (350 → 31 líneas) en `Endpoints/` y extraer `EmisorDesafio2Fa.EmitirYEnviarAsync` en `FlujoAutenticacion2Fa` eliminando tres copias del flujo de emisión/invalidación 2FA.
- **Refactorización y ajuste `S6.ComunicacionesReporteria`:** modularizar `Program.cs` (340 → 39 líneas) en `Endpoints/` y soportar `IntegrationEventEnvelope` (`payload`) con fallback a JSON plano en `ProyectorEventosImpacto`.
- **Pruebas unitarias de `Application`:** agregar pruebas aisladas con dobles en memoria en `S1.Identidad.UnitTests`, `S2.CatalogoFondos.UnitTests` y `S6.ComunicacionesReporteria.UnitTests` (`RF-33`), más prueba de envoltorio en `ProyectorEventosImpactoTests`.

## Capabilities

### New Capabilities

<!-- Ninguna: refactorización interna y ampliación de cobertura de pruebas (skip_specs). -->

### Modified Capabilities

<!-- Ninguna: se preservan todas las rutas, contratos HTTP, eventos y migraciones. -->

## Impact

- **Servicios tocados:** `S1.Identidad`, `S2.CatalogoFondos` y `S6.ComunicacionesReporteria` (solo módulos de Jesús + modularización no disruptiva de `S6/Program.cs`).
- Sin cambios en `S3`, `S4`, `S5`, `building-blocks/`, `contracts/`, `Directory.Packages.props` ni migraciones EF Core.
