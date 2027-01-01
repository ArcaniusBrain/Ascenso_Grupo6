# Tasks: Migrar proyecciones de impacto a MongoDB y consumir pagos fallidos/devueltos

- [x] 1. Crear el módulo `Infrastructure/Lectura/Impacto/` (`IAlmacenProyeccionImpacto`, `DocumentosImpacto`, `ColeccionesImpacto`, `ProyeccionImpactoMongo`, `ImpactoDependencyInjection`, `InicializadorImpactoMongo`).
- [x] 2. Implementar `IAlmacenProyeccionImpacto` en `RepositorioProyeccionImpactoEfCore` con soporte de incidencias fuera de orden.
- [x] 3. Actualizar `ProyectorEventosImpacto`, `ConsumidorEventosImpactoRabbitMqWorker` y `DependencyInjection` para consumir `PeriodoAbierto.v1`, `PagoFallido.v1` y `PagoDevuelto.v1` y usar `PagoConfirmadoV1.CodigoPeriodo`.
- [x] 4. Agregar pruebas SQLite, pruebas MongoDB (Testcontainers) y prueba de arquitectura para `RF-33`.
- [x] 5. Actualizar `openspec/specs/reportes-impacto-donantes/spec.md` y validar compilación, pruebas y OpenSpec.
