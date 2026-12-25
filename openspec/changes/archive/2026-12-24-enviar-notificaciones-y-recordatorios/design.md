# Design

## Context

`Ascenso.S6.ComunicacionesReporteria` ya cuenta con `ComunicacionesDbContext` (PostgreSQL, schema `s6_comunicaciones`, con `OutboxMessages`, `InboxMessages` y `RegistrosDecision`), cinco consumidores RabbitMQ construidos directamente sobre `RabbitMQ.Client` 7.1.2 que comparten `LectorEventoIntegracion`, workers en memoria basados en `Channel<T>`, `IRelojNegocio` (`RelojSistemaCaracas` en `UTC-4`), y endpoints Minimal API bajo `/api/v1/...` autenticados mediante `ComunicacionesHttpHelpers.ConActorAsync`. En `Directory.Packages.props` ya están fijados `Hangfire.Core` `1.8.25`, `Hangfire.AspNetCore` `1.8.25` y `Hangfire.PostgreSql` `1.21.1`, y en `deploy/docker-compose.yml` ya existe el contenedor `mailpit` (`1025` SMTP / `8025` UI). No está declarado `MailKit` en `Directory.Packages.props`.

Este diseño cubre RF-29 (`HU-29.1`, `HU-29.2`) y RF-30 (`HU-30.1`) exclusivamente dentro de `services/Ascenso.S6.ComunicacionesReporteria/`, sin modificar `S1–S5`, `Ascenso.Contracts`, `Ascenso.SharedKernel` ni `Directory.Packages.props`.

## Goals / Non-Goals

**Goals:**
- Modelar en `S6.Domain` los agregados `ConfiguracionNotificacionPrograma` y `RegistroEnvio` (ambos heredando `RaizDeAgregado<Guid>` con `Version: int` explícita según `ADR-25`) y el servicio de dominio de plantillas sin PII socioeconómica ni justificaciones internas prohibidas (`R26`, `R20`).
- Consumir de forma idempotente (RabbitMQ + `LectorEventoIntegracion` + `InboxMessages` en PostgreSQL) los 16 eventos v1 ya existentes en `Ascenso.Contracts`, manteniendo una proyección local mínima en `s6_comunicaciones` para resolver correos, teléfonos, destinatarios y pertenencia a programas.
- Implementar cola en segundo plano con throttling, reintentos con backoff y reanudación idempotente por destinatario para envíos masivos por ciclo (`HU-29.2`).
- Integrar Hangfire `1.8.25` + `Hangfire.PostgreSql` con `IRelojNegocio` (`UTC-4`) para ejecutar el job diario de recordatorios (`HU-30.1`), consultando vencimientos activos a través de un puerto dedicado en S6 (`IConsultaVencimientosRecordatorios`).
- Definir `ICanalNotificacion` con `CorreoSmtpAdapter` (usando `System.Net.Mail.SmtpClient`, compatible con Mailpit y sin agregar paquetes a `Directory.Packages.props`) y `SmsAdapter` stub, listo para reutilización futura en `HU-31.1`.
- Exponer endpoints modulares en `Api/Endpoints/NotificacionesEndpoints.cs` bajo `/api/v1/notificaciones/...` y actualizar `contracts/openapi.yaml` y `CATALOGO_PUERTOS_ADAPTADORES.csv`.

**Non-Goals:**
- Modificar `S1`, `S2`, `S3`, `S4`, `S5`, `Ascenso.Contracts`, `Ascenso.SharedKernel` o `Directory.Packages.props`.
- Implementar avisos al comité (`HU-31.1` / `RF-31`), aunque se deja lista la abstracción `ICanalNotificacion` y `RegistroEnvio` para reutilizarla.
- Implementar envío de OTP (responsabilidad exclusiva de S1 según `ADR-20`).
- Integrar un proveedor productivo de SMS/SMTP real (queda en adaptador stub / SMTP configurable contra Mailpit).
- Implementar notificaciones push en tiempo real con SignalR (no requerido en HU-29.1/29.2/30.1).

## Decisions

### D1. Agregados y servicios de dominio en `S6.Domain` (DDD v3.3, ADR-25)

