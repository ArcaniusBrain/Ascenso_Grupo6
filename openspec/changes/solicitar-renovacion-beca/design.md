# Design

## Context

**RF-26** (HU-26.1 y HU-26.2, 26 escenarios) se divide en tres cambios de OpenSpec en la misma rama `feat/renovar-beca` y un solo PR. Se archivan en este orden:

| # | Cambio | Alcance | Escenarios |
|---|---|---|---|
| 1 | `solicitar-renovacion-beca` (este) | Ventana de renovación, solicitud del becario y reserva S4 → S2 | HU-26.1 E1–E11; HU-26.2 E3 y E10 trasladados al envío (R31) |
| 2 | `resolver-solicitud-renovacion` | Aprobación o rechazo por el coordinador con la evaluación de permanencia (S5 → S4) | HU-26.2 E1, E2, E7, E8, E9, E13 (E15 queda abierta para el cliente, pregunta 1) |
| 3 | `inactivar-becas-no-renovadas` | Cierre de la ventana (Hangfire), excepciones del programa y paso a *Inactiva* | HU-26.2 E4, E5, E6, E11, E12, E14 |

Se divide porque cada parte toca un frente distinto (S2 en el 1, S5 en el 2, Hangfire y doble beneficio en el 3) y cada una cabe en una revisión.

**Estado actual de `main` (`c65bc80`):**
- S4 tiene `Beca` con `TramoBeca`, `Suspension`, `Desembolso`, `TransicionesBeca` (ya incluye *Activa* → *Renovada*, *Renovada* → *Activa* y *Activa* → *Inactiva*), `PoliticaAutorizacionGestionBeca` (coordinador por `ProgramasAsignados`; becario dueño por cédula), `IClienteReservasS2` con `ReservarOfertaAsync` y `LiberarReservaAsync` (`ClienteReservasS2Http`, timeout 3 s, fail closed), `ConsultarVinculoReservaHandler` (solo busca ofertas) y `UnidadAtomicaDecisiones`. No existen `VentanaRenovacion` ni `SolicitudRenovacion`.
- S2 ya implementa `POST /internal/v1/fondos/reservas/renovaciones` (`PresupuestoPrograma.ReservarRenovacion`: idempotente por `operationId`, clave única `(becaId, codigoPeriodo)`, `409 PRESUPUESTO_INSUFICIENTE`, un monto igual al disponible sí alcanza) y el conciliador `ConciliarReservasHuerfanasHandler`, que a los 30 minutos libera toda reserva `RESERVADA` cuyo vínculo S4 niegue.
- `TipoDecision.RENOVACION_SOLICITADA` ya existe en el Shared Kernel. `VentanaFechas` ya evalúa en UTC-4 con el cierre incluido hasta las 23:59:59.999 y acepta apertura igual a cierre.
- S4 no tiene referencia local de periodos académicos.

## Goals / Non-Goals

**Goals:**
- `VentanaRenovacion` como agregado propio, una por programa y periodo.
- Solicitud de renovación con las reglas en `Beca` y la reserva autoritativa en S2 primero (D-1).
- Que ninguna reserva de renovación quede huérfana ni se libere por error (ADR-26).

**Non-Goals:**
- Aprobar o rechazar (cambio 2), cerrar la ventana e inactivar (cambio 3).
- *Renovada* → *Activa* al marcarse el periodo actual (HU-38.2, RF-38 de Jesús; S4 reacciona a `PeriodoMarcadoActual.v1` en ese RF).
- Vistas de `frontend/`.
- Modificar la ventana una vez definida (la HU no lo pide; pregunta 6).

## Decisions

### 1. Agregado `VentanaRenovacion` (DDD §11a)

`Domain/Agregados/VentanaRenovacion.cs`, `RaizDeAgregado<Guid>` (trae `Version`):

