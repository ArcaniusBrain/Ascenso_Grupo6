# Design

## Context

S4 (`services/Ascenso.S4.Becas`) ya tiene los cuatro proyectos, la migración `InitialCreate` en `Infrastructure/Persistencia/Migrations/`, las tablas de Outbox/Inbox y `registro_decisiones` append-only (RF-35) en el schema `s4_becas`, y la ruta `GET /api/v1/becas/historial` (RF-18). El agregado `Beca` (`Domain/Becas/Beca.cs`) es el **esqueleto compartido** que dejó Leonel: propiedades base, `TramoBeca`, `EstadoBeca` con los siete estados y `Version` explícita. No tiene métodos de transición.

Restricciones que condicionan el diseño:
- **Sin desembolsos.** La entidad `Desembolso` (RF-19/RF-20) todavía no existe. Se acordó (decisión del usuario en la propuesta) exponer la regla en `Beca` y dejar los estados *Aplazado*/*Programado* del desembolso a RF-19.
- **Sin despachador de Outbox.** S4 no registra `AddOutboxRabbitMqDispatcher`: los mensajes quedarían en la tabla sin publicarse.
- **Sin Hangfire.** Ningún servicio configura Hangfire todavía, aunque la lámina obligatoria lo exige para las tareas programadas.
- **S6 no envía correos todavía.** El envío pertenece a RF-29 (Daniel). S4 solo produce los eventos.
- **Enrutamiento.** El Gateway YARP (`s4-becas`, `/api/v1/becas/{**catch-all}`) y el BFF (`/api/v1/becas` → S4) ya enrutan cualquier ruta nueva bajo ese prefijo.

## Goals / Non-Goals

**Goals:**
- Transiciones *Activa* → *Suspendida* y *Suspendida* → *Activa* en el dominio, con la entidad `Suspension` (`DDD_v3.3 §11b`), dentro de una máquina de estados explícita (ADR-08).
- `RegistroDecision` `SUSPENSION`/`REANUDACION` y eventos de integración en la misma transacción que la beca (ADR-12, ADR-13, D-6).
- Proceso programado idempotente para el aviso de fecha de revisión (HU-21.3).
- Regla de dominio de "desembolso permitido" lista para que la consuma RF-19/RF-20.

**Non-Goals:**
- Crear la entidad `Desembolso`, el calendario de pagos o la confirmación con OTP (RF-19/RF-20, Leonel).
- La pausa voluntaria y la reactivación tras pausa (RF-27, `SolicitarPausa`/`ReactivarTrasPausa`). Este cambio solo **reconoce** una suspensión de tipo `PAUSA` para negar "Reanudar".
- La revocación (RF-22) y la salida de *Inactiva* (Anexo B HU-21.2 #3).
- El envío real de correos y la resolución de quién es el coordinador de un programa en S6 (RF-29, HU-29.1).
- Pantallas del frontend.

## Decisions

### 1. Entidad `Suspension` dentro del agregado `Beca` (DDD §11b, ADR-08, ADR-16/25)

`Suspension : Entidad<Guid>` con `Tipo (TipoSuspension: Suspension | Pausa)`, `Motivo (Justificacion)`, `AccionRequerida (string)`, `FechaRevision (DateOnly?, nula = indefinida)`, `InicioUtc`, `FinUtc (nulo mientras está vigente)` y `AvisoRevisionEnviadoUtc (DateTimeOffset?)`. `Beca` mantiene `_suspensiones` (1:N) y expone `SuspensionVigente` (la que tiene `FinUtc` nulo).

Métodos nuevos de `Beca`. Las reglas viven aquí y los handlers no deciden nada:
- `Suspender(string? motivo, string? accionRequerida, DateOnly? fechaRevision, bool indefinida, DateTimeOffset ahoraUtc)`:
  - Exige `Estado == Activa`.
  - Valida el motivo con el mensaje literal "Debes indicar el motivo de la suspensión.", la acción requerida, y que haya fecha o indefinida con "Indica una fecha de revisión o marca la suspensión como indefinida.".
  - Crea la `Suspension`, pasa la beca a `Suspendida`, incrementa `Version` y registra el evento de dominio `BecaSuspendida`.
- `Reanudar(string? justificacion, DateTimeOffset ahoraUtc)`:
  - Exige `Estado == Suspendida` y que la suspensión vigente sea de tipo `Suspension`, no `Pausa`.
  - Valida la justificación con "Debes justificar la reanudación.".
  - Cierra la suspensión (`FinUtc`), pasa la beca a `Activa`, incrementa `Version` y registra `BecaReanudada`. No modifica la suspensión cerrada, solo le asigna su fin: la historia queda completa.
- `DesembolsosEnPausa` / `ExigirDesembolsosNoPausados()`: lanza `ExcepcionDeDominio("La beca está suspendida. Sus desembolsos están en pausa.", "BECA_SUSPENDIDA")` cuando `Estado == Suspendida`. Es el punto de integración que usará RF-20: como el desembolso vive dentro de `Beca`, la confirmación simultánea (HU-21.1 E7) queda protegida por la `Version` del mismo agregado.
- `AccionesDisponibles()`: devuelve `Suspender`/`Reanudar` con su disponibilidad y el motivo de no disponibilidad (pausa → remitir a reactivación tras pausa; concluida → "no se reactiva"; ya suspendida → remitir a reanudar o revocar).
- `MarcarAvisoRevisionEnviado(DateTimeOffset ahoraUtc)`: exige `Suspendida`, una suspensión vigente con fecha de revisión, el día de revisión ya iniciado en UTC-4 y que el aviso no se haya enviado antes. No cambia el estado (HU-21.3 E2).

Las transiciones se controlan con una tabla de transiciones explícita (patrón State ligero) en `Domain/Becas/TransicionesBeca.cs`, que se alinea con `§15.2` y que RF-22/26/27 ampliarán. Se descartó **Stateless**: agrega una dependencia al dominio para solo dos transiciones, y la tabla cumple ADR-08 igual de bien.

**Alternativa descartada:** guardar motivo y fecha como columnas en `becas`. No conserva el historial de suspensiones (RF-28 la necesita) y no distingue la pausa.

### 2. Autorización: coordinador del programa (HU-37.1)

Se replica el patrón de S3 (`ActorActual` + `PoliticaAutorizacionCiclos`): un `ActorActual(UsuarioId, Rol, ProgramasAsignados, Cedula)` resuelto en el controlador desde los claims o las cabeceras `X-Actor-*` (fallback que ya usa `HistorialBecasController`), y `PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(actor, beca.ProgramaId)` en `Application`. La lista `ProgramasAsignados` llega en la cabecera `X-Actor-Programas` o en el claim `programas`, igual que en S3.

Para `GET /suspension`, el becario se autoriza comparando su cédula con `ReferenciaPersona.Cedula` del `PostulanteId` de la beca (misma técnica que `PoliticaAccesoHistorialBecas`). Así Lucía no ve los datos de Pedro (HU-21.1 E6).

### 3. Transacción: agregado + `RegistroDecision` + Outbox (ADR-12, ADR-13, D-6)

Los handlers `SuspenderBecaHandler` y `ReanudarBecaHandler` cargan la beca, autorizan, invocan el dominio y llaman a `UnidadAtomicaDecisiones.ConfirmarAsync(db, …, mensajesAdicionales)`:
- El `RegistroDecision` se crea con `RegistroDecision.Crear(SUSPENSION | REANUDACION, SujetoRef beca, ActorDecision.Usuario, ahora, motivo | justificación, "S4", correlationId, programaId, estadoAnterior, estadoNuevo, datosJson{fechaRevision, indefinida, accionRequerida})`.
- `DecisionRegistrada.v1` lo agrega la propia unidad atómica.
- El mensaje adicional es `BecaSuspendida.v1` al suspender y `BecaActivada.v1` al reanudar.

Una sola transacción toca un solo agregado (`Beca`).

**Concurrencia (HU-21.2 E6, HU-21.1 E7):** `DbUpdateConcurrencyException` → `409` con "La beca ya no está suspendida." al reanudar. Si la segunda petición llega después del commit, el dominio lanza `BECA_NO_SUSPENDIDA` con el mismo `409`.

### 4. Eventos de integración (`Ascenso.Contracts`, revisión de todo el equipo)

| Evento | Productor | Consumidores | Versión | Cambio |
|---|---|---|---|---|
| `BecaSuspendida.v1` | S4 | S3, S6 | 1 (compatible) | + `string? Motivo`, `string? AccionRequerida` opcionales al final del record. S6 arma el correo con el motivo (cliente lo confirma) y la marca de indefinida (`FechaRevision == null`). |
| `BecaActivada.v1` | S4 | S3, S6 | 1 (sin cambios) | Se publica también al reanudar, con el `CodigoPeriodo` del último tramo. Las proyecciones informativas vuelven a *Activa*. |
| `RevisionSuspensionAlcanzada.v1` | S4 | S6 | 1 (nuevo) | `BecaId`, `PostulanteId`, `ProgramaId`, `SuspensionId`, `Motivo`, `DateOnly FechaRevision`. S6 resuelve el coordinador del programa y envía el aviso (RF-29). |
| `DecisionRegistrada.v1` | S4 | S6 | 1 (sin cambios) | Alimenta la trazabilidad y la línea de tiempo (HU-28.1). |

**Alternativa descartada** para la reanudación: crear `BecaReanudada.v1`. Ningún consumidor necesita distinguir "activada" de "reanudada", y `DecisionRegistrada.v1` (tipo `REANUDACION`) ya da el detalle a S6.

Se actualizan `contracts/EVENTOS_E_INTERFACES.md` (tabla de publicaciones) y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`. La prueba `building-blocks/tests/.../ContractsTests.cs` cubre la compatibilidad, porque los campos nuevos son opcionales.

### 5. Proceso programado del aviso de revisión (HU-21.3, lámina: Hangfire)

- **Configuración.** Hangfire se configura en S4 con `Hangfire.PostgreSql` sobre el **mismo schema `s4_becas`** (`SchemaName = "s4_becas"`, con las tablas propias de Hangfire). Así se respeta "un schema y un usuario por servicio" sin tocar `deploy/postgres/init-schemas.sql`. Se descartó un schema aparte `s4_hangfire`, que exigiría un rol y permisos nuevos.
- **Creación de las tablas de Hangfire.** El rol de ejecución `s4_becas_app` solo tiene `USAGE` y DML sobre `s4_becas`, así que no puede crear tablas. Por eso Hangfire arranca con `PrepareSchemaIfNecessary = false` y sus tablas las crea `--migrar` (rol `s4_becas_migrator`) con `PostgreSqlObjectsInstaller.Install`. Los privilegios por defecto del schema dan al rol de ejecución acceso DML a esas tablas.
- **Dependencia transitiva.** `Hangfire.Core` arrastra `Newtonsoft.Json` 11.0.1, con una vulnerabilidad alta (GHSA-5crp-9r3c-p9vr) que `NuGetAudit` trata como error. Se fija `Newtonsoft.Json` 13.0.4 como referencia directa de `Infrastructure`.
- **Activación.** El servidor de Hangfire y la tarea recurrente solo se registran con `Hangfire:Habilitado=true` **y** una cadena `ConnectionStrings:BecasDb`. Sin ella (pruebas con SQLite), S4 arranca sin Hangfire.
- **Tarea recurrente.** `VigilarRevisionesSuspensionJob` corre **cada hora** (cron configurable `Hangfire:CronRevisionSuspensiones`). En cada corrida:
  1. Consulta los ids de las becas `Suspendida` cuya suspensión vigente es de tipo `Suspension`, tiene `FechaRevision <= HoyCaracas` y no tiene `AvisoRevisionEnviadoUtc`.
  2. Por cada beca, en su propia transacción: carga, `MarcarAvisoRevisionEnviado(ahora)`, agrega `RevisionSuspensionAlcanzada.v1` al Outbox y guarda.
- **Idempotencia.** La marca en la suspensión y el `Version` impiden un segundo aviso aunque dos ejecuciones se crucen (`409` → se ignora). Si el envío falla, el mensaje sigue en el Outbox y se reintenta. S6 deduplica por `eventId` (Inbox).
- **Sin `RegistroDecision`.** El aviso no es una decisión ni cambia el estado (HU-21.3 E2).
- **Tiempo.** La lógica de "día alcanzado" usa `IRelojNegocio` y `RelojSistemaCaracas.InicioDeDiaCaracas(fecha)` en el dominio, no `FechaLimite.Vencida`, que solo es verdadera al **terminar** el día. Así el aviso nunca sale antes de las 00:00 UTC-4 del día de revisión (HU-21.3 E5).
- **Pruebas.** El job es una clase con dependencias inyectadas que se prueba invocándola directamente con un reloj falso. En la configuración de pruebas, Hangfire no arranca su servidor.

### 6. Persistencia y migración

- Tabla `s4_becas.suspensiones_beca`: `id`, `beca_id` (FK con cascada), `tipo`, `motivo`, `accion_requerida`, `fecha_revision` (`date` nullable), `inicio_utc`, `fin_utc`, `aviso_revision_enviado_utc`.
- Índice parcial `(fecha_revision) WHERE fin_utc IS NULL AND aviso_revision_enviado_utc IS NULL` para la consulta del job.
- `Beca.Suspensiones` se mapea con acceso por campo, igual que `Tramos`.
- Migración `AgregarSuspensionesBeca` generada con `dotnet ef migrations add`.

### 7. API pública (`contracts/openapi.yaml`)

| Ruta | Actor | Respuestas |
|---|---|---|
| `POST /api/v1/becas/{becaId}/suspender` · `SuspensionRequest{motivo, accionRequerida, fechaRevision?, indefinida}` | Coordinador del programa | 200 `OperacionConfirmada`, 400/422 validación, 403, 404, 409 |
| `POST /api/v1/becas/{becaId}/reanudar` · `ReanudacionRequest{justificacion}` | Coordinador del programa | 200, 400/422, 403, 404, 409 |
| `GET /api/v1/becas/{becaId}/acciones` | Coordinador del programa | 200 `AccionesBecaResponse[{accion, disponible, motivoNoDisponible?}]`; a quien no coordina el programa le devuelve 403, con lo que no se le ofrece ninguna acción |
| `GET /api/v1/becas/{becaId}/suspension` | Becario dueño o coordinador del programa | 200 `SuspensionVigenteResponse{motivo, accionRequerida, fechaRevision?, indefinida, inicio}`; 404 si no hay suspensión vigente |

Los errores usan `application/problem+json` (RFC 9457) con el `detail` igual al mensaje literal de la HU. Se agrega además el registro `AddOutboxRabbitMqDispatcher<BecaDbContext>(configuration, "s4-becas")` en `AddS4Infrastructure`.

## Risks / Trade-offs

- [El aviso al becario depende de RF-29 (S6, Daniel)] → S4 publica `BecaSuspendida.v1` con motivo y acción. Las pruebas de este cambio verifican el contenido del evento en el Outbox y que solo nombre al becario afectado; el correo de punta a punta se verifica cuando S6 consuma el evento.
- [Los escenarios de desembolso (HU-21.1 E3/E7, HU-21.2 E7) no son de punta a punta sin RF-19/20] → se prueban con la regla de dominio `ExigirDesembolsosNoPausados` y con el conflicto de `Version`. Queda anotado en `INTEGRACION_EQUIPO.md` para que Leonel llame la regla y aplique *Aplazado*/*Programado* (`§15.4`).
- [Cambio de `Ascenso.Contracts` compartido] → solo propiedades opcionales y un evento nuevo. El PR se marca para revisión de todo el equipo.
- [Primera configuración de Hangfire en el repositorio] → queda aislada en `Infrastructure` de S4, con su almacenamiento en el schema propio. El servidor de Hangfire se puede desactivar por configuración (`Hangfire:Habilitado`) en pruebas y migraciones.
- [Fusión con el trabajo de Leonel sobre `Beca.cs`] → solo se agregan miembros, una colección y un parámetro opcional final `suspensiones` en el constructor, compatible con las llamadas existentes de RF-18. `EstadoBeca` no cambia.