1. **`ConfiguracionNotificacionPrograma : RaizDeAgregado<Guid>`**
   - **Desviación explícita respecto a `DDD_v3.3.md` (§6.1 / §8):** en el DDD original el VO `ConfigComunicacion` reside dentro de `Programa` en `S2`. Dado el alcance de este incremento (sin tocar `S2` ni `Ascenso.Contracts`), `ConfiguracionNotificacionPrograma` se modela como raíz de agregado propia en `S6` indexada de forma única por `ProgramaId`, preservando el aislamiento de schemas (`s6_comunicaciones`) y el contrato funcional de `HU-29.1` y `HU-30.1`. Cuando `S2` incorpore eventos de configuración de programa, podrá sincronizarse sin romper S6.
   - **Estado e invariantes:**
     - `ProgramaId: Guid` (único), `CanalesAdicionales: IReadOnlyCollection<CanalNotificacionTipo>` (por ejemplo `SMS`; `CORREO` es implícito e irremovible), `DiasAnticipacionRecordatorio: IReadOnlyList<int>` (ordenados descendentemente, sin duplicados).
     - `IntentarDesactivarCorreo()` / validación en `ActualizarCanales(bool incluirCorreo, IEnumerable<CanalNotificacionTipo> adicionales)`: si `incluirCorreo == false`, lanza `ExcepcionDeDominio` con mensaje literal `"El correo electrónico es el canal mínimo y no se puede desactivar."` (`HU-29.1 FA-1`).
     - `ActualizarDiasAnticipacion(IEnumerable<int> dias)`: rechaza colección vacía o cualquier valor `<= 0` con mensaje literal `"Indica cuántos días antes del vencimiento se envía el recordatorio."` (`HU-30.1 FA-1`).
     - Toda mutación invoca `IncrementarVersion()` (`ADR-25`) y se persiste mediante `IUnidadTrabajoComunicaciones` con control de concurrencia optimista (sin grabar `RegistroDecision` vía `UnidadAtomicaDecisiones`, ya que `Ascenso.SharedKernel.Trazabilidad.TipoDecision` no incluye un tipo para configuración de notificaciones y este PR no modifica `Ascenso.SharedKernel`).

2. **`RegistroEnvio : RaizDeAgregado<Guid>`**
   - Alineado con `DDD_v3.3.md` (§6.1, §14) extendido con `SujetoId` (clave de entidad afectada: `PostulacionId`, `OfertaId`, `BecaId`, `CicloId`, `SuspensionId`, `ReporteId`, `PlazoId`) y `LoteId: Guid?` (para rastreo de envíos masivos `HU-29.2`).
   - **Clave de idempotencia única:** `(DestinatarioId, Hito, AnticipacionDias, SujetoId, Canal)` con índice único en `s6_comunicaciones.registros_envio`. Garantiza que ningún reproceso, disparo duplicado ni reanudación tras interrupción duplique una notificación o recordatorio (`HU-29.1 FA-6`, `HU-29.2 FA-3/FA-4`, `HU-30.1 FA-5`).
   - **Estados (`EstadoEnvio`):** `PENDIENTE`, `ENTREGADO`, `FALLIDO`.
   - **Métodos:** `CrearPendiente(...)`, `MarcarEntregado(DateTimeOffset enUtc)`, `MarcarFallido(string detalleError, DateTimeOffset enUtc)`, `PrepararReintento(DateTimeOffset enUtc)` (solo desde `FALLIDO`, incrementando `Intentos`). Cada transición invoca `IncrementarVersion()`.

3. **Servicio de dominio `GeneradorPlantillaNotificacion` (y `PoliticaPrivacidadNotificacion`)**
   - Construye asunto y cuerpo en español con lo ocurrido, la acción esperada (o `"No se requiere ninguna acción."` cuando aplique `HU-29.1 FA-3`) y fechas límite formateadas estrictamente en `UTC-4` con texto `"hasta las 23:59 (UTC-4) del dd/MM/yyyy"` (`R20`).
   - Para `OfertaEmitidaV1`: incluye enlace relativo/configurable `/ofertas/{ofertaId}` y fecha límite en `UTC-4` hasta las `23:59`.
   - Para `BecaSuspendidaV1`: incluye `Motivo` y `AccionRequerida` (`R26`, `HU-29.1 Escenario 11`).
   - Para `RenovacionAprobadaV1`, `RenovacionRechazadaV1`, `ConsecuenciaPermanenciaAplicadaV1`, `BecaRevocadaV1` y demás hitos: nunca incluye justificaciones internas del coordinador ni PII socioeconómica (ingresos declarados, composición familiar, cédula).
   - **Autorización por programa (`PoliticaAccesoNotificaciones`):** valida en los casos de uso que el actor sea `COORDINADOR` asignado al `ProgramaId` (o rechaza con `403` y mensaje literal `"No tienes permiso para gestionar este programa."`, `HU-29.1 FA-4`, `HU-30.1 FA-3`).

