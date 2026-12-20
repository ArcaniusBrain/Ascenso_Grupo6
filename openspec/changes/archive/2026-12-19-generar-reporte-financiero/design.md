# Design

## Context

La motivación y alcance están en `proposal.md`. Estado observado en `main` (`7ffffa5`):

- **S6 (`Ascenso.S6.ComunicacionesReporteria`)** ya cuenta con la infraestructura CQRS de lectura en MongoDB (`LecturaMongo`: `MongoDB.Driver` 3.14.2, `Testcontainers.MongoDb` 4.17.0, `LecturaMongoOptions`, `LecturaMongoDependencyInjection`, base `ascenso_lectura`), introducida por `RF-28` y `RF-34` con degradación `503 LECTURA_NO_DISPONIBLE` cuando MongoDB no está configurado.
- S6 ya aplica el patrón `Channel<Guid>` + `BackgroundService` en `ProcesadorReportesInstitucionalesWorker` y `ProcesadorReportesImpactoWorker`.
- **Gateway YARP** (`gateway/Ascenso.Gateway/appsettings.json`) ya enruta `/api/v1/reportes/{**catch-all}` hacia `cluster-s6`; no requiere cambios para `/api/v1/reportes/financiero/...`.
- **Contratos de eventos ya publicados** en `Ascenso.Contracts` (`S2` y `S4`):
  - `S2`: `AporteRegistrado.v1` (`ComandosDonante.cs`). **Observación:** `S2` hoy no publica `ProgramaCreado.v1`.
  - `S4`: `OfertaEmitida.v1`, `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1`, `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaInactivada.v1`, `BecaRevocada.v1`, `RenovacionSolicitada.v1`, `RenovacionAprobada.v1`, `RenovacionRechazada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1`, `PagoDevuelto.v1`.
- **Autoritativa en `S2`:** `PresupuestoPrograma.cs` protege `Disponible = Aportes - Otorgado - OfertasPendientes - RenovacionesPendientes >= 0` y no libera cupo ni presupuesto ante `BecaInactivada` (`R27`). En `S4`, una renovación dentro de la duración original no genera reserva adicional (`ExcedeDuracionOriginal == false`, `R32/A2`).
- **Pendiente técnico `D3`:** Firebase Storage desde .NET sigue abierto (`pendientes-v1.3.md`), por lo que el almacenamiento de archivos exportados debe quedar detrás de una interfaz sin acoplar el dominio ni agregar paquetes a `Directory.Packages.props`.

## Goals / Non-Goals

**Goals:**
- Modelo de lectura `estado_financiero` en MongoDB (`ef_*`) idempotente y tolerante a duplicados y desorden de llegada.
- Cálculo exacto y puro en Domain (`CalculadoraEstadoFinanciero`), consistente con `PresupuestoPrograma` (S2) y todos los escenarios de `HU-23.1`.
- Consulta que persiste un *snapshot* inmutable (`snapshotId`) y exportación asíncrona que genera el archivo **exclusivamente** desde ese *snapshot* (`Anexo A`).
- Formato `CSV` (UTF-8 con BOM, compatible con Excel) por defecto y `JSON` opcional, detrás de `IAlmacenamientoExportacionFinanciera`.
- Autorización estricta para `FINANZAS` y `DIRECCION` (`403` para cualquier otro rol).
- Documentación explícita en `INTEGRACION_EQUIPO.md` de acuerdos pendientes, decisiones provisionales y responsables por servicio.