| Miembro | Tipo | Nota |
|---|---|---|
| `ProgramaId` | `Guid` | Solo ID |
| `Periodo` | `CodigoPeriodo` | Periodo al que se renueva |
| `Fechas` | `VentanaFechas` | Apertura y cierre en UTC-4 |
| `DefinidaPor`, `DefinidaUtc` | `Guid`, `DateTimeOffset` | Autor y fecha |

- Fábrica `VentanaRenovacion.Definir(id, programaId, periodo, apertura, cierre, autor, ahoraUtc)`. Si `cierre < apertura` lanza `ExcepcionDeDominio` con el literal **"La fecha de cierre debe ser posterior a la de apertura."** (`VENTANA_FECHAS_INCOHERENTES`) **antes** de construir `VentanaFechas`, cuyo mensaje genérico no es el de la HU. Apertura igual a cierre se acepta (ventana de un día): FA-1 solo rechaza el cierre *anterior* a la apertura (pregunta 7).
- `EstaAbierta(ahoraUtc)` = `Fechas.Contiene(ahoraUtc)`; `EstaCerrada(ahoraUtc)` = `Fechas.EstaVencida(ahoraUtc)`.
- Índice único `(programa_id, codigo_periodo)`. El handler consulta `ObtenerPorProgramaYPeriodoAsync` (DDD §19) y, si existe, responde `409 VENTANA_YA_DEFINIDA` con la ventana existente en el cuerpo; la carrera entre lectura y escritura la resuelve el índice con el mismo `409` (HU-26.1 FA-2, E10).
- No se valida que el periodo esté registrado en S2: S4 no tiene esa referencia y no hay llamada síncrona permitida. El periodo se valida con `CodigoPeriodo` y la interfaz solo ofrece los periodos que lista S2 (`GET /api/v1/periodos`). Pregunta 8.
- Definir la ventana es configuración del programa, no una decisión sobre una persona: no genera `RegistroDecision` (igual que la configuración de condiciones en S2). Autor y fecha quedan en la fila.

### 2. Entidad `SolicitudRenovacion` dentro de `Beca` (DDD §11b, §15.11)

`Domain/Agregados/SolicitudRenovacion.cs`, `Entidad<Guid>`:

| Miembro | Tipo | Nota |
|---|---|---|
| `Periodo` | `CodigoPeriodo` | Periodo de la ventana |
| `VentanaRenovacionId` | `Guid` | Ventana con la que se solicitó |
| `MontoComprometido` | `Dinero` | Monto del último tramo, fijado al enviar (R31); no se recalcula |
| `ExcedeDuracionOriginal` | `bool` | `true` si el periodo renovado excede la duración original de la beca (decisión 2b) |
| `ReservaId` | `Guid?` | Reserva de S2; solo existe si `ExcedeDuracionOriginal`. En ese caso S4 no registra la solicitud sin `reservaId` (`EVENTOS_E_INTERFACES.md`) |
| `Estado` | `EstadoSolicitudRenovacion` (`Pendiente`, `Aprobada`, `Rechazada`) | §15.11 |
| `SolicitadaPor`, `SolicitadaUtc` | `Guid`, `DateTimeOffset` | Trazabilidad |

En `Beca`:
- `ValidarSolicitudRenovacion(VentanaRenovacion ventana, DateTimeOffset ahoraUtc)`: sin cambiar estado, en este orden:
  1. `ventana.ProgramaId != ProgramaId` → `422 VENTANA_DE_OTRO_PROGRAMA` (técnico; FA-5: la API nunca ofrece esa ventana, ver decisión 5).
  2. `Estado != Activa` → **"Solo puedes solicitar la renovación con una beca activa."** (`BECA_NO_ACTIVA`, FA-4, E6).
  3. `!ventana.EstaAbierta(ahoraUtc)` → **"La ventana de renovación para {periodo} no está abierta."** (`VENTANA_NO_ABIERTA`, FA-3, E5, E8, E11).
  4. Ya existe una solicitud de la beca para ese periodo, en cualquier estado → `409 SOLICITUD_RENOVACION_DUPLICADA`, "Ya solicitaste la renovación para {periodo}." (técnico; pregunta 5).
  
  El orden 2 → 3 sigue E6 ("la ventana está abierta" pero la beca no está *Activa*).
