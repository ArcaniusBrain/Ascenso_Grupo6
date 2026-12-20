# Proposal

## Why

El equipo financiero y Dirección necesitan conocer y exportar el estado real de los fondos de cada programa (presupuesto total, comprometido, desembolsado y disponible) para controlar la ejecución presupuestaria y compartir reportes agregados con los donantes sin exponer datos socioeconómicos individuales ni degradar las operaciones diarias. Este cambio implementa **RF-23** (**HU-23.1**, Escenarios 1–12 y FA-1–FA-5), respetando las decisiones del cliente **C1** (monto fijo por periodo), **C3** (beca *Inactiva*), **R27** (*Inactiva* no libera cupo ni presupuesto), **R31/A1** (renovación con monto fijado al solicitar), **R32/A2** (oferta reserva toda la duración de la beca), las reglas de **RF-12**, **RF-20**, **RF-21**, **RF-22**, **RF-33** y **RF-37**, el Anexo A (aislamiento de la reportería y exportación desde el mismo *snapshot* consultado), el modelo de dominio `DDD_v3.3.md` (§14, §18.2 `estado_financiero` / `IConsultaEstadoFinanciero`, D-10 y D-14) y los ADR-02, ADR-05, ADR-07, ADR-09, ADR-13 y ADR-27.

## What Changes

- Se agrega en **S6 (`Ascenso.S6.ComunicacionesReporteria`)** el modelo de lectura CQRS `estado_financiero` en MongoDB (`ef_*`, base `ascenso_lectura`), reutilizando la infraestructura `LecturaMongo` ya existente en S6, con degradación `503 LECTURA_NO_DISPONIBLE` si MongoDB no está configurado.
- Se agrega un proyector idempotente y tolerante a desorden de llegada con cola RabbitMQ dedicada `s6.estado-financiero` (Inbox `ef_inbox`) que consume los eventos de integración ya publicados por S2 y S4 (`AporteRegistrado.v1`, `OfertaEmitida.v1`, `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1`, `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaInactivada.v1`, `BecaRevocada.v1`, `RenovacionSolicitada.v1`, `RenovacionAprobada.v1`, `RenovacionRechazada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1` y `PagoDevuelto.v1`), sin modificar `Ascenso.Contracts`.
- Se agrega el servicio de dominio puro `CalculadoraEstadoFinanciero` que calcula presupuesto total, comprometido (becas otorgadas no desembolsadas, ofertas pendientes y renovaciones pendientes que exceden la duración original), desembolsado (solo pagos confirmados sin incidencia), disponible y conteos agregados por estado de beca, excluyendo datos socioeconómicos individuales.
- Se agrega consulta con *snapshot* inmutable (`GET /api/v1/reportes/financiero/programas/{programaId}`) y exportación asíncrona en segundo plano (`POST /api/v1/reportes/financiero/programas/{programaId}/exportaciones`, `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}`, `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}/archivo`) basada exactamente en ese *snapshot*, en formato `CSV` (UTF-8 con BOM, por defecto) o `JSON` (opcional), detrás del puerto `IAlmacenamientoExportacionFinanciera` (persistido en MongoDB por ahora y desacoplado de Firebase Storage `D3`).
- Se restringe el acceso únicamente a `FINANZAS` y `DIRECCION` (`403` para cualquier otro rol), con alcance global para `DIRECCION` y alcance acotado a `X-Actor-Programas` para `FINANZAS` cuando viene informado.
- Se actualizan `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md`, `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv` y `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` (acuerdos y avisos concretos por compañero y zona exacta).

## Capabilities

### New Capabilities
<!-- Ninguna: se reutiliza la capacidad `reportes` del catálogo. -->

### Modified Capabilities
- `reportes`: agrega los requisitos de consulta agregada, tratamiento de ofertas/renovaciones pendientes, becas suspendidas/inactivas/revocadas, exclusión de desembolsos fallidos o devueltos, exportación asíncrona desde el mismo *snapshot*, confidencialidad agregada y control de acceso de `HU-23.1` (`RF-23`).

## Impact

- **Servicios afectados:** únicamente **S6** (`services/Ascenso.S6.ComunicacionesReporteria`).
- **Sin cambios en:** `S1`, `S2`, `S3`, `S4`, `S5`, `Ascenso.SharedKernel`, `Ascenso.Contracts`, `Directory.Packages.props` ni `gateway/` (YARP ya enruta `/api/v1/reportes/{**catch-all}` hacia `cluster-s6`).
- **Sin migración EF Core:** toda la proyección, *snapshots*, exportaciones e Inbox viven en MongoDB (`ef_*`).
- **Contratos y documentación afectados:** `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md`, `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv` y `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`.
- **Coordinación pendiente documentada:** ausencia de `ProgramaCreado.v1` en S2 (Jesús), preguntas abiertas del Anexo B de `HU-23.1` (programas asignados a `FINANZAS`, formato/persistencia y Firebase Storage `D3`, sin desglose por donante) y estrategia de reproyección histórica de eventos (Jesús, Leonel, Daniel y Diego).
