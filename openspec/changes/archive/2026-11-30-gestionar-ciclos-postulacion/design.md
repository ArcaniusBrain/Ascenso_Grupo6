# Design

## Context

`services/Ascenso.S3.PostulacionEvaluacion/` es el microservicio responsable de los Bounded Contexts **Postulación** y **Evaluación y Selección** (`ADR-02`). Hoy solo contiene un `README.md` y no está incorporado a `Ascenso.sln`, mientras que `S1`, `S2` y `S6` ya establecen la plantilla de 7 proyectos, persistencia PostgreSQL aislada por schema (`deploy/postgres/init-schemas.sql` ya crea `s3_postulacion_evaluacion` con roles `s3_postulacion_evaluacion_migrator` y `s3_postulacion_evaluacion_app`), Outbox/RabbitMQ (`AddOutboxRabbitMqDispatcher`) y endurecimiento append-only de `registro_decisiones` (`RF-35`).

Este diseño inicializa **S3** e implementa `RF-02` (`HU-02.1` y `HU-02.2`) sobre el agregado `CicloPostulacion` y el servicio de dominio `PoliticaVentanaPostulacion`, alineando rutas públicas en `/api/v1/ciclos` con `contracts/openapi.yaml`, el Gateway YARP y el BFF de `frontend/`.

## Goals / Non-Goals

**Goals:**
- Inicializar los 7 proyectos estándar de `Ascenso.S3.PostulacionEvaluacion` en `Ascenso.sln` (puerto local `5103`, schema `s3_postulacion_evaluacion`), siguiendo exactamente la estructura y pruebas de arquitectura de `S2` y `S6` (`ADR-01`, `ADR-04`, `ADR-05`, `ADR-23`, `ADR-24`, `ADR-27`).
- Modelar e implementar `CicloPostulacion`, `CriterioElegibilidad`, `DocumentoRequerido`, `PoliticaVentanaPostulacion` e `ICicloPostulacionRepository` según `DDD_v3.3.md §9a` con `Version` explícita (`ADR-16`, `ADR-25`, `DDD-07`) y reloj inyectado `IRelojNegocio` en UTC-4 (`ADR-17`, `R20`, `C4`, `C15`, `C16`).
- Publicar `CicloPublicadoV1` (ya existente en `Ascenso.Contracts`) mediante Outbox transaccional + `AddOutboxRabbitMqDispatcher` (`ADR-13`).
- Proveer `PostulacionEvaluacionDbContextFactory`, migración `InitialCreate` con trigger append-only `RF-35` (`ADR-12`), soporte `--migrar` en `Program.cs` y alta de `S3` en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
- Integrar lectura HTTP real hacia `S2` (`IConsultorCatalogoS2` / `ConsultorCatalogoS2Http`) con resiliencia (`ADR-26`) sin leer el schema de `S2`.
- Completar `/api/v1/ciclos` en `contracts/openapi.yaml` y su catálogo CSV, y agregar el prefijo `/api/v1/ciclos` en Gateway (`appsettings.json`, `GatewayRoutingTests.cs`, `gateway/README.md`) y Frontend BFF (`frontend/src/lib/bff/router.ts`) sin eliminar `/api/v1/convocatorias`.

**Non-Goals:**
- No implementa `Postulante`, `Postulacion`, envío de postulaciones (`HU-01.1`, `HU-03.x`), verificación automática de elegibilidad (`HU-04.1`), apertura de evaluación ni congelación de rúbrica (`R16`, `D-4`).
- No modifica `Ascenso.Contracts` ni `Ascenso.SharedKernel` (no requiere cambios transversales).
- No implementa pantallas frontend (solo registra el prefijo `/api/v1/ciclos` en el enrutador del BFF).
- No modifica el código de `S2` ni crea proyecciones locales por Inbox de eventos de `S2` (queda como evolución posterior).

## Decisions