**Non-Goals:**
- Modificar `S1`, `S2`, `S3`, `S4`, `S5`, `Ascenso.SharedKernel`, `Ascenso.Contracts`, `Directory.Packages.props` ni `gateway/`.
- Migrar `RF-33` a MongoDB ni alterar las colecciones `ci_*` (`RF-34`) o `linea_tiempo_beca` (`RF-28`).
- Implementar vistas en `frontend/`.
- Integrar Firebase Storage (`D3`) o generar PDF/XLSX (requeriría paquetes adicionales).
- Desglosar aportes por donante (pregunta abierta Anexo B #4) o emitir notificaciones por correo/SignalR (solo se expone el estado y aviso de disponibilidad en la API de exportación).
- Reproyección automática de eventos históricos previos al despliegue.

## Decisions

### D1. Capacidad y persistencia CQRS en MongoDB (`LecturaMongo`, `ADR-07`, `D-14`)
- Se reutiliza la capacidad `reportes` del catálogo de `openspec/config.yaml`.
- Se reutiliza la conexión `LecturaMongo` ya registrada en S6 (`ascenso_lectura`). No hay tablas PostgreSQL ni migración EF Core.
- Si `LecturaMongo:ConnectionString` está vacío, S6 arranca igual, no levanta proyector ni consumidor, y los endpoints `/api/v1/reportes/financiero/...` responden `503` con código `LECTURA_NO_DISPONIBLE` y el mismo mensaje genérico de `RF-28` y `RF-34` («La información no está disponible en este momento. Intenta más tarde.»), después de verificar la autorización.

### D2. Colecciones MongoDB (`ef_*`) e idempotencia ante desorden de llegada
Siguiendo el patrón de `RF-34` (`ci_*`) y `RF-28` (`lt_inbox`), como MongoDB standalone no ofrece transacciones multi-documento, cada efecto es idempotente por clave natural y la marca en `ef_inbox` se escribe **después** del efecto:

| Colección | `_id` | Contenido clave | Notas de desorden / idempotencia |
|---|---|---|---|
| `ef_aportes` | `aporteId` | `programaId`, `codigoPeriodo`, `monto` (`Decimal128`), `moneda`, `registradoEnUtc` | `ReplaceOne` con `IsUpsert = true`. |
| `ef_ofertas` | `ofertaId` | `programaId`, `montoTotalReservado`, `montoTotalAceptado`, `moneda`, `estadoFinal` (`null`/`ACEPTADA`/`RECHAZADA`/`EXPIRADA`), `ocurridoEnUtc` | `OfertaEmitida.v1` solo usa `SetOnInsert` para `estadoFinal` (`null`), nunca revierte un `estadoFinal` ya registrado. |
| `ef_becas` | `becaId` | `programaId`, `moneda`, `transiciones[]` (`eventId`, `estado`, `ocurridoEnUtc`), `montoNoDesembolsadoRevocado?` | Transiciones únicas por `eventId` (`Not ElemMatch` + `Push`). Estado vigente = última transición por `ocurridoEnUtc`; si existe `Revocada`, prevalece como estado terminal y conserva `montoNoDesembolsadoRevocado`. |
| `ef_renovaciones` | `solicitudRenovacionId` | `becaId`, `programaId`, `codigoPeriodo`, `excedeDuracionOriginal`, `monto`, `moneda`, `estadoFinal` (`null`/`APROBADA`/`RECHAZADA`) | `RenovacionSolicitada.v1` solo usa `SetOnInsert` para `estadoFinal` (`null`), nunca revierte `APROBADA` ni `RECHAZADA`. |
| `ef_pagos` | `pagoId` | `becaId`, `programaId?`, `monto`, `moneda`, `confirmado`, `incidencia` (`null`/`FALLIDO`/`DEVUELTO`) | `incidencia` nunca se borra si `PagoConfirmado.v1` llega después de `PagoFallido.v1` o `PagoDevuelto.v1`. |
| `ef_snapshots` | `snapshotId` | `programaId`, `moneda`, cifras calculadas, desglose por estado de beca, `calculadoEnUtc`, `sinMovimientos` | Inmutable: solo `InsertOne`. |
| `ef_exportaciones` | `exportacionId` | `programaId`, `snapshotId`, `formato`, `estado` (`PREPARANDO`/`LISTO`/`FALLIDO`), `mensaje`, `nombreArchivo`, `contentType`, `tamanoBytes`, `solicitadoPorUsuarioId`, `solicitadoEnUtc`, `completadoEnUtc` | Actualizado por el worker al finalizar. |
| `ef_archivos_exportacion` | `exportacionId` | `contentType`, `nombreArchivo`, `contenidoBytes`, `creadoEnUtc` | Respaldo local desacoplado detrás de `IAlmacenamientoExportacionFinanciera`. |
| `ef_inbox` | `s6.estado-financiero:{eventId}` | `consumidor`, `eventId`, `eventType`, `procesadoEnUtc` | Escrito después del efecto; ignora clave duplicada `11000`. |

Índices creados al arrancar (`InicializadorEstadoFinancieroMongo`): `programaId` en `ef_aportes`, `ef_ofertas`, `ef_becas`, `ef_renovaciones`, `ef_pagos`, `ef_snapshots` y `ef_exportaciones`; `estado` en `ef_exportaciones` (para reencolar `PREPARANDO` al arrancar); `becaId` en `ef_pagos`.

### D3. Cola RabbitMQ propia y eventos consumidos (sin cambios en `Ascenso.Contracts`)
Cola durable: `s6.estado-financiero`, enlazada al exchange topic `ascenso.eventos`. Se implementa en `ConsumidorEstadoFinancieroRabbitMqWorker` + `ProyectorEstadoFinanciero`. Si `RabbitMq:Host` o `LecturaMongo:ConnectionString` están vacíos, el worker queda inactivo.

| Evento (`routing key` / `eventType`) | Productor | Consumidores actuales + RF-23 | Versión | Efecto en `ef_*` |
|---|---|---|---|---|
| `AporteRegistrado.v1` | S2 | S2, S6 (RF-33, RF-34, **RF-23**) | v1 (sin cambio) | Upsert en `ef_aportes`. |
| `OfertaEmitida.v1` | S4 | S2, S3, S6 (**RF-23**) | v1 (sin cambio) | Upsert en `ef_ofertas` (`estadoFinal` nulo solo en insert). |
| `OfertaAceptada.v1` | S4 | S2, S3, S6 (**RF-23**) | v1 (sin cambio) | Marca `estadoFinal = ACEPTADA` y `montoTotalAceptado`. |
| `OfertaRechazada.v1` | S4 | S2, S3, S6 (**RF-23**) | v1 (sin cambio) | Marca `estadoFinal = RECHAZADA`. |
| `OfertaExpirada.v1` | S4 | S2, S3, S6 (**RF-23**) | v1 (sin cambio) | Marca `estadoFinal = EXPIRADA`. |
| `BecaActivada.v1` | S4 | S3, S5, S6 (RF-33, RF-34, **RF-23**) | v1 (sin cambio) | Registra transición `Activa` en `ef_becas`. |
| `BecaSuspendida.v1` | S4 | S3, S6 (RF-33, RF-34, **RF-23**) | v1 (sin cambio) | Registra transición `Suspendida` en `ef_becas`. |
| `BecaInactivada.v1` | S4 | S3, S4, S6 (RF-34, **RF-23**) | v1 (sin cambio) | Registra transición `Inactiva` en `ef_becas`. |
| `BecaRevocada.v1` | S4 | S2, S3, S4, S6 (RF-33, RF-34, **RF-23**) | v1 (sin cambio) | Registra transición `Revocada` y `montoNoDesembolsadoRevocado` en `ef_becas`. |
| `RenovacionSolicitada.v1` | S4 | S2, S6 (**RF-23**) | v1 (sin cambio) | Upsert en `ef_renovaciones` (`estadoFinal` nulo solo en insert). |
| `RenovacionAprobada.v1` | S4 | S2, S6 (**RF-23**) | v1 (sin cambio) | Marca `estadoFinal = APROBADA`. |
| `RenovacionRechazada.v1` | S4 | S2, S6 (**RF-23**) | v1 (sin cambio) | Marca `estadoFinal = RECHAZADA`. |
| `PagoConfirmado.v1` | S4 | S2, S6 (RF-33, RF-34, **RF-23**) | v1 (sin cambio) | Upsert en `ef_pagos` (`confirmado = true`, preserva `incidencia`). |
| `PagoFallido.v1` | S4 | S2, S6 (RF-34, **RF-23**) | v1 (sin cambio) | Marca `incidencia = FALLIDO`. |
| `PagoDevuelto.v1` | S4 | S2, S6 (RF-34, **RF-23**) | v1 (sin cambio) | Marca `incidencia = DEVUELTO`. |

Los mensajes de `PagoFallido.v1` y `PagoDevuelto.v1` no traen `programaId`; se asocian por `pagoId`/`becaId` y al consultar se resuelven los pagos del programa cruzando por `programaId` o `becaId` en `ef_becas`.

### D4. Fórmulas contables puras (`CalculadoraEstadoFinanciero` en Domain)
Para un `programaId` dado (y sin mezclar monedas; moneda tomada de los hechos del programa o `"USD"` si no hay movimientos):

- `PresupuestoTotal = Σ Aporte.Monto`
- `Desembolsado = Σ Pago.Monto` donde `confirmado == true` y `incidencia == null`
- `OfertasPendientes = Σ Oferta.MontoTotalReservado` donde `estadoFinal == null`
- `RenovacionesPendientes = Σ Renovacion.Monto` donde `estadoFinal == null` y `excedeDuracionOriginal == true`
- `OtorgadoBruto = Σ Oferta[ACEPTADA].MontoTotalAceptado + Σ Renovacion[APROBADA && excedeDuracionOriginal].Monto`
- `OtorgadoNeto = max(0, OtorgadoBruto - Σ Beca[Revocada].MontoNoDesembolsado)`
- `ComprometidoBecas = max(0, OtorgadoNeto - Desembolsado)`
- `Comprometido = ComprometidoBecas + OfertasPendientes + RenovacionesPendientes`
- `Disponible = max(0, PresupuestoTotal - Comprometido - Desembolsado)`

Verificación de reglas clave:
- **Oferta pendiente (Esc. 10):** suma en `OfertasPendientes` -> `Comprometido`.
- **Oferta rechazada/expirada (Esc. 11 / FA-5):** sale de `OfertasPendientes` -> vuelve a `Disponible`.
- **Renovación pendiente (Esc. 7):** solo suma si `excedeDuracionOriginal == true` (`R31/A1`); si `false`, ya está cubierta por la oferta original (`R32/A2`).
- **Beca *Suspendida* (Esc. 3) o *Inactiva* (Esc. 12):** no resta de `OtorgadoNeto`, por lo que lo no desembolsado permanece en `ComprometidoBecas` y no pasa a `Disponible` (`R27`, `C3`).
- **Beca *Revocada* (Esc. 2):** `montoNoDesembolsado` se resta de `OtorgadoNeto`; lo ya desembolsado permanece en `Desembolsado` y lo no desembolsado vuelve a `Disponible`.
- **Desembolso fallido/devuelto (Esc. 4):** `incidencia != null` -> excluido de `Desembolsado`.
- **Programa sin eventos proyectados (FA-1 / Esc. 6):** devuelve las cuatro cifras en `0`, moneda `"USD"`, `sinMovimientos = true` y conteos en `0` (en lugar de `404`), porque S2 hoy no publica `ProgramaCreado.v1` y S6 no puede consultar S2 síncronamente (`ADR-02`, `ADR-05`).
- **Confidencialidad (Esc. 9):** ningún modelo ni DTO incluye cédula, ingreso familiar ni datos socioeconómicos individuales.

### D5. Consulta con *snapshot* inmutable y exportación asíncrona (`Anexo A` + `FA-3`)
1. `GET /api/v1/reportes/financiero/programas/{programaId}`:
   - Valida autorización (`FINANZAS` o `DIRECCION` y alcance de programa).
   - Carga hechos de `ef_*`, calcula con `CalculadoraEstadoFinanciero`, guarda el *snapshot* inmutable en `ef_snapshots` con nuevo `snapshotId` y responde `200 OK` con el DTO completo (cifras + desglose de becas por estado + `ofertasPendientes` + `renovacionesPendientes` + `snapshotId` + `calculadoEnUtc` + `sinMovimientos`).
2. `POST /api/v1/reportes/financiero/programas/{programaId}/exportaciones` con cuerpo opcional `{ snapshotId?: guid, formato?: "CSV" | "JSON" }` (`CSV` por defecto):
   - Valida autorización y formato (`422 FORMATO_EXPORTACION_INVALIDO` si no es `CSV` o `JSON`).
   - Si viene `snapshotId`, verifica que exista y pertenezca al mismo `programaId` (`404 SNAPSHOT_NO_ENCONTRADO` si no). Si no viene, toma y guarda un *snapshot* nuevo en ese momento.
   - Guarda `ExportacionEstadoFinanciero` en estado `PREPARANDO` en `ef_exportaciones`, encola `exportacionId` en `IColaExportacionesFinancieras` (`Channel<Guid>`) y responde `202 Accepted` con `Location: /api/v1/reportes/financiero/exportaciones/{exportacionId}` y mensaje «La exportación del estado financiero está en curso.».
3. `ProcesadorExportacionesFinancierasWorker` (`BackgroundService`, reencola `PREPARANDO` al arrancar):
   - Invoca `GenerarExportacionEstadoFinancieroCommand`, que lee **únicamente** el *snapshot* referenciado en `ef_snapshots` (nunca recalcula), serializa mediante `FormateadorExportacionFinanciera` (`CSV` UTF-8 con BOM y escape RFC 4180 o `JSON` estructurado), persiste los bytes mediante `IAlmacenamientoExportacionFinanciera` y actualiza el estado a `LISTO` con aviso «La exportación del estado financiero está lista para descarga.» (o `FALLIDO` ante excepción no cancelada).
4. `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}`:
   - Valida autorización y alcance respecto al `programaId` de la exportación (`404 EXPORTACION_NO_ENCONTRADA` si no existe). Devuelve estado, aviso, metadatos y enlace de descarga cuando está `LISTO`.
5. `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}/archivo`:
   - Valida autorización y alcance. Si aún no está `LISTO`, responde `409 EXPORTACION_NO_LISTA`. Si está `LISTO`, lee desde `IAlmacenamientoExportacionFinanciera` y devuelve el archivo con `Content-Type` (`text/csv; charset=utf-8` o `application/json; charset=utf-8`) y `Content-Disposition: attachment`.

Alternativas descartadas:
- *Recalcular al exportar*: incumple `Anexo A` y `HU-23.1` Esc. 5.
- *Generar el archivo de forma síncrona en el POST*: incumple `FA-3` y Esc. 8.
- *Hangfire*: es para tareas programadas, no para colas bajo demanda.
- *Paquetes de PDF/Excel*: exigirían modificar `Directory.Packages.props` sin acuerdo previo del equipo.

### D6. Autorización (`PoliticaAutorizacionEstadoFinanciero`)
- Solo `FINANZAS` y `DIRECCION` (`403 ACCESO_DENEGADO_REPORTES` para cualquier otro rol; `401 NO_AUTENTICADO` sin actor).
- `DIRECCION` tiene acceso global a todos los programas.
- `FINANZAS` tiene acceso global cuando `X-Actor-Programas` está ausente o vacío, y restringido estrictamente a los `programaId` listados cuando viene informado (`403` fuera de alcance), en espera de la respuesta definitiva de Anexo B #2.
- Sin OTP (basta la sesión verificada en dos pasos de Keycloak/S1, `ADR-09`). Sin `RegistroDecision` (consultar y exportar no son decisiones de negocio).

### D7. Contratos, catálogo e integración de equipo
- `contracts/openapi.yaml`: documentar los 4 endpoints bajo `/api/v1/reportes/financiero/...` y sus esquemas (`EstadoFinancieroDto`, `SolicitarExportacionFinancieraRequest`, `ExportacionFinancieraDto`, `FormatoExportacionFinanciera`).
- `contracts/EVENTOS_E_INTERFACES.md`: agregar sección de coherencia `RF-23` documentando la cola `s6.estado-financiero`, los 15 eventos consumidos y las colecciones `ef_*`.
- `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`: precisar el consumo de `RF-23` en S6 en las filas correspondientes si aplica.
- `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`: agregar sección completa de `RF-23` con zonas exactas de código, acuerdos/avisos pendientes por compañero:
  - **Jesús (S2):** ausencia de `ProgramaCreado.v1` (impacto en `FA-1` / distinción entre programa inexistente vs. sin movimientos) y validación de identidad de `PresupuestoPrograma` vs. `CalculadoraEstadoFinanciero`.
  - **Daniel y Diego (base S6):** nuevas rutas `/api/v1/reportes/financiero/...`, cola `s6.estado-financiero`, `Program.cs` y autorización provisional de `FINANZAS`.
  - **Sebas (`LecturaMongo` / S4):** reutilización de `LecturaMongo` (`ascenso_lectura`), confirmación de eventos de `RF-26`/`RF-27` (`Renovacion*`, `BecaInactivada`) y estrategia de reproyección histórica.

### D8. Agregados, puertos, servicios y ADRs aplicados
- **Agregados transaccionales nuevos:** ninguno (modelo CQRS de lectura en S6; `ADR-25` no aplica a nuevas raíces en PostgreSQL).
- **Agregados productores (sin modificar):** `PresupuestoPrograma` y `Donante` (S2), `Oferta` y `Beca` (S4).
- **Servicios de dominio en S6:** `CalculadoraEstadoFinanciero` y `FormateadorExportacionFinanciera`.
- **Puertos en Application:** `IConsultaEstadoFinanciero` (`DDD_v3.3.md` §18.2), `IProyeccionEstadoFinanciero`, `IRepositorioExportacionesFinancieras`, `IAlmacenamientoExportacionFinanciera`, `IColaExportacionesFinancieras` y `PoliticaAutorizacionEstadoFinanciero`.
- **ADRs aplicados:** ADR-02 (sin llamadas síncronas nuevas), ADR-04 (Clean Architecture en S6), ADR-05 y ADR-13 (Outbox/Inbox y aislamiento por cola), ADR-07 (MongoDB), ADR-09 (2FA de sesión), ADR-27 (MediatR 12.5.0). Sin contradicciones con el DDD ni con ningún ADR.

## Risks / Trade-offs

- **[Ausencia de `ProgramaCreado.v1` en S2]** → S6 no distingue un `programaId` inexistente de uno sin aportes ni becas; ambos devuelven cifras en `0` (`sinMovimientos = true`). Mitigación: documentado en `INTEGRACION_EQUIPO.md` para acordar con Jesús si S2 publica `ProgramaCreado.v1` en el futuro.
- **[Eventos históricos previos al despliegue]** → mientras la cola `s6.estado-financiero` no exista, los eventos anteriores no están en `ef_*`. Mitigación: el equipo debe definir una estrategia de reproyección común con `RF-28`, `RF-34`, `RF-35` y `RF-36`.
- **[Almacenamiento temporal de exportaciones en MongoDB]** → `ef_archivos_exportacion` sirve mientras `D3` (Firebase Storage) siga abierto y tiene límite de 16 MB por documento BSON. Mitigación: puerto `IAlmacenamientoExportacionFinanciera` listo para intercambiar por Firebase Storage sin tocar dominio ni casos de uso.
- **[Concurrencia/desorden entre eventos de S2 y S4]** → resuelto con `SetOnInsert` para `estadoFinal`, preservación de `incidencia` y transiciones únicas por `eventId`.
- **[Cálculo sobre todos los hechos del programa]** → indexado por `programaId` y persistido en `ef_snapshots` para reutilización en exportación.

## Migration Plan

1. Desplegar S6 con el consumidor `s6.estado-financiero` y las colecciones `ef_*` (índices creados automáticamente al arrancar; sin migración EF Core ni cambios en otros servicios).
2. No se requiere cambio en `gateway/` ni en `Ascenso.Contracts`.
3. Reproyectar eventos históricos si el despliegue ocurre sobre una base con datos previos.
4. Reversión: deshabilitar/retirar el registro de `AddEstadoFinanciero` y el worker en S6; los demás servicios y proyecciones no se ven afectados.

## Open Questions

Preguntas abiertas del **Anexo B (`HU-23.1`)** que **no** se fijan en la spec como reglas definitivas:

1. **Anexo B `HU-23.1` #1 (Umbral de rendimiento):** no existe un SLA numérico definido en el PRD para exportaciones de gran volumen; se verifica asincronía y no bloqueo observable, pero no un umbral de latencia.
2. **Anexo B `HU-23.1` #2 (Asignación de programas al rol financiero):** pendiente de respuesta del cliente (depende de pregunta #2 de permisos). Valor provisional aceptado por el usuario (19-dic-2026): `DIRECCION` global; `FINANZAS` global si `X-Actor-Programas` está vacío y restringido a esos IDs si viene informado.
3. **Anexo B `HU-23.1` #3 / P19 (Formato y persistencia del archivo exportado):** pendiente confirmar qué formato espera el donante y si el archivo debe conservarse en Firebase Storage (`D3` abierto). Valor provisional aceptado por el usuario (19-dic-2026): `CSV` UTF-8 con BOM por defecto y `JSON` opcional, almacenados temporalmente en MongoDB detrás de `IAlmacenamientoExportacionFinanciera`.
4. **Anexo B `HU-23.1` #4 (Desglose por donante):** pendiente confirmar si basta el total del programa o si se requiere desglosar aportes por donante. Valor provisional aceptado por el usuario (19-dic-2026): **no** se exige en este cambio; documentado en `INTEGRACION_EQUIPO.md`.
5. **Pendiente de integración con S2 (Jesús):** S2 hoy no publica `ProgramaCreado.v1`; se devuelve `0` (`sinMovimientos = true`) para programas sin eventos en S6 hasta acordar si S2 emite el evento.
