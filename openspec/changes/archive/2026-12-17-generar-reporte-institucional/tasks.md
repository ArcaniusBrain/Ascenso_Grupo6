# Tasks — `generar-reporte-institucional` (RF-34 · HU-34.1)

## 1. Acuerdos de equipo y contratos compartidos

- [x] 1.1 Crear `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` con la sección `RF-34` y la tabla «Acuerdos pendientes con el equipo (antes de fusionar el PR)» (`#` · qué se acuerda · con quién · por qué · estado **Pendiente**) con estas filas:
  1. Eventos nuevos `PostulacionRecibida.v1` y `PeriodoAbierto.v1`, y propiedades opcionales en `Ascenso.Contracts` — todo el equipo.
  2. Publicación de `PeriodoAbierto.v1` en S2 — Jesús.
  3. Publicación de `PostulacionRecibida.v1` en S3 con universidad y carrera de la copia, y carrera alineada con el catálogo de S2 — Daniel y Diego.
  4. Llenar `PostulacionId`/`CodigoPeriodo` en los handlers de S4 de oferta, compromiso y desembolsos — Leonel.
  5. `MongoDB.Driver` y `Testcontainers.MongoDb` en `Directory.Packages.props` — todo el equipo.
  6. Colecciones `ci_*` reutilizables por el panel `RF-40` y un solo mecanismo de agregados (Anexo A HU-40.1) — Diego.
  7. Migración futura de las proyecciones de `RF-33` a MongoDB y defecto de `PagoFallido`/`PagoDevuelto` no descontados — Jesús.

  Verificación: el archivo existe y la tabla tiene las 7 filas en **Pendiente**.
- [x] 1.2 Agregar la misma tabla (solo las filas que les tocan) en `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md` (crearlo si no existe), `services/Ascenso.S3.PostulacionEvaluacion/INTEGRACION_EQUIPO.md` (crearlo si no existe) y `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`. Verificación: revisión del diff; cada fila remite a la de S6.
- [x] 1.3 Agregar en `building-blocks/Ascenso.Contracts/Eventos/` estos cambios, todos como propiedades opcionales al final con `= null` (design D10):
  - `PostulacionRecibidaV1` y `PeriodoAbiertoV1` nuevos.
  - `PostulacionId?` en `BecaActivadaV1`.
  - `CodigoPeriodo?` en `BecaSuspendidaV1`, `BecaRevocadaV1`, `BecaInactivadaV1`, `PagoConfirmadoV1`, `PagoFallidoV1` y `PagoDevueltoV1`.

  Verificación: `dotnet build Ascenso.sln` sin errores y `dotnet test` de S2–S6 en verde (compatibilidad).
- [x] 1.4 Prueba de compatibilidad en `building-blocks/tests`: un JSON v1 sin las propiedades nuevas se deserializa con `null`, y uno con ellas conserva los valores. Verificación: la prueba pasa.
- [x] 1.5 Actualizar `contracts/EVENTOS_E_INTERFACES.md` (tabla de publicaciones y nueva sección «Coherencia RF-34»), `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv` (`PostulacionRecibida` y `PeriodoAbierto` → S6) y `MAPEO_34_EVENTOS_DOMINIO.csv`. Verificación: revisión del diff; los CSV abren con el mismo número de columnas.

## 2. Domain (S6)

- [x] 2.1 Value object `CodigoPeriodoComparable` (formato `AAAA-N`, orden cronológico). Verificación: pruebas unitarias de orden y de formato inválido.
- [x] 2.2 Modelos de hechos del dominio de lectura (`HechoPostulacion`, `HechoBeca` con `Transiciones`, `HechoPago`, `HechoAporte`) y `EstadoBecaProyectado` (*Otorgada*, *Activa*, *Suspendida*, *Renovada*, *Inactiva*, *Concluida*, *Revocada*). Verificación: compila sin referencias externas; la prueba de arquitectura de S6 sigue en verde.
- [x] 2.3 `HechoBeca.EstadoEn(periodo)`: última transición con periodo ≤ P, ordenada por `(periodo, ocurridoEnUtc)` (design D4). Verificación: pruebas unitarias que nombran los Escenarios 11 y 12 y una prueba de transiciones que llegan en desorden.
- [x] 2.4 `PoliticaConteoConsolidado` con los valores provisionales de design D5. *Inactiva*, *Revocada* y *Concluida* nunca cuentan. Verificación: pruebas unitarias de cada regla, una de ellas que comprueba que *Inactiva* no cuenta aunque se amplíe la definición.
- [x] 2.5 Servicio de dominio `CalculadoraConsolidadoInstitucional`: postulantes, becarios activos, gestionado y desembolsado, para la vista general y los desgloses por periodo, universidad y carrera (con universidad y carrera de la copia, enlazadas por `PostulacionId`; dinero nulo en el desglose por universidad o carrera, design D6/D7). Verificación: pruebas unitarias nombradas por escenario:
  - Escenario 1: 120/30/50.000/12.000.
  - Escenario 2: el pago fallido no suma.
  - Escenario 4: 80 postulantes en 2026-1.
  - Escenario 5: 20 becarios activos de UCAB.
  - Escenario 6: sin datos para la carrera Arquitectura.
  - Escenario 9: todo en 0.
  - Escenarios 11 y 12.
