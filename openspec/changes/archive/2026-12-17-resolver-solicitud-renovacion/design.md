# Design

## Context

Segundo de los tres cambios de **RF-26** (división y lista común de preguntas en `openspec/changes/solicitar-renovacion-beca/design.md`). Parte de lo que deja `solicitar-renovacion-beca`: `SolicitudRenovacion` *Pendiente* dentro de `Beca`, con `MontoComprometido` (último tramo, decidido por el usuario el 17-dic-2026), `ExcedeDuracionOriginal` y `ReservaId` opcional. Solo las renovaciones que exceden la duración original tienen reserva en S2 (`RenovacionesPendientes`); las demás usan el presupuesto que la oferta ya reservó por toda la duración (R32).

**Dependencia de RF-25.** La rama `origin/feat/evaluar-cumplimiento-permanencia` (aún no en `main`) agrega en S5 el agregado `EvaluacionCumplimiento` (`Resultado` = `CUMPLE` | `NO_CUMPLE`, `BecaId`, `Periodo`, `EvaluadoUtc`, una por reporte), el handler `RegistrarEvaluacionCumplimientoHandler` (`Application/CasosDeUso/EvaluacionesCumplimiento.cs`) y la publicación de `IncumplimientoDetectado.v1` **solo** con `NO_CUMPLE`. Este cambio no puede implementarse hasta que esa rama esté en `main`; no se copia nada de ella.

**S2** ya tiene `ConfirmarReservaCommand` → `PresupuestoPrograma.ConfirmarRenovacion` (de `RenovacionesPendientes` a `Otorgado`) y `LiberarReservaInternaCommand` con motivo `RECHAZO`, expuesto como `POST /internal/v1/fondos/reservas/{reservaId}/liberar`. S2 todavía no consume eventos de S4.

## Goals / Non-Goals

**Goals:**
- Que S4 conozca la última evaluación de cumplimiento de cada beca sin llamadas síncronas.
- Aprobar y rechazar con las reglas en `Beca` y un solo agregado por transacción.
- Liberar la reserva al rechazar sin perderla si S2 no responde.

**Non-Goals:**
- Asignar o cambiar el monto al aprobar (HU-26.2 paso 3 y E15): **decidido por el usuario (17-dic-2026)** que el monto es el del último tramo y no cambia al aprobar; E15 queda como pregunta abierta para el cliente (pregunta 1 de RF-26).
- *Renovada* → *Activa* al marcarse el periodo actual (HU-38.2, RF-38, Jesús).
- Inactivación al cierre de la ventana (cambio 3).
- Mostrar el presupuesto disponible: la interfaz lo lee de S2 (`GET /api/v1/programas/{programaId}/presupuesto`, HU-12.1). S4 no tiene llamada permitida para consultarlo.

## Decisions

### 1. Evento `CumplimientoEvaluado.v1` (S5 → S4)

**Contrato nuevo** en `building-blocks/Ascenso.Contracts/Eventos/EventosSeguimientoV1.cs`:

```csharp
public sealed record CumplimientoEvaluadoV1(
    Guid EvaluacionCumplimientoId,
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    string Resultado,          // "CUMPLE" | "NO_CUMPLE"
    DateTimeOffset EvaluadoUtc);
```

- **Productor S5:** `RegistrarEvaluacionCumplimientoHandler` lo agrega a los eventos de `ConfirmarDecisionAsync` en **toda** evaluación, en la misma transacción. `IncumplimientoDetectado.v1` no cambia (lo siguen usando HU-25.2 y S6).
- **Consumidor S4:** `ConsumidorEventosBecaRabbitMqWorker` enlaza la routing key `CumplimientoEvaluado.v1` y un procesador nuevo `ProyectorCumplimientoBecas` hace upsert por `beca_id` en `referencia_cumplimiento_becas` (`beca_id` PK, `evaluacion_id`, `codigo_periodo`, `resultado`, `evaluado_utc`). **Descarta el evento si su `EvaluadoUtc` es anterior al guardado** (los eventos pueden llegar desordenados, garantía 4 de `EVENTOS_E_INTERFACES.md`). Inbox y upsert en la misma transacción, como `ProcesadorEventosBeneficios`.
- **Puerto** `IConsultaCumplimientoBeca.ObtenerUltimaAsync(becaId)` → `CumplimientoBecaDto(Resultado, CodigoPeriodo, EvaluadoUtc)` o `null`.
- "Última evaluación" = la de `EvaluadoUtc` más reciente de la beca, como dice HU-26.2 paso 2. No se exige que sea de un periodo concreto (pregunta 10).

