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

## `RF-28` · Línea de tiempo de la beca (`consultar-linea-tiempo-beca`, `HU-28.1`) — Sebas

- **Estado:** implementado en S6 (proyección de lectura y consulta). S4 es el dueño funcional de RF-28 y la fuente autoritativa de sus decisiones; S6 solo proyecta.
- **Fuente:** `DecisionRegistradaV1` publicado por S4 y S5 desde su Outbox (`UnidadAtomicaDecisiones`). Entran las decisiones con sujeto `BECA` y `OFERTA_ACEPTADA` con `DatosResumenJson.becaId`, que se muestra como otorgamiento. `DATOS_PAGO_*` y las decisiones de postulación se ignoran (`EVENTO_NO_RELEVANTE`, sin marca de Inbox).
- **Cola y consumidor:** `s6.linea-tiempo-beca` (durable), enlazada a la *routing key* `DecisionRegistradaV1` en `ascenso.eventos`. Se implementa en `Infrastructure/Mensajeria/ConsumidorLineaTiempoBecaRabbitMqWorker.cs` y `ProyectorLineaTiempoBeca.cs`. El *worker* queda inactivo si `RabbitMq:Host` o `LecturaMongo:ConnectionString` están vacíos.
- **Persistencia (MongoDB, ADR-07, D-14):** base `ascenso_lectura`, con las colecciones `linea_tiempo_beca` (un documento por evento, `_id = registroDecisionId`), `linea_tiempo_beca_cabeceras` (beca, programa, titular y otorgamiento) y `lt_inbox`. El adaptador está en `Infrastructure/Lectura/LineaTiempo/`. Los índices se crean al arrancar (`InicializadorIndicesLineaTiempo`). No hay migración EF Core.
- **Idempotencia:** *upsert* por `registroDecisionId`. La cabecera solo completa valores nulos, y la marca en `lt_inbox` se escribe **después** del efecto, porque MongoDB standalone no tiene transacciones de varios documentos. Es el mismo patrón que RF-34.
- **Rutas públicas** (solo GET; otros verbos responden `405`), publicadas por YARP con la ruta `s6-lineas-tiempo`:
  - `GET /api/v1/lineas-tiempo/becas?programaId=&pagina=&tamanoPagina=`: becas consultables.
  - `GET /api/v1/lineas-tiempo/becas/{becaId}?pagina=&tamanoPagina=`: línea de tiempo paginada (50 por defecto y 200 como máximo).
  - `GET /api/v1/lineas-tiempo/becas/{becaId}/eventos/{eventoId}`: detalle de un evento.
- **Acceso:**
  - `BECARIO`: sus becas, por `propietarioUsuarioId`.
  - `COORDINADOR`: las becas de sus programas, por `X-Actor-Programas`.
  - Otros roles: `403`.
  - Una beca ajena o inexistente responde `404` con el mismo mensaje. Sin MongoDB configurado, responde `503` (`LECTURA_NO_DISPONIBLE`) con el mensaje genérico «La información no está disponible en este momento. Intenta más tarde.», el mismo que usa RF-34.
- **Detalle por audiencia:** lista blanca de campos por tipo. El becario no ve las justificaciones internas, salvo el motivo de la suspensión. Es provisional (Anexo B HU-28.1 #1 y #2); el usuario lo aceptó provisionalmente el 17-dic-2026.
- **Pausa y reactivación (`distinguir-fases-pausa-linea-tiempo`):** la etiqueta distingue «Pausa solicitada», «Pausa aprobada», «Pausa rechazada» y «Verificación académica no favorable» con `fase` y `resultado` de `DatosResumenJson` (RF-27). Se calcula al consultar, así que también corrige los eventos ya proyectados.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Proyección `linea_tiempo_beca` en MongoDB, sus rutas `/api/v1/lineas-tiempo/*` y su consumidor en S6 | Daniel y Diego (base de S6) y Jesús (patrón de proyector de RF-33) | Es un servicio de otros integrantes. | **Acordado por Jesús (18-dic-2026)**; falta el OK de Daniel y Diego |
| 2 | Primer uso de MongoDB en S6, compartido con RF-34: los paquetes `MongoDB.Driver` y `Testcontainers.MongoDb` y la conexión `LecturaMongo` (`Infrastructure/Lectura/`). Se trajo el commit de RF-34 sin duplicarlo; el cambio que se fusione primero los aporta y el otro los reutiliza (ADR-07, D-14). Sigue abierto el pendiente B7 con el profesor. | Todo el equipo | `Directory.Packages.props` y la configuración de S6 son compartidos. | **Acordado (18-dic-2026, Jesús)** |
| 3 | Ruta YARP `s6-lineas-tiempo` (`/api/v1/lineas-tiempo/{**catch-all}` → `cluster-s6`) | Todo el equipo | El gateway es compartido. | **Acordado (18-dic-2026, Jesús)** |
| 4 | Cola propia `s6.linea-tiempo-beca`, independiente del futuro consumidor de `registro_decisiones` (HU-35.2) | Jesús (RF-35) | Los dos consumen `DecisionRegistradaV1` y no deben pisarse. | **Acordado (18-dic-2026, Jesús)** |
| 5 | Reproyección de las decisiones publicadas antes de desplegar los consumidores de S6: hoy se pierden, porque la cola aún no existe | Jesús y Leonel | Afecta también a HU-35.2 y a RF-36. | **Acordado por Jesús (18-dic-2026)**; falta el OK de Leonel |
| 6 | `fase` (`PAUSA`) y `resultado` (`REACTIVACION`) de `DatosResumenJson` son parte del contrato: S6 los usa para la etiqueta de la línea de tiempo. Es el mismo acuerdo 5 de `RF-27` en S4 | Daniel (S6) | Si S4 los renombra, la línea de tiempo vuelve a mostrar una pausa rechazada como «Pausa». | **Pendiente** |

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
