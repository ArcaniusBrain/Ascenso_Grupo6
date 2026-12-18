# Design

## Context

Ver `proposal.md` (Why) para la motivación. Estado actual de S4 que condiciona el diseño:

- **Agregado `Beca`** (`Domain/Agregados/Beca.cs`, compartido con Leonel): ya tiene la entidad `Suspension` con `TipoSuspension { Suspension, Pausa }`, `FechaRevision`, `InicioUtc`/`FinUtc` y `AvisoRevisionEnviadoUtc`; la tabla `TransicionesBeca` ya incluye `Activa → Suspendida`, `Suspendida → Activa` y `Suspendida → Inactiva`; `Reanudar` ya rechaza la pausa con `MensajesBeca.BecaEnPausa` (HU-21.2 FA-2); y `ExigirEstadoParaEjecutarPago` ya bloquea registrar o confirmar pagos de una beca *Suspendida* o *Inactiva*.
- **Desembolsos dentro de `Beca`** (RF-19/RF-20): `Suspender` pasa a `Aplazado` los `Programado` con fecha dentro de la suspensión y `Reanudar` los devuelve todos a `Programado` (R12, DDD-09). `Revocar` los cancela.
- **Trazabilidad:** `IUnidadTrabajoBecas.ConfirmarDecisionAsync` confirma beca + `RegistroDecision` + Outbox en una transacción (ADR-12, D-6). `TipoDecision` ya tiene `PAUSA`, `REACTIVACION` e `INACTIVACION`.
- **Procesos programados:** `TareasProgramadasS4` registra con Hangfire `VigilarRevisionesSuspensionJob` (HU-21.3) y la expiración de ofertas.
- **Mensajería entrante:** `ConsumidorEventosBecaRabbitMqWorker` (cola `s4.beneficios-persona`) y `ProcesadorEventosBeneficios` reflejan `BecaRevocada.v1` en `BeneficiosPersona` con Inbox en la misma transacción. El comentario del worker ya anticipa `BecaInactivada.v1`.
- **Datos del programa en S4:** `s4_becas.referencia_programas` se siembra hoy a mano; no hay consumidor de eventos de `Programa` de S2. `DuracionMaxPausaMeses` vive en `CondicionesPermanencia` de S2 (`int >= 0`, `0` = no permite pausas, **C17**).
- **Contratos:** `BecaInactivadaV1(BecaId, PostulanteId, ProgramaId, Motivo)` ya existe en `EventosBecasV1.cs` sin productor; S3 ya lo consume. `RevisionSuspensionAlcanzadaV1` no indica el tipo de suspensión. `CondicionesPermanenciaConfiguradasV1` existe solo en la rama `origin/feat/evaluar-cumplimiento-permanencia` (RF-25), aún no fusionada.
- **API:** `contracts/openapi.yaml` tiene un esqueleto `POST /api/v1/becas/{becaId}/pausas` con `JustificarCommand` heredado de v1.3, sin implementación.

## Goals / Non-Goals

**Goals:**
- Métodos de dominio `SolicitarPausa`, `AprobarPausa`, `RechazarPausa`, `ReactivarTrasPausa` y `VencerPausa` (DDD_v3.3 §11b, §15.2, §15.12, §16.2) sin agregar transiciones a la tabla ni duplicar `Suspension`.
- Validar la duración contra la máxima del programa con una proyección local alimentada por evento (ADR-05, ADR-13), sin llamada síncrona.
- Aviso de vencimiento y paso a *Inactiva* con un proceso programado idempotente (Hangfire).
- Dejar la conducta de los desembolsos vencidos durante la pausa **reversible** hasta que el cliente responda el Anexo B #12.