- `SolicitarRenovacion(solicitudId, ventana, CompromisoRenovacion compromiso, Guid? reservaId, autor, ahoraUtc)`: repite la validación, exige `reservaId` si y solo si `compromiso.ExcedeDuracionOriginal`, agrega la solicitud *Pendiente*, `IncrementarVersion()` y registra el evento de dominio `RenovacionSolicitada` (DDD §16.2).
- `MontoRenovacion()`: devuelve el `MontoAprobado` del tramo más reciente de la beca (por `Periodo`). **Decidido por el usuario (17-dic-2026):** el monto es el del último tramo y el coordinador no lo cambia al aprobar. Sin tramos → `422 BECA_SIN_TRAMO` (técnico).

Una validación previa separada sigue el molde de `ValidarRevocacion`: no se reserva en S2 algo que el dominio va a rechazar.

### 2b. Reserva solo del exceso sobre la duración original (R31 + R32)

**Decidido por el usuario (17-dic-2026):** la oferta ya reservó en S2 **toda la duración** de la beca (`Oferta.MontoTotal = Monto × DuracionPeriodos`, R32), así que una renovación dentro de esa duración **no reserva de nuevo**. Solo se reserva la renovación que **excede** la duración original.

- `Beca.CalcularCompromisoRenovacion(int duracionOriginalPeriodos)` → value object `CompromisoRenovacion(Dinero Monto, bool ExcedeDuracionOriginal)`. Regla: los periodos ya otorgados son los tramos de la beca (`Tramos.Count`: el de la oferta y uno por cada renovación aprobada); el periodo que se renueva excede la duración original si `Tramos.Count >= duracionOriginalPeriodos`. Con `duracionOriginalPeriodos <= 0` lanza `ExcepcionDeDominio` técnica.
- El handler obtiene `duracionOriginalPeriodos` de la `Oferta` de la beca (`IOfertaRepository.ObtenerPorIdAsync(beca.OfertaId)`, mismo servicio y schema). No se agrega columna a `Beca` ni se toca `BecaFactory` (Leonel).
- Como el monto es el del último tramo y la oferta reservó `Monto × DuracionPeriodos`, el exceso es siempre el periodo completo: la reserva es por `Monto` y `duracionPeriodos = 1`, como ya implementa S2.
- *Cubierta:* sin llamada a S2, sin `reservaId`, sin compensación; el presupuesto disponible no cambia (spec "Renovación dentro de la duración original").
- *Excede:* reserva síncrona S4 → S2 antes de registrar (decisión 3).

### 3. Orden de la operación y compensación (DDD D-1, ADR-02, ADR-26)

`SolicitarRenovacionHandler` (delgado):
1. Autoriza al becario dueño (decisión 5), carga `Beca` y la ventana `(beca.ProgramaId, codigoPeriodo)`; si no hay ventana → `422 VENTANA_NO_ABIERTA` con el mismo literal de FA-3.
2. Idempotencia previa: si la beca ya tiene una solicitud con ese `operationId` (columna `operation_id`), devuelve la existente.
3. `beca.ValidarSolicitudRenovacion(ventana, ahora)`; carga la `Oferta` de la beca y calcula `compromiso = beca.CalcularCompromisoRenovacion(oferta.DuracionPeriodos)`.
4. **Solo si `compromiso.ExcedeDuracionOriginal` — transacción 1 (S2):** `IClienteReservasS2.ReservarRenovacionAsync(programaId, becaId, codigoPeriodo, monto, moneda, operationId)` → `POST /internal/v1/fondos/reservas/renovaciones` (scope `fondos.reservar`). El esquema del comando no cambia; cambia su significado: **solo el exceso sobre la duración original** (se actualiza la descripción en `openapi-interno.yaml` y §"Reserva de presupuesto" de `EVENTOS_E_INTERFACES.md`). Si la renovación está cubierta se salta este paso y el 6. Traducción:
   - `409` con código `PRESUPUESTO_INSUFICIENTE` → `409` con el literal **"El programa no tiene presupuesto disponible para renovar."** (HU-26.2 FA-2/FA-7 trasladados al envío por R31; C19 ya fija que la segunda solicitud concurrente se rechaza).
   - `409 RESERVA_DUPLICADA` → `409 SOLICITUD_RENOVACION_DUPLICADA`.
   - Timeout, `5xx` o sin respuesta → `503` fail closed, sin registrar nada.
