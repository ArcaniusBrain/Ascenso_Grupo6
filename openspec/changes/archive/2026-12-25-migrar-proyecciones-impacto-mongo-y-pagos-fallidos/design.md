# Design: Proyección CQRS de reportes de impacto en MongoDB y reconciliación de pagos fallidos/devueltos

## Context

`S6` ya expone una infraestructura compartida `LecturaMongo` (`ADR-07`) reutilizada por `RF-28`, `RF-34`, `RF-23` y `RF-36`. Mientras tanto, `ConsentimientoDonante` y `SolicitudReporteImpacto` son agregados transaccionales que permanecen en PostgreSQL (`s6_comunicaciones`), pero las proyecciones de lectura de `RF-33` deben operar en MongoDB en despliegue.

## Decisions

1. **Separación de puerto de escritura `IAlmacenProyeccionImpacto`:** `ProyectorEventosImpacto` depende de `IAlmacenProyeccionImpacto` y `IRelojNegocio`, manteniendo una sobrecarga de constructor con `ComunicacionesDbContext` para compatibilidad con pruebas SQLite existentes.
2. **Selección automática por configuración (`ImpactoDependencyInjection`):**
   - Con `LecturaMongo:ConnectionString` configurado: registra `ColeccionesImpacto`, `ProyeccionImpactoMongo` (como `IRepositorioProyeccionImpacto` e `IAlmacenProyeccionImpacto`) e `InicializadorImpactoMongo` (`imp_periodos`, `imp_aportes`, `imp_becarios`, `imp_desembolsos`, `imp_reportes_academicos`, `imp_inbox`).
   - Sin `LecturaMongo`: registra `RepositorioProyeccionImpactoEfCore` como respaldo para desarrollo local y pruebas SQLite sin Docker.
3. **Privacidad por diseño en MongoDB (`R36/A6`):** `BecarioImpactoDocumento` omite por completo los campos socioeconómicos sensibles (`IngresoFamiliarSensible`, `ComposicionFamiliarSensible`).
4. **Tolerancia a llegada fuera de orden en pagos (`HU-20.2`, `HU-33.1`):**
   - `PagoFallido.v1` y `PagoDevuelto.v1` marcan `Estado = FALLIDO` / `DEVUELTO` vía upsert.
   - `PagoConfirmado.v1` usa `$setOnInsert` sobre `Estado = CONFIRMADO` (y en EF Core preserva el estado si ya existe), de modo que un `PagoConfirmado.v1` tardío nunca revierte una incidencia previa.
   - `ServicioAnonimizacionImpacto` ya suma únicamente desembolsos en estado `CONFIRMADO`, descontando automáticamente fallidos y devueltos.
5. **Resolución de periodo en `PagoConfirmado.v1`:** Se prioriza `evento.CodigoPeriodo` cuando viene poblado; solo si es nulo o vacío se recurre al último periodo proyectado o al semestre de `FechaPago`.