4. **Registro en `ArchitectureTests`:** agregar `ConfiguracionNotificacionPrograma` y `RegistroEnvio` a `ArquitecturaComunicacionesTests` (`Todas_Las_Raices_De_S6_Heredan_RaizDeAgregado_Con_Version_Explicita`) y mantener `Domain` libre de dependencias de Hangfire, EF Core, RabbitMQ o `System.Net.Mail`.

### D2. Consumidor RabbitMQ con Inbox y proyección local de correlación (DDD-14, ADR-13)

Siguiendo el patrón vigente en `S6` (`RabbitMQ.Client` `7.1.2` + `LectorEventoIntegracion.cs` + `InboxMessages` en `ComunicacionesDbContext`), se implementa `ConsumidorNotificacionesRabbitMqWorker` suscrito a una cola dedicada `s6.notificaciones` sobre el exchange topic `ascenso.eventos` (`ConsumerName = "s6.notificaciones"`).

- **Motivo de proyección local mínima en `s6_comunicaciones`:** en `Ascenso.Contracts`, solo `UsuarioRegistradoV1` trae `Correo`/`Telefono`/`TipoUsuario`; eventos como `OfertaRechazadaV1`, `OfertaExpiradaV1`, `ReporteAcademicoRegistradoV1` y `ConsecuenciaPermanenciaAplicadaV1` no repiten `PostulanteId` o `ProgramaId`. Para respetar el aislamiento de schemas y no modificar `S1–S5` ni `Ascenso.Contracts`, el consumidor mantiene 3 tablas ligeras de correlación en `s6_comunicaciones`:
  - `notif_contactos_usuario` (`UsuarioId`, `Correo`, `Telefono`, `TipoUsuario`, `ActualizadoEnUtc`)
  - `notif_correlacion_referencias` (`TipoReferencia` [`OFERTA`|`BECA`|`POSTULACION`], `ReferenciaId`, `PostulanteId`, `ProgramaId`, `CicloId?`, `EstadoActual?`)
  - `notif_coordinadores_programa` (`ProgramaId`, `CoordinadorUsuarioId`) — alimentada al configurar notificaciones del programa o desde `DecisionRegistradaV1` con `ActorRol == "COORDINADOR"`.

#### Tabla de eventos de integración consumidos (todos existentes v1, sin cambios en `Ascenso.Contracts`)