### 1. Estructura de S3 y plantilla base (`ADR-01`, `ADR-02`, `ADR-04`, `ADR-05`, `ADR-24`, `ADR-27`)
Se crean 7 proyectos en `services/Ascenso.S3.PostulacionEvaluacion/` y se registran en `Ascenso.sln`:
- `Ascenso.S3.PostulacionEvaluacion.Domain` (referencia únicamente `Ascenso.SharedKernel`).
- `Ascenso.S3.PostulacionEvaluacion.Application` (referencia `Domain`, `Ascenso.SharedKernel`, `Ascenso.Contracts` y `MediatR` `12.5.0` fijado por `ADR-27`).
- `Ascenso.S3.PostulacionEvaluacion.Infrastructure` (referencia `Application`, `Ascenso.Messaging.Outbox`, `EF Core 10`, `Npgsql` y `Microsoft.Extensions.Http`).
- `Ascenso.S3.PostulacionEvaluacion.Api` (puerto local `5103`, `GET /health`, soporte `--migrar`, mapeo de `ExcepcionDeDominio` y `DbUpdateConcurrencyException` → `409 Conflict` en `application/problem+json`).
- `tests/Ascenso.S3.PostulacionEvaluacion.{UnitTests,IntegrationTests,ArchitectureTests}` (mismas reglas de aislamiento que `S2`/`S6`: `Domain` sin EF/ASP.NET/MassTransit/Http; `Application` sin `Infrastructure`/`Api`/`Outbox`; raíces heredan `RaizDeAgregado<Guid>`).

