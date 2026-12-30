# Proposal: Mostrar convocatorias y postulaciones en la plataforma web

## Why

El backend de **S3 (`Ascenso.S3.PostulacionEvaluacion`)** ya implementa en `main` los flujos transaccionales de convocatorias, perfil de postulante, postulación con prevención de doble beneficio, carga/rechazo de documentos, verificación/anulación de elegibilidad y retiro voluntario (**RF-01, RF-02, RF-03, RF-04 y RF-05**; **HU-01.1, HU-01.2, HU-02.1, HU-02.2, HU-03.1, HU-03.2, HU-04.1, HU-04.2 y HU-05.1**). Sin embargo, el frontend en Next.js App Router (`frontend/`, `ADR-28`) todavía no cuenta con:

- Contratos tipados para S3 (`frontend/src/lib/contratos/s3.ts`).
- La implementación de la ruta `/convocatorias` (ya declarada en `SECCIONES_PLATAFORMA`).
- La sección `/postulaciones` y sus subrutas para postulantes y coordinadores.

Este cambio habilita la interfaz completa de **RF-01 a RF-05** sobre la base BFF (`openspec/specs/frontend-base-bff/spec.md`) y el sistema visual de Figma, respetando las decisiones del cliente (`C2`, `C3`, `C4`, `C5`, `C15`, `C16`, `C17`, `R1`, `R3`, `R10`, `R20`, `R22`, `R23`, `R35`, `R39`, `S6`) y los ADRs vigentes (`ADR-02`, `ADR-06`, `ADR-09`, `ADR-12`, `ADR-16`, `ADR-25`, `ADR-28`, `ADR-30`).

Durante el relevamiento del backend actual en `main` se verificó que **no existen huecos bloqueantes** que obliguen a modificar `services/`, `Directory.Packages.props` ni `package.json`, pero sí particularidades relevantes documentadas en `design.md`:

1. `/api/v1/convocatorias` no existe en S3 ni en `contracts/openapi.yaml`; la consulta pública de convocatorias abiertas se realiza vía `GET /api/v1/ciclos?soloPublicados=true` junto con `GET /api/v1/ciclos/{cicloId}` y `GET /api/v1/ciclos/{cicloId}/ventana`.
2. `GET /api/v1/postulaciones` devuelve `postulanteId` (GUID) y `copiaPerfil` sin nombre ni cédula del postulante, y restringe el acceso a `POSTULANTE`, `COORDINADOR`, `EVALUADOR` y `ADMIN_FINANCIERO` (responde `403` a `DIRECCION` y `COMITE`).
3. `GET /api/v1/postulantes/mi-perfil` puede responder HTTP `202` con `estadoRegistro = "COMPLETANDO_REGISTRO"` mientras se procesa `UsuarioRegistradoV1` (`ADR-30`).
4. La carga de documentos en S3 recibe JSON con `contenidoBase64` (compatible con el proxy BFF actual sin `multipart/form-data`) y la descarga devuelve JSON con `urlTemporal` y `expiraEnUtc` (`ADR-06`).

## What Changes

- **Contratos tipados S3 (`frontend/src/lib/contratos/s3.ts`)**: definiciones TypeScript alineadas exactamente con los DTOs reales de S3 y `contracts/openapi.yaml` para ciclos, ventana UTC-4, perfil de postulante, postulaciones, documentos, carga/descarga/rechazo, verificación/anulación de elegibilidad y retiros, consumidos exclusivamente a través de `llamarApiBff` / `llamarBackendDesdeBff` (`ADR-28`).
- **Navegación (`frontend/src/lib/navegacion.ts` y `navegacion.test.ts`)**:
  - Implementar la página declarada en `/convocatorias` (`frontend/src/app/(app)/convocatorias/page.tsx`).
  - Agregar la entrada `postulaciones` (`/postulaciones`) en `SECCIONES_PLATAFORMA` para `POSTULANTE` y `COORDINADOR`, junto con sus páginas y subrutas (`frontend/src/app/(app)/postulaciones/...`), actualizando `navegacion.test.ts`.
- **Convocatorias (RF-02) en `/convocatorias`**:
  - **Coordinador**: crear, editar (mientras no esté publicado) y publicar ciclos de postulación de sus programas asignados (periodo, ventana apertura/cierre UTC-4 hasta 23:59, cupo de becarios nuevos, criterios extensibles y documentos requeridos con marca de obligatoriedad), y consultar la ventana efectiva incluyendo corte por inicio de inscripciones por universidad.
  - **Postulante**: consultar convocatorias publicadas con sus fechas UTC-4, cupo, criterios, documentos y estado de ventana para su universidad, y postular directamente.
  - **Dirección y Comité** (roles incluidos en `SECCIONES_PLATAFORMA` para `/convocatorias`): vista de solo lectura de convocatorias publicadas sin disparar consultas restringidas.
