# Integración del Equipo — S6 · Comunicaciones y Reportería (`Ascenso.S6.ComunicacionesReporteria`)

Este documento registra cómo se conectan los RF que viven en `S6` con el trabajo de los demás integrantes. Lo usan todas las personas que agregan consumidores o proyecciones a S6. La base de S6 (envíos, avisos y consultas) es de **Daniel** y **Diego**, y el patrón de proyector con Inbox lo dejó **Jesús** con `RF-33` (DDD v3.3 §2.2).

---

## Corrección de una prueba intermitente de `RF-33` (`corregir-prueba-intermitente-impacto`, Sebas)

- **Problema:** `ReportesImpactoDominioTests.HU33_1_CapaAnonimizacion_Oculta_Sensibles_Filtra_Desembolsos_Y_Aplica_Consentimiento` (`tests/Ascenso.S6.ComunicacionesReporteria.UnitTests`) fallaba a veces. Buscaba `"450"` y `"210"` (ingresos declarados) en el JSON completo del reporte, y los `Guid.NewGuid()` del JSON a veces contienen esos dígitos. Como la CI corre todas las pruebas de la solución, ponía en rojo PR sin relación con S6.
- **Corrección:** los ingresos de los datos de prueba pasan a `450.37m` y `210.91m`, y las aserciones buscan `"450.37"` y `"210.91"`. Un `Guid` nunca contiene un punto. La prueba verifica lo mismo que antes y no cambia código de producción.
- **Verificación:** la prueba pasó 20 de 20 ejecuciones seguidas.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Cambio en la prueba `HU33_1_CapaAnonimizacion_Oculta_Sensibles_Filtra_Desembolsos_Y_Aplica_Consentimiento` (solo datos y aserciones) | Jesús (dueño de `RF-33`) | Es una prueba de otro integrante; el cambio evita fallos aleatorios en la CI de todos los PR. | **Acordado (18-dic-2026, Jesús)** — fusionado en #26 |

Al cerrar el acuerdo, cambiar su estado a **Acordado (fecha, quién)**.

---

## Corrección de la lectura del sobre de eventos (`corregir-lectura-sobre-eventos-s6`, Sebas)

- **Problema:** S4 y S5 publican cada evento dentro del sobre `IntegrationEventEnvelope`, con el evento en `payload` (`contracts/EVENTOS_E_INTERFACES.md`, ADR-13); S2 y S3 lo publican solo. `ProyectorEventosImpacto` (`RF-33`), `ProyectorEstadoFinanciero` (`RF-23`) y `ProyectorConsolidadoInstitucional` (`RF-34`) leían el JSON completo como si fuera el evento, así que los eventos de S4 quedaban con todos sus campos por defecto. En local, cada `PagoConfirmado.v1` quedaba en un bucle de reintentos (`23502: null value in column "moneda" of relation "proyeccion_desembolsos_impacto"`), y el estado financiero y el consolidado proyectaban los eventos de S4 con `Guid.Empty`, sin monto ni moneda.
- **Corrección:** `Infrastructure/Mensajeria/LectorEventoIntegracion.cs` lee el `payload` del sobre o, si no hay sobre, el evento solo. Es la regla que ya usaban `ProyectorLineaTiempoBeca` (`RF-28`) y `ProyectorAuditoriaDecisiones` (`RF-36`). Ahora la usan los cinco proyectores; en esos dos últimos no cambia el comportamiento. No cambian contratos, colas, rutas ni índices.
- **Pruebas:** una prueba por proyector afectado con los eventos dentro del sobre real (`tests/.../IntegrationTests/SobreEventoPrueba.cs`). Las pruebas con el evento solo siguen en verde.
- **Datos ya proyectados:** los eventos de S4 que ya se consumieron con el error quedaron marcados en `ef_inbox` y `ci_inbox`, así que no vuelven a llegar. Sus documentos en `ef_*` y `ci_*` siguen con `Guid.Empty` y hay que reproyectarlos. El repositorio no tiene un mecanismo de reproyección: es el mismo pendiente del acuerdo 5 de `RF-28`, el 4 de `RF-23` y el 5 de `RF-36`. Mientras tanto, en desarrollo se reconstruye el entorno con `docker compose`. La proyección de impacto (`RF-33`) no necesita reproyección: los `PagoConfirmado.v1` fallidos nunca se marcaron en `inbox_messages` y siguen en la cola `s6.proyeccion-impacto` hasta que se procesen bien.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Lector compartido `LectorEventoIntegracion` en los cinco proyectores de S6 | Daniel y Diego (base de S6) | Es código base de S6 que usarán los próximos consumidores. | **Pendiente** |
| 2 | Cambio en `ProyectorEventosImpacto` | Jesús (`RF-33`) | Es un proyector de otro integrante. | **Pendiente** |
| 3 | Cambio en `ProyectorEstadoFinanciero` y reproyección de `ef_*` con `Guid.Empty` | Leonel (`RF-23`) | Es un proyector de otro integrante; sin reproyectar, el estado financiero del programa sigue saliendo en 0 para los eventos de S4 ya consumidos. | **Acordado (22-dic-2026, Leonel)** |
| 4 | Cambio en `ProyectorConsolidadoInstitucional` y reproyección de `ci_*` con `Guid.Empty` | Sebas (`RF-34`) | Sin reproyectar, el consolidado mantiene becas y pagos con `Guid.Empty`. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)**.

