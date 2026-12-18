# Integración del Equipo — S2 · Catálogo y Fondos (`Ascenso.S2.CatalogoFondos`)

Este documento registra cómo se conecta el trabajo de otros integrantes con S2 (dueño: Jesús, `DDD_v3.3.md` §2.2).

---

## `RF-34` · Reporte consolidado institucional (S6, Sebas)

S2 publica `PeriodoAbierto.v1` al abrir un periodo, para que el reporte de S6 conozca **todos** los periodos del calendario y no solo el actual (`HU-34.1` FA-4). El cambio no toca el dominio, las rutas ni las migraciones. Ver `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Evento nuevo `PeriodoAbiertoV1` en `building-blocks/Ascenso.Contracts` (fila 1 de S6) | Todo el equipo | `Ascenso.Contracts` es compartido. | **Pendiente** |
| 2 | Publicar `PeriodoAbierto.v1` por Outbox desde `AbrirPeriodoHandler`, en la misma transacción (fila 2 de S6) | Jesús | El cambio vive en S2. | **Pendiente** |
| 3 | Migrar más adelante las proyecciones de `RF-33` a MongoDB y descontar `PagoFallido.v1`/`PagoDevuelto.v1` en su proyector (fila 7 de S6) | Jesús | Defecto y desviación de `ADR-07` detectados al planificar `RF-34`; fuera de este PR. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.