## Migration Plan

1. Aplicar la migración `AgregarSuspensionesBeca` con `deploy/migrar-bd.(ps1|sh)` (S4 `--migrar`).
2. El mismo `--migrar` crea o actualiza las tablas de Hangfire en `s4_becas`. Al arrancar S4 con `Hangfire:Habilitado=true`, se registra la tarea recurrente `s4-revision-suspensiones`.
3. **Rollback:** revertir a `InitialCreate` (`dotnet ef database update InitialCreate`) elimina `suspensiones_beca`. Las tablas de Hangfire se pueden borrar sin afectar al dominio. Los consumidores ignoran los campos opcionales nuevos.

## Open Questions

Preguntas del Anexo B que **no** se especifican; se implementa la conducta mínima indicada:
- **HU-21.1 #1:** ¿se rechaza una fecha de revisión anterior a hoy? No se valida; se acepta cualquier fecha.
- **HU-21.1 #2 y HU-21.3 #1:** ¿el aviso de la fecha de revisión llega también al becario? Solo se avisa al coordinador. El evento lleva `PostulanteId`, de modo que S6 podría ampliarlo sin tocar S4.
- **HU-21.1 #3:** ¿la dirección puede suspender becas de programas que no coordina? No; solo el coordinador del programa.
- **HU-21.2 #1:** ¿la fecha de revisión funciona como bloqueo mínimo? No hay bloqueo. HU-21.3 E4 ya describe una reanudación anterior a la fecha.
- **HU-21.2 #2:** límite de suspensiones sucesivas. No hay límite.
- **HU-21.2 #3:** reactivación desde *Inactiva*. Fuera de alcance.
- **HU-21.2 #4:** desembolsos vencidos durante una pausa. Pertenece a RF-27.
- **HU-21.3 #2:** hora del envío dentro del día. Hay una corrida cada hora, así que el aviso sale en la primera hora del día de revisión (UTC-4).
- **HU-21.3 #3:** reiteración del aviso o recordatorio previo. Se envía una sola vez.
- **HU-21.3 #4:** nueva fecha de revisión tras el aviso. No se admite: una beca *Suspendida* no se vuelve a suspender.

