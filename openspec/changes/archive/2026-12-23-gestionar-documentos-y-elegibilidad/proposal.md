# Proposal

## Why

La capacidad `postulaciones` en `S3` actualmente cubre el perfil del postulante, el envío de postulaciones con prevención de doble beneficio y el retiro voluntario (`RF-01`, `RF-05`), pero aún no implementa la gestión de documentos de soporte ni la verificación de elegibilidad (`RF-03`, `RF-04`: `HU-03.1`, `HU-03.2`, `HU-04.1`, `HU-04.2`). Sin este incremento, una postulación creada en estado `Recibida` no puede adjuntar documentos en almacenamiento privado (`ADR-06`), gestionar rechazos con fecha límite en UTC-4 (`R20`, `ADR-17`), completar su documentación para transitar a `EnVerificacion`, evaluarse automáticamente sobre `CopiaPerfil` con criterios del ciclo, restricciones de `S2` y promedio certificado (`C5`, `C17`, `R13`, `R14`, `R22`, `R35`), ni permitir la anulación justificada de `NoElegible` por el coordinador del programa con trazabilidad inmutable (`RF-35`, `RF-37`, `ADR-12`, `ADR-25`).

## What Changes

- Completar la entidad interna `DocumentoCargado` y el agregado `Postulacion` en `S3` para:
  - Cargar y volver a subir documentos con `ReferenciaArchivo` privada (sin URL pública persistida), respetando la fecha límite de resubida en UTC-4 (día límite incluido hasta las 23:59, `R20`) y transicionando automáticamente de `Recibida` a `EnVerificacion` cuando todos los documentos obligatorios quedan cargados.
  - Rechazar documentos en estado `Recibida` con motivo obligatorio y fecha límite configurable, sin sobrescribir rechazos previos en el registro de decisiones y sin inventar un proceso automático de vencimiento.
  - Descargar documentos mediante enlace temporal autorizado exclusivamente al titular, al coordinador del programa o a los evaluadores asignados a esa postulación, registrando en `auditoria_accesos_denegados` los intentos de acceso indebido (`HU-03.1` E8).
- Incorporar el objeto de valor `MotivoNoElegibilidad`, el servicio de dominio genérico y extensible `VerificadorElegibilidad` (recorriendo `CicloPostulacion.Criterios` sobre `CopiaPerfil`, restricciones universidad/carrera de `S2` y promedio vía `IFuenteAcademicaS3` donde la API prevalece sobre el registro manual, `R35`) y la operación `AnularNoElegible` exclusiva del coordinador del programa (sin permitir doble anulación ni anulación desde otros estados).
- Registrar de forma atómica con `UnidadAtomicaDecisiones` (`ADR-12`) las decisiones `DOCUMENTO_RECHAZADO`, `NO_ELEGIBLE` (incluyendo `via_entrada` según `R35`) y `ANULACION_NO_ELEGIBLE`, incrementando la versión explícita del agregado `Postulacion` (`ADR-25`) en toda mutación, incluidas las de `DocumentoCargado`.
- Agregar en `S3` los puertos `IAlmacenamientoArchivos` (adaptador desacoplado compatible con `D3` y pruebas con doble en memoria, sin nuevos paquetes NuGet) e `IFuenteAcademicaS3` (adaptador configurable con precedencia API sobre manual).
- Generar una nueva migración de EF Core en `PostulacionEvaluacionDbContext` (schema `s3_postulacion_evaluacion`) para los nuevos campos de `postulacion_documentos` y el motivo de no elegibilidad en `postulaciones`.
- Exponer endpoints Minimal API en `Ascenso.S3.PostulacionEvaluacion.Api` para listar documentos, subir/confirmar documento, obtener enlace temporal de descarga, rechazar documento, ejecutar `POST /api/v1/postulaciones/{postulacionId}/verificar` y `POST /api/v1/postulaciones/{postulacionId}/anular-no-elegible`.
- Actualizar `contracts/openapi.yaml` (conservando el `operationId` `S3postapiv1postulacionespostulacionIdverificar` y extendiendo rutas/esquemas de documentos y anulación) y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv`.

## Capabilities

### New Capabilities

Ninguna. El comportamiento pertenece íntegramente a la capacidad existente `postulaciones` del catálogo (`RF-01`, `RF-03`, `RF-04`, `RF-05`).

### Modified Capabilities

- `postulaciones`: agrega la carga y descarga autorizada de documentos de soporte, el rechazo documental con motivo y fecha límite de resubida en UTC-4, la verificación automática de elegibilidad con motor extensible sobre copia de perfil y promedio certificado, y la anulación justificada del resultado `NoElegible` por el coordinador del programa (`HU-03.1`, `HU-03.2`, `HU-04.1`, `HU-04.2`).

## Impact

- **Servicios afectados:** únicamente **S3** (`services/Ascenso.S3.PostulacionEvaluacion/` en sus capas `Domain`, `Application`, `Infrastructure`, `Api` y proyectos `tests/{UnitTests,IntegrationTests,ArchitectureTests}`).
- **Servicios y módulos NO modificados:** `S1`, `S2`, `S4`, `S5`, `S6`, `building-blocks/Ascenso.Contracts`, `building-blocks/Ascenso.SharedKernel` y `Directory.Packages.props`.
- **Contratos y matrices actualizados en este mismo PR:** `contracts/openapi.yaml` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv`.
- **Persistencia:** nueva migración de EF Core en `s3_postulacion_evaluacion` (sin tocar schemas de otros servicios).
