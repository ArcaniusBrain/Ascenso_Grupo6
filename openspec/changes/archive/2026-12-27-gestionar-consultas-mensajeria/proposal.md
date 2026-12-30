# Proposal

## Why

La plataforma ASCENSO requiere habilitar la mensajería de consultas entre postulantes/becarios y coordinadores de programa dentro del sistema para resolver dudas sin depender de correo electrónico externo (**RF-32**, **HU-32.1**, **HU-32.2**). Actualmente S6 (`Ascenso.S6.ComunicacionesReporteria`) cuenta con notificaciones, recordatorios y proyecciones de correlación de postulaciones y becas, pero no implementa el agregado `Consulta`, su flujo de respuesta y cierre con control de concurrencia optimista (**ADR-16**, **ADR-25**), las reglas de inclusión de becas en estado *Inactiva* (**R30**) y sujeto opcional (**R44** / excepción acordada v1.3 sobre B6), ni el canal de avisos en tiempo real con SignalR (**ADR-15**, **ADR-28**). Además, `contracts/openapi.yaml` modela `GET /api/v1/consultas` devolviendo un único `ConsultaRegistrada` en lugar de una bandeja paginada y omite las rutas de detalle, respuesta y cierre.

## What Changes

- **Dominio de consultas en S6 (`Ascenso.S6.ComunicacionesReporteria.Domain`):**
  - Incorporar el agregado raíz `Consulta : RaizDeAgregado<Guid>` con entidad hija `Mensaje` y objeto de valor `SujetoOpcional` (R44), estados `ABIERTA`, `RESPONDIDA` y `CERRADA`, llamadas a `IncrementarVersion()` en toda mutación (ADR-25) y preservación de contenido en texto plano anti-XSS persistido exclusivamente en PostgreSQL (`s6_comunicaciones`, prohibido Firebase Storage/Realtime).
  - Aplicar las reglas de negocio y autorización en datos de **HU-32.1** y **HU-32.2**: bloquear creación si el postulante o becario no tiene postulaciones ni becas con `"Para enviar una consulta necesitas tener una postulación o una beca."`, permitir asociar a sus propias postulaciones (S3) y becas incluidas *Inactiva* (R30), rechazar referencias ajenas (`403`), validar mensaje y respuesta obligatoria (`"Escribe una respuesta antes de enviarla."`), restringir visualización, respuesta y cierre al coordinador del programa (`403` `"No tienes permiso para gestionar este programa."`) y proteger escrituras concurrentes (`409 Conflict`).
- **Aplicación e Infraestructura en S6:**
  - Reutilizar la proyección/correlación local existente en S6 (`notif_correlacion_referencias` + `LectorEventoIntegracion.cs`, ampliando la cobertura de estados de becas como `Inactiva` cuando lleguen eventos de integración) sin consultar schemas de S3 ni S4.
  - Agregar nueva migración EF Core sobre `ComunicacionesDbContext` en el schema `s6_comunicaciones` para persistir `consultas` y `consulta_mensajes`.
  - Implementar tiempo real con SignalR mediante `NotificacionesHub` mapeado en `/hubs/comunicaciones` (usando únicamente el SDK web de .NET 10, sin agregar paquetes externos) para emitir avisos de nuevas respuestas y cambios de estado, respetando **ADR-15** y **ADR-28** (sin usar SignalR ni Firebase como persistencia autoritativa).
- **API y Contratos:**
  - Exponer endpoints modulares en `Api/Endpoints/ConsultasEndpoints.cs`:
    - `GET /api/v1/consultas` (bandeja paginada filtrada por titular o programas del coordinador)
    - `POST /api/v1/consultas` (crear consulta)
    - `GET /api/v1/consultas/{consultaId}` (detalle y conversación autorizada)
    - `POST /api/v1/consultas/{consultaId}/responder` (registrar respuesta)
    - `POST /api/v1/consultas/{consultaId}/cerrar` (cerrar consulta)
  - **BREAKING** en contrato OpenAPI de `GET /api/v1/consultas`: corregir `contracts/openapi.yaml` para devolver una lista paginada de consultas en lugar de un único `ConsultaRegistrada`, y documentar `GET /api/v1/consultas/{consultaId}`, `POST /api/v1/consultas/{consultaId}/responder`, `POST /api/v1/consultas/{consultaId}/cerrar` y el sujeto opcional en `POST /api/v1/consultas`.
  - Actualizar `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv` con los nuevos puertos y adaptadores de S6 para consultas y avisos en tiempo real.

## Capabilities

### New Capabilities
- `consultas`: Mensajería de consultas entre postulantes/becarios y coordinadores de programa, con asociación a postulaciones o becas propias (incluidas becas *Inactiva* y sujeto opcional según R44), seguimiento de estados (`ABIERTA`, `RESPONDIDA`, `CERRADA`), control de concurrencia optimista, aislamiento por programa y avisos en tiempo real (RF-32: HU-32.1, HU-32.2).

### Modified Capabilities
<!-- Ninguna capacidad existente cambia sus requisitos en openspec/specs/. -->

## Impact

- **Servicios afectados:** exclusivamente **S6** (`services/Ascenso.S6.ComunicacionesReporteria/` — proyectos `Domain`, `Application`, `Infrastructure`, `Api` y pruebas `UnitTests`, `IntegrationTests`, `ArchitectureTests`).
- **Contratos y matrices actualizados en el mismo PR:** `contracts/openapi.yaml` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv`.
- **Sin modificaciones fuera de alcance:** no se modifican `S1`, `S2`, `S3`, `S4`, `S5`, `Ascenso.Contracts`, `Ascenso.SharedKernel` ni `Directory.Packages.props`.
