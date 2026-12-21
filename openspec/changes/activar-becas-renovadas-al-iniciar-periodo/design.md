# Design

## Context

- **Lo que ya existe:**
  - `Beca.AprobarRenovacion` (RF-26, HU-26.2) agrega el tramo del periodo renovado (`OrigenTramo.Renovacion`), pasa la beca a *Renovada* y registra `RenovacionAprobada` y `BecaRenovada`.
  - `EstadoBeca.CuentaComoActiva()` ya cuenta *Renovada* para el no doble beneficio.
  - Pausa (`BecaPausa`, HU-27.1) y `ResolverDesembolso` (HU-19.1) exigen *Activa*.
- **Lo que falta:**
  - `Beca.IniciarNuevoPeriodo(periodo)`, que figura en DDD §15.2 y en la secuencia §16.4e.
  - Que S4 consuma `PeriodoMarcadoActual.v1`.

  S2 (`MarcarPeriodoActualCommand`) ya lo publica por el Outbox con `CalendarioId`, `CodigoPeriodo` y `CodigoPeriodoAnterior`, y `EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv` ya declaran a S4 como consumidor («Idempotente por códigoPeriodo»).
- **Patrones de S4 que se reutilizan:**
  - `ConsumidorEventosBecaRabbitMqWorker`: una sola cola con Inbox, despacho por `EsRelevante(eventType)` a un procesador por tipo y ack después de procesar.
  - `ProcesarCierreVentanasRenovacionJob` (RF-26, DDD-22): un trabajo de Hangfire paginado que corre cada 5 minutos, procesa cada beca en su propia transacción con `RegistroDecision.CrearAutomatica`, es idempotente y marca la unidad completada solo cuando no quedan candidatas.
- **Regla de precedencia aplicada:** HU-38.2 todavía dice que al marcar el periodo actual las renovaciones rechazadas pasan a *Inactiva*. La decisión del cliente R38, recogida en DDD-08 y DDD-22, dejó como único disparador de esa inactivación el cierre de la ventana de renovación, que ya está implementado. Este cambio solo hace la parte *Renovada* → *Activa*. No hay contradicción con el DDD.

## Goals / Non-Goals

**Goals:**
- *Renovada* → *Activa* para las becas renovadas para el periodo que S2 marca como actual: en segundo plano, una transacción por beca, idempotente, reanudable y con un `RegistroDecision` por beca.
- Atender solo el último periodo marcado cuando llegan dos casi a la vez (HU-38.2 E6).

**Non-Goals:**
- Inactivar renovaciones rechazadas o becas sin solicitud: ya lo hace el cierre de ventana (DDD-22).
- Cambiar S2, `PeriodoMarcadoActual.v1` o `BecaActivada.v1`.
- Cambios en el frontend: «Mi beca» ya muestra el estado que devuelve S4.

## Decisions

1. **Dominio: `Beca.IniciarNuevoPeriodo(CodigoPeriodo periodo, DateTimeOffset ahoraUtc)`.**
   - Devuelve `false` si la beca no está *Renovada* o si no tiene un tramo `OrigenTramo.Renovacion` para ese periodo. Así es idempotente y deja sin tocar las *Suspendida*, las *Renovada* para otro periodo y las que tienen una solicitud pendiente.
   - Si aplica, `CambiarEstado(EstadoBeca.Activa)`, `IncrementarVersion()` (ADR-16, ADR-25) y `Registrar(new BecaActivada(...))`.
   - La regla vive en el agregado. El handler solo carga, invoca, persiste y publica.