*Alternativas descartadas:* (a) leer `DecisionRegistrada.v1` de tipo `CUMPLIMIENTO_EVALUADO` y su `datosJson`: es un evento para S6 (D-14) y su `datosJson` no es un contrato; (b) inferir "Cumple" por ausencia de `IncumplimientoDetectado.v1`: confunde "Cumple" con "sin evaluar" (FA-1); (c) consulta síncrona S4 → S5: no está en la lista cerrada de ADR-02.

**DDD.** Se agrega la relación **Seguimiento → Gestión de Becas** (*Customer / Supplier*) en el Context Map (§3) y el evento en §16.2, con la entrada **DDD-21** en el registro de cambios (RF-26 tiene reservadas DDD-20 a DDD-24).

### 2. `Beca.AprobarRenovacion` (DDD §11b, §15.2, §15.11)

`AprobarRenovacion(solicitudId, ResultadoCumplimiento? ultimaEvaluacion, string? justificacion, autor, ahoraUtc)`:
1. Solicitud inexistente → `404`; no *Pendiente* → `409 SOLICITUD_YA_RESUELTA` "La solicitud de renovación ya fue resuelta." (técnico).
2. `Estado != Activa` → `409 BECA_NO_ACTIVA_PARA_RENOVAR` "La beca ya no está activa; no se puede renovar." (HU-26.2 FA-6 y E8 no fijan el texto; técnico).
3. `ultimaEvaluacion != CUMPLE` (incluye `null`) → **"El becario no tiene una evaluación de cumplimiento favorable."** (`SIN_CUMPLIMIENTO_FAVORABLE`, FA-1, E2).
4. Justificación vacía → `422` con el mensaje de `Justificacion` (la HU pide escribirla en el paso 3 pero no fija el texto).
5. Agrega `TramoBeca(Guid.NewGuid(), solicitud.Periodo, solicitud.MontoComprometido, OrigenTramo.Renovacion)`, solicitud → *Aprobada* (con `ResueltaPor`, `ResueltaUtc`, `Justificacion`), `CambiarEstado(Renovada)` (la tabla `TransicionesBeca` ya lo permite), `IncrementarVersion()` y los eventos de dominio `RenovacionAprobada` y `BecaRenovada` (§16.2).

El orden 2 → 3 sigue E8: la beca revocada se rechaza por estado aunque la evaluación sea favorable.

El resultado de cumplimiento entra como parámetro: `Beca` no conoce S5; el handler lo lee de la proyección local. Es el mismo patrón que `ServicioAceptacionOferta` con el tope de matrícula.

### 3. `Beca.RechazarRenovacion`

`RechazarRenovacion(solicitudId, justificacion, autor, ahoraUtc)`: exige solicitud *Pendiente* y justificación; la marca *Rechazada* y **no cambia el estado de la beca** en ningún caso (FA-3: "sigue *Activa*"; si la beca ya está *Suspendida* o *Revocada*, rechazar es la forma de liberar la reserva). Evento de dominio `RenovacionRechazada`. El paso a *Inactiva* de la beca rechazada lo hace el cierre de la ventana (cambio 3, pregunta 11).

### 4. Presupuesto (D-1, HU-12.2, R31)

- **Aprobar** no llama a S2 de forma síncrona: nada reduce lo disponible.
  - *Dentro de la duración original* (`ReservaId` nulo): el presupuesto ya está en `Otorgado` desde la aceptación de la oferta (R32). `RenovacionAprobada.v1` sale sin `ReservaId` y S2 no hace nada.
  - *Excede la duración* (`ReservaId` presente): S2 consume `RenovacionAprobada.v1` y ejecuta `ConfirmarReservaCommand` (de `RenovacionesPendientes` a `Otorgado`). Mientras S2 no tenga ese consumidor, el monto sigue contado como no disponible, así que nunca se sobregira. Esto cubre E7: el disponible ya quedó en cero al reservar y no se descuenta otra vez.
