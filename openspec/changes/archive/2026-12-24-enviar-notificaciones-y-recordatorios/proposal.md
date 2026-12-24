# Proposal

## Why

Actualmente `Ascenso.S6.ComunicacionesReporteria` solo implementa proyecciones de reportería, consentimientos de donantes y exportación de auditoría, pero carece del módulo de notificaciones automáticas por hitos, procesamiento masivo en segundo plano y recordatorios programados antes de vencimientos. Sin esta capacidad, postulantes, becarios y coordinadores no reciben avisos oportunos sobre cambios en sus postulaciones, ofertas, becas, suspensiones, renovaciones o reportes académicos, ni recordatorios proactivos antes de fechas límite.

Este cambio implementa **RF-29** (`HU-29.1`, `HU-29.2`) y **RF-30** (`HU-30.1`), aplicando las decisiones del cliente **C3** (estado `Inactiva` no final), **R20** (fechas límite en `UTC-4` hasta las `23:59`), **R26** (inclusión del motivo y acción requerida en el correo de suspensión) y **R30** (las becas en estado `Inactiva` siguen recibiendo recordatorios), junto con los lineamientos de **DDD-14** (suscripción directa a eventos de integración sin intermediación de Trazabilidad), **ADR-13** (mensajería RabbitMQ con Inbox), **ADR-14** (Hangfire para trabajos programados idempotentes), **ADR-20** (S6 para notificaciones de negocio con abstracción de canales extensible) y **ADR-25** (versión explícita en cada raíz de agregado).

## What Changes

- **Dominio de notificaciones en S6:** incorporación de los agregados raíz `ConfiguracionNotificacionPrograma` (correo electrónico como canal mínimo irremovible, canales adicionales configurables y días de anticipación por programa, aislado por programa del coordinador) y `RegistroEnvio` (trazabilidad de estado `ENTREGADO`/`FALLIDO` e idempotencia por destinatario, hito, anticipación y sujeto), más servicio de plantillas de contenido mínimo sin PII socioeconómica ni justificaciones internas prohibidas (`R26`, `R20`).
- **Consumidor RabbitMQ con Inbox en S6:** nuevo consumidor usando `LectorEventoIntegracion` e `InboxMessages` en `ComunicacionesDbContext` para reaccionar a los 16 eventos v1 ya publicados en `Ascenso.Contracts` (`UsuarioRegistradoV1`, `PostulacionRecibidaV1`, `OfertaEmitidaV1` con enlace `/ofertas/{ofertaId}`, `OfertaAceptadaV1`, `OfertaRechazadaV1`, `OfertaExpiradaV1`, `BecaActivadaV1`, `BecaSuspendidaV1` con `Motivo`/`AccionRequerida`, `RevisionSuspensionAlcanzadaV1`, `BecaRevocadaV1`, `ReporteAcademicoRegistradoV1` tardío, `ConsecuenciaPermanenciaAplicadaV1`, `RenovacionSolicitadaV1`, `RenovacionAprobadaV1`, `RenovacionRechazadaV1` y `DecisionRegistradaV1`), manteniendo una proyección local mínima en `s6_comunicaciones` para resolver destinatarios, correos y pertenencia a programas.
- **Envío masivo en segundo plano (`HU-29.2`):** cola dedicada con control de tasa (throttling), reintentos con backoff, aislamiento del camino transaccional y reanudación idempotente por destinatario para hitos que afectan a todo un ciclo.
- **Recordatorios diarios programados (`HU-30.1`):** integración de Hangfire `1.8.25` + `Hangfire.PostgreSql` con `IRelojNegocio` (`UTC-4`) para recordar plazos próximos de resubida de documentos rechazados, ventanas de renovación y reportes académicos (excluyendo estados finales e incluyendo becas `Inactiva`), consultando vencimientos activos mediante un puerto dedicado en S6 sin tocar S4 ni S5.
- **Puertos y adaptadores de canal (`ADR-20`):** definición de `ICanalNotificacion` en `Application` con adaptadores `CorreoSmtpAdapter` (compatible con Mailpit) y `SmsAdapter` (stub), dejando lista la abstracción reutilizable para `HU-31.1`.
- **Persistencia, CLI y API en S6:** nueva migración EF Core sobre `ComunicacionesDbContext` (schema `s6_comunicaciones`), instalación/inicialización de tablas Hangfire en `--migrar` y endpoints modulares bajo `/api/v1/notificaciones/...` en `Api/Endpoints/`.
- **Contratos y catálogos:** actualización de `contracts/openapi.yaml` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv`.

## Capabilities

### New Capabilities
- `notificaciones`: Configuración de canales y anticipación de recordatorios por programa, envío automático e idempotente de notificaciones por hitos y envíos masivos en segundo plano, trazabilidad de envíos y recordatorios diarios antes de vencimientos (RF-29 y RF-30: HU-29.1, HU-29.2, HU-30.1).

### Modified Capabilities
<!-- Ninguna capacidad existente en openspec/specs/ sufre cambios en sus requisitos. -->

## Impact

- **Servicios afectados:** exclusivamente `services/Ascenso.S6.ComunicacionesReporteria/` (`Domain`, `Application`, `Infrastructure`, `Api` y sus proyectos `UnitTests`, `IntegrationTests` y `ArchitectureTests`).
- **Sin cambios en otros servicios ni bloques compartidos:** NO se modifican `S1`, `S2`, `S3`, `S4`, `S5`, `building-blocks/Ascenso.Contracts`, `building-blocks/Ascenso.SharedKernel` ni `Directory.Packages.props`.
- **Persistencia:** nueva migración EF Core en `ComunicacionesDbContext` (schema `s6_comunicaciones`) y esquema/tablas de almacenamiento de Hangfire inicializadas en el arranque `--migrar`.
- **Contratos y documentación:** actualización de `contracts/openapi.yaml` (rutas `/api/v1/notificaciones/...`) y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv` (puertos `ICanalNotificacion`, `IConsultaVencimientosRecordatorios` y repositorios/cola de notificaciones).