2. **Registro y evento.** Por beca, en la misma transacción (`UnidadAtomicaDecisiones`, ADR-12, D-6):
   - un `RegistroDecision.CrearAutomatica` de tipo `ACTIVACION`, con estado anterior *Renovada* y nuevo *Activa*;
   - justificación «Inicio del periodo {codigoPeriodo}: la beca renovada vuelve a estar activa.»;
   - `datosJson = { codigoPeriodo, origen: "INICIO_PERIODO" }`;
   - un `BecaActivada.v1` por el Outbox, con los mismos datos que ya usan la firma del compromiso y la reanudación (incluido `UniversidadId`, para S5).

   Se usa `ACTIVACION` y no un tipo nuevo, porque el Shared Kernel ya tiene ese valor y la línea de tiempo de S6 ya lo muestra como «Activación». El texto de la justificación lo pone el sistema; no es un valor del cliente.
3. **Consumo (S4 Infrastructure): `ProcesadorInicioPeriodo`.**
   - Atiende `PeriodoMarcadoActual.v1` en la cola actual de S4. Se agrega su routing key y su rama `EsRelevante`.
   - Deduplica por Inbox y guarda una fila `InicioPeriodo` (`codigoPeriodo`, `marcadoEnUtc` = `occurredAtUtc` del sobre, `completadoUtc`, `reemplazadoUtc`) en una tabla nueva del schema de S4, con su migración de EF Core.
   - Si ya hay una fila del mismo periodo sin completar, no crea otra (HU-38.2 E8).
   - El consumidor no recorre becas: responde rápido y deja el lote al trabajo.
4. **Trabajo: `ProcesarInicioPeriodoJob`** (Hangfire, cada 5 minutos, con el mismo `IRelojNegocio` que el cierre de ventana).
   - Toma la fila pendiente con el `marcadoEnUtc` más reciente.
   - Las filas pendientes más antiguas se marcan `reemplazadoUtc` sin tocar becas (HU-38.2 E6: solo cuenta el periodo que quedó actual).
   - Pagina los `becaId` candidatos (estado *Renovada* con tramo de renovación para el periodo) en lotes de 100 y procesa cada uno en su propia transacción.
   - Si una beca da conflicto de concurrencia, la reintenta en la siguiente corrida.
   - Marca la fila `completadoUtc` cuando no quedan candidatas.
   - Es reanudable porque la consulta solo devuelve becas todavía *Renovada* (HU-38.2 E10).
5. **Sin llamadas síncronas nuevas.** El periodo actual llega solo por evento. Se respeta ADR-02 y la lista cerrada de llamadas síncronas.

## Risks / Trade-offs

- **Orden de los eventos:**
  - RabbitMQ no garantiza el orden entre dos `PeriodoMarcadoActual.v1`. Se decide por `occurredAtUtc` del sobre, que viene del Outbox de S2.
  - Si S2 registrara dos marcas con la misma marca de tiempo, ganaría la última que llegue.
  - Se acepta: S2 serializa el cambio con concurrencia optimista (HU-38.2 E6).
- **Beca *Renovada* para un periodo reemplazado:** con dos marcas casi simultáneas, una beca renovada para el periodo que no quedó actual sigue *Renovada* hasta que ese periodo se marque. Es lo que pide HU-38.2 E6.
- **Latencia:** el cambio puede tardar hasta 5 minutos en aplicarse después de marcar el periodo. Se acepta, porque HU-38.2 lo pide en segundo plano.

## Migration Plan

- Migración de EF Core que crea la tabla `inicios_periodo` en el schema de S4.
- Las becas que hoy están *Renovada* en ambientes de prueba pasan a *Activa* la próxima vez que S2 marque su periodo. No hay reproceso retroactivo: si su periodo ya estaba marcado antes del despliegue, hay que volver a marcarlo en S2, y eso no cambia nada en S2 (HU-38.2 FA-1).

## Preguntas abiertas

- **Anexo B, S4:** validar con el cliente el supuesto S4 («una beca *Renovada* vuelve a *Activa* al iniciar el nuevo periodo»). El cambio aplica el supuesto, como manda la precedencia de supuestos S1–S12.
- **Anexo B, HU-38.2:** una renovación decidida en el mismo instante que el cambio de periodo. No se especifica. Con este diseño, si la aprobación llega antes de que termine el trabajo, la beca se activa en esa corrida o en la siguiente.
