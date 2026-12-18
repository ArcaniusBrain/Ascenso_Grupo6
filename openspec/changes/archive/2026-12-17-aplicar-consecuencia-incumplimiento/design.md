# Design

## Context

La motivación, el lugar de este cambio en `RF-25` y la decisión sobre `R41` están en `proposal.md`. Estado de partida (rama `feat/evaluar-cumplimiento-permanencia`):

- **S5** (cambio 1, archivado): `EvaluacionCumplimiento` registra el resultado y publica `IncumplimientoDetectado.v1(EvaluacionCumplimientoId, ReporteId, BecaId, CodigoPeriodo, CondicionesIncumplidas)` cuando es "No cumple". El DDD §12 le asigna `RegistrarConsecuencia(tipo, siguientePaso, justificacion)`, que todavía no existe en el código.
- **S2** (cambio 2, planificado): `PoliticaConsecuencias` en `Programa` y el evento `PoliticaConsecuenciasConfigurada.v1(ProgramaId, Contempladas, Descripcion, ActualizadoEnUtc)`.
- **S4**:
  - `Beca` ya tiene `Suspender(motivo, accionRequerida, fechaRevision, indefinida, ahora)`, `ValidarRevocacion(motivo, incumplimientoGrave)` y `Revocar(...)`, con sus transiciones (`HU-21.1`, `HU-22.1`).
  - `RevocarBecaHandler` es el molde para el código de un solo uso: valida el dominio antes de consumir el código, y si la confirmación falla después de consumirlo responde `REVOCACION_NO_CONFIRMADA` (R42).
  - `ValidarRevocacionBecaQuery` es el paso previo sin código.
  - Hay un consumidor RabbitMQ con Inbox (`ConsumidorEventosBecaRabbitMqWorker`/`ProcesadorEventosBeneficios`) que hoy solo procesa `BecaRevocada.v1`.
- **Contrato ya publicado** en `contracts/openapi.yaml`: `POST /api/v1/becas/{becaId}/consecuencias` con `AplicarConsecuenciaCommand` (`evaluacionCumplimientoId`, `consecuencia`, `siguientePaso`, `justificacion`, `fechaRevision?`, `otp` solo para `REVOCACION`, `operationId`).
- **Shared Kernel:** ya existen `TipoDecision.CONSECUENCIA_APLICADA` y `TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA`.

**Tensión de agregados.** El DDD guarda la consecuencia en `EvaluacionCumplimiento` (S5), pero suspender o revocar cambia `Beca` (S4), y una transacción solo puede modificar un agregado. No existe consistencia transaccional entre servicios.

## Goals / Non-Goals

**Goals:**
- Aplicar la consecuencia sobre `Beca` en una sola transacción, con el `RegistroDecision` y los eventos.
- Que el coordinador vea solo las consecuencias de la política **vigente**.
- Que S5 refleje la consecuencia en `EvaluacionCumplimiento` y muestre al becario su resultado.