5. **Transacción 2 (S4):** `beca.SolicitarRenovacion(...)` + `RegistroDecision` `RENOVACION_SOLICITADA` + `RenovacionSolicitada.v1` + `DecisionRegistrada.v1` con `UnidadAtomicaDecisiones`.
6. Solo si hubo reserva: si la transacción 2 falla (concurrencia de `Version`, índice único, error de dominio), se compensa con `LiberarReservaAsync(reservaId, operationId derivado, "COMPENSACION")` de forma silenciosa, como `EmitirOfertaHandler`. Si la compensación también falla, el conciliador de S2 la libera a los 30 minutos porque el vínculo responde `false`.

*Alternativa descartada:* registrar la solicitud y reservar por evento. D-1 exige que lo que reduce lo disponible se haga primero y de forma síncrona.

### 4. Vínculo de reservas de renovación (ADR-26)

`ConsultarVinculoReservaHandler` busca primero la oferta y, si no la encuentra, la solicitud por `reserva_id` (`IBecaRepository.ObtenerPorReservaRenovacionAsync`). Respuesta: `existeVinculo = true`, `tipoVinculo = SOLICITUD_RENOVACION`, `recursoId = solicitudId`. Los valores ya están en `openapi-interno.yaml`. Solo aplica a las renovaciones que excedieron la duración original, las únicas con reserva propia. **Sin este paso el conciliador de S2 libera esas reservas a los 30 minutos**, por eso va en este cambio y no en otro.

### 5. Autorización (RF-37, HU-26.1 FA-5)

| Operación | Quién | Si no aplica |
|---|---|---|
| Definir y consultar la ventana de un programa | Coordinador con el programa en `ProgramasAsignados` | `403 PROGRAMA_NO_ASIGNADO` |
| Consultar la renovación de una beca | Becario dueño (cédula, `EsBecarioDueno`) o coordinador del programa | `404` (la beca se trata como inexistente, igual que en RF-21) |
| Solicitar la renovación | Solo el becario dueño | `404` |

La ventana que ve el becario se busca **por el `ProgramaId` de su beca**, nunca por un `programaId` recibido, así que nunca ve ni usa la de otro programa (Anexo A HU-26.1: filtro en la consulta de datos).

### 6. Consulta de la renovación de una beca (HU-26.1 E3, E9)

`GET /api/v1/becas/{becaId}/renovacion` devuelve la ventana "vigente" del programa de la beca: la abierta ahora; si no hay, la próxima por abrir; si no, la última cerrada. Incluye `estadoVentana` (`ABIERTA`, `PROXIMA`, `CERRADA`), las fechas, el periodo y la solicitud de la beca para ese periodo si existe. Sin ninguna ventana responde `200` con `ventana = null` y `mensaje = "Aún no hay una ventana de renovación definida para tu programa."` (E3 no fija el texto; es técnico).

### 7. Evento de integración nuevo

| Evento | Productor | Consumidores | Versión | Payload |
|---|---|---|---|---|
| `RenovacionSolicitada.v1` | S4 | S2 (vincular la reserva solo si `ReservaId` no es nulo; opcional, el conciliador ya vincula), S6 (aviso al coordinador, RF-29) | 1 | `SolicitudRenovacionId, BecaId, PostulanteId, ProgramaId, CodigoPeriodo, Guid? ReservaId, bool ExcedeDuracionOriginal, Monto, Moneda` |
| `DecisionRegistrada.v1` | S4 | S6 | 1 | Sin cambio; nuevo tipo `RENOVACION_SOLICITADA` en la línea de tiempo (HU-28.1) |

