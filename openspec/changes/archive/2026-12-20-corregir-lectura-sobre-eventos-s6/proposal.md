# Proposal

## Why

`contracts/EVENTOS_E_INTERFACES.md` (ADR-13) dice que todo evento de integración viaja en el sobre común `IntegrationEventEnvelope`, con el evento en la propiedad `payload`. S4 y S5 ya publican así desde su Outbox (`BecaRepositoryEfCore.CrearMensaje`, `UnidadAtomicaDecisiones`); S2 y S3 todavía publican el evento solo. En S6, los proyectores de `RF-28` y `RF-36` aceptan las dos formas, pero otros tres leen el JSON completo como si fuera el evento:

- `ProyectorEventosImpacto` (`RF-33`, `HU-33.1`), en `PeriodoMarcadoActual.v1`, `AporteRegistrado.v1` y `PagoConfirmado.v1`;
- `ProyectorEstadoFinanciero` (`RF-23`, `HU-23.1`), en sus 15 eventos;
- `ProyectorConsolidadoInstitucional` (`RF-34`, `HU-34.1`), en sus 11 eventos.

Con un evento dentro del sobre, todos los campos quedan con su valor por defecto. En el entorno local se observó:

- cada `PagoConfirmado.v1` de S4 queda en un bucle de reintentos con `23502: null value in column "moneda" of relation "proyeccion_desembolsos_impacto" violates not-null constraint`;
- el estado financiero y el consolidado proyectan los eventos de S4 con `Guid.Empty` y sin moneda ni monto, así que el estado financiero del programa sale en 0.

Esto incumple requisitos vigentes: «Consulta del estado financiero por programa (HU-23.1)» y los demás de `HU-23.1` en `reportes`; «Vista general consolidada de todos los programas (HU-34.1)», «El presupuesto desembolsado solo incluye desembolsos confirmados (HU-34.1)» y «Becario activo derivado del estado de la beca (HU-34.1)» en `reportes`; y «Consumo idempotente con Inbox en S6 para proyecciones CQRS de impacto» en `mensajeria-outbox-rabbitmq`. Es una corrección: devuelve el comportamiento que esas specs ya piden, sin requisitos nuevos.

## What Changes

- Nuevo lector compartido `LectorEventoIntegracion` (clase interna de `Infrastructure/Mensajeria/` en S6). Si el JSON es un objeto con la propiedad `payload` y esta es un objeto, deserializa ese `payload`; si no, deserializa el JSON completo. Es la misma regla que ya usan `ProyectorLineaTiempoBeca` y `ProyectorAuditoriaDecisiones`.
- `ProyectorEventosImpacto`, `ProyectorEstadoFinanciero` y `ProyectorConsolidadoInstitucional` leen sus eventos con ese lector. `ProyectorLineaTiempoBeca` y `ProyectorAuditoriaDecisiones` pasan a usarlo también, sin cambiar su comportamiento.
- Pruebas de integración que entregan a cada proyector afectado eventos dentro del sobre real y comprueban los valores proyectados. Las pruebas que entregan el evento solo se conservan: S2 y S3 publican así.
- Nota en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` con el acuerdo pendiente con los dueños de cada proyector, y el aviso de que los datos ya proyectados con `Guid.Empty` deben reproyectarse.

## Capabilities

### New Capabilities

<!-- Ninguna: es una corrección que devuelve el comportamiento ya especificado (skip_specs). -->

### Modified Capabilities

<!-- Ninguna: los requisitos de `reportes` y `mensajeria-outbox-rabbitmq` no cambian. -->

## Impact

- **S6:** `Infrastructure/Mensajeria/` (lector nuevo y los cinco proyectores), pruebas de integración de los tres proyectores afectados e `INTEGRACION_EQUIPO.md`.
- **S1–S5:** sin cambios. Los productores siguen publicando igual.
- **Contratos (`Ascenso.Contracts`) y Shared Kernel:** sin cambios. Solo se aplica el sobre que ya fija `EVENTOS_E_INTERFACES.md`.
- **Sin cambios** en rutas, colas, migraciones de EF Core, índices de MongoDB ni YARP.
- **Datos ya proyectados:** los eventos de S4 que S6 ya consumió con este error quedaron marcados en `ef_inbox` y `ci_inbox` y no vuelven a llegar. Sus documentos en `ef_*` y `ci_*` siguen con `Guid.Empty` hasta que se reproyecten. El repositorio no tiene un mecanismo de reproyección: es el pendiente compartido de `RF-28` (acuerdo 5), `RF-23` (acuerdo 4) y `RF-36` (acuerdo 5) en `INTEGRACION_EQUIPO.md`. Mientras tanto, en desarrollo se reconstruye el entorno con `docker compose`. `PagoConfirmado.v1` en la proyección de impacto no necesita reproyección: nunca se marcó en el Inbox y se reencola hasta que se procese bien.