- [x] 2.6 Normalización de carrera (sin espacios extremos, en minúsculas, sin diacríticos). Verificación: prueba unitaria («Ingeniería Civil » = «ingenieria civil»).

## 3. Application (S6)

- [x] 3.1 Puertos `IProyeccionConsolidadoInstitucional` (lectura de hechos para el cálculo), `IRepositorioSolicitudesInstitucionales`, `IConsultaInstitucional` y `IColaReportesInstitucionales`. Verificación: compilación; la prueba de arquitectura confirma que `Application` no referencia `Infrastructure` ni `MongoDB.Driver`.
- [x] 3.2 `SolicitarReporteInstitucionalCommand` + handler:
  - Valida el rol `DIRECCION` (`403` en otro caso).
  - Valida que el periodo exista (`PERIODO_INEXISTENTE` con «El periodo 2028-1 no existe en el calendario académico.»).
  - Crea la solicitud `PREPARANDO`, la encola y devuelve «El reporte se está preparando.».

  Verificación: pruebas unitarias con dobles, nombradas por los Escenarios 7, 8 y 10.
- [x] 3.3 `GenerarReporteInstitucionalCommand` (lo usa el worker): carga los hechos, invoca la calculadora, guarda `LISTO` con las cifras, `mensajeSinDatos` y `actualizadoEnUtc`, o `FALLIDO` si hay error. El handler no contiene reglas. Verificación: pruebas unitarias del flujo `LISTO`, `FALLIDO` y sin datos (Escenario 6).
- [x] 3.4 `ObtenerReporteInstitucionalQuery`: devuelve el estado y las cifras; solo `DIRECCION`. Verificación: prueba unitaria `PREPARANDO` → mensaje literal, y `LISTO` → cifras.

## 4. Infrastructure (S6)

- [x] 4.1 Si `consultar-linea-tiempo-beca` (RF-28) no los agregó antes, agregar `MongoDB.Driver` y `Testcontainers.MongoDb` a `Directory.Packages.props` y referenciarlos solo en `S6.Infrastructure` y en las pruebas de integración de S6. Si ya están, reutilizar sus referencias y la conexión sin duplicarlas (design D2). Agregar las opciones `LecturaMongo` (`ConnectionString`, `Database`) en `appsettings.json` sin secretos y las variables en `deploy/.env.example` (`S6_MONGO_CONNECTION_STRING`). Verificación: `dotnet build` en verde y `git grep` sin credenciales reales.
- [x] 4.2 Adaptador `ProyeccionConsolidadoMongo`: colecciones `ci_*` y `consolidado_institucional`, con índices creados al arrancar (design D2). Verificación: prueba de integración con `Testcontainers.MongoDb` que crea y consulta los índices.
- [x] 4.3 `ProyectorConsolidadoInstitucional`: upserts idempotentes por clave natural, transiciones con `$addToSet` por `eventId`, incidencia irreversible del pago, respaldo del periodo por `marcadoActualDesdeUtc` y `ci_inbox` escrito después del efecto (design D3/D4). Verificación: pruebas de integración contra Mongo:
  - Duplicado omitido.
  - Reproceso tras caída simulada entre el efecto y el Inbox sin doble conteo.
  - `PagoFallido` antes y después de `PagoConfirmado`.
  - Mensaje sin `CodigoPeriodo`.