---

## `RF-28` · Línea de tiempo de la beca (`consultar-linea-tiempo-beca`, `HU-28.1`) — Sebas

- **Estado:** implementado en S6 (proyección de lectura y consulta). S4 es el dueño funcional de RF-28 y la fuente autoritativa de sus decisiones; S6 solo proyecta.
- **Fuente:** `DecisionRegistradaV1` publicado por S4 y S5 desde su Outbox (`UnidadAtomicaDecisiones`). Entran las decisiones con sujeto `BECA` y `OFERTA_ACEPTADA` con `DatosResumenJson.becaId`, que se muestra como otorgamiento. `DATOS_PAGO_*` y las decisiones de postulación se ignoran (`EVENTO_NO_RELEVANTE`, sin marca de Inbox).
- **Cola y consumidor:** `s6.linea-tiempo-beca` (durable), enlazada a la *routing key* `DecisionRegistradaV1` en `ascenso.eventos`. Se implementa en `Infrastructure/Mensajeria/ConsumidorLineaTiempoBecaRabbitMqWorker.cs` y `ProyectorLineaTiempoBeca.cs`. El *worker* queda inactivo si `RabbitMq:Host` o `LecturaMongo:ConnectionString` están vacíos.
- **Persistencia (MongoDB, ADR-07, D-14):** base `ascenso_lectura`, con las colecciones `linea_tiempo_beca` (un documento por evento, `_id = registroDecisionId`), `linea_tiempo_beca_cabeceras` (beca, programa, titular y otorgamiento) y `lt_inbox`. El adaptador está en `Infrastructure/Lectura/LineaTiempo/`. Los índices se crean al arrancar (`InicializadorIndicesLineaTiempo`). No hay migración EF Core.
- **Idempotencia:** *upsert* por `registroDecisionId`. La cabecera solo completa valores nulos, y la marca en `lt_inbox` se escribe **después** del efecto, porque MongoDB standalone no tiene transacciones de varios documentos. Es el mismo patrón que RF-34.
- **Rutas públicas** (solo GET; otros verbos responden `405`), publicadas por YARP con la ruta `s6-lineas-tiempo`:
  - `GET /api/v1/lineas-tiempo/becas?programaId=&pagina=&tamanoPagina=`: becas consultables.
  - `GET /api/v1/lineas-tiempo/becas/{becaId}?pagina=&tamanoPagina=&orden=`: línea de tiempo paginada (50 por defecto y 200 como máximo). `orden` es `asc` (por defecto) o `desc` (`mostrar-linea-tiempo`); otro valor responde `400` `PAGINACION_INVALIDA` «El orden debe ser asc o desc.».
  - `GET /api/v1/lineas-tiempo/becas/{becaId}/eventos/{eventoId}`: detalle de un evento.
- **Acceso:**
  - `BECARIO`: sus becas, por `propietarioUsuarioId`.
  - `COORDINADOR`: las becas de sus programas, por `X-Actor-Programas`.
  - Otros roles: `403`.
  - Una beca ajena o inexistente responde `404` con el mismo mensaje. Sin MongoDB configurado, responde `503` (`LECTURA_NO_DISPONIBLE`) con el mensaje genérico «La información no está disponible en este momento. Intenta más tarde.», el mismo que usa RF-34.