**Non-Goals:**
- **Notificación al becario por correo** (`HU-29.1`) y aviso de la fecha de revisión (`HU-21.3`, ya implementado para toda suspensión). Le corresponden a S6 (Daniel) y quedan como acuerdo.
- **Más de una consecuencia sobre el mismo incumplimiento** (Anexo B `HU-25.2` #1): no se permite (provisional, decisión 3).
- **Consecuencias progresivas obligatorias:** descartadas por la decisión sobre `R41`.
- **Frontend.**

## Decisions

### 1. S4 aplica la consecuencia; S5 la refleja de forma eventual

Se descarta aplicar la consecuencia en S5 por tres razones:
- El contrato público ya la ubica en S4 (`/api/v1/becas/{becaId}/consecuencias`).
- La suspensión y la revocación son transiciones de `Beca`.
- S5 no puede llamar a S4: no está en la lista cerrada del `ADR-02`.

El flujo queda así:

1. S4 aplica la consecuencia sobre `Beca` y, en la misma transacción, guarda:
   - El `RegistroDecision` `CONSECUENCIA_APLICADA`.
   - `BecaSuspendida.v1` o `BecaRevocada.v1`, si cambia el estado.
   - El evento nuevo `ConsecuenciaPermanenciaAplicada.v1`.
2. S5 consume el evento y llama a `EvaluacionCumplimiento.RegistrarConsecuencia` (DDD §12) en una transacción propia, con Inbox.

### 2. Entidad interna `ConsecuenciaPermanencia` en `Beca` (S4; DDD-18)

| Miembro | Tipo | Nota |
|---|---|---|
| `Id` | `Guid` | |
| `EvaluacionCumplimientoId` | `Guid` | Única dentro de la beca (decisión 3) |
| `CodigoPeriodo` | `CodigoPeriodo` | |
| `CondicionesIncumplidas` | `IReadOnlyList<string>` | Copia del caso |
| `Tipo` | `Consecuencia` (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`) | Enumeración local de S4, con los mismos nombres que en S2 y `openapi.yaml` |
| `SiguientePaso` | `string` | Lo ve el becario |
| `Justificacion` | `string` | Interna; no se muestra al becario (pregunta abierta 2) |
| `AutorId`, `AplicadaUtc` | | |

**Método de la raíz** `Beca.AplicarConsecuenciaPermanencia(caso, tipo, siguientePaso, justificacion, contempladas, fechaRevision, indefinida, ahoraUtc)`. Valida en este orden, antes de cualquier cambio:

1. `caso.BecaId == Id`; si no → `CASO_NO_CORRESPONDE`.
2. **Siguiente paso** no vacío → si no, "Indica el siguiente paso para el becario." (`SIGUIENTE_PASO_OBLIGATORIO`, FA-1).
3. **`tipo ∈ contempladas`** (política vigente) → si no, `CONSECUENCIA_NO_CONTEMPLADA` (FA-3, E8), con un mensaje técnico porque la HU no lo fija.
4. **Sin consecuencia previa** para esa evaluación → si no, `CONSECUENCIA_YA_APLICADA` (decisión 3).

Después aplica según el tipo:

- **`LLAMADO_ATENCION`:** solo agrega la entidad. La beca no cambia de estado (E1). Exige que la beca no esté en un estado final (*Revocada*, *Concluida*). Si lo está, responde `BECA_EN_ESTADO_FINAL`, con mensaje técnico (FA-6).
- **`SUSPENSION`:** llama a `Suspender(motivo: justificacion, accionRequerida: siguientePaso, fechaRevision, indefinida, ahora)`. Así reutiliza `HU-21.1`: solo desde *Activa* (E10), motivo obligatorio y fecha de revisión o marca de indefinida.
- **`REVOCACION`:** llama a `Revocar(motivo: justificacion, incumplimientoGrave: true, ahora)` (R19, E11). Reutiliza las transiciones de `HU-22.1`: *Activa*, *Suspendida* e *Inactiva*.

Cada aplicación agrega la entidad e incrementa `Version` una sola vez, aunque internamente se llame a `Suspender` o `Revocar` (DDD-07).

*Alternativa descartada:* guardar la consecuencia solo en S5 y que S4 actúe por un evento. Dejaría la suspensión o revocación sin confirmar de forma síncrona, y el código de un solo uso se consumiría en S4 sin poder garantizar la transición.

### 3. Una consecuencia por evaluación (provisional)

Anexo B `HU-25.2` #1 está abierto: "¿más de una consecuencia sobre el mismo incumplimiento?". Mientras no se resuelva, se permite **una sola** consecuencia por `EvaluacionCumplimientoId`, porque el flujo de la HU termina en una sola aplicación (paso 5). Un nuevo incumplimiento llega con otro reporte y otra evaluación.

### 4. Proyecciones locales en S4 (ACL, no son agregados)

| Tabla en `s4_becas` | Fuente | Uso |
|---|---|---|
| `referencia_politicas_consecuencias` (`programa_id` PK, `contempladas`, `actualizado_en_utc`) | `PoliticaConsecuenciasConfigurada.v1` de S2. Upsert y descarte de fotos más viejas | Consecuencias que se ofrecen y se aceptan (E8). Sin fila, no se ofrece ninguna |
| `casos_incumplimiento` (`evaluacion_cumplimiento_id` PK, `reporte_id`, `beca_id`, `codigo_periodo`, `condiciones_incumplidas`, `detectado_utc`) | `IncumplimientoDetectado.v1` de S5. Insert idempotente | Casos que puede abrir el coordinador. "Pendiente" = no existe `ConsecuenciaPermanencia` con ese `evaluacion_cumplimiento_id`; se calcula con un *anti join* y nunca se escribe sobre la proyección al aplicar |

Se agregan las dos *routing keys* al consumidor de S4, con el mismo patrón Inbox de `ProcesadorEventosBeneficios`. Si un caso llega antes que la beca, el consumidor lo guarda igual; la beca se valida al aplicar la consecuencia.

### 5. Casos de uso y API de S4 (coordinador del programa)

Todos autorizan con `PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma`, igual que la suspensión y la revocación.

| Ruta | Respuesta |
|---|---|
| `GET /api/v1/becas/consecuencias/pendientes?programaId` | Casos sin consecuencia de los programas del coordinador, con becario, periodo y condiciones |
| `GET /api/v1/becas/{becaId}/consecuencias/opciones?evaluacionCumplimientoId` | Condición incumplida, periodo y `consecuenciasDisponibles`: las que contempla la política vigente (E8) y que el estado actual de la beca admite |
| `POST /api/v1/becas/{becaId}/consecuencias/validar` | Validación previa **sin código** (molde de `revocacion/validar`), para pedir el desafío a S1 solo si la revocación procede |
| `POST /api/v1/becas/{becaId}/consecuencias` (`AplicarConsecuenciaCommand`, ya en `openapi.yaml`) | 200 `{becaId, estado, consecuencia, operationId, version}`; 403/404/409/422 |

**Handler `AplicarConsecuenciaHandler` (delgado):**

1. Autoriza.
2. Carga la beca, el caso y la política vigente.
3. Idempotencia por `operationId`, igual que en la revocación.
4. Valida el dominio sin mutar.
5. **Solo si es `REVOCACION`**, valida y consume el código con `IValidadorOtp` y `TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA` (E7, E12; mensajes de `HU-22.1`).
6. Aplica y confirma con `IUnidadTrabajoBecas.ConfirmarDecisionAsync`.

Si la confirmación falla después de consumir el código, responde `REVOCACION_NO_CONFIRMADA` y se pide un código nuevo (R42), igual que en `RevocarBecaHandler`.

### 6. Trazabilidad y eventos

**`RegistroDecision` `CONSECUENCIA_APLICADA`:**
- Sujeto `BECA`, actor usuario, `programaId`, `propietarioUsuarioId`, `estadoAnterior` y `estadoNuevo`.
- `datosJson` con `evaluacionCumplimientoId`, `tipo`, `codigoPeriodo`, `condicionesIncumplidas` y `siguientePaso`.
- La justificación va en el campo `Justificacion` del registro.

Se usa un solo registro por operación, aunque haya suspensión o revocación, para que la línea de tiempo muestre una única decisión.

| Evento | Productor | Consumidores | Versión | Cambio |
|---|---|---|---|---|
| `ConsecuenciaPermanenciaAplicada.v1` | S4 | **S5** (registro y vista del becario), S6 (notificación `HU-29.1`, pendiente) | 1 | **Nuevo**: `EvaluacionCumplimientoId`, `BecaId`, `CodigoPeriodo`, `CondicionesIncumplidas`, `Consecuencia` (string), `SiguientePaso`, `AplicadaUtc`. Sin la justificación interna |
| `BecaSuspendida.v1` | S4 | S3, S6 | 1 | Sin cambio. Se publica en la suspensión con `Motivo` y `AccionRequerida = siguientePaso` (el correo incluye el motivo) |
| `BecaRevocada.v1` | S4 | S2, S3, S4, S6 | 1 | Sin cambio. Libera presupuesto y excluye del doble beneficio, como hoy |
| `IncumplimientoDetectado.v1` | S5 | **S4 (nuevo consumidor)**, S6 | 1 | Sin cambio |
| `PoliticaConsecuenciasConfigurada.v1` | S2 | **S4 (nuevo consumidor)** | 1 | Del cambio 2 |

### 7. S5: `RegistrarConsecuencia` y vista del becario

**Consumidor nuevo.** Agrega `ConsecuenciaPermanenciaAplicada.v1` a `RoutingKeys` y lo procesa con el patrón Inbox:
- Carga la evaluación por `EvaluacionCumplimientoId` y llama a `EvaluacionCumplimiento.RegistrarConsecuencia(tipo, siguientePaso, aplicadaUtc)`.
- `RegistrarConsecuencia` solo se admite con resultado `NO_CUMPLE` y sin consecuencia previa; si llega duplicado, no hace nada.
- Incrementa `Version`.
- No deja `RegistroDecision` en S5, porque la decisión ya está registrada en S4. Es una proyección autoritativa del hecho dentro del agregado, igual que en el DDD.

**Migración `AgregarConsecuenciaEvaluacion`.** Agrega a `evaluaciones_cumplimiento` las columnas `consecuencia`, `siguiente_paso` y `consecuencia_aplicada_utc`, todas *nullable*.

**Vista del becario.** `GET /api/v1/seguimiento/mis-evaluaciones-permanencia?becaId`:
- Solo para el becario dueño de la beca; para cualquier otro actor la beca no existe (E6, misma política de `RF-24`).
- Devuelve, por periodo: `resultado`, `condicionesIncumplidas`, `consecuencia?`, `siguientePaso?` y `mensaje`.
- **`mensaje`:**
  - Con "Cumple": "Cumples las condiciones de permanencia del periodo {periodo}." (E5).
  - Con `REVOCACION`: "Tu beca no puede reactivarse. Para continuar, debes postular de nuevo." (E9, FA-5).
  - Los dos son textos técnicos: la HU describe qué se indica, pero no el literal.
- **No incluye la justificación interna** (Anexo B `HU-25.2` #2: solo lo que E4 enumera).

### 8. DDD (`docs/dominio/DDD_v3.3.md`)

- **DDD-18:** `Beca` gana la entidad interna `ConsecuenciaPermanencia` y el método `AplicarConsecuenciaPermanencia`. `EvaluacionCumplimiento.RegistrarConsecuencia` se alimenta del evento `ConsecuenciaPermanenciaAplicada` de Becas.
- **DDD-19:** las notas "consecuencias progresivas" (`Programa`, `EvaluacionCumplimiento` y la invariante de §17) pasan a decir "consecuencias ordenadas por gravedad (`R41`); el coordinador elige cualquiera que contemple la política, incluida la revocación directa por incumplimiento grave (`R19`)". El cambio se registra en el registro de cambios de la v3.3, citando la decisión del 17-dic-2026.

## Risks / Trade-offs

- **[Consistencia eventual S4 → S5]:** durante unos segundos, el becario puede ver el incumplimiento sin la consecuencia. → Es aceptable porque la decisión autoritativa está en S4 y en `RegistroDecision`. El consumidor es idempotente.
- **[Caso que llega a S4 antes o después de la beca]:** → El caso se guarda igual y la beca se valida al aplicar la consecuencia.
- **[Programa sin política proyectada]:** no se ofrece ninguna consecuencia. → Es coherente con FA-3. Se documenta en `INTEGRACION_EQUIPO.md` que primero hay que guardar la política (cambio 2).
- **[`Beca` compartido con Leonel]:** el cambio es aditivo (una entidad nueva y un método que reutiliza `Suspender` y `Revocar`). → Las pruebas de `HU-21.x` y `HU-22.x` deben seguir en verde, y queda en la tabla de acuerdos.
- **[Código consumido y confirmación fallida]:** → Igual que en `HU-22.1`: se pide un código nuevo (R42).

## Migration Plan

1. Desplegar `Ascenso.Contracts` con `ConsecuenciaPermanenciaAplicadaV1`.
2. Aplicar las migraciones `AgregarConsecuenciasPermanencia` (S4: entidad y dos proyecciones) y `AgregarConsecuenciaEvaluacion` (S5). Ambas son aditivas.
3. Desplegar S4, que empieza a consumir la política y los casos, y luego S5.
4. Los casos "No cumple" anteriores a la cola de S4 no llegan a la proyección. Para el entorno de desarrollo se republica o se siembra. La republicación masiva queda fuera de alcance.
5. **Rollback:** revertir el código. Las tablas y columnas son aditivas y pueden quedarse.

## Open Questions

Se registran sin especificarlas, según la regla de no invención:

1. **Anexo B `HU-25.2` #1:** ¿más de una consecuencia sobre el mismo incumplimiento? Provisional: una (decisión 3).
2. **Anexo B `HU-25.2` #2 y `HU-28.1` #1:** ¿qué parte de la justificación interna ve el becario? Provisional: ninguna; ve solo la condición, el periodo, la consecuencia y el siguiente paso.
3. **Anexo B `HU-25.2` #3 (`R4d`):** ¿el reenvío invalida el código anterior? Es una regla de S1 que esta HU no fija.
4. **Anexo B `HU-25.2` #4 (`R18c`):** ¿el aviso de la fecha de revisión llega también al becario? Lo decide S6 (`HU-21.3`).
5. **Equipo (Daniel, S6):** consumir `ConsecuenciaPermanenciaAplicada.v1` para notificar al becario (`HU-29.1`).