`RenovacionSolicitadaV1` va en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`. El `MAPEO_34_EVENTOS_DOMINIO.csv` ya lo marca como de integración con consumidor S6.

### 8. `RegistroDecision`

`RENOVACION_SOLICITADA`, sujeto `BECA`, actor usuario `BECARIO`, `programaId`, `propietarioUsuarioId = PostulanteId`, `estadoNuevo = PENDIENTE`, `CorrelationId = operationId`, `datosJson = {solicitudId, codigoPeriodo, monto, moneda, excedeDuracionOriginal, reservaId?}`.

### 9. Persistencia (migración `AgregarSolicitudesRenovacion`, schema `s4_becas`)

- `ventanas_renovacion`: `id`, `programa_id`, `codigo_periodo`, `apertura`, `cierre`, `definida_por`, `definida_utc`, `version`; único `(programa_id, codigo_periodo)`.
- `solicitudes_renovacion` (`OwnsMany`/colección de `Beca`, FK `beca_id` en cascada): `id`, `beca_id`, `ventana_renovacion_id`, `codigo_periodo`, `monto`, `moneda`, `excede_duracion_original`, `reserva_id` (nullable; único filtrado `WHERE reserva_id IS NOT NULL`), `operation_id`, `estado`, `solicitada_por`, `solicitada_utc`; único `(beca_id, codigo_periodo)`.

### 10. API pública (`contracts/openapi.yaml`, tag S4)

| Ruta | Actor | Respuestas |
|---|---|---|
| `POST /api/v1/becas/renovaciones/ventanas` `{programaId, codigoPeriodo, apertura, cierre}` | Coordinador del programa | `201`, `403`, `409` ya definida (con la existente), `422` fechas incoherentes |
| `GET /api/v1/becas/renovaciones/ventanas?programaId&codigoPeriodo` | Coordinador del programa | `200`, `403`, `404` |
| `GET /api/v1/becas/{becaId}/renovacion` | Becario dueño o coordinador | `200`, `404` |
| `POST /api/v1/becas/{becaId}/renovaciones` `{codigoPeriodo, operationId}` (ruta existente; se agrega `operationId` a `RenovarCommand`) | Becario dueño | `201 {solicitudId, estado, codigoPeriodo, montoComprometido, moneda, solicitadaUtc}`, `404`, `409`, `422`, `503` |

Las rutas literales (`renovaciones/...`) no chocan con `{becaId:guid}`, igual que `GET /api/v1/becas/historial`. YARP ya enruta `/api/v1/becas` a S4.

*Observación:* `gateway/Ascenso.Gateway/appsettings.json` enruta `/api/v1/renovaciones/**` a **S5**, aunque la renovación es de S4 (ADR-02). Este cambio no usa ese prefijo y no lo toca; se anota como acuerdo con el equipo.

## Risks / Trade-offs

- **[Reserva solo del exceso (decidido por el usuario, 17-dic-2026)]** → Una renovación dentro de la duración original usa el presupuesto que la oferta ya comprometió (R32) y no reserva nada; solo la que excede esa duración reserva en S2. Si se rechaza una renovación cubierta, el presupuesto que la oferta reservó para ese periodo sigue ocupado: la beca queda *Inactiva* al cierre y conserva su presupuesto y su cupo (R27). Cambia el significado del contrato de reserva de renovación (acuerdo con Jesús).
- **[Cálculo de la duración consumida]** → Se cuenta con los tramos de la beca. Hoy `BecaFactory` crea solo el tramo del primer periodo y cada renovación aprobada agrega uno, así que `Tramos.Count` es el número de periodos otorgados. Si Leonel cambiara la fábrica para crear todos los tramos de la duración al otorgar, la regla debe pasar a contar los tramos de origen `Renovacion`; queda en el acuerdo con Leonel.
- **[Reserva sin solicitud]** → Si S4 cae entre la reserva y el registro, el conciliador de S2 libera la reserva a los 30 minutos (vínculo `false`). Si S4 no responde, S2 no libera (fail closed).
- **[Pico de solicitudes en la ventana]** (Anexo A HU-26.1) → La solicitud toca un solo agregado `Beca` y una fila de `PresupuestoPrograma` en S2. La contención está en S2, que ya reintenta por `Version`.
- **[Agregado compartido con Leonel]** → Solo se agrega una colección y métodos en `Beca.cs`; el constructor gana un parámetro opcional final `solicitudesRenovacion`, compatible con las llamadas actuales.

## Migration Plan

1. Desplegar `Ascenso.Contracts` con `RenovacionSolicitadaV1` (aditivo).
2. Aplicar la migración `AgregarSolicitudesRenovacion` con `deploy/migrar-bd.*` (dos tablas nuevas).
3. Desplegar S4. S2 no cambia.
4. **Rollback:** apagar las rutas nuevas; las tablas son aditivas. Las reservas por exceso ya creadas siguen vinculadas y se liberan al rechazar (cambio 2) o a mano con la ruta privada de liberación.

## Open Questions

Lista común de RF-26 (los cambios 2 y 3 la referencian por número). Ninguna se especifica en `specs/` como regla del cliente si sigue abierta (regla de no invención).

1. **Decidido por el usuario (17-dic-2026).** El monto de la renovación es el del último tramo de la beca y se fija al enviar la solicitud (R31); el coordinador no lo cambia al aprobar. **Sigue abierta para el cliente:** HU-26.2 paso 3 y E15 (el coordinador asigna un monto, que puede ser mayor, al aprobar; C1 "después se le puede asignar más dinero"; Anexo B HU-26.1 #3 y HU-26.2 #4). E15 queda fuera hasta que el cliente responda.
2. **Decidido por el usuario (17-dic-2026).** Doble compromiso R32/R31: no se reserva de nuevo dentro de la duración original; solo se reserva la renovación que la excede (decisión 2b). Requiere el acuerdo con Jesús para cambiar el contrato de reserva de renovación a "solo exceso sobre la duración original".
3. **Aceptado provisionalmente por el usuario (17-dic-2026); abierta para el cliente.** Anexo B HU-12.2 #2: ¿plazo máximo para una solicitud pendiente antes de liberar su reserva? No se implementa ninguno: la reserva dura hasta que se resuelve.
4. **Aceptado provisionalmente por el usuario (17-dic-2026); abierta para el cliente.** Anexo B HU-26.1 #2: ¿una ventana por programa y periodo aunque el programa tenga becarios de varias universidades con fechas distintas (C4)? Provisional: una por programa y periodo, como dice la regla de la HU.
5. **Aceptado provisionalmente por el usuario (17-dic-2026); abierta para el cliente.** Anexo B HU-26.1 #1: ¿más de una solicitud por beca y periodo? Provisional: una sola, en cualquier estado.
6. **Aceptado provisionalmente por el usuario (17-dic-2026); abierta para el cliente.** ¿Se puede modificar una ventana ya definida? HU-26.1 solo muestra la existente (FA-2). Provisional: no se modifica.
7. **Aceptado provisionalmente por el usuario (17-dic-2026); abierta para el cliente.** Ventana de un día (apertura = cierre): se acepta, porque FA-1 solo rechaza el cierre anterior a la apertura, aunque el mensaje dice "posterior".
8. **Aceptado provisionalmente por el usuario (17-dic-2026); acuerdo con Jesús.** S4 no puede comprobar que el periodo esté registrado. Provisional: la interfaz solo ofrece los periodos de S2; un evento `PeriodoAbierto.v1` queda como alternativa.
9. **Aceptado provisionalmente por el usuario (17-dic-2026).** La ventana "vigente" que ve el becario (decisión 6) es una regla de presentación propuesta por el equipo.
