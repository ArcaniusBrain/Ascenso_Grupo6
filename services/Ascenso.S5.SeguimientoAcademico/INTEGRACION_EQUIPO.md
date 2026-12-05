# Integración del Equipo — S5 · Seguimiento Académico (`Ascenso.S5.SeguimientoAcademico`)

Este documento registra cómo se conecta el trabajo de **Sebas** en S5 (`RF-24`) con el de los demás integrantes. Indica los puntos exactos en el código y qué piezas están simuladas o sembradas hasta la integración.

---

## `RF-24` · Registrar el reporte académico (`registrar-reporte-academico`)

- **Estado:** `HU-24.1` implementada. `HU-24.2` implementada salvo el Escenario 2 / FA-1 (convenio sin intercambio de datos), que queda como pregunta abierta (ver abajo). `HU-24.3` (lotes por API) va en el cambio `recibir-reportes-academicos-por-api`.
- **Schema PostgreSQL:** `s5_seguimiento`, con la migración `InitialCreate`. Incluye `registro_decisiones` append-only (`RF-35`) y un trigger que impide `UPDATE` y `DELETE` sobre `reportes_academicos` (`HU-24.2` E5).
- **Agregados:** `PlazoReporte` (un plazo por programa y periodo, con índice único) y `ReporteAcademico` (append-only, calcula `Tardio` en UTC-4 con `FechaLimite`, conserva el texto del estado de matrícula y su clasificación según `ADR-29`).
- **Trazabilidad:** cada reporte deja un `RegistroDecision` `REPORTE_ACADEMICO` y publica `DecisionRegistrada.v1` y `ReporteAcademicoRegistrado.v1`, todo en la misma transacción.
- **Endpoints públicos** (documentados en `contracts/openapi.yaml`; YARP ya enruta los prefijos a `cluster-s5`):
  - `POST /api/v1/seguimiento/plazos-reporte` y `GET /api/v1/seguimiento/plazos-reporte`: coordinador del programa.
  - `GET /api/v1/seguimiento/periodos`: cualquier usuario autenticado.
  - `GET /api/v1/seguimiento/mis-becas`: becario.
  - `GET /api/v1/seguimiento/universidad/becarios`: enlace de universidad.
  - `GET /api/v1/seguimiento/alertas-entrega-tardia`: coordinador.
  - `POST /api/v1/reportes-academicos` y `GET /api/v1/reportes-academicos?becaId=`: becario dueño, enlace de la universidad de la beca o coordinador del programa (solo lectura).
- **Actor:** se toma de los claims (`sub`, rol, `programas`, `universidad_id`) o, detrás de YARP, de las cabeceras `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` y **`X-Actor-Universidad-Id`** (nueva).

### Referencias locales (ACL, no son agregados)

| Tabla en `s5_seguimiento` | Fuente | Estado |
|---|---|---|
| `referencia_becas` | `BecaActivada.v1` de S4 (consumidor `ProyectorReferenciasSeguimiento`, cola `s5.referencias-seguimiento`) | **Conectado** |
| `referencia_periodos` | `PeriodoMarcadoActual.v1` de S2, más la siembra de desarrollo | **Parcial** |
| `referencia_universidades` | Siembra de desarrollo (`SembradoDesarrollo:Universidades`) | **Pendiente S2** |
| `referencia_personas` | Siembra de desarrollo (`SembradoDesarrollo:Personas`) | **Pendiente S3** |

La siembra solo corre en `Development`, es idempotente y toma los datos de `appsettings.Development.json`, sin identificadores inventados.

**Formato de los mensajes.** El consumidor acepta el payload solo (como publica S2) o envuelto en `IntegrationEventEnvelope` (como publican S4 y S5), porque los productores no usan hoy el mismo formato.

### Conexiones por compañero

| Compañero | Qué conecta / comparte | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Jesús** (S2 — calendario y universidades) | Periodos registrados y vía de datos académicos del convenio. | `ProyectorReferenciasSeguimiento` (consume `PeriodoMarcadoActual.v1`); tablas `referencia_periodos` y `referencia_universidades` | 1) Publicar un evento de **periodo registrado** (hoy solo llega el periodo marcado como actual). 2) Publicar un evento de **universidad/convenio** con `UniversidadId`, nombre y `ViaDatosAcademicos`. 3) **Conflicto a resolver:** `HU-24.2` E2 / FA-1 rechaza al enlace cuando "el convenio no incluye intercambio de datos académicos", pero el DDD v3.3 (cambio #9) quitó `NINGUNA` y `ViaDatosAcademicos` solo admite `API` o `MANUAL`. Mientras no se decida, S5 no bloquea por la vía del convenio. |
| **Daniel** (S3 — postulante) | Nombre del becario para la alerta (`HU-24.1` E3) y dueño de la beca. | `referencia_personas`; `ReferenciaBecaSeguimiento.PropietarioUsuarioId` | 1) Confirmar que `PostulanteId` coincide con el `UsuarioId` del becario. Es la convención que ya usa S4 (`propietarioUsuarioId: beca.PostulanteId`) y que S5 replica. 2) Indicar qué evento publicará el nombre de la persona para reemplazar la siembra. |
| **Daniel** (S6 — notificaciones, `RF-29`) | Aviso al coordinador de la entrega tardía. | `ReporteAcademicoRegistrado.v1` (`Tardio`, `OrigenReporte`) en `building-blocks/Ascenso.Contracts/Eventos/EventosSeguimientoV1.cs` | Consumir el evento y avisar al coordinador del programa cuando `Tardio = true`. S5 ya expone la alerta para consulta en `GET /api/v1/seguimiento/alertas-entrega-tardia`. |
| **Daniel** (S6 — línea de tiempo, `HU-28.1`) | Reportes académicos en la línea de tiempo de la beca. | `DecisionRegistrada.v1` (`REPORTE_ACADEMICO`) | Proyectarlo en `linea_tiempo_beca`. |
| **Leonel** (S4 — `Beca` compartido) | `Beca.UniversidadId` y `BecaActivada.v1` con `UniversidadId`. | Ver `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` | Conservar `UniversidadId` en cualquier nueva vía de creación de becas. |
| **Frontend** (BFF Next.js) | Cabecera del enlace de universidad. | `frontend/src/lib/bff/proxy.ts` | Enviar `X-Actor-Universidad-Id` desde la sesión del enlace. Sin ella, S5 responde `403` (fail closed). |

### Decisiones provisionales (`design.md` §8 y §9)

- **Entrega sin fecha límite registrada:** el reporte se registra sin marca de tardío. Pendiente de confirmar con el cliente.
- **Varios reportes de la misma beca y periodo:** se aceptan y coexisten, todos append-only (Anexo B `HU-24.1` #1 y `HU-24.2` #2). `RF-25` decidirá cuál evalúa.
- **Estado de la beca:** no se filtra para entregar (Anexo B `HU-24.1` #2).
