# Proposal

## Why

La Fundación Ascenso necesita habilitar la gestión y publicación de ciclos de postulación (`RF-02`, prioridad *Debe tener*) para que cada coordinador de programa configure fechas de apertura y cierre, cupo de becarios nuevos, criterios de elegibilidad adicionales y documentos requeridos (`HU-02.1`), y publique convocatorias cuya ventana valide tanto el calendario común en UTC-4 hasta las 23:59 (`R20`) como el cierre por fecha de inicio de inscripciones de cada universidad aliada desde las 00:00 UTC-4 (`HU-02.2`, `C4`, `C15`, `C16`).

Actualmente `services/Ascenso.S3.PostulacionEvaluacion/` solo contiene un `README.md` y no forma parte de `Ascenso.sln`. Inicializar los siete proyectos estándar de **S3** (`ADR-01`, `ADR-02`, `ADR-04`, `ADR-05`, `ADR-24`) junto con su primer agregado (`CicloPostulacion`) desbloquea el bloque funcional de Postulación y Evaluación y entrega el evento `CicloPublicadoV1` hacia **S2** y **S6** (`ADR-13`).

## What Changes

- **Bootstrap de S3 (`Ascenso.S3.PostulacionEvaluacion`)**: crear e incorporar a `Ascenso.sln` los 7 proyectos estándar (`Domain`, `Application`, `Infrastructure`, `Api`, `UnitTests`, `IntegrationTests`, `ArchitectureTests`) tomando `S2` y `S6` como plantilla, con schema PostgreSQL `s3_postulacion_evaluacion`, puerto local `5103`, `PostulacionEvaluacionDbContextFactory`, migración inicial con endurecimiento append-only de `registro_decisiones` (`RF-35`, `ADR-12`), soporte `--migrar` en `Program.cs` y actualización de `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
- **Dominio y aplicación de `ciclos-postulacion` (`RF-02`, `HU-02.1`, `HU-02.2`)**: implementar el agregado `CicloPostulacion` (con `Version` explícita según `ADR-25`), los Value Objects extensibles `CriterioElegibilidad` y `DocumentoRequerido`, el servicio de dominio `PoliticaVentanaPostulacion` (ventana común UTC-4 hasta 23:59 + cierre por inicio de inscripciones universitario desde 00:00 UTC-4 según `C4`/`C15`/`C16`), la publicación idempotente de `CicloPublicadoV1` vía `AddOutboxRabbitMqDispatcher` y la lectura HTTP real hacia **S2** para validar periodos, programas y consultar inicios de inscripciones universitarios.
- **API pública, contratos y enrutamiento bajo `/api/v1/ciclos`**: exponer en `S3` los endpoints de creación, configuración, consulta pública/interna, verificación de ventana y publicación (`/api/v1/ciclos/{cicloId}/publicar`), completar los endpoints faltantes de `HU-02.1`/`HU-02.2` en `contracts/openapi.yaml` y su catálogo CSV correspondiente, y agregar el prefijo `/api/v1/ciclos` en `gateway/Ascenso.Gateway/appsettings.json`, `GatewayRoutingTests.cs`, `gateway/README.md` y `frontend/src/lib/bff/router.ts` conservando `/api/v1/convocatorias` sin eliminarlo.

## Capabilities

### New Capabilities

- `ciclos-postulacion`: configuración, publicación, consulta y validación de ventana de ciclos de postulación (fechas UTC-4, cupo de becarios nuevos, criterios de elegibilidad extensibles, documentos requeridos y cierre por inicio de inscripciones de universidad aliada; `RF-02`, `HU-02.1`, `HU-02.2`).

### Modified Capabilities

<!-- Sin cambios a requisitos de capacidades existentes en openspec/specs/. -->

## Impact

- **Servicios afectados**:
  - **S3 (`services/Ascenso.S3.PostulacionEvaluacion/`)**: creación de los 7 proyectos, persistencia en schema `s3_postulacion_evaluacion`, migración inicial `InitialCreate`, publicación Outbox de `CicloPublicadoV1` y cliente HTTP hacia **S2**.
  - **S2 (`services/Ascenso.S2.CatalogoFondos/`)**: sin cambios de código requeridos; consumido por **S3** mediante lectura HTTP de sus endpoints vigentes de periodos, programas e inicio de inscripciones por universidad.
  - **Gateway (`gateway/Ascenso.Gateway/`)** y **Frontend BFF (`frontend/src/lib/bff/router.ts`)**: registro aditivo del prefijo `/api/v1/ciclos` hacia `cluster-s3` manteniendo `/api/v1/convocatorias`.
  - **Deploy (`deploy/migrar-bd.ps1`, `deploy/migrar-bd.sh`)** y **Solución (`Ascenso.sln`)**: alta de `S3` en la solución y en los scripts de migración PostgreSQL.
- **Contratos y catálogos**:
  - Actualización de `contracts/openapi.yaml` (alta de endpoints de creación/edición/consulta/verificación de ventana bajo `/api/v1/ciclos` manteniendo `POST /api/v1/ciclos/{cicloId}/publicar`) y verificación/actualización del catálogo CSV correspondiente en `docs/arquitectura/v1.3/04_MATRICES/`.
- **`Ascenso.Contracts` y `Ascenso.SharedKernel`**: **no se modifican**. `CicloPublicadoV1` ya existe en `Ascenso.Contracts`, y `RaizDeAgregado<TId>`, `IRelojNegocio`, `RelojSistemaCaracas` y `CodigoPeriodo` ya existen en `Ascenso.SharedKernel`.
