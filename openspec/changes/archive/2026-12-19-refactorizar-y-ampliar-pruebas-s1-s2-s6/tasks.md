# Tasks

## 1. Refactorización estructural en S1, S2 y S6

- [x] 1.1 Modularizar `S2.CatalogoFondos.Api/Program.cs` en `Endpoints/`, extraer `IEntityTypeConfiguration<T>` de `CatalogoFondosDbContext` y separar `ComandosPrograma` y `ComandosPresupuesto` eliminando duplicación.
- [x] 1.2 Modularizar `S1.Identidad.Api/Program.cs` en `Endpoints/` y extraer `EmisorDesafio2Fa` en `FlujoAutenticacion2Fa`.
- [x] 1.3 Modularizar `S6.ComunicacionesReporteria.Api/Program.cs` en `Endpoints/` y soportar `IntegrationEventEnvelope` en `ProyectorEventosImpacto`.

## 2. Ampliación de pruebas unitarias y verificación

- [x] 2.1 Agregar pruebas unitarias aisladas de handlers de `Application` en `S1.Identidad.UnitTests`, `S2.CatalogoFondos.UnitTests` y `S6.ComunicacionesReporteria.UnitTests` (`RF-33`), más prueba de `IntegrationEventEnvelope` en `ProyectorEventosImpactoTests`.
- [x] 2.2 Compilar `Ascenso.sln` en `Release` (0 advertencias, 0 errores), ejecutar todas las pruebas unitarias, de arquitectura y de integración afectadas, y verificar mejora de cobertura con `coverlet.collector`.