**Non-Goals:**
- La salida de *Inactiva* hacia *Activa* o *Concluida* (`Beca.SalirDeInactiva`, C3, R28): la HU-27.2 la excluye y pertenece a HU-26.2.
- Reactivar becas *Suspendida* por un motivo distinto a "Pausa" (Anexo B HU-27.2, pregunta 2).
- El envío real de correos y avisos (RF-29, HU-29.1, Daniel) y la línea de tiempo (RF-28). Las proyecciones de lectura de S6 se quedan en MongoDB (decisión del usuario del 17-dic-2026, ADR-07); este cambio no las toca: S6 solo consume los eventos de la decisión 6.
- Consultar o proyectar en S4 la información académica de S5.
- Actualizar en `referencia_programas` las otras condiciones de permanencia (promedio, horas, reportes) que trae el evento de S2: son de RF-15 (Leonel).
- Pantallas del frontend (se planifican con el diseño de Figma en el cambio de frontend de S4).

## Decisions

### 1. Entidad `SolicitudPausa` dentro de `Beca`; la pausa aprobada reutiliza `Suspension` (DDD §11b, §15.12)

`SolicitudPausa : Entidad<Guid>` con `Motivo (MotivoPausa: LicenciaMedica | RetiroTemporal)`, `DuracionMeses (int)`, `Explicacion (string)`, `Estado (EstadoSolicitudPausa: Pendiente | Aprobada | Rechazada)`, `SolicitadaUtc`, `SolicitanteUsuarioId`, `ResueltaUtc?`, `ResueltaPorUsuarioId?`, `JustificacionResolucion (Justificacion?)` y `SuspensionId?` (la pausa creada al aprobar). `Beca` mantiene `_solicitudesPausa` (1:N, tabla `s4_becas.solicitudes_pausa_beca`). Una solicitud resuelta no se modifica (append-only en la práctica; la historia la da `RegistroDecision`).

Métodos de `Beca` (las reglas viven aquí; los handlers no deciden):
- `SolicitarPausa(MotivoPausa? motivo, int duracionMeses, string? explicacion, int? duracionMaxPausaMeses, Guid solicitanteId, DateTimeOffset ahoraUtc)`: en este orden, exige motivo ("Selecciona el motivo de la pausa."), `Estado == Activa` ("Solo puedes pedir una pausa con una beca activa."), duración `<= duracionMaxPausaMeses` ("La pausa no puede superar la duración máxima del programa ({N} meses)."), crea la solicitud *Pendiente*, incrementa `Version` y registra `PausaSolicitada`. El orden reproduce HU-27.1 paso 4 y deja comprobar cada FA por separado.
- `AprobarPausa(Guid solicitudId, string? justificacion, DateTimeOffset ahoraUtc)`: exige solicitud *Pendiente*, justificación ("Justifica la decisión sobre la pausa.") y `Estado == Activa` (FA-6: si no, `ExcepcionDeDominio` y no cambia nada, ni la solicitud). Crea `Suspension(Tipo = Pausa, Motivo = "Pausa", AccionRequerida = "", FechaRevision = FechaVencimiento)`, pasa a `Suspendida` con `CambiarEstado`, aplica la regla de desembolsos de la decisión 3, marca la solicitud *Aprobada*, incrementa `Version` y registra `BecaSuspendida`.
- `RechazarPausa(Guid solicitudId, string? justificacion, DateTimeOffset ahoraUtc)`: exige *Pendiente* y justificación; marca *Rechazada*; la beca no cambia.
- `ReactivarTrasPausa(ResultadoVerificacionAcademica? resultado, string? justificacion, DateTimeOffset ahoraUtc)`: exige `Suspendida` con `SuspensionVigente.Tipo == Pausa`, `resultado` no nulo ("Debes verificar el estatus académico antes de reactivar.") y justificación. Con `Favorable` cierra la pausa, pasa a `Activa`, aplica la decisión 3, incrementa `Version` y registra `BecaReactivadaTrasPausa`. Con `NoFavorable` no cambia el estado y devuelve el resultado para que el handler lo registre (FA-2).
- `RequiereAvisoVencimientoPausa(ahoraUtc)` / `MarcarAvisoVencimientoPausaEnviado(ahoraUtc)`: análogo a HU-21.3 pero solo para `Tipo == Pausa`; reutiliza `AvisoRevisionEnviadoUtc` y `Suspension.RevisionAlcanzada`.
- `PausaVencida(ahoraUtc)` / `VencerPausa(ahoraUtc)`: vence cuando `ahoraUtc >= InicioDeDiaCaracas(FechaVencimiento + 1 día)`, es decir, terminado el día de vencimiento completo hasta las 23:59 UTC-4 (R20). Cierra la pausa, pasa a `Inactiva` (`Suspendida → Inactiva` ya está en la tabla), no toca los desembolsos (una beca *Inactiva* ya no puede pagar), incrementa `Version` y registra `BecaInactivada(Motivo = PausaVencida)`.
- `EvaluarReanudacion` no cambia (sigue remitiendo a la reactivación). `AccionesDisponibles` gana `ReactivarTrasPausa` para que la interfaz del coordinador lo ofrezca.