Textos de interfaz que la HU no fija (propuestos, a confirmar en la revisión del PR):
- **Acción requerida vacía:** "Indica lo que el becario debe resolver para reanudar." La HU exige registrar la acción requerida, pero no define el mensaje.
- **Remisión por pausa:** "Esta beca está en pausa. Usa la reactivación tras pausa."
- **Beca concluida:** "Una beca concluida no se reactiva."
- **Beca ya suspendida:** "La beca ya está suspendida. Puedes reanudarla o revocarla."
- **Suspender una beca que no está activa:** "Solo se puede suspender una beca activa."
- **Reanudar una beca revocada:** "Una beca revocada no se reactiva."
- **Reanudar una beca que no está suspendida:** "La beca ya no está suspendida." si está *Activa* (es el mensaje que ve el segundo coordinador en HU-21.2 E6) y "La beca no está suspendida." en los demás estados.
- **Acceso denegado:** "Solo el coordinador del programa de esta beca puede gestionarla." y, en la consulta de la suspensión, "No tienes permiso para consultar esta beca."
- **Sin suspensión vigente:** "La beca no tiene una suspensión vigente."
- **Conflicto de versión al suspender:** "La beca fue modificada por otro usuario. Recarga e intenta nuevamente."

Todos están centralizados en `MensajesBeca`, `PoliticaAutorizacionGestionBeca` y `ExcepcionConflictoConcurrencia` para cambiarlos en un solo lugar.