- **Detalle por audiencia:** lista blanca de campos por tipo. El becario no ve las justificaciones internas, salvo el motivo de la suspensión. Es provisional (Anexo B HU-28.1 #1 y #2); el usuario lo aceptó provisionalmente el 17-dic-2026.
- **Vista en la plataforma (`mostrar-linea-tiempo`, Sebas):** la sección «Línea de tiempo» de «Mi beca» pide `orden=desc&tamanoPagina=4` para mostrar los últimos cuatro eventos sin recorrer el histórico (Anexo A HU-28.1). Con `desc` se invierte el mismo orden total (fecha, rango de categoría e id) en `OrdenLineaTiempo.Ordenar(eventos, descendente)` y en `ConsultaLineaTiempoMongo` (el índice `ix_linea_tiempo_beca_fecha` se recorre hacia atrás). Sin el parámetro nada cambia. No toca proyecciones, colecciones ni eventos.
- **Pausa y reactivación (`distinguir-fases-pausa-linea-tiempo`):** la etiqueta distingue «Pausa solicitada», «Pausa aprobada», «Pausa rechazada» y «Verificación académica no favorable» con `fase` y `resultado` de `DatosResumenJson` (RF-27). Se calcula al consultar, así que también corrige los eventos ya proyectados.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Proyección `linea_tiempo_beca` en MongoDB, sus rutas `/api/v1/lineas-tiempo/*` y su consumidor en S6 | Daniel y Diego (base de S6) y Jesús (patrón de proyector de RF-33) | Es un servicio de otros integrantes. | **Acordado por Jesús (18-dic-2026)**; falta el OK de Daniel y Diego |
| 2 | Primer uso de MongoDB en S6, compartido con RF-34: los paquetes `MongoDB.Driver` y `Testcontainers.MongoDb` y la conexión `LecturaMongo` (`Infrastructure/Lectura/`). Se trajo el commit de RF-34 sin duplicarlo; el cambio que se fusione primero los aporta y el otro los reutiliza (ADR-07, D-14). Sigue abierto el pendiente B7 con el profesor. | Todo el equipo | `Directory.Packages.props` y la configuración de S6 son compartidos. | **Acordado (18-dic-2026, Jesús)** |
| 3 | Ruta YARP `s6-lineas-tiempo` (`/api/v1/lineas-tiempo/{**catch-all}` → `cluster-s6`) | Todo el equipo | El gateway es compartido. | **Acordado (18-dic-2026, Jesús)** |
| 4 | Cola propia `s6.linea-tiempo-beca`, independiente del futuro consumidor de `registro_decisiones` (HU-35.2) | Jesús (RF-35) | Los dos consumen `DecisionRegistradaV1` y no deben pisarse. | **Acordado (18-dic-2026, Jesús)** |
| 5 | Reproyección de las decisiones publicadas antes de desplegar los consumidores de S6: hoy se pierden, porque la cola aún no existe | Jesús y Leonel | Afecta también a HU-35.2 y a RF-36. | **Acordado (18-dic-2026, Jesús; 19-dic-2026, Leonel)** |
| 6 | `fase` (`PAUSA`) y `resultado` (`REACTIVACION`) de `DatosResumenJson` son parte del contrato: S6 los usa para la etiqueta de la línea de tiempo. Es el mismo acuerdo 5 de `RF-27` en S4 | Daniel (S6) | Si S4 los renombra, la línea de tiempo vuelve a mostrar una pausa rechazada como «Pausa». | **Pendiente** |
| 7 | Parámetro `orden` (`asc` o `desc`) en `GET /api/v1/lineas-tiempo/becas/{becaId}` (`Program.cs`, `ObtenerLineaTiempoBecaQuery`, `IConsultaLineaTiempo`) y en `contracts/openapi.yaml` (`mostrar-linea-tiempo`) | Daniel y Diego (base de S6) | `Program.cs` y el puerto son de la base de S6; el cambio es compatible (sin el parámetro, todo sigue igual). | **Pendiente** |
| 8 | Hueco H3 de `mostrar-linea-tiempo`: `estadoActual` de `GET /api/v1/lineas-tiempo/becas` toma el último `estadoNuevo`, que en los desembolsos es el estado del pago (`Registrado`, `Confirmado`), no el de la beca. La plataforma no usa esa ruta; se corrige en un `fix/` aparte | Sebas (S6) | Quien use esa lista vería «Confirmado» como estado de una beca. | **Pendiente** |
| 9 | Hueco H2 de `mostrar-linea-tiempo` (pregunta abierta 3): `CONSECUENCIA_APLICADA` y `RENOVACION_*` no tienen lista blanca en `PoliticaDetalleEventoLineaTiempo`, así que el becario solo ve su etiqueta y su fecha. **No se amplió**: lo decide Sebas | Sebas (S6) | HU-28.1 pide «fecha, tipo y detalle» en cada evento. | **Pendiente de decisión** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Leonel** (S4) | Decisiones de oferta, compromiso, activación y desembolsos que alimentan la línea de tiempo | `AceptarOferta.cs` (`OFERTA_ACEPTADA` con `becaId`), `FirmarCompromisoBeca.cs`, `RegistrarPago.cs`, `ConfirmarPago.cs`, `MarcarIncidenciaDesembolso.cs`, `ResolverDesembolso.cs` | No renombrar `becaId` en los datos de `OFERTA_ACEPTADA` (acuerdo #1 de S4). |
| **Jesús** (RF-35) | Mismo evento `DecisionRegistradaV1` para `registro_decisiones` | `Ascenso.Messaging.Outbox/UnidadAtomicaDecisiones.cs` | Acuerdos #4 y #5. |
| **Daniel y Diego** (base S6) | Arranque de S6, `ResolverActor` y manejo de errores en `Program.cs` | `Ascenso.S6.ComunicacionesReporteria.Api/Program.cs` | Acuerdo #1. |

---

## `RF-34` · Reporte consolidado institucional (`generar-reporte-institucional`, `mostrar-reporte-institucional`)

- **Dueño:** Sebas (`DDD_v3.3.md` §2.2).
- **Lectura CQRS:** colecciones `ci_*` y `consolidado_institucional` en MongoDB (`LecturaMongo`, `ADR-07`, `D-14`), escritas solo por `ProyectorConsolidadoInstitucional`, con la cola `s6.consolidado-institucional`.
- **Rutas:** `POST /api/v1/reportes/institucional` y `GET /api/v1/reportes/institucional/{solicitudId}`, solo para `DIRECCION`.
- **Eventos que consume:** `PeriodoAbierto.v1`, `PeriodoMarcadoActual.v1`, `PostulacionRecibida.v1`, `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1`, `PagoDevuelto.v1` y `AporteRegistrado.v1`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Eventos nuevos `PostulacionRecibidaV1` y `PeriodoAbiertoV1`, y propiedades opcionales (`PostulacionId` en `BecaActivadaV1`; `CodigoPeriodo` en `BecaSuspendidaV1`, `BecaRevocadaV1`, `BecaInactivadaV1`, `PagoConfirmadoV1`, `PagoFallidoV1` y `PagoDevueltoV1`) en `building-blocks/Ascenso.Contracts` | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige el acuerdo de todos (`openspec/config.yaml`). Los cambios son aditivos y compatibles con v1. | **Acordado (18-dic-2026, Jesús)** |
| 2 | Publicar `PeriodoAbierto.v1` desde `AbrirPeriodoHandler` de S2, sin cambios de dominio, ruta ni migración | Jesús (dueño de S2) | El cambio vive en un servicio de otro integrante. Sin el evento, S6 no distingue un periodo pasado de uno inexistente (`HU-34.1` FA-4). | **Acordado (18-dic-2026, Jesús)** |
| 3 | Publicar `PostulacionRecibida.v1` desde `CrearPostulacionHandler` de S3, con la universidad y la carrera de la copia del perfil y sin cédula ni datos socioeconómicos. Alinear el texto de la carrera de la copia con `CarreraElegible` de S2 | Daniel y Diego (S3) | El cambio vive en un servicio de otros integrantes. El desglose por carrera compara nombres normalizados porque la copia guarda la carrera en texto libre. | **Pendiente** |
| 4 | Llenar `PostulacionId` (`AceptarOferta`; `FirmarCompromisoBeca` con un `IOfertaRepository` opcional en el constructor) y `CodigoPeriodo` (`ConfirmarPago`, `ResolverDesembolso`, `MarcarIncidenciaDesembolso`) en los handlers de S4 | Leonel (S4, `RF-15` a `RF-20`) | Son handlers de otro integrante. En los de Sebas, `ReanudarBeca` llena `PostulacionId` en el mismo PR; `SuspenderBeca` y `RevocarBeca` no llenan `CodigoPeriodo` porque S4 no conoce el periodo actual, y S6 lo resuelve por el instante del evento. | **Pendiente** |
| 5 | `MongoDB.Driver` 3.14.2 y `Testcontainers.MongoDb` 4.17.0 en `Directory.Packages.props` | Todo el equipo | `Directory.Packages.props` es un archivo crítico para `pr-guardrails`. Lo comparte con `RF-28` (`consultar-linea-tiempo-beca`). | **Acordado (18-dic-2026, Jesús)** |
| 6 | El panel `RF-40` reutiliza las colecciones `ci_*` en vez de montar otro mecanismo de agregados | Diego (`RF-40`) | El Anexo A de `HU-40.1` pide un solo mecanismo de agregados para `RF-34` y `RF-40`. | **Pendiente** |
| 7 | Migrar más adelante las proyecciones de `RF-33` de PostgreSQL a MongoDB y corregir que su proyector no descuenta `PagoFallido.v1`/`PagoDevuelto.v1` | Jesús (`RF-33`) | Fuera del alcance de este PR; `ADR-07` y la decisión del usuario del 17-dic-2026 fijan MongoDB para las proyecciones de S6. | **Acordado (18-dic-2026, Jesús)** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## `RF-23` · Estado financiero por programa (`generar-reporte-financiero`, `HU-23.1`) — Leonel

- **Estado:** implementado en S6 (modelo de lectura CQRS `estado_financiero`, consulta con *snapshot* inmutable y exportación asíncrona). **Sin cambios** en `S1`–`S5`, `Ascenso.Contracts`, `Ascenso.SharedKernel`, `Directory.Packages.props` ni `gateway/` (YARP ya enruta `/api/v1/reportes/{**catch-all}` → `cluster-s6`).
- **Cola y consumidor:** `s6.estado-financiero` (durable) enlazada a `ascenso.eventos` con los 15 eventos v1 ya existentes: `AporteRegistrado.v1` (S2), `OfertaEmitida.v1`, `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1`, `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaInactivada.v1`, `BecaRevocada.v1`, `RenovacionSolicitada.v1`, `RenovacionAprobada.v1`, `RenovacionRechazada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1` y `PagoDevuelto.v1` (S4). Se implementa en `Infrastructure/Mensajeria/ConsumidorEstadoFinancieroRabbitMqWorker.cs` y `ProyectorEstadoFinanciero.cs`. Queda inactivo si `RabbitMq:Host` o `LecturaMongo:ConnectionString` están vacíos.
- **Persistencia (MongoDB, `ADR-07`, `D-14`):** reutiliza `LecturaMongo` (`ascenso_lectura`) con colecciones `ef_aportes`, `ef_ofertas`, `ef_becas`, `ef_renovaciones`, `ef_pagos`, `ef_snapshots`, `ef_exportaciones`, `ef_archivos_exportacion` y `ef_inbox`. Índices creados al arrancar (`InicializadorEstadoFinancieroMongo`). Sin migración EF Core. Idempotente y tolerante a llegada fuera de orden (`SetOnInsert` en estados finales, preservación de `incidencia` y prioridad terminal para `Revocada`).
- **Rutas públicas** (en `Api/Program.cs`, bajo `/api/v1/reportes/financiero/...`, sin cambios en YARP):
  - `GET /api/v1/reportes/financiero/programas/{programaId}`: calcula con `CalculadoraEstadoFinanciero`, guarda *snapshot* inmutable (`snapshotId`) en `ef_snapshots` y devuelve cifras + desglose agregado.
  - `POST /api/v1/reportes/financiero/programas/{programaId}/exportaciones`: recibe `{ snapshotId?, formato? }` (`CSV` UTF-8 con BOM por defecto, o `JSON`). Responde `202 Accepted` y `ProcesadorExportacionesFinancierasWorker` genera el archivo desde ese mismo *snapshot* (`Anexo A`).
  - `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}`: estado (`PREPARANDO`/`LISTO`/`FALLIDO`) y aviso de disponibilidad.
  - `GET /api/v1/reportes/financiero/exportaciones/{exportacionId}/archivo`: descarga (`409 EXPORTACION_NO_LISTA` mientras está en curso).
- **Acceso:** `FINANZAS` y `DIRECCION` únicamente (`403 ACCESO_DENEGADO_REPORTES` para otros roles). `DIRECCION` global; `FINANZAS` global si `X-Actor-Programas` está ausente/vacío y restringido a esos IDs si viene informado (`PoliticaAutorizacionEstadoFinanciero`, provisional por Anexo B #2). Sin MongoDB configurado responde `503 LECTURA_NO_DISPONIBLE`.
- **Confidencialidad:** solo cifras agregadas y conteos por estado de beca; nunca almacena ni devuelve cédula, ingreso familiar ni datos socioeconómicos (`HU-23.1` Esc. 9).

### Acuerdos y avisos pendientes con el equipo (revisión de PR)

| # | Qué se acuerda o se avisa | Con quién | Zona exacta en código | Estado |
|---|---|---|---|---|
| 1 | `S2` hoy **no publica `ProgramaCreado.v1`**: si S6 recibe una consulta para un `programaId` sin eventos proyectados todavía, devuelve las 4 cifras en `0` (`USD`, `sinMovimientos = true`) en vez de `404`. Si S2 decide publicar `ProgramaCreado.v1`, S6 podrá distinguir programa inexistente (`404`) de programa sin movimientos (`200` en `0`). | **Jesús** (dueño de S2) | `services/Ascenso.S2.CatalogoFondos/.../ComandosPrograma.cs` y `S6 Domain/EstadoFinanciero/CalculadoraEstadoFinanciero.cs` | **Pendiente (aviso para PR)** |
| 2 | Validar paridad de fórmula contable entre `PresupuestoPrograma` (S2) y `CalculadoraEstadoFinanciero` (S6), incluyendo `R27` (`Inactiva` no libera) y `R31/R32` (solo `ExcedeDuracionOriginal == true` suma como renovación pendiente/aprobada adicional). | **Jesús** (S2) | `S2 Domain/Agregados/PresupuestoPrograma.cs` ↔ `S6 Domain/EstadoFinanciero/CalculadoraEstadoFinanciero.cs` | **Pendiente (revisión en PR)** |
| 3 | Nuevas rutas `/api/v1/reportes/financiero/...`, worker `ProcesadorExportacionesFinancierasWorker`, cola `s6.estado-financiero` y regla provisional de `X-Actor-Programas` para `FINANZAS` (**Anexo B `HU-23.1` #2**). | **Daniel y Diego** (base S6) | `S6 Api/Program.cs`, `S6 Infrastructure/DependencyInjection.cs`, `S6 Application/Puertos/PuertosEstadoFinanciero.cs` | **Pendiente (revisión en PR)** |
| 4 | Reutilización de `LecturaMongo` (`ascenso_lectura`), consumo de `Renovacion*` (`ExcedeDuracionOriginal`) y `BecaInactivada.v1` sin liberar comprometido (`RF-26`/`RF-27`), y estrategia común de reproyección histórica de eventos anteriores al despliegue (mismo punto que `RF-28`, `RF-34`, `RF-35` y `RF-36`). | **Sebas** (`LecturaMongo`, S4 `RF-26`/`RF-27`) y **Jesús** (`RF-35`) | `S6 Infrastructure/Lectura/EstadoFinanciero/` y `S6 Infrastructure/Mensajeria/ProyectorEstadoFinanciero.cs` | **Pendiente (revisión en PR)** |
| 5 | **Anexo B `HU-23.1` #3 / P19 + `D3` (Firebase Storage):** exportación provisional en `CSV` (UTF-8 con BOM) y `JSON`, guardada en MongoDB (`ef_archivos_exportacion`) detrás del puerto `IAlmacenamientoExportacionFinanciera`. Cuando se resuelva `D3`, solo se reemplaza ese adaptador sin tocar dominio ni casos de uso. | **Todo el equipo** | `S6 Application/Puertos/PuertosEstadoFinanciero.cs` (`IAlmacenamientoExportacionFinanciera`) y `S6 Infrastructure/Lectura/EstadoFinanciero/ProyeccionEstadoFinancieroMongo.cs` | **Provisional (aviso para PR)** |
| 6 | **Anexo B `HU-23.1` #4 (desglose por donante):** **no** se exige ni se implementa desglose de aportes por donante en este cambio (solo totales del programa y desglose por estado de becas/ofertas/renovaciones). `AporteRegistradoV1` ya trae `DonanteId`/`NombreDonante` por si el cliente lo pide luego. | **Todo el equipo** | `S6 Domain/EstadoFinanciero/CalculadoraEstadoFinanciero.cs` y `openspec/changes/archive/2026-12-19-generar-reporte-financiero/design.md` | **Provisional (aviso para PR)** |
| 7 | **Pantalla `/estado-financiero` (`mostrar-estado-financiero-auditoria`, frontend de becas):** consume las cuatro rutas de `RF-23` por el BFF, para `FINANZAS` y `DIRECCION`. Exporta **siempre** con el `snapshotId` de las cifras en pantalla (nunca sin él; ante `404 SNAPSHOT_NO_ENCONTRADO` ofrece volver a consultar) y descarga el archivo byte a byte (el BFF ahora reenvía `Content-Disposition` y la marca UTF-8 del CSV). Las exportaciones se siguen con un registro de la sesión de la pestaña porque S6 no lista las exportaciones de una persona (**hueco H2**); si el cliente decide conservar los archivos (**Anexo B `HU-23.1` #3**), hace falta una consulta `GET` de exportaciones por usuario. El acuerdo #1 (`ProgramaCreado.v1`) se ve en pantalla como cifras en `0` para un programa recién creado en S2. | **Leonel** (dueño de `RF-23`) y **Jesús** (#1) | `frontend/src/app/(app)/estado-financiero/`, `frontend/src/components/fondos-auditoria/`, `frontend/src/lib/fondos-auditoria/`, `frontend/src/lib/bff/respuestaProxy.ts` | **Acordado por Leonel (22-dic-2026)**; pendiente aviso #1 de Jesús |

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Jesús** (S2) | `AporteRegistrado.v1`, fórmula de `PresupuestoPrograma` y ausencia de `ProgramaCreado.v1` | `ComandosDonante.cs`, `ComandosPrograma.cs`, `PresupuestoPrograma.cs` | Acuerdos #1 y #2. |
| **Sebas** (S4 / `LecturaMongo`) | `LecturaMongo` (`ascenso_lectura`), eventos `Renovacion*` y `BecaInactivada.v1` | `LecturaMongoDependencyInjection.cs`, `EventosBecasV1.cs` | Acuerdo #4 (reproyección histórica). |
| **Daniel y Diego** (base S6) | `Program.cs`, `DependencyInjection.cs`, `ResolverActor` y autorización provisional de `FINANZAS` | `Ascenso.S6.ComunicacionesReporteria.Api/Program.cs` | Acuerdo #3. |

---

## `RF-36` · Exportación para auditorías externas (`exportar-auditoria-fondos-decisiones`, `HU-36.1`) — Leonel

- **Estado:** implementado en S6 (proyección *append-only* `aud_decisiones`, reutilización contable de `RF-23`, sanitización centralizada y exportación asíncrona). **Sin cambios** en `S1`–`S5`, `Ascenso.Contracts`, `Ascenso.SharedKernel`, `Directory.Packages.props` ni `gateway/` (YARP ya enruta `/api/v1/reportes/{**catch-all}` → `cluster-s6`).
- **Cola y consumidor:** `s6.auditoria-exportacion` (durable) enlazada a `DecisionRegistradaV1` en `ascenso.eventos` (también acepta `DecisionRegistrada.v1` como `eventType`). Implementado en `Infrastructure/Mensajeria/ConsumidorAuditoriaDecisionesRabbitMqWorker.cs` y `ProyectorAuditoriaDecisiones.cs`. Permanece inactivo si `RabbitMq:Host` o `LecturaMongo:ConnectionString` están vacíos.
- **Persistencia (MongoDB, `ADR-07`, `D-14`):** reutiliza `LecturaMongo` (`ascenso_lectura`) con colecciones `aud_decisiones` (*append-only*, **sin** `DatosResumenJson` crudo; solo extrae `pagoId` y `metodo` de `PAGO_REGISTRADO`/`PAGO_CONFIRMADO`), `aud_exportaciones`, `aud_archivos_exportacion` y `aud_inbox`. Además amplía aditivamente `ef_pagos` (`RF-23`) con `desembolsoId`, `fechaPago`, `destinatario` y `codigoPeriodo` (campos ya presentes en `PagoConfirmado.v1`). Índices creados al arrancar (`InicializadorAuditoriaMongo`). Sin migración EF Core.
- **Rutas públicas** (en `Api/Program.cs`, bajo `/api/v1/reportes/auditoria/...`, sin cambios en YARP):
  - `POST /api/v1/reportes/auditoria/exportaciones`: recibe `{ tipo: "USO_FONDOS" | "REGISTRO_DECISIONES", programaId?, formato? }` (`CSV` UTF-8 con BOM por defecto, o `JSON`). Prevalida autorización, tipo, formato, programa existente (`404 PROGRAMA_NO_ENCONTRADO`, `"El programa indicado no existe."`) y decisiones existentes cuando `tipo = REGISTRO_DECISIONES` (`404 SIN_DECISIONES_PARA_EXPORTAR`, `"No hay decisiones registradas para exportar."`). Responde `202 Accepted` con `"La exportación se está generando."`.
  - `GET /api/v1/reportes/auditoria/exportaciones/{exportacionId}`: estado (`PREPARANDO`/`LISTO`/`FALLIDO`) y mensaje literal de `HU-36.1`.
  - `GET /api/v1/reportes/auditoria/exportaciones/{exportacionId}/archivo`: descarga (`409 EXPORTACION_NO_LISTA` en `PREPARANDO`, `409 EXPORTACION_FALLIDA` en `FALLIDO`, nunca entrega archivo incompleto).
- **Acceso:** exclusivamente `DIRECCION` (`403 ACCESO_DENEGADO_AUDITORIA` para `COORDINADOR`, `FINANZAS`, `EVALUADOR`, `ENLACE_UNIVERSIDAD`, `BECARIO`, `POSTULANTE`; `401 NO_AUTENTICADO` sin actor). Sin OTP adicional (2FA de sesión). Sin MongoDB configurado responde `503 LECTURA_NO_DISPONIBLE`.
- **Confidencialidad y reutilización:** `SanitizadorAuditoria` (en `Domain/Auditoria/`, alineado con `ServicioAnonimizacionImpacto`) impone lista blanca estricta de identificadores opacos, cifras, fechas, método, destinatario, estado y trazabilidad; nunca expone cédulas, datos socioeconómicos ni cuentas bancarias sin máscara. `USO_FONDOS` reutiliza `CalculadoraEstadoFinanciero` (`RF-23`) e incluye `"Sin desembolsos registrados"` cuando un programa no tiene pagos.

### Acuerdos y avisos pendientes con el equipo (revisión de PR)

| # | Qué se acuerda o se avisa | Con quién | Zona exacta en código | Estado |
|---|---|---|---|---|
| 1 | `S2` hoy **no publica `ProgramaCreado.v1`**: S6 considera existente un `programaId` solo si aparece en `ef_*` o `aud_decisiones`, devolviendo `404 PROGRAMA_NO_ENCONTRADO` (`"El programa indicado no existe."`) en caso contrario. Si S2 publica `ProgramaCreado.v1` a futuro, también se podrán exportar programas recién creados sin eventos previos. | **Jesús** (dueño de S2) | `services/Ascenso.S2.CatalogoFondos/.../ComandosPrograma.cs` y `S6 Infrastructure/Lectura/Auditoria/ProyeccionAuditoriaMongo.cs` | **Pendiente (aviso para PR)** |
| 2 | Convivencia de la cola `s6.auditoria-exportacion` (`aud_decisiones`, *append-only*, solo lectura) con el futuro consumidor de `HU-35.2` (`registro_decisiones`) sobre `DecisionRegistradaV1`. No se pisan porque usan colas e Inbox independientes. | **Jesús** (`RF-35`) | `S6 Infrastructure/Mensajeria/ConsumidorAuditoriaDecisionesRabbitMqWorker.cs` y `ProyectorAuditoriaDecisiones.cs` | **Pendiente (revisión en PR)** |
| 3 | `ConfirmarPago.cs` (`S4`) hoy no incluye `metodo` dentro de `datosJson` en `PAGO_CONFIRMADO`; `RF-36` lo resuelve 100 % en S6 correlacionando por `pagoId` con `PAGO_REGISTRADO` (`RegistrarPago.cs`) y `PAGO_CONFIRMADO` de `ResolverDesembolso.cs` (respaldo `"No especificado"`). Queda como mejora opcional futura agregarlo también en `ConfirmarPago.cs`. | **Jesús** (`RF-35`) y **Leonel** (`S4`) | `S4 Application/CasosDeUso/Desembolsos/ConfirmarPago.cs` ↔ `S6 Infrastructure/Mensajeria/ProyectorAuditoriaDecisiones.cs` | **Informativo (aviso para PR)** |
| 4 | Nuevas rutas `/api/v1/reportes/auditoria/...`, worker `ProcesadorExportacionesAuditoriaWorker`, cola `s6.auditoria-exportacion` y autorización exclusiva `DIRECCION` (**provisional Anexo B `HU-36.1` #2**). | **Daniel y Diego** (base S6) | `S6 Api/Program.cs`, `S6 Api/Workers/ProcesadorExportacionesAuditoriaWorker.cs`, `S6 Infrastructure/DependencyInjection.cs` | **Pendiente (revisión en PR)** |
| 5 | Ampliación aditiva de `ef_pagos` (`desembolsoId`, `fechaPago`, `destinatario`, `codigoPeriodo`) reutilizando `LecturaMongo` (`ascenso_lectura`), y estrategia común de reproyección histórica de eventos previos al despliegue (mismo punto que `RF-28 #5`, `RF-34` y `RF-23`). | **Sebas** (`LecturaMongo` / S4) | `S6 Infrastructure/Lectura/EstadoFinanciero/DocumentosEstadoFinanciero.cs` y `ProyeccionEstadoFinancieroMongo.cs` | **Pendiente (revisión en PR)** |
| 6 | **Anexo B `HU-36.1` #1, #4 y #5 + `D3` (Firebase Storage):** formato provisional `CSV` (UTF-8 con BOM) por defecto y `JSON` opcional, guardados temporalmente en MongoDB (`aud_archivos_exportacion`) detrás de `IAlmacenamientoExportacionAuditoria`, y detalle limitado a identificadores opacos (cero datos socioeconómicos, cédulas ni cuentas bancarias). | **Todo el equipo** | `S6 Domain/Auditoria/SanitizadorAuditoria.cs`, `FormateadorExportacionAuditoria.cs`, `S6 Application/Puertos/PuertosAuditoria.cs` | **Provisional (aviso para PR)** |
| 7 | **Pantalla `/auditoria` (`mostrar-estado-financiero-auditoria`, frontend de becas):** consume las tres rutas de `RF-36` por el BFF; solo `DIRECCION` la ve en la navegación y el `403` de S6 se muestra tal cual a cualquier otro rol que abra la dirección. Muestra tal cual «No hay decisiones registradas para exportar.», «El programa indicado no existe.» y «No se pudo generar la exportación. Intenta de nuevo.», sin ofrecer archivo. Igual que en `RF-23`, S6 no lista las exportaciones de una persona (**hueco H2**, **Anexo B `HU-36.1` #4**): la pantalla usa el registro de la sesión de la pestaña. El acuerdo #1 (`ProgramaCreado.v1`) se ve como «El programa indicado no existe.» al elegir un programa recién creado en S2. | **Leonel** (dueño de `RF-36`) y **Jesús** (#1) | `frontend/src/app/(app)/auditoria/`, `frontend/src/components/fondos-auditoria/AuditoriaVista.tsx`, `frontend/src/lib/fondos-auditoria/auditoria.ts` | **Acordado por Leonel (22-dic-2026)**; pendiente aviso #1 de Jesús |

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Jesús** (`S2` / `RF-35`) | `DecisionRegistradaV1`, ausencia de `ProgramaCreado.v1`, cola independiente de `HU-35.2` y `metodo` en pagos | `UnidadAtomicaDecisiones.cs`, `ComandosPrograma.cs`, `ProyectorAuditoriaDecisiones.cs` | Acuerdos #1, #2 y #3. |
| **Sebas** (`LecturaMongo` / `S4`) | `LecturaMongo` (`ascenso_lectura`), `ef_pagos` ampliado y reproyección histórica | `DocumentosEstadoFinanciero.cs`, `ProyeccionEstadoFinancieroMongo.cs` | Acuerdo #5. |
| **Daniel y Diego** (base `S6`) | `Program.cs`, `DependencyInjection.cs`, worker y autorización exclusiva `DIRECCION` | `Ascenso.S6.ComunicacionesReporteria.Api/Program.cs`, `ProcesadorExportacionesAuditoriaWorker.cs` | Acuerdo #4. |

---

## Correo de oferta emitida (`mostrar-ofertas-compromiso-historial`, RF-15, HU-15.1 Escenario 5, RF-29)

Sin cambios de código en S6. El postulante entra a su oferta desde «Mis ofertas»; falta el correo que avisa que la oferta se emitió (detalle en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`).

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | S6 consume `OfertaEmitida.v1` y envía el correo con el enlace `/ofertas/{ofertaId}` (H6) | Daniel (S6) y Leonel (S4) | `HU-15.1` Escenario 5: «abre el correo y entra a la oferta». | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** aquí y en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.

---

## Corrección · Formato CSV compatible con Excel regional en español (`corregir-costo-matricula-s4-y-csv-s6`, `RF-23`, `RF-36`, Leonel)

- **Problema resuelto:** al abrir los CSV descargados con doble clic en Excel con configuración regional en español (separador `;`, decimal `,`), las filas quedaban en una sola columna y los montos con punto decimal se leían como texto.
- **Qué cambia en S6 (`Domain`):** `FormateadorExportacionFinanciera.cs` (`RF-23`) y `FormateadorExportacionAuditoria.cs` (`RF-36`) emiten ahora delimitador `;`, montos con decimal `,` sin separador de miles (ej. `40000,00`) y escape RFC 4180 para `;`, `"`, `\r` y `\n`, manteniendo el BOM UTF-8 (`EF BB BF`) y sin agregar líneas auxiliares `sep=`.
- **Sin cambios en:** `JSON`, rutas, contratos, `frontend/` ni BFF (el proxy binario sigue entregando los bytes tal cual).
- **Pruebas:** `EstadoFinancieroDominioTests.cs`, `EstadoFinancieroHandlersTests.cs`, `AuditoriaExportacionDominioTests.cs`, `EstadoFinancieroApiTests.cs` y `AuditoriaApiTests.cs`.