- **Rechazar**: (1) transacción S4 con la solicitud *Rechazada*, `RegistroDecision` y `RenovacionRechazada.v1`; (2) **solo si la solicitud tiene `ReservaId`**, después, `IClienteReservasS2.LiberarReservaAsync(reservaId, operationId determinista, "RECHAZO")`, como `ExpirarOfertasVencidasHandler`. Si S2 falla, el rechazo queda firme y S2 libera al consumir `RenovacionRechazada.v1` (idempotente por `operationId` y por estado `LIBERADA`). La liberación es S4 → S2 "liberar presupuesto", que sí está en la lista cerrada. Si la solicitud estaba dentro de la duración original no hay nada que liberar: el presupuesto que reservó la oferta para ese periodo sigue ocupado y la beca queda *Inactiva* al cierre conservándolo (R27, cambio 3).
- **HU-26.2 E3 y E10** (sin presupuesto, aprobaciones concurrentes): con R31 la competencia por el saldo ocurre al **enviar** la solicitud y la resuelve `solicitar-renovacion-beca` (C19). Dos aprobaciones simultáneas ya no compiten por saldo, porque cada una tiene su reserva.

### 5. Eventos de integración nuevos

| Evento | Productor | Consumidores | Versión | Payload |
|---|---|---|---|---|
| `CumplimientoEvaluado.v1` | S5 | **S4 (nuevo)**; S6 opcional (panel HU-40.1) | 1 | Decisión 1 |
| `RenovacionAprobada.v1` | S4 | S2 (confirmar reserva, solo si `ReservaId` no es nulo), S6 (aviso al becario, HU-29.1) | 1 | `SolicitudRenovacionId, BecaId, PostulanteId, ProgramaId, CodigoPeriodo, Guid? ReservaId, bool ExcedeDuracionOriginal, Monto, Moneda` |
| `RenovacionRechazada.v1` | S4 | S2 (liberar como respaldo, solo si `ReservaId` no es nulo), S6 (aviso al becario) | 1 | Mismo payload |
| `DecisionRegistrada.v1` | S4 | S6 | 1 | Sin cambio; tipos `RENOVACION_APROBADA` y `RENOVACION_RECHAZADA` |

Los eventos de renovación **no** llevan la justificación del coordinador: Anexo B (HU-25.2) deja abierto qué parte de la justificación ve el becario (pregunta 12). La justificación queda en `RegistroDecision`.

### 6. `RegistroDecision`

`RENOVACION_APROBADA` / `RENOVACION_RECHAZADA`, sujeto `BECA`, actor usuario `COORDINADOR`, `programaId`, `propietarioUsuarioId = PostulanteId`, `estadoAnterior`/`estadoNuevo` de la beca, justificación del coordinador, `CorrelationId = operationId`, `datosJson = {solicitudId, codigoPeriodo, monto, moneda, excedeDuracionOriginal, reservaId?, resultadoCumplimiento}`. No se guarda el promedio ni datos académicos.

### 7. Autorización y consultas (HU-26.2 FA-8, E9)

- Coordinador con el programa de la beca en `ProgramasAsignados` (`PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma`). Si no lo es: `403` en aprobar o rechazar (E9) y `404` en el detalle.
- `GET /api/v1/becas/renovaciones/solicitudes?programaId&estado` filtra **en SQL** por `programa_id IN ProgramasAsignados` (Anexo A: filtro en la consulta de datos). Por defecto `estado = PENDIENTE`. Devuelve beca, becario (`referencia_personas`), periodo, monto, fecha y la última evaluación.
- `GET /api/v1/becas/{becaId}/renovaciones/{solicitudId}` devuelve la solicitud, el estado de la beca y la última evaluación (`resultado`, `codigoPeriodo`, `evaluadoUtc` o `null`).

### 8. Concurrencia

Aprobar, rechazar, suspender, revocar y el cierre de ventana escriben sobre `Beca` y chocan por `Version` (ADR-16). El perdedor recibe `409` y vuelve a cargar: si la beca fue revocada en medio, la aprobación se rechaza por estado (E8).