**Fecha de vencimiento:** `FechaVencimiento = HoyCaracas(aprobación).AddMonths(DuracionMeses)`. La HU no pide una fecha de inicio en la solicitud y la beca queda *Suspendida* al aprobar, así que la pausa empieza ese día. Con el ejemplo de la HU-27.2 E7 (3 meses que vencen el 01/03/2027) la aprobación fue el 01/12/2026. **Duración aprobada = duración solicitada:** la HU no da al coordinador un campo para cambiarla.

**Alternativa descartada:** un agregado `SolicitudPausa` propio. La aprobación cambia el estado de la beca y debe chocar por `Version` con un pago simultáneo (Anexo A HU-27.1): una transacción, un agregado (lámina 34) obliga a que viva dentro de `Beca`, como dice el DDD.

### 2. Duración máxima del programa: proyección local por evento de S2 (ADR-05, ADR-13)

S4 consume `CondicionesPermanenciaConfiguradas.v1` (S2 → S4) con un `ProcesadorCondicionesPrograma` propio e Inbox (consumidor `s4.referencia-pausa-programas`). El evento llega por la cola existente de `ConsumidorEventosBecaRabbitMqWorker`, que ya despacha los eventos de S2 y S5 de RF-25 a `ProcesadorReferenciasConsecuencias`; no se crea otra cola ni otro worker, y guarda en una tabla nueva `s4_becas.referencia_pausa_programas (programa_id PK, duracion_max_pausa_meses int, actualizado_en_utc)`. Descarta la foto si `ActualizadoEnUtc` es anterior a la guardada (regla del contrato). El handler de `SolicitarPausa` lee la máxima con el puerto `IConsultaDuracionMaxPausa` y se la pasa al dominio.