| Evento (`Ascenso.Contracts.Eventos`) | Productor | Consumidores (en este cambio) | Versión | Acción en S6 (`s6.notificaciones`) |
|---|---|---|---|---|
| `UsuarioRegistradoV1` | S1 | S6 | v1 | Upsert contacto en `notif_contactos_usuario` + notificación de bienvenida. |
| `PostulacionRecibidaV1` | S3 | S6 | v1 | Correlación `POSTULACION` + notificación de recepción al postulante. |
| `OfertaEmitidaV1` | S4 | S6 | v1 | Correlación `OFERTA` + notificación con enlace `/ofertas/{ofertaId}` y fecha límite `23:59 (UTC-4)`. |
| `OfertaAceptadaV1` | S4 | S6 | v1 | Notificación de confirmación al postulante (sin acción requerida). |
| `OfertaRechazadaV1` | S4 | S6 | v1 | Resuelve `PostulanteId` por `OfertaId` y notifica rechazo registrado. |
| `OfertaExpiradaV1` | S4 | S6 | v1 | Resuelve `PostulanteId` por `OfertaId` y notifica expiración de oferta. |
| `BecaActivadaV1` | S4 | S6 | v1 | Correlación `BECA` (`Activa`) + notificación de beca activa al becario. |
| `BecaSuspendidaV1` | S4 | S6 | v1 | Actualiza correlación `BECA` + notificación al becario incluyendo `Motivo` y `AccionRequerida` (`R26`). |
| `RevisionSuspensionAlcanzadaV1` | S4 | S6 | v1 | Aviso interno idempotente al coordinador del programa (`HU-21.3` / `HU-27.2`). |
| `BecaRevocadaV1` | S4 | S6 | v1 | Actualiza correlación `BECA` (`Revocada`) + notificación al becario sin justificación interna. |
| `ReporteAcademicoRegistradoV1` | S5 | S6 | v1 | Resuelve `BecaId`; si `Tardio == true`, avisa al coordinador del programa (`HU-24.1`); marca cumplimiento local para recordatorios. |
| `ConsecuenciaPermanenciaAplicadaV1` | S4 | S6 | v1 | Resuelve `BecaId` y notifica consecuencia y `SiguientePaso` al becario sin justificación interna. |
| `RenovacionSolicitadaV1` | S4 | S6 | v1 | Aviso al coordinador del programa de nueva solicitud de renovación. |
| `RenovacionAprobadaV1` | S4 | S6 | v1 | Notificación al becario de renovación aprobada (sin justificación interna). |
| `RenovacionRechazadaV1` | S4 | S6 | v1 | Notificación al becario de renovación rechazada (sin justificación interna). |
| `DecisionRegistradaV1` | S1–S5 | S6 | v1 | Correlación auxiliar (p. ej. `COORDINADOR` por `ProgramaId`, pagos confirmados / hitos sin evento dedicado si aplica) sin exponer `Justificacion` al destinatario. |

- **Atomicidad Inbox:** cada mensaje guarda el registro en `InboxMessages (ConsumerName = "s6.notificaciones", EventId)` dentro de la misma transacción EF Core que crea los `RegistroEnvio` en estado `PENDIENTE` (o actualiza correlación) y luego encola el despacho asíncrono.

### D3. Cola en segundo plano, throttling y reintentos para envíos masivos (`HU-29.2`)

- **Desacoplamiento del camino transaccional:** al dispararse un envío individual o un envío masivo por ciclo (`POST /api/v1/notificaciones/envios-masivos` o evento de ciclo), el caso de uso crea los `RegistroEnvio` en estado `PENDIENTE` (en lotes paginados y saltando los ya existentes por clave única), encola el `LoteId` / `RegistroEnvioId` en `IColaDespachoNotificaciones` (`Channel<Guid>` acotado) y responde inmediatamente `202 Accepted` sin esperar la entrega SMTP/SMS (`HU-29.2 Escenarios 2 y 3`). Si el ciclo no tiene destinatarios, retorna sin crear envíos (`Escenario 6`).
- **Worker dedicado (`DespachadorNotificacionesWorker : BackgroundService`):**
  - **Throttling:** `SemaphoreSlim` / `PeriodicTimer` configurable por `NotificacionesOptions` (`MaxEnviosPorSegundo`, `TamanoLote`, `MaxReintentos`, `BackoffBaseSegundos`).
  - **Reintentos selectivos:** si un canal falla, el envío queda en `FALLIDO` con `DetalleError` y se programa reintento con backoff exponencial (y también puede reintentarse manualmente solo sobre `FALLIDO` vía endpoint). Nunca reenvía registros en estado `ENTREGADO` (`Escenario 4`).
  - **Reanudación tras interrupción (`Escenario 7`):** al iniciar el worker, consulta los `RegistroEnvio` en estado `PENDIENTE` en PostgreSQL por lotes paginados y continúa exactamente desde los pendientes.

### D4. Job diario de recordatorios con Hangfire `1.8.25` e `IRelojNegocio` (`HU-30.1`, ADR-14)