- [x] 4.4 Consumidor RabbitMQ `ConsumidorConsolidadoInstitucionalRabbitMqWorker` (cola `s6.consolidado-institucional`, routing keys de los 11 eventos de design D2), inactivo si `RabbitMq:Host` está vacío, como el de `RF-33`. Verificación: prueba de arranque sin broker y prueba del despacho por `eventType`.
- [x] 4.5 Cola `Channel<Guid>` y `ProcesadorReportesInstitucionalesWorker`, que vuelve a encolar las solicitudes `PREPARANDO` al arrancar. Verificación: prueba de integración en la que una solicitud pasa a `LISTO`, y otra en la que se reencola tras reiniciar.
- [x] 4.6 Registrar todo en `DependencyInjection.cs` y extender `ArquitecturaComunicacionesTests` (`Domain`/`Application` sin `MongoDB.*`). Verificación: `dotnet test` de S6 en verde.

## 5. Api (S6)

- [x] 5.1 `POST /api/v1/reportes/institucional` (`202` con `solicitudId` y «El reporte se está preparando.»; `403`; `404` `PERIODO_INEXISTENTE`) y `GET /api/v1/reportes/institucional/{solicitudId}` en `Program.cs`, con `ProblemDetails` RFC 9457. Verificación: pruebas de integración con `WebApplicationFactory` y adaptador en memoria, nombradas por los Escenarios 1, 7, 8 y 10.
- [x] 5.2 Prueba de integración del Escenario 3: mientras una solicitud está en `PREPARANDO` con el worker bloqueado, otra ruta de S6 responde sin esperar. Verificación: la prueba pasa con un tiempo máximo acotado.
- [x] 5.3 Documentar las dos rutas, sus DTO (`SolicitarReporteInstitucionalRequest`, `ReporteInstitucionalDto`) y los errores en `contracts/openapi.yaml` (tag `S6`), y la ruta en el catálogo CSV correspondiente de `04_MATRICES/`. Actualizar `MATRIZ_40_RF_ARQUITECTURA.csv` (RF-34 → «En implementación»). Verificación: el YAML se valida con el validador de OpenAPI que use el equipo (o `npx @redocly/cli lint contracts/openapi.yaml`) y revisión del diff.
- [x] 5.4 Actualizar `services/Ascenso.S6.ComunicacionesReporteria/README.md` y `docs/guias-integracion/05-s6-comunicaciones-reporteria.md` con el consolidado (colecciones, eventos, rutas y variables). Verificación: revisión del diff.

## 6. Productores (S2, S3 y S4), solo con los acuerdos 2, 3 y 4 cerrados

- [x] 6.1 S2: publicar `PeriodoAbierto.v1` por Outbox en `AbrirPeriodoHandler`, en la misma transacción, sin cambios de dominio ni migración. Verificación: prueba de integración de S2 que encuentra el mensaje en el Outbox.
- [x] 6.2 S3: publicar `PostulacionRecibida.v1` en `CrearPostulacionHandler` con la universidad y la carrera de `CopiaPerfil`, sin cédula ni datos socioeconómicos. Verificación: prueba de integración de S3 que revisa el payload del Outbox y que no contiene `IngresoFamiliar`.
- [x] 6.3 S4: llenar `PostulacionId` en `BecaActivadaV1` (`AceptarOferta` desde la oferta; `FirmarCompromisoBeca` y `ReanudarBeca` con un `IOfertaRepository` opcional en el constructor) y `CodigoPeriodo` en `ConfirmarPago`, `ResolverDesembolso` y `MarcarIncidenciaDesembolso` (el periodo del desembolso). `SuspenderBeca` y `RevocarBeca` no lo llenan, porque S4 no conoce el periodo actual (design D4 y D10). Verificación: las pruebas de S4 existentes siguen en verde, más una prueba por handler sobre el payload.
- [x] 6.4 Registrar en el `INTEGRACION_EQUIPO.md` de S4 que `BecaInactivada.v1`, la reactivación (`BecaActivada.v1`) y `BecaConcluida.v1` de `RF-26`/`RF-27` deben llevar `CodigoPeriodo` (y `PostulacionId` en la reactivación). Verificación: revisión del diff.

## 7. Verificación integral

- [x] 7.1 Prueba de extremo a extremo en S6: secuencia de eventos simulados de los Escenarios 1, 4, 5, 11 y 12 → proyector → solicitud → worker → `GET` con las cifras esperadas. Verificación: la prueba pasa contra Mongo en Testcontainers.
- [x] 7.2 `dotnet test Ascenso.sln` y `openspec validate --all --strict` en verde. Verificación: salida de ambos comandos.

## Workflow follow-up

- Cerrar los 7 acuerdos (estado **Acordado (fecha, quién)**) antes de fusionar el PR.
- Implementar después el cambio hermano `mostrar-reporte-institucional` en la misma rama y archivar ambos antes de fusionar.
