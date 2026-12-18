# Integración del Equipo — S6 · Comunicaciones y Reportería (`Ascenso.S6.ComunicacionesReporteria`)

Este documento registra cómo se conecta el trabajo de cada integrante en S6 con el resto del equipo. S6 se reparte por consumidor sobre la base de envíos que monta Daniel (`DDD_v3.3.md` §2.2).

---

## `RF-34` · Reporte consolidado institucional (`generar-reporte-institucional`, `mostrar-reporte-institucional`)

- **Dueño:** Sebas (`DDD_v3.3.md` §2.2).
- **Lectura CQRS:** colecciones `ci_*` y `consolidado_institucional` en MongoDB (`LecturaMongo`, `ADR-07`, `D-14`), escritas solo por `ProyectorConsolidadoInstitucional`, con la cola `s6.consolidado-institucional`.
- **Rutas:** `POST /api/v1/reportes/institucional` y `GET /api/v1/reportes/institucional/{solicitudId}`, solo para `DIRECCION`.
- **Eventos que consume:** `PeriodoAbierto.v1`, `PeriodoMarcadoActual.v1`, `PostulacionRecibida.v1`, `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1`, `PagoDevuelto.v1` y `AporteRegistrado.v1`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Eventos nuevos `PostulacionRecibidaV1` y `PeriodoAbiertoV1`, y propiedades opcionales (`PostulacionId` en `BecaActivadaV1`; `CodigoPeriodo` en `BecaSuspendidaV1`, `BecaRevocadaV1`, `BecaInactivadaV1`, `PagoConfirmadoV1`, `PagoFallidoV1` y `PagoDevueltoV1`) en `building-blocks/Ascenso.Contracts` | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige el acuerdo de todos (`openspec/config.yaml`). Los cambios son aditivos y compatibles con v1. | **Pendiente** |
| 2 | Publicar `PeriodoAbierto.v1` desde `AbrirPeriodoHandler` de S2, sin cambios de dominio, ruta ni migración | Jesús (dueño de S2) | El cambio vive en un servicio de otro integrante. Sin el evento, S6 no distingue un periodo pasado de uno inexistente (`HU-34.1` FA-4). | **Pendiente** |
| 3 | Publicar `PostulacionRecibida.v1` desde `CrearPostulacionHandler` de S3, con la universidad y la carrera de la copia del perfil y sin cédula ni datos socioeconómicos. Alinear el texto de la carrera de la copia con `CarreraElegible` de S2 | Daniel y Diego (S3) | El cambio vive en un servicio de otros integrantes. El desglose por carrera compara nombres normalizados porque la copia guarda la carrera en texto libre. | **Pendiente** |
| 4 | Llenar `PostulacionId` (`AceptarOferta`; `FirmarCompromisoBeca` con un `IOfertaRepository` opcional en el constructor) y `CodigoPeriodo` (`ConfirmarPago`, `ResolverDesembolso`, `MarcarIncidenciaDesembolso`) en los handlers de S4 | Leonel (S4, `RF-15` a `RF-20`) | Son handlers de otro integrante. En los de Sebas, `ReanudarBeca` llena `PostulacionId` en el mismo PR; `SuspenderBeca` y `RevocarBeca` no llenan `CodigoPeriodo` porque S4 no conoce el periodo actual, y S6 lo resuelve por el instante del evento. | **Pendiente** |
| 5 | `MongoDB.Driver` 3.14.2 y `Testcontainers.MongoDb` 4.17.0 en `Directory.Packages.props` | Todo el equipo | `Directory.Packages.props` es un archivo crítico para `pr-guardrails`. Lo comparte con `RF-28` (`consultar-linea-tiempo-beca`). | **Pendiente** |
| 6 | El panel `RF-40` reutiliza las colecciones `ci_*` en vez de montar otro mecanismo de agregados | Diego (`RF-40`) | El Anexo A de `HU-40.1` pide un solo mecanismo de agregados para `RF-34` y `RF-40`. | **Pendiente** |
| 7 | Migrar más adelante las proyecciones de `RF-33` de PostgreSQL a MongoDB y corregir que su proyector no descuenta `PagoFallido.v1`/`PagoDevuelto.v1` | Jesús (`RF-33`) | Fuera del alcance de este PR; `ADR-07` y la decisión del usuario del 17-dic-2026 fijan MongoDB para las proyecciones de S6. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.