- **Almacenamiento e inicialización:** `Hangfire.Core` `1.8.25`, `Hangfire.AspNetCore` `1.8.25` y `Hangfire.PostgreSql` `1.21.1` (ya presentes en `Directory.Packages.props`). Siguiendo exactamente el patrón de `TareasProgramadasS4.cs` y los permisos de `deploy/postgres/init-schemas.sql` (donde el rol de ejecución no tiene permiso para crear tablas ni schemas adicionales), Hangfire almacena sus tablas en `ComunicacionesDbContext.Schema` (`s6_comunicaciones`) con `PrepareSchemaIfNecessary = false` en runtime. Las tablas de Hangfire se instalan únicamente dentro de `--migrar` invocando `PostgreSqlObjectsInstaller.Install(conexion, ComunicacionesDbContext.Schema)` con el rol de migración. En pruebas con SQLite/InMemory, el registro de Hangfire es desactivable vía configuración (`Hangfire:Habilitado = false`) para invocar el caso de uso `ProcesarRecordatoriosDiariosCommand` directamente con `IRelojNegocio` fijo.
- **Puerto dedicado de vencimientos (`IConsultaVencimientosRecordatorios`):**
  - Definido en `S6.Application/Puertos/PuertosNotificaciones.cs`.
  - Expone `ListarVencimientosActivosAsync(DateOnly fechaHoyUtc4, int maxAnticipacionDias, CancellationToken ct)` devolviendo `VencimientoRecordatorioDto(TipoPlazoRecordatorio TipoPlazo, Guid SujetoId, Guid DestinatarioId, Guid ProgramaId, string NombrePlazo, DateOnly FechaLimiteUtc4, string EstadoCaso, bool Cumplido)`.
  - **Adaptador por defecto en `S6.Infrastructure` (`ConsultaVencimientosLocalAdapter`):** lee únicamente de `s6_comunicaciones` (proyección local de plazos/cumplimientos actualizable por eventos como `ReporteAcademicoRegistradoV1` con sus tres orígenes `BECARIO`, `ENLACE_UNIVERSIDAD`, `API_UNIVERSIDAD`, sin tocar `S4` ni `S5` ni leer sus schemas). En pruebas unitarias e integración se inyecta un doble en memoria para validar todos los escenarios de `HU-30.1`.
- **Regla de filtrado y cálculo (`UTC-4`, `R20`, `C3`, `R30`):**
  - Usa `IRelojNegocio.AhoraUtc4` para obtener `hoyUtc4 = DateOnly.FromDateTime(...)`.
  - Excluye cualquier vencimiento con `Cumplido == true`, con `FechaLimiteUtc4 < hoyUtc4` (vencido tras las 23:59 UTC-4 del día límite), con `FechaLimiteUtc4 == hoyUtc4` (día de vencimiento en curso, anticipación 0) o con estado final (`RETIRADA`, `NO_ELEGIBLE`, `RECHAZADA`, `CONCLUIDA`, `REVOCADA`).
  - **Incluye explícitamente** becas en estado `INACTIVA` (`C3`, `R30`) tanto para reporte académico como para ventana de renovación.
  - Calcula `diasRestantes = FechaLimiteUtc4.DayNumber - hoyUtc4.DayNumber`. Si `diasRestantes` coincide con alguno de `DiasAnticipacionRecordatorio` de la configuración del programa, crea `RegistroEnvio` con `(DestinatarioId, Hito = "RECORDATORIO_" + TipoPlazo, AnticipacionDias = diasRestantes, SujetoId)` y lo despacha por todos los canales activos del programa.

### D5. Puertos y adaptadores de canal (`ICanalNotificacion`, ADR-20)

- **Puerto en `S6.Application`:** `ICanalNotificacion` con propiedad `CanalNotificacionTipo Canal` y método `Task<ResultadoEnvioCanal> EnviarAsync(MensajeNotificacion mensaje, CancellationToken ct)`. Reutilizable directamente por `HU-31.1`.
- **`CorreoSmtpAdapter` (`S6.Infrastructure`):** implementa `ICanalNotificacion` para `CanalNotificacionTipo.Correo` usando `System.Net.Mail.SmtpClient` (BCL .NET 10, cero dependencias nuevas en `Directory.Packages.props`), configurado vía sección `Notificaciones:Smtp` (`Host`, `Puerto`, `Remitente`, `Usuario`, `Contrasena`, `UsarSsl`), compatible de fábrica con Mailpit (`localhost:1025`, `UsarSsl = false`).
- **`SmsAdapter` (`S6.Infrastructure`):** adaptador stub para `CanalNotificacionTipo.Sms` que registra el envío simulado mediante `ILogger` y retorna éxito (o fallo simulado configurable en pruebas) hasta que la Fundación defina proveedor externo de SMS.

### D6. Endpoints HTTP y actualización de contratos

Se agrega `Api/Endpoints/NotificacionesEndpoints.cs` mapeado bajo `/api/v1/notificaciones`, usando `ComunicacionesHttpHelpers.ConActorAsync` y `ProblemDetails` RFC 9457:

| Método y Ruta | Rol / Autorización | Propósito |
|---|---|---|
| `GET /api/v1/notificaciones/programas/{programaId}/configuracion` | `COORDINADOR` del programa | Consulta canales activos (correo siempre activo + adicionales) y días de anticipación. |
| `PUT /api/v1/notificaciones/programas/{programaId}/configuracion/canales` | `COORDINADOR` del programa | Activa/desactiva canales adicionales (rechaza desactivar correo con `422`). Persiste vía `IUnidadTrabajoComunicaciones` (`ADR-25`). |
| `PUT /api/v1/notificaciones/programas/{programaId}/configuracion/recordatorios` | `COORDINADOR` del programa | Configura días enteros `> 0` de anticipación (rechaza `<= 0` con `422`). Persiste vía `IUnidadTrabajoComunicaciones` (`ADR-25`). |
| `POST /api/v1/notificaciones/envios-masivos` | `COORDINADOR` del programa | Encola envío masivo por ciclo en segundo plano (`202 Accepted`) con `LoteId` y cantidad encolada (`0` si sin destinatarios). |
| `POST /api/v1/notificaciones/envios-masivos/{loteId}/reintentar-fallidos` | `COORDINADOR` del programa | Reencola únicamente los envíos en estado `FALLIDO` del lote (`202 Accepted`). |
| `GET /api/v1/notificaciones/registros` | `COORDINADOR` del programa | Consulta trazabilidad de `RegistroEnvio` filtrable por `programaId`, `loteId`, `estado` y `hito`. |