- **Tabla propia y no columna en `referencia_programas`:** esa tabla se siembra con nombre, alcance y montos que el evento no trae; una fila parcial rompería RF-15/RF-19. La tabla propia permite el *upsert* solo con `ProgramaId`.
- **Programa sin condiciones recibidas** (`null`): el dominio rechaza la solicitud (*fail closed*) con `PAUSA_SIN_DURACION_MAXIMA`; no se asume ni `0` ni "sin límite". El texto exacto es la decisión D-5.
- **`DuracionMaxPausaMeses = 0`** (C17, el programa no permite pausas): cualquier duración positiva lo supera y se muestra el mensaje de FA-1 con "(0 meses)". Ver D-4.
- **Dependencia:** el contrato `CondicionesPermanenciaConfiguradasV1` y su publicación en S2 vienen de `feat/evaluar-cumplimiento-permanencia` (RF-25, acuerdos #1, #2 y #4 de `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md` en esa rama). Esta rama se rebasa sobre `main` cuando esa se fusione; hasta entonces las pruebas siembran `referencia_pausa_programas` directamente. Los programas que configuraron sus condiciones antes de RF-25 no publicaron el evento: el coordinador debe volver a guardarlas.

**Alternativa descartada:** llamar a S2 de forma síncrona. No está en la lista cerrada de ADR-02 (CLAUDE.md §3).

### 3. Desembolsos durante la pausa y Anexo B #12 (R12, DDD-09, §15.4)

- **Al aprobar:** se pasan a `Aplazado` los desembolsos `Programado` con `FechaPrevista` entre el día de aprobación y `FechaVencimiento` (misma regla que `Suspender`). Así quedan detenidos (HU-27.1 paso 8) y no se cancelan, porque la beca no concluye.
- **Al reactivar con verificación favorable:** vuelven a `Programado` solo los `Aplazado` con `FechaPrevista >= día de reactivación` (HU-27.2: "los desembolsos con fecha posterior a la reactivación vuelven a poder registrarse"). Los que cayeron **durante** la pausa siguen `Aplazado`: ni se pagan ni se cancelan. Se agrega a `Desembolso` un método `ReprogramarSiVenceDesde(DateOnly)` en lugar de reutilizar `ReprogramarTrasReanudacion`, que devuelve todos.
- **Al vencer la pausa:** no se tocan; la beca *Inactiva* ya bloquea pagos (C3) y la beca puede volver a *Activa* por HU-26.2.
- **Cuando el cliente responda el Anexo B #12:** si "sí se pagan", basta reprogramar también los anteriores (una línea en `ReactivarTrasPausa` y una migración de datos para los que ya quedaron `Aplazado`); si "no", se cancelan. Ninguna respuesta exige rehacer este cambio.

### 4. Información académica sin llamada S4 → S5 (ADR-02)

S4 **no** puede llamar a S5 (no está en la lista cerrada) y la regla de la reactivación no necesita datos de S5: el DDD modela `ReactivarTrasPausa(estatusVerificado, justificación)`, es decir, la verificación es un juicio del coordinador que S4 registra. Para el paso 2 de la HU-27.2 ("el sistema muestra la información académica más reciente"), la interfaz del coordinador lee la ruta pública existente de S5 `GET /api/v1/reportes-academicos?becaId=` (ya autorizada al coordinador del programa) a través del Gateway, y luego envía el resultado a S4. La confidencialidad (Anexo A HU-27.2) la aplica S5 en su consulta.

**Alternativa descartada:** proyectar `ReporteAcademicoRegistrado.v1` en S4. Duplica en S4 datos académicos que no usa ninguna regla, amplía la superficie de datos sensibles en otro schema y obliga a mantener la réplica.

### 5. Trazabilidad con los `TipoDecision` existentes (ADR-12, RF-35)

Sin tocar el Shared Kernel:

| Momento | `TipoDecision` | Actor | Estado anterior → nuevo | `datosJson` |
|---|---|---|---|---|
| Solicitud | `PAUSA` | Becario (`BECARIO`) | `Activa → Activa` | `fase = SOLICITADA`, `solicitudId`, `motivoPausa`, `duracionMeses` |
| Aprobación | `PAUSA` | Coordinador | `Activa → Suspendida` | `fase = APROBADA`, `solicitudId`, `suspensionId`, `fechaVencimiento` |
| Rechazo | `PAUSA` | Coordinador | `Activa → Activa` | `fase = RECHAZADA`, `solicitudId` |
| Verificación favorable | `REACTIVACION` | Coordinador | `Suspendida → Activa` | `resultado = FAVORABLE`, `suspensionId` |
| Verificación no favorable | `REACTIVACION` | Coordinador | `Suspendida → Suspendida` | `resultado = NO_FAVORABLE`, `suspensionId` |
| Vencimiento | `INACTIVACION` (`CrearAutomatica`) | Sistema | `Suspendida → Inactiva` | `motivo = PAUSA_VENCIDA`, `suspensionId`, `fechaVencimiento` |

La explicación del becario no va en `datosJson` (puede contener datos médicos); queda solo en `SolicitudPausa`, visible para el becario y el coordinador. Ver D-6 sobre la alternativa de tipos nuevos.

### 6. Eventos de integración (ADR-13)

| Evento | Versión | Productor | Consumidores | Cuándo |
|---|---|---|---|---|
| `DecisionRegistrada.v1` | sin cambios | S4 | S6 | En cada fila de la decisión 5 (S6 notifica la solicitud al coordinador y el rechazo al becario, RF-29, y alimenta la línea de tiempo) |
| `BecaSuspendida.v1` | sin cambios | S4 | S3, S6 | Al aprobar: `TipoSuspension = "PAUSA"`, `FechaRevision = FechaVencimiento`, `Motivo = "Pausa"`, `AccionRequerida = null` |
| `BecaActivada.v1` | sin cambios | S4 | S3, S5, S6 | Al reactivar (igual que `Reanudar`) |
| `RevisionSuspensionAlcanzada.v1` | **campo opcional nuevo** `TipoSuspension` (`"SUSPENSION"`/`"PAUSA"`, nulo en mensajes antiguos = `SUSPENSION`) | S4 | S6 | El día del vencimiento de la pausa; HU-21.3 pasa a enviar `"SUSPENSION"` |
| `BecaInactivada.v1` | sin cambios; primer productor | S4 | S3, S6 y **S4** (`s4.beneficios-persona`) | Al vencer la pausa, `Motivo = "PAUSA_VENCIDA"` |
| `CondicionesPermanenciaConfiguradas.v1` | sin cambios (de RF-25) | S2 | S5 y **S4** (`s4.referencia-pausa-programas`) | Al configurar condiciones en S2 |

El motivo de la pausa (licencia médica o retiro temporal) no viaja en ningún evento: es información sensible y la notificación solo exige el motivo de la **suspensión** ("Pausa", R26). Se actualizan `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv` (S4 consumidor de `BecaInactivada` y de `CondicionesPermanenciaConfiguradas`; uso de `BecaSuspendida`/`RevisionSuspensionAlcanzada` para la pausa).

### 7. Proceso programado `VigilarPausasJob` (Hangfire, §16.2)

Job nuevo en `Application/CasosDeUso/Pausas/` (sin dependencia de Hangfire), registrado en `TareasProgramadasS4` con id `s4-vencimiento-pausas` y cron `Hangfire:CronVencimientoPausas` (por defecto cada hora, como HU-21.3). Por corrida: lista con `IBecaRepository.ListarIdsConPausaPorAvisarOVencidaAsync(hoyCaracas)` y, por beca y en su propia transacción:
1. Si `PausaVencida`: `VencerPausa` + `RegistroDecision` `INACTIVACION` automático + `BecaInactivada.v1` con `ConfirmarDecisionAsync`.
2. Si no, y `RequiereAvisoVencimientoPausa`: marca el aviso + `RevisionSuspensionAlcanzada.v1` (`TipoSuspension = "PAUSA"`) con `ConfirmarAsync`.

Un `ExcepcionConflictoConcurrencia` (el coordinador reactivó a la vez) se omite y la próxima corrida reevalúa el estado vigente: es idempotente y no duplica la auditoría (mismo criterio que Anexo A HU-26.2). Si el servicio estuvo caído el día del vencimiento, la corrida siguiente vence la pausa sin enviar el aviso tardío, porque la beca ya no admite reactivación. Se descartó unir este job con `VigilarRevisionesSuspensionJob`: la pausa además cambia el estado, y mantenerlos separados deja intacto HU-21.3.

### 8. Doble beneficio de la beca *Inactiva* (C3, S6)

`ProcesadorEventosBeneficios` acepta también `BecaInactivada.v1` y envía `ExcluirBecaDelDobleBeneficioCommand(BecaId, PostulanteId, EstadoBeca.Inactiva)`; el worker agrega la *routing key*. `BeneficiosPersona.ReflejarEstadoBeca` ya decide con `PoliticaEstadoBeca.CuentaComoActiva`, que excluye *Inactiva*. Una transacción por agregado (no se modifica `BeneficiosPersona` dentro del job). Igual que en RF-22, sin broker configurado la exclusión no ocurre; las pruebas invocan el procesador directamente.

### 9. API pública (`GestionBecaController` o `PausasBecaController`, bajo `/api/v1/becas`)

| Ruta | Quién | Respuesta |
|---|---|---|
| `POST /api/v1/becas/{becaId}/pausas` `{ motivo: LICENCIA_MEDICA \| RETIRO_TEMPORAL, duracionMeses, explicacion }` | Becario titular | `201` con la solicitud *Pendiente* |
| `GET /api/v1/becas/{becaId}/pausas` | Becario titular o coordinador del programa | Solicitudes de la beca y pausa vigente con su fecha de vencimiento |
| `GET /api/v1/becas/pausas/pendientes` | Coordinador | Solicitudes *Pendiente* de sus programas |
| `POST /api/v1/becas/{becaId}/pausas/{solicitudId}/resolver` `{ decision: APROBAR \| RECHAZAR, justificacion }` | Coordinador del programa | `200` `OperacionBecaConfirmada` |
| `GET /api/v1/becas/pausas/vigentes` | Coordinador | Becas *Suspendida* con tipo `Pausa` de sus programas (flujo de reactivación, HU-27.2 FA-3/FA-4) |
| `POST /api/v1/becas/{becaId}/reactivar-tras-pausa` `{ verificacion: FAVORABLE \| NO_FAVORABLE, justificacion }` | Coordinador del programa | `200` `OperacionBecaConfirmada` |

Errores en `application/problem+json` con el `detail` igual al mensaje literal de la HU: `422` validaciones, `403` actor no autorizado, `404` beca o solicitud inexistente (o ajena, para el becario), `409` estado o concurrencia (FA-6, beca ya no activa, solicitud ya resuelta). Se reemplaza el esqueleto `JustificarCommand` de `POST .../pausas` en `contracts/openapi.yaml`. Las rutas literales `pausas/...` no chocan con `{becaId:guid}`; el Gateway ya enruta `/api/v1/becas/{**catch-all}`.

### 10. Autorización

Se reutiliza `PoliticaAutorizacionGestionBeca`: `ExigirCoordinadorDePrograma` para resolver, listar y reactivar; para solicitar, una regla nueva `ExigirBecarioDueno(actor, cedulaBecario)` con `EsBecarioDueno` (la cédula sale de `IReferenciaPersonasBeca`). Un becario que pide la beca de otro recibe `404`, para no revelar que existe. La tabla completa de permisos sigue pendiente (Anexo B #2); el 2FA del coordinador lo resuelve Keycloak (Anexo A HU-27.1).

### 11. Concurrencia (ADR-16, ADR-25)

Toda operación pasa por la `Version` de `Beca`: aprobar la pausa frente a confirmar un pago (Anexo A HU-27.1), dos coordinadores resolviendo la misma solicitud, y la reactivación frente al vencimiento del job. El perdedor recibe `409` con `ExcepcionConflictoConcurrencia.MensajeConflicto`.

## Risks / Trade-offs

- [La rama de RF-25 no se fusiona o cambia el contrato] → Las pruebas siembran `referencia_pausa_programas`; el consumidor es la única pieza bloqueada y es la última tarea de Infrastructure. Si el contrato cambia, solo cambia el procesador.
- [Programas configurados antes de RF-25 sin duración máxima en S4] → Fail closed: el becario no puede pedir la pausa hasta que el coordinador vuelva a guardar las condiciones. Se documenta en `INTEGRACION_EQUIPO.md`.
- [Desembolsos `Aplazado` de la pausa que quedan sin resolver] → Son visibles en el calendario de RF-19 y reversibles cuando se responda el Anexo B #12; el riesgo es operativo, no de dinero pagado de más.
- [S6 todavía no distingue el aviso de pausa] → El campo nuevo es opcional; mientras S6 no lo lea, el coordinador recibe el aviso genérico de revisión, que sigue siendo correcto para HU-27.2 E8.
- [Reutilizar `PAUSA` para solicitud, aprobación y rechazo] → La línea de tiempo y los filtros de auditoría deben leer `fase` en `datosJson`. Se acuerda con Daniel (S6) antes de fusionar.
- [Sin broker, la beca *Inactiva* sigue contando para el doble beneficio] → Igual que RF-22; con RabbitMQ configurado funciona solo.

## Migration Plan

1. Rebasar la rama sobre `main` después de fusionar `feat/evaluar-cumplimiento-permanencia`.
2. Migración EF Core `AgregarPausasBeca` (`20261218025749`) en `s4_becas`: tablas `solicitudes_pausa_beca` (FK `beca_id` en cascada, índice por `estado`) y `referencia_pausa_programas`. Solo agrega tablas; no hay datos que migrar.
3. Despliegue: `--migrar` con el rol de migración; las *routing keys* nuevas (`BecaInactivada.v1`, `CondicionesPermanenciaConfiguradas.v1`) se enlazan solas a la cola de S4 al arrancar.
4. Reversión: la migración se revierte con `dotnet ef database update AgregarConsecuenciasPermanencia` (la última previa, de RF-25) si no hay solicitudes registradas; con datos, se deja la tabla y se desactiva el job con `Hangfire:CronVencimientoPausas`.

## Open Questions

Preguntas abiertas del Anexo B que este cambio **no** especifica:
- **Anexo B #12 (HU-27.1, HU-27.2; R12 "¿aplica también a la pausa?"):** ¿los desembolsos con fecha durante la pausa se pagan al reactivar? Mientras tanto quedan `Aplazado` (decisión 3).
- **Anexo B #18c (R18c; HU-27.2 pregunta 3):** ¿el aviso del vencimiento de la pausa llega también al becario? Hoy solo al coordinador; el evento lleva `PostulanteId` para que S6 lo agregue sin cambiar S4.
- **Anexo B #2:** tabla completa de permisos por rol (¿Dirección puede resolver pausas de programas que no coordina?).
- **Anexo B HU-27.2 pregunta 2:** reactivación de becas *Suspendida* por un motivo distinto a "Pausa" (fuera de alcance).
- **Anexo B HU-21.2 #3 / HU-26.2:** mecanismo de salida de *Inactiva* (fuera de alcance; la beca inactivada por pausa vencida lo usará).

Decisiones de diseño cerradas con el usuario (cambiaban un escenario o un mensaje; se aplican tal cual en specs y tasks):
- **D-1 · Inicio y duración aprobada:** la pausa empieza el día de la aprobación y la duración aprobada es la solicitada (decisión 1). **Aceptado por el usuario (17-dic-2026).**
- **D-2 · Varias solicitudes pendientes:** no se limita cuántas solicitudes pendientes puede tener una beca; al aprobar una, las demás fallan por FA-6 y el coordinador las rechaza. **Aceptado por el usuario (17-dic-2026).**
- **D-3 · Duración no positiva:** `422` con "La duración de la pausa debe ser de al menos 1 mes." **Aceptado por el usuario (17-dic-2026).**
- **D-4 · Programa que no permite pausas (`0`, C17):** se muestra el mensaje de FA-1 con "(0 meses)", sin mensaje propio. **Aceptado por el usuario (17-dic-2026).**
- **D-5 · Programa sin duración máxima recibida en S4:** `503` con "No se pudo verificar la duración máxima de pausa del programa. Intenta más tarde." **Aceptado por el usuario (17-dic-2026).**
- **D-6 · Tipos de decisión:** se reutiliza `TipoDecision.PAUSA` con `fase` (y `REACTIVACION` con `resultado`); no se toca el Shared Kernel. **Aceptado por el usuario (17-dic-2026).**
- **D-7 · Mensajes sin literal en la HU:** reactivar sin justificación muestra "Justifica la decisión sobre la pausa." (el de HU-27.1 FA-4) y aprobar una solicitud cuya beca ya no está *Activa* (FA-6) muestra "La beca ya no está activa. No se puede aplicar la pausa." **Aceptado por el usuario (17-dic-2026).**
