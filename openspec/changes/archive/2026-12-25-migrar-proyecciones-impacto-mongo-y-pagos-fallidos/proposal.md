# Proposal: Migrar proyecciones CQRS de reportes de impacto a MongoDB y consumir pagos fallidos/devueltos

## Why

El módulo de reportes de impacto a donantes (`RF-33`, `HU-33.1`) en `Ascenso.S6.ComunicacionesReporteria` tenía dos brechas frente a la arquitectura y al contrato de eventos:

1. Sus proyecciones de lectura (`periodos`, `aportes`, `becarios`, `desembolsos`, `reportes_academicos`) solo se almacenaban en PostgreSQL/EF Core, mientras el resto de los modelos de lectura CQRS de `S6` (`RF-23`, `RF-28`, `RF-34`, `RF-36`) ya operan sobre MongoDB (`LecturaMongo`, `ADR-07`).
2. `ProyectorEventosImpacto` y `ConsumidorEventosImpactoRabbitMqWorker` únicamente consumían `PeriodoMarcadoActual.v1`, `AporteRegistrado.v1` y `PagoConfirmado.v1`, sin actualizar la proyección cuando S4 publica `PagoFallido.v1`, `PagoDevuelto.v1` o `PeriodoAbierto.v1`, ni priorizar `CodigoPeriodo` explícito de `PagoConfirmado.v1`.

## What Changes

- Agregar el adaptador `Lectura/Impacto` en `Ascenso.S6.ComunicacionesReporteria.Infrastructure` (`ColeccionesImpacto`, `DocumentosImpacto`, `ProyeccionImpactoMongo`, `ImpactoDependencyInjection`, `InicializadorImpactoMongo`) con colecciones `imp_*` en MongoDB cuando `LecturaMongo:ConnectionString` está configurado, conservando `RepositorioProyeccionImpactoEfCore` como respaldo para entornos locales o pruebas sin MongoDB.
- Introducir el puerto interno `IAlmacenProyeccionImpacto` para desacoplar `ProyectorEventosImpacto` del motor de persistencia.
- Extender `ProyectorEventosImpacto` y `ConsumidorEventosImpactoRabbitMqWorker` para consumir `PeriodoAbierto.v1`, `PagoFallido.v1` y `PagoDevuelto.v1` (además de los tres eventos existentes), tolerando llegada fuera de orden e idempotencia Inbox, y usando `PagoConfirmadoV1.CodigoPeriodo` cuando viene informado.
- Añadir pruebas de integración SQLite y MongoDB (Testcontainers) y prueba de arquitectura para `RF-33`.

## Impact

- Servicio afectado: `services/Ascenso.S6.ComunicacionesReporteria` (Infrastructure y tests).
- Sin cambios en contratos compartidos (`building-blocks/`), sin migraciones nuevas en PostgreSQL y sin impacto en el frontend.