### 9. Persistencia (migración `ResolverSolicitudesRenovacion`)

- `solicitudes_renovacion`: columnas nuevas `resuelta_por`, `resuelta_utc`, `justificacion_resolucion`, `operation_id_resolucion`.
- `referencia_cumplimiento_becas` (decisión 1).

### 10. API pública (`contracts/openapi.yaml`, tag S4)

| Ruta | Actor | Respuestas |
|---|---|---|
| `GET /api/v1/becas/renovaciones/solicitudes?programaId&estado` | Coordinador | `200 {items}`, `403` |
| `GET /api/v1/becas/{becaId}/renovaciones/{solicitudId}` | Coordinador del programa | `200`, `404` |
| `POST /api/v1/becas/{becaId}/renovaciones/{solicitudId}/aprobar` `{justificacion, operationId}` | Coordinador del programa | `200`, `403`, `404`, `409`, `422` |
| `POST /api/v1/becas/{becaId}/renovaciones/{solicitudId}/rechazar` `{justificacion, operationId}` | Coordinador del programa | `200`, `403`, `404`, `409`, `422` |

No piden código de un solo uso: la HU no lo exige y la lista de operaciones con OTP (R4–R6) no incluye la renovación.

## Risks / Trade-offs

- **[Dependencia de RF-25 sin fusionar]** → El cambio no se implementa hasta que `feat/evaluar-cumplimiento-permanencia` esté en `main`. Si se reordena, la tarea de S5 se hace sobre esa rama.
- **[Evaluaciones anteriores a este cambio]** → Las evaluaciones registradas antes de publicar `CumplimientoEvaluado.v1` no llegan a S4 y esas becas aparecen "sin evaluación". En desarrollo se siembran; una republicación masiva queda fuera.
- **[S2 sin consumidores]** → Solo afecta a las renovaciones que exceden la duración original. Sin el consumidor de `RenovacionAprobada.v1`, el monto aprobado sigue en `RenovacionesPendientes` y no en `Otorgado`: el disponible es correcto, el desglose no. Se acuerda con Jesús.
- **[Contrato nuevo y cambio en S5]** → Aditivos. `IncumplimientoDetectado.v1` no cambia.

## Migration Plan

1. Fusionar RF-25 (`feat/evaluar-cumplimiento-permanencia`) en `main`.
2. Desplegar `Ascenso.Contracts` con los tres records nuevos.
3. Desplegar S5 (empieza a publicar `CumplimientoEvaluado.v1`).
4. Aplicar la migración de S4 y desplegarla; el worker enlaza la routing key nueva a `s4.beneficios-persona` o a una cola propia `s4.cumplimiento-becas` (decisión de implementación, con prueba).
5. **Rollback:** apagar las rutas nuevas; la proyección y las columnas son aditivas.

## Open Questions

Preguntas 1 a 9: ver `solicitar-renovacion-beca/design.md`. La **1** (monto = último tramo; E15 abierta para el cliente) y la **2** (reserva solo del exceso) están **decididas por el usuario (17-dic-2026)**. Nuevas, todas **aceptadas provisionalmente por el usuario (17-dic-2026)** y abiertas para el cliente:

10. ¿La aprobación exige la evaluación del periodo en curso, o basta con la última registrada? HU-26.2 dice "la última evaluación"; provisional: la última por fecha.
11. El paso a *Inactiva* de la beca con renovación rechazada: HU-26.2 FA-3 y S11 dicen "al marcarse como actual el siguiente periodo", pero DDD-08 y R38 dejan como único disparador el cierre de la ventana. Se resuelve en `inactivar-becas-no-renovadas`; aquí la beca solo sigue *Activa*.
12. Anexo B HU-25.2: ¿qué parte de la justificación ve el becario? Provisional: los eventos no la llevan.
13. Anexo B Área 7: decisión de renovación en el mismo instante en que se marca el nuevo periodo. Provisional: lo resuelve la `Version` de `Beca`; el perdedor reintenta.
14. HU-26.2 FA-6 y E8 no fijan el mensaje para la beca que ya no está *Activa*; se usa un texto técnico.