### 2. Modelo de dominio DDD (`DDD_v3.3.md §9a`, `D-1`, `D-5`, `D-7`, `D-12`, `DDD-07`)
- **Agregado raíz `CicloPostulacion : RaizDeAgregado<Guid>`**:
  - Propiedades: `ProgramaId (Guid)`, `CodigoPeriodo (CodigoPeriodo)`, `FechaApertura (DateOnly)`, `FechaCierre (DateOnly)`, `CupoNuevos (int)`, `Publicado (bool)`, `FechaPublicacionUtc (DateTimeOffset?)`, colecciones privadas de `CriterioElegibilidad` y `DocumentoRequerido`, y `Version (int)` explícita heredada (`ADR-25`).
  - Invariantes en `Domain`:
    - `FechaCierre > FechaApertura`; si no, `ExcepcionDeDominio("CICLO_FECHAS_INVALIDAS", "La fecha de cierre debe ser posterior a la fecha de apertura.")`.
    - `CupoNuevos` obligatorio y `> 0`; si falta o `<= 0`, `ExcepcionDeDominio("CICLO_CUPO_INVALIDO", "Indica el cupo disponible del ciclo.")`.
    - Nace con `Publicado = false` (invisible para postulantes).
    - `ConfigurarCriterios(IEnumerable<CriterioElegibilidad>)`: reemplaza los criterios adicionales; si alguno viene con valor vacío, `ExcepcionDeDominio("CICLO_CRITERIO_SIN_VALOR", $"Indica el valor de '{etiqueta}'.")`; permite colección vacía.
    - `ConfigurarDocumentos(IEnumerable<DocumentoRequerido>)`: reemplaza los documentos requeridos; si alguno viene sin nombre, `ExcepcionDeDominio("CICLO_DOCUMENTO_SIN_NOMBRE", "Indica el nombre del documento.")`.
    - `Publicar(DateTimeOffset fechaPublicacionUtc)`: valida que no esté publicado aún (idempotencia/conflicto controlado), cambia `Publicado = true`, registra `FechaPublicacionUtc`, incrementa `Version` y emite el evento de dominio `CicloPublicadoDominio`.
  - **Value Objects extensibles**:
    - `CriterioElegibilidad(TipoCriterioElegibilidad Tipo, OperadorCriterio Operador, string Valor)` con `TipoCriterioElegibilidad` (`PROMEDIO_MINIMO`, `CARRERA_ESPECIFICA`, `UMBRAL_INGRESO`) y `OperadorCriterio` (`MAYOR_O_IGUAL`, `MENOR_O_IGUAL`, `IGUAL`, `EN_LISTA`) — modelo extensible sin columnas fijas por criterio (`HU-02.1` restricción técnica #15).
    - `DocumentoRequerido(string Nombre, bool Obligatorio)`.
- **Servicio de dominio `PoliticaVentanaPostulacion` (`DDD_v3.3.md §9a, §16.3`, `HU-02.2`, `C4`, `C15`, `C16`, `R20`)**:
  - Función pura única reutilizable por consulta de convocatorias y futura recepción de postulaciones (`HU-01.1`), sin acceso a repositorios:
    `Evaluar(CicloPostulacion ciclo, DateOnly? inicioInscripcionesUniversidad, IRelojNegocio reloj) -> ResultadoVentanaPostulacion`
  - Reglas exactas usando `reloj.AhoraCaracas` (`UTC-4`, nunca reloj cliente):
    1. Si `!ciclo.Publicado` → no admitida (`CICLO_NO_PUBLICADO`).
    2. Apertura desde `00:00:00 UTC-4` de `ciclo.FechaApertura`: si `ahoraCaracas < inicioApertura` → rechazada con `"Esta convocatoria abre el {fechaFormateadaEs}. Aún no puedes postular."` (p. ej. `"Esta convocatoria abre el 1 de octubre de 2026. Aún no puedes postular."`).
    3. Cierre inclusive hasta `23:59:59.9999999 UTC-4` de `ciclo.FechaCierre` (a partir de `00:00 UTC-4` del día siguiente se rechaza): si `ahoraCaracas > finCierre` → rechazada con `"Esta convocatoria cerró el {fechaFormateadaEs}. Ya no se aceptan postulaciones."`.
    4. Si `inicioInscripcionesUniversidad.HasValue` y `ahoraCaracas >= InicioDeDiaCaracas(inicioInscripcionesUniversidad.Value)` (`00:00 UTC-4`, `C15`) → rechazada (`UNIVERSIDAD_INSCRIPCIONES_INICIADAS`). Si es `null` → `inscripcionesIniciadas = false`, aplica solo la ventana común (`C16`).
- **Repositorio `ICicloPostulacionRepository`** (en `Domain`, implementado con EF Core en `Infrastructure`):
  - `ObtenerPorIdAsync`, `ListarAsync` (con filtros por `programaId`, `codigoPeriodo`, `soloPublicados`), `AgregarAsync`, `GuardarCambiosAsync`.

### 3. Persistencia, concurrencia, Outbox y RF-35 (`ADR-05`, `ADR-12`, `ADR-13`, `ADR-16`, `ADR-25`)
- **`PostulacionEvaluacionDbContext`**:
  - `Schema = "s3_postulacion_evaluacion"`, aplicado con `HasDefaultSchema(Schema)` cuando el proveedor es `Npgsql` (en `IntegrationTests` usa SQLite in-memory igual que `S2`/`S6`).
  - Tablas: `ciclos_postulacion` (con `ConfigurarVersionExplicita<CicloPostulacion, Guid>()` y columnas JSONB/texto para `criterios_json` y `documentos_json`, o tablas hijas propias dentro del mismo agregado), `outbox_messages`, `inbox_messages`, `registro_decisiones`.
  - Índice compuesto por `(publicado, fecha_apertura, fecha_cierre)` y `(programa_id, codigo_periodo)` para consultas baratas en periodos de cierre (`HU-02.2` RNF #12).
  - `AppendOnlyRegistroDecisionInterceptor` registrado en el `DbContext`.
  - `PostulacionEvaluacionDbContextFactory` (`IDesignTimeDbContextFactory`) usando `ASCENSO_MIGRATION_CONNECTION_STRING` → `ConnectionStrings__PostulacionEvaluacionDb` → fallback `s3_postulacion_evaluacion_migrator`, y `MigrationsHistoryTable("__ef_migrations_history", Schema)`.
  - Migración `InitialCreate` ejecuta `RegistroDecisionSqlAppendOnly.GenerarSqlPostgreSql(PostulacionEvaluacionDbContext.Schema)` dentro de `Up(...)` (`RF-35`).
- **Evento de integración `CicloPublicadoV1` (`ADR-13`, `EVENTOS_E_INTERFACES.md`)**:
  - Contrato existente en `Ascenso.Contracts.Eventos.CicloPublicadoV1(Guid CicloId, Guid ProgramaId, string CodigoPeriodo, int CupoNuevos, DateOnly Apertura, DateOnly Cierre)`.
  - Productor: **S3** (`s3-postulacion-evaluacion`), versión `v1`.
  - Consumidores: **S2** (registrar/actualizar cupo de ciclo en `PresupuestoPrograma`, idempotente) y **S6** (proyecciones e indicadores).
  - Escrito como `OutboxMessage` en la misma transacción del `SaveChangesAsync` al publicar el ciclo, y despachado con `services.AddOutboxRabbitMqDispatcher<PostulacionEvaluacionDbContext>(configuration, "s3-postulacion-evaluacion")`.
- **Nota sobre `RegistroDecision` y `Ascenso.SharedKernel`**: `TipoDecision` en `Ascenso.SharedKernel` no incluye un valor específico para publicación de ciclo y modificar el `SharedKernel` exige acuerdo transversal del equipo; por ello este cambio aprovisiona la tabla `registro_decisiones` + trigger append-only en S3 y publica `CicloPublicadoV1` en Outbox sin alterar `Ascenso.SharedKernel`.

### 4. Autorización por rol y programa (`ADR-11`, `HU-02.1`, `HU-02.2`, `HU-37.1`)
- Resolución de actor igual a `S2`/`S6` (`ResolverActor(HttpContext)` vía claims JWT o headers `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas`).
- Operaciones de escritura/configuración/publicación (`POST /api/v1/ciclos`, `PUT /api/v1/ciclos/{cicloId}`, `POST /api/v1/ciclos/{cicloId}/publicar`) y lectura de borradores: exigen rol `COORDINADOR` **y** que `ProgramaId` esté asignado al coordinador en `X-Actor-Programas` (reforzado en el handler de `Application`, devolviendo `403 Forbidden` en caso contrario).
- Lectura pública de convocatorias (`GET /api/v1/ciclos` con `soloPublicados=true`, `GET /api/v1/ciclos/{cicloId}` si está publicado, `GET /api/v1/ciclos/{cicloId}/ventana`): accesible a postulantes y personal autenticado; jamás expone ciclos no publicados a postulantes.

### 5. Lectura real hacia S2 (`IConsultorCatalogoS2`, `ADR-02`, `ADR-26`)
- Puerto `IConsultorCatalogoS2` en `S3.Application`:
  - `PeriodoExisteAsync(string codigoPeriodo, CancellationToken)` → `GET /api/v1/periodos/{codigoPeriodo}` en S2 (`200` → existe, `404` → no existe).
  - `ProgramaExisteAsync(Guid programaId, CancellationToken)` → `GET /api/v1/programas/{programaId}` en S2 (`200` → existe, `404` → no existe).
  - `ObtenerInicioInscripcionesUniversidadAsync(Guid universidadId, string codigoPeriodo, CancellationToken)` → `GET /api/v1/universidades/{universidadId}/inicios-inscripciones/{codigoPeriodo}` en S2 (`200` → `DateOnly`, `404` → `null` según `C16`).
- Adaptador `ConsultorCatalogoS2Http` en `S3.Infrastructure` registrado sobre `HttpClient`, implementando la resiliencia `ADR-26` (timeout 3 s, máx. 2 reintentos GET, circuit breaker y fail-closed `503`) directamente en el adaptador siguiendo el mismo patrón de `S2` (`ConsultorVinculoReservaS4Http`), con URL base configurable vía `Integracion:S2:BaseUrl` (sin localhost hardcodeado) y propagación de `X-Correlation-Id` y credenciales/headers de actor necesarios hacia S2. Ante fallo de red o 5xx de S2, falla cerrado con `503 Service Unavailable` (`ProblemDetails`).
- **Desviación declarada respecto a la lista cerrada síncrona de `ADR-02` (v1.3 §3.1)**: `ADR-02` lista `S3 → S2: consultar disponibilidad`, mientras que para validar existencia de periodo/programa y leer la fecha de inicio de inscripciones universitaria en este primer incremento sin cruzar schemas de PostgreSQL, S3 consume los endpoints de lectura ya publicados por S2. Esta dependencia síncrona de lectura podrá reemplazarse posteriormente por proyecciones locales vía Inbox de eventos de S2 sin cambiar el puerto `IConsultorCatalogoS2` ni el dominio.

### 6. Contratos HTTP, Gateway, Frontend BFF y Deploy
- **Endpoints bajo `/api/v1/ciclos`** (completados en `contracts/openapi.yaml` y registrados en `docs/arquitectura/v1.3/04_MATRICES/MATRIZ_73_HU_ARQUITECTURA.csv` / catálogo correspondiente):
  - `POST /api/v1/ciclos` — crear ciclo en borrador (`201 Created`).
  - `PUT /api/v1/ciclos/{cicloId}` — actualizar configuración de criterios y documentos (y datos editables antes de publicar) (`200 OK`).
  - `GET /api/v1/ciclos` — listar ciclos (para coordinador filtrado por sus programas; si `soloPublicados=true` o actor postulante, solo convocatorias publicadas con mensaje `"No hay convocatorias publicadas en este momento."` cuando está vacío).
  - `GET /api/v1/ciclos/{cicloId}` — obtener detalle de ciclo/convocatoria (oculta borradores a postulantes o coordinadores ajenos).
  - `POST /api/v1/ciclos/{cicloId}/publicar` — contrato existente en `contracts/openapi.yaml` (`200 OK`, emite `CicloPublicadoV1`).
  - `GET /api/v1/ciclos/{cicloId}/ventana?universidadId={guid}` — evalúa `PoliticaVentanaPostulacion` con el reloj del servidor UTC-4 y el inicio de inscripciones de `S2`.
- **Gateway YARP y Frontend BFF**:
  - Agregar ruta `"s3-ciclos": { "ClusterId": "cluster-s3", "Match": { "Path": "/api/v1/ciclos/{**catch-all}" } }` en `gateway/Ascenso.Gateway/appsettings.json`, caso de prueba en `gateway/tests/Ascenso.Gateway.Tests/GatewayRoutingTests.cs` y fila en `gateway/README.md`, **conservando `/api/v1/convocatorias`**.
  - Agregar `{ prefijo: "/api/v1/ciclos", servicio: "S3" }` en `frontend/src/lib/bff/router.ts`, **conservando `/api/v1/convocatorias`**.
- **Deploy**: agregar paso de migración de `S3` (`schema: s3_postulacion_evaluacion`, `ConnectionStrings__PostulacionEvaluacionDb`) en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.

## Risks / Trade-offs

- **Dependencia HTTP síncrona `S3 → S2` para catálogo** → Mitigación: puerto aislado `IConsultorCatalogoS2` + resiliencia `ADR-26` (timeout 3 s, 2 reintentos GET, circuit breaker, fail-closed `503`); permite migrar luego a proyección local vía Inbox sin tocar `Domain` ni `Application`.
- **Concurrencia al cierre de ventana (`HU-02.2 Escenario 8`)** → Mitigación: `PoliticaVentanaPostulacion` es función pura determinista sobre `IRelojNegocio`; cuando se implemente `HU-01.1` (`Postulacion`), invocará esta misma política dentro de su transacción de escritura.
- **Preguntas abiertas del Anexo B (no especificadas en `specs/`, registradas para seguimiento)**:
  - `HU-02.1 #1` (cupo lleno bloquea postulaciones vs otorgamiento), `#2` (cupo único vs por universidad), `#3` (lista de criterios generales y sentido máx/mín del umbral de ingreso), `#4` (valor mínimo válido de cupo; se asume `> 0`), `#5` (unicidad de nombres de documentos), `#6` (reutilización de criterios/documentos entre ciclos), `#7` (división de la historia para planeación; se mantiene unificada en este cambio), `#8` (presentación visual sin criterios adicionales).
  - `HU-02.2 #1` (hora exacta de apertura; se asume `00:00 UTC-4`), `#2` (texto exacto del mensaje cuando la universidad ya inició inscripciones), `#3` (universidad sin fecha de inicio de inscripciones registrada para ese periodo; se adopta la decisión de equipo `C16`: las disponibilidades siguen abiertas, `inscripcionesIniciadas = false`), `#4` (efecto sobre postulaciones ya recibidas), `#5` (mostrar fecha de inicio de inscripciones de la universidad en la convocatoria), `#6` (edición o despublicación tras publicar; por seguridad se bloquea la mutación post-publicación en este incremento), `#7` (cierre anticipado por cupo agotado).
  - `General #2` (permisos detallados de `DIRECCION` frente a `COORDINADOR` sobre ciclos).