- Se actualizan `contracts/openapi.yaml` (sección `paths` y `components/schemas` para las rutas anteriores, tag `S6`) y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv` (actualizando la fila de `ICanalNotificacion` y registrando `IConsultaVencimientosRecordatorios` e `IColaDespachoNotificaciones`).

## Risks / Trade-offs

- **Ubicación temporal de `ConfiguracionNotificacionPrograma` en S6 vs. `Programa.ConfigComunicacion` en S2:** mantiene cero impacto en `S2` y `Ascenso.Contracts` en este PR, a costa de requerir una futura sincronización si el coordinador gestiona la configuración desde la pantalla de `S2`.
- **Resolución de correos y referencias vía proyección local:** si un evento de `S4`/`S5` llega antes de `UsuarioRegistradoV1` o `BecaActivadaV1`, el envío no tendrá correo resuelto y quedará registrado como `FALLIDO` con detalle explícito para reintento posterior, evitando pérdida silenciosa.
- **Uso de `System.Net.Mail.SmtpClient`:** evita tocar `Directory.Packages.props` y funciona perfectamente contra Mailpit; si en producción se requiere SMTP avanzado (STARTTLS estricto/XOAUTH2), el adaptador detrás de `ICanalNotificacion` puede reemplazarse por `MailKit` sin tocar `Domain` ni `Application`.
- **Fuente de vencimientos en `IConsultaVencimientosRecordatorios`:** al no modificar `S4` ni `S5`, los vencimientos de documentos rechazados, ventanas de renovación y plazos de reporte dependen de eventos proyectados localmente en `s6_comunicaciones` hasta que los servicios productores publiquen eventos específicos de apertura/actualización de plazos.

## Migration Plan

1. Agregar migración EF Core `AgregarModuloNotificaciones` sobre `ComunicacionesDbContext` creando en schema `s6_comunicaciones` las tablas:
   - `configuraciones_notificacion_programa` (índice único en `programa_id`, token de concurrencia `version`)
   - `registros_envio` (índice único en `(destinatario_id, hito, anticipacion_dias, sujeto_id, canal)`, índices por `estado`, `lote_id` y `programa_id`, token de concurrencia `version`)
   - `notif_contactos_usuario`, `notif_correlacion_referencias`, `notif_coordinadores_programa`, `notif_vencimientos_proyeccion`
2. Extender el bloque `--migrar` de `Program.cs` para ejecutar `db.Database.MigrateAsync()` y luego instalar las tablas de Hangfire dentro de `ComunicacionesDbContext.Schema` (`s6_comunicaciones`) mediante `PostgreSqlObjectsInstaller.Install(conexion, ComunicacionesDbContext.Schema)` cuando la cadena de conexión sea PostgreSQL (en runtime Hangfire corre con `SchemaName = ComunicacionesDbContext.Schema` y `PrepareSchemaIfNecessary = false`, igual que `TareasProgramadasS4.cs`).
3. Rollback: revertir la migración EF Core a `20261126175459_InitialCreate` y, de ser necesario, eliminar las tablas de Hangfire creadas en `s6_comunicaciones`.

## Open Questions

Preguntas abiertas del **Anexo B** (`docs/requisitos/historias-de-usuario/anexo-b-preguntas-abiertas.md`) que permanecen sin definir por el cliente y no se fijan como regla definitiva en `spec.md`:

### Transversales
- **Anexo B #2:** ¿Qué puede ver y hacer cada rol exactamente (tabla completa de permisos de coordinador, evaluador, administrador financiero, Dirección y enlace de universidad)?
- **Anexo B #18c:** Cuando llega la fecha de revisión de una suspensión (`HU-21.3`), ¿también se avisa al becario además del coordinador?

### HU-29.1
- **Anexo B (HU-29.1 #1):** ¿Qué canales adicionales al correo se van a ofrecer para los hitos (SMS, push, mensajería)? *(En este incremento se implementa `SmsAdapter` stub como canal adicional demostrable detrás de `ICanalNotificacion`).*
- **Anexo B (HU-29.1 #2):** Al desactivarse un canal adicional, ¿se avisa a quienes lo tenían activo de que dejarán de recibir notificaciones por ese medio, o simplemente dejan de llegar?
- **Anexo B (HU-29.1 #3):** ¿Quién además del coordinador del programa puede configurar los canales de notificación (por ejemplo, Dirección en programas sin coordinador asignado)?
- **Anexo B (HU-29.1 #4):** ¿Un envío fallido se reintenta automáticamente, y con qué política, o queda para resolución manual de soporte?
- **Anexo B (HU-29.1 #5):** ¿Puede el postulante o becario elegir por qué canales adicionales quiere recibir las notificaciones, o la elección es exclusivamente del programa?
- **Anexo B (HU-29.1 #6):** ¿Hace falta un criterio de aceptación propio para el contenido mínimo necesario del mensaje (ausencia de ingreso declarado y composición familiar) o se verifica solo en pruebas de confidencialidad?
- **Anexo B (HU-29.1 #7):** ¿Por qué canal recibe un usuario interno los avisos automáticos del módulo (correo de trabajo, aviso dentro de la plataforma o ambos)?

### HU-29.2
- **Anexo B (HU-29.2 #1):** ¿Qué tiempo de respuesta se considera aceptable para el resto de la plataforma mientras corre un envío masivo?
- **Anexo B (HU-29.2 #2):** ¿Cuántos reintentos y con qué espaciado se hacen sobre un envío fallido antes de darlo por definitivamente no entregado, y quién ve esa lista?
- **Anexo B (HU-29.2 #3):** ¿Hay un volumen máximo de destinatarios por ciclo que la Fundación espere manejar?

### HU-30.1
- **Anexo B (HU-30.1 #1):** ¿La anticipación configurada es un valor único por programa para los tres tipos de plazo (documentos, renovación, reporte académico), o cada tipo puede tener la suya? *(En este incremento se modela una lista única por programa, extensible por tipo si el cliente lo pide).*
- **Anexo B (HU-30.1 #2):** ¿Existe una fecha límite de carga de los documentos obligatorios distinta del cierre de la convocatoria (`RF-02`), o el recordatorio de documentos aplica solo a la fecha de reposición de un documento rechazado (`RF-03`)?
- **Anexo B (HU-30.1 #3):** ¿A qué hora del día (`UTC-4`) se envía el recordatorio dentro de su momento de anticipación? *(Se deja configurable mediante expresión cron en Hangfire, por defecto `08:00 UTC-4`).*
- **Anexo B (HU-30.1 #4):** ¿Quién además del coordinador del programa puede configurar la anticipación de los recordatorios (por ejemplo, Dirección en programas sin coordinador asignado)?
- **Anexo B (HU-30.1 #5):** ¿Debe recibir recordatorio quien tiene el plazo pendiente pero su beca está *Suspendida* (incluida la pausa de `RF-27`)?