- **Postulaciones — Postulante (RF-01, RF-03, RF-04, RF-05) en `/postulaciones`**:
  - Edición de `mi-perfil` en secciones independientes (datos personales/académicos y datos socioeconómicos) con guardado parcial, indicador de campos faltantes y manejo de estado `COMPLETANDO_REGISTRO` (`202`).
  - Envío de postulación mostrando el bloqueo explícito por doble beneficio (`HU-01.2`, fail closed `R39`) y mensajes literales del backend.
  - Carga y resubida de documentos de soporte con indicador de postulación completa/incompleta, visualización de motivo de rechazo y fecha límite UTC-4 (`HU-03.2`), y descarga autorizada mediante enlace temporal (`ADR-06`).
  - Consulta del estado de verificación de elegibilidad y visualización de `MotivoNoElegibilidad` cuando corresponda (`HU-04.1`).
  - Retiro voluntario con `Modal` de confirmación explícita antes de persistir (`HU-05.1`).
- **Postulaciones — Coordinador (RF-03, RF-04, RF-05) en `/postulaciones`**:
  - Bandeja de postulaciones acotada a los programas asignados al coordinador, filtrable por ciclo y estado.
  - Revisión de documentos, descarga autorizada y rechazo con motivo obligatorio y fecha límite UTC-4 (`HU-03.2`).
  - Ejecución de verificación de elegibilidad (`HU-04.1`) y anulación justificada de `NoElegible` (`HU-04.2`).
  - Consulta del listado de postulaciones retiradas del ciclo (`HU-05.1`).
- **Sistema visual y pruebas unitarias**:
  - Uso exclusivo de componentes compartidos de `src/components/ui/` (`Boton`, `Campo`, `CampoSelect`, `CampoFecha`, `CampoArea`, `Estado`, `Aviso`, `Modal`, `TablaResponsive`, `PanelLateral`, `SeccionPanel`, `FranjaEstado`), unidades relativas (`rem`/`em`) y diseño responsive desde `20 rem` (`320 px`) sin desplazamiento horizontal.
  - Pruebas unitarias en Vitest (`frontend/src/lib/.../*.test.ts`) para contratos, reglas de presentación, estados, fechas UTC-4 y navegación.

## Capabilities

### New Capabilities

Ninguna. Se reutilizan las capacidades vigentes del catálogo en `openspec/config.yaml`.

### Modified Capabilities

- `ciclos-postulacion`: (Solo `## ADDED Requirements`) Requisitos observables de la interfaz web para crear, editar, publicar y consultar convocatorias y su ventana efectiva en UTC-4 (RF-02; HU-02.1, HU-02.2).
- `postulaciones`: (Solo `## ADDED Requirements`) Requisitos observables de la interfaz web para perfil por secciones, envío con bloqueo por doble beneficio, gestión documental con rechazo y descarga autorizada, verificación y anulación de elegibilidad, y retiro voluntario con confirmación modal e historial de retiros (RF-01, RF-03, RF-04, RF-05; HU-01.1, HU-01.2, HU-03.1, HU-03.2, HU-04.1, HU-04.2, HU-05.1).

## Impact

- **Código modificado**: exclusivamente dentro de `frontend/`:
  - `frontend/src/lib/contratos/s3.ts` (nuevo)
  - `frontend/src/lib/navegacion.ts` y `frontend/src/lib/navegacion.test.ts` (actualizados)
  - `frontend/src/lib/postulaciones/` (helpers puros de estados, validaciones, fechas UTC-4 y pruebas Vitest)
  - `frontend/src/components/convocatorias/` y `frontend/src/components/postulaciones/` (componentes cliente)
  - `frontend/src/app/(app)/convocatorias/page.tsx` y `frontend/src/app/(app)/postulaciones/...` (páginas servidor y subrutas)
- **Servicios backend afectados**: ninguno en código. Se consumen únicamente endpoints ya existentes en **S3** (`Ascenso.S3.PostulacionEvaluacion`) y catálogos de solo lectura en **S2** (`Ascenso.S2.CatalogoFondos`: programas, universidades y periodos) a través de YARP y el BFF (`ADR-28`).
- **Contratos y dependencias**: no se modifican `Ascenso.Contracts`, `Ascenso.SharedKernel`, `contracts/openapi.yaml`, `Directory.Packages.props` ni `package.json`.
