# Design

## Context

Este cambio completa la capacidad `ofertas` en `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/`) implementando `RF-15` (`HU-15.1` emitir y consultar oferta; `HU-15.2` expirar oferta vencida) y la conciliación segura `S2 -> S4` (`ADR-26`).

### Activos ya existentes que se reutilizan del esqueleto de `RF-16` y de otros servicios
- **Agregado `Oferta`** (`Ascenso.S4.Becas.Domain/Ofertas/Oferta.cs`): ya posee todas las propiedades de emisión (`PostulacionId`, `PostulanteId`, `ProgramaId`, `UniversidadId`, `CicloId`, `ReservaId`, `Periodo`, `Monto`, `DuracionPeriodos`, `ExigeCompromiso`, `Condiciones`, `FechaLimite`, `CartaReferencia`, `Estado`, `Version`), el cálculo `MontoTotal` y el método `Expirar(DateTimeOffset ahoraUtc)`.
- **Eventos de dominio**: `OfertaEmitida` y `OfertaExpirada` ya existen en `Ascenso.S4.Becas.Domain/Ofertas/EventosDominioOferta.cs`.
- **Value Objects en `Ascenso.SharedKernel`**: `FechaLimite` (evaluación en `UTC-4` hasta las `23:59`, `R20`), `ReferenciaArchivo` (`ADR-06`, prohíbe URLs públicas `http://`/`https://`), `CodigoPeriodo`, `Dinero`, `Justificacion`.
- **Contratos de eventos en `Ascenso.Contracts`**: `OfertaEmitidaV1` y `OfertaExpiradaV1` ya existen en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`.
- **Infraestructura en `S4`**: tabla `s4_becas.ofertas`, `OfertasController`, `UnidadTrabajoOfertasEfCore` (`RegistroDecision` + Outbox en la misma transacción), `ProveedorTokenServicioKeycloak` y `TareasProgramadasS4` (`Hangfire` configurado sobre PostgreSQL en schema `s4_becas`).
- **Servicios externos listos en `S2` (`Ascenso.S2.CatalogoFondos`)**:
  - Endpoints internos `POST /internal/v1/fondos/reservas` y `POST /internal/v1/fondos/reservas/{reservaId}/liberar` ya implementados en `Ascenso.S2.CatalogoFondos.Api/Program.cs` (`ReservarOfertaInternaHandler`, `LiberarReservaInternaHandler`).
  - Cliente reconciliador `ConsultorVinculoReservaS4Http` en `S2` que ya invoca `GET /internal/v1/reservas/{reservaId}/vinculo`.

## Goals / Non-Goals

**Goals:**
- Implementar la emisión de ofertas (`OfertaFactory.Emitir`, `EmitirOfertaHandler`, `POST /api/v1/ofertas`) cumpliendo `DDD_v3.3 §16.4a`: transacción en `S2` para reservar presupuesto por toda la duración (`R32`) + guardado de carta en puerto documental + transacción en `S4` para persistir `Oferta`, `RegistroDecision` (`OFERTA_EMITIDA`) y `OfertaEmitidaV1`, con compensación automática (`COMPENSACION`) hacia `S2` ante fallo de almacenamiento o persistencia.
- Exponer `GET /api/v1/ofertas/{ofertaId}` (`ConsultarOfertaHandler`) para que el postulante titular o coordinador del programa consulte los términos vigentes o el mensaje de expiración tras las `23:59 UTC-4`.
- Implementar la expiración automática (`ExpirarOfertasVencidasHandler` + job `Hangfire` `ExpirarOfertasVencidasJob`) con consistencia bajo concurrencia (`Version` de `Oferta`), actor `Sistema` (`RegistroDecision.CrearAutomatica`, `RF-35`), `OfertaExpiradaV1` y liberación en `S2` (`EXPIRACION`).
- Exponer `GET /internal/v1/reservas/{reservaId}/vinculo` (`ReservasInternasController`) para completar el circuito `S2 -> S4` de `ADR-26`.
- Documentar claramente en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` qué queda conectado directamente (`S2`, `Hangfire`, `Ascenso.Contracts`) y qué queda desacoplado/simulado (`Firebase Storage`, proyección de `PostulacionSeleccionadaV1` y lista de espera en `S3`, sincronización de condiciones en `ReferenciaPrograma` desde `S2`, consumidores `S6`).

**Non-Goals:**
- No implementar `S3` (`Postulacion`, ranking `HU-09.2` ni lógica de selección del siguiente candidato de lista de espera `HU-10.2` / `HU-15.2` Escenarios 2, 3 y 7); esa responsabilidad vive en `S3` al consumir `OfertaExpiradaV1` y `CupoLiberadoV1`, lo cual queda delimitado en `INTEGRACION_EQUIPO.md`.
- No conectar credenciales reales de Firebase Storage ni crear infraestructura fuera de `services/Ascenso.S4.Becas/` y `contracts/openapi.yaml`.
- No modificar `Ascenso.Contracts`, `Ascenso.SharedKernel`, `S1`, `S2`, `S3`, `S5` ni `S6`.

## Decisions

### 1. Modelo de dominio y fábrica (`DDD_v3.3 §17`, `ADR-12`, `ADR-16`)
- **`OfertaFactory.Emitir(...)`** en `Ascenso.S4.Becas.Domain/Ofertas/OfertaFactory.cs`:
  - Recibe los datos validados del caso de uso (`ofertaId`, `postulacionId`, `postulanteId`, `programaId`, `universidadId`, `cicloId`, `reservaId`, `CodigoPeriodo`, `Dinero montoPorPeriodo`, `duracionPeriodos`, `exigeCompromiso`, `CondicionesPermanencia?`, `FechaLimite`, `ReferenciaArchivo carta`, `ahoraUtc`, `permitirFechaLimiteEnMismoDia`).
  - Valida que `Condiciones` no sea nula (`"El programa no tiene condiciones de permanencia definidas."`, código `PROGRAMA_SIN_CONDICIONES`), que la fecha límite no esté vencida respecto a `ahoraUtc` (`UTC-4`, `R20`), crea `Oferta` en estado `Pendiente` y registra `OfertaEmitida(ofertaId, postulacionId, ahoraUtc)`.
- **Mensajes literales (`MensajesOferta.cs`)**: se centralizan los textos exigidos por los escenarios de `HU-15.1` y `HU-15.2`:
  - `"El programa no tiene condiciones de permanencia definidas."` (`PROGRAMA_SIN_CONDICIONES`)
  - `"No se pudo guardar la carta de otorgamiento. Intenta de nuevo."` (`CARTA_NO_GUARDADA`)
  - `"No tienes permiso para gestionar este programa."` (`PROGRAMA_NO_ASIGNADO`)
  - `"Esta postulación ya tiene una oferta pendiente."` (`OFERTA_DUPLICADA_PENDIENTE`)
  - `"oferta expirada"` (motivo estándar de `RegistroDecision` en `HU-15.2` E6)

### 2. Flujo de emisión, idempotencia y compensación (`DDD_v3.3 §16.4a`, `ADR-02`, `ADR-06`, `ADR-13`)
- **`EmitirOfertaCommand(ActorActual? Actor, Guid PostulacionId, DateOnly FechaLimite, Guid OperationId)`**:
  1. **Autorización (`RF-37`)**: solo rol `COORDINADOR` (becarios/postulantes/evaluadores reciben `403`, `ACCESO_DENEGADO_OFERTA`). Sin OTP ni 2FA en la operación (`HU-15.1` E12).
  2. **Idempotencia previa**: si ya existe una emisión registrada para `(POSTULACION, postulacionId, OFERTA_EMITIDA, operationId)` y la oferta ya existe en `S4`, devuelve el resultado idempotente existente sin volver a reservar ni reemitir carta.
  3. **Validación de postulación seleccionada (`S3` proyectado localmente)**: consulta `IConsultaPostulacionSeleccionada.ObtenerPorPostulacionIdAsync(postulacionId)`. Si no existe o no fue seleccionada → `404`/`422`; si su estado no es `EnEvaluacion` (p. ej. `Retirada`, `NoElegible`, `Rechazada`) → `409` informando su estado actual (`HU-15.1` FA-7 / E11).
  4. **Validación de programa asignado y condiciones (`RF-37`, `HU-15.1` E2/E7)**: verifica que el coordinador tenga `programaId` asignado (si `Actor.ProgramasAsignados` está informado y no contiene `programaId`, devuelve `403` `"No tienes permiso para gestionar este programa."`) y consulta `IReferenciaProgramaOferta`. Si `!programa.TieneCondicionesPermanencia` o condiciones nulas → `422` `"El programa no tiene condiciones de permanencia definidas."`.
  5. **Unicidad de oferta pendiente (`HU-15.1` E8)**: verifica `IOfertaRepository.ExistePendientePorPostulacionAsync(postulacionId)` (respaldado además por índice único parcial en PostgreSQL sobre `(postulacion_id, ciclo_id)` donde `estado = 'Pendiente'`). Si ya hay una pendiente → `409` `"Esta postulación ya tiene una oferta pendiente."`.
  6. **Reserva autoritativa en `S2` (`POST /internal/v1/fondos/reservas`, `R32`)**: llama `IClienteReservasS2.ReservarOfertaAsync(programaId, postulacionId, cicloId, operationId, codigoPeriodo)`. `S2` decide autoritativamente `MontoTotal`, `DuracionPeriodos` y `Moneda`, verificando cupo de convocatoria, cupo del programa, presupuesto disponible (descontando ofertas pendientes, E13) y fecha de cierre universitario (`HU-12.1`). Ante indisponibilidad o conflicto de presupuesto/cupo, `S4` no guarda carta ni registra decisión y propaga el motivo exacto devuelto por `S2` (`HU-15.1` E3).
  7. **Guardado de carta + persistencia atómica con compensación (`ADR-06`, `HU-15.1` E4)**:
     - Calcula el `Dinero` por periodo (`MontoTotal / DuracionPeriodos`) y llama a `IAlmacenamientoArchivos.GuardarCartaOfertaAsync(...)`. Si falla, ejecuta `IClienteReservasS2.LiberarReservaAsync(reservaId, operationIdCompensacion, "COMPENSACION")` y lanza `"No se pudo guardar la carta de otorgamiento. Intenta de nuevo."`.
     - Crea la `Oferta` vía `OfertaFactory.Emitir(...)` y persiste junto con `RegistroDecision.Crear` (`OFERTA_EMITIDA`, `POSTULACION`, `postulacionId`, `Actor`, motivo de otorgamiento, `CorrelationId = operationId`) y evento de integración `OfertaEmitidaV1` vía `IUnidadTrabajoOfertas.ConfirmarDecisionAsync`.
     - Si falla la persistencia en `S4` (p. ej. violación de índice único por carrera simultánea), ejecuta la compensación hacia `S2` (`COMPENSACION`) antes de propagar el error; si además cayese el proceso antes de compensar, `S2` cuenta con `GET /internal/v1/reservas/{reservaId}/vinculo` (`ADR-26`).

### 3. Consulta de oferta (`GET /api/v1/ofertas/{ofertaId}`)
- **`ConsultarOfertaHandler`**:
  - Autoriza únicamente al postulante titular (`oferta.PostulanteId == actor.UsuarioId`) o al coordinador responsable del programa (`COORDINADOR` asignado a `oferta.ProgramaId`). Cualquier otro actor recibe `403`.
  - Evalúa `EstaExpirada = oferta.EstaExpirada(ahoraUtc)`. Si está expirada (`Estado == Expirada` o `Pendiente && FechaLimite.Vencida(ahoraUtc)`), retorna `PuedeResponder = false` y `MensajeEstado = $"Esta oferta expiró el {oferta.FechaLimite.Fecha:dd/MM/yyyy}."` (`HU-15.1` E6). Si está vigente `Pendiente`, `PuedeResponder = (actor.UsuarioId == oferta.PostulanteId)` y expone monto por periodo, duración, monto total, condiciones de permanencia, fecha límite y ruta de carta (`HU-15.1` E5).

### 4. Expiración automática y carrera de concurrencia (`HU-15.2`, `ADR-12`, `ADR-16`)
- **`ExpirarOfertasVencidasHandler`** invocado por `ExpirarOfertasVencidasJob` (Hangfire en `TareasProgramadasS4`, cron configurable en `Hangfire:CronExpiracionOfertas`, por defecto `"*/5 * * * *"`):
  - Consulta en BD todas las `Oferta` en estado `Pendiente` (no consulta ni toca ofertas `Aceptada`, `Rechazada` ni `Expirada`, cumpliendo E4) cuyo `FechaLimite` ya venció según `IRelojNegocio.AhoraUtc` (`UTC-4`, día incluido hasta las `23:59:59.999`).
  - Procesa **una oferta por transacción** (un agregado por transacción, `DDD_v3.3 §16.4`):
    - Llama `oferta.Expirar(ahoraUtc)`.
    - Registra `RegistroDecision.CrearAutomatica` (`OFERTA_EXPIRADA`, sujeto `POSTULACION` / `postulacionId`, justificación `"oferta expirada"`, actor `Sistema`, sin OTP/2FA).
    - Agrega al Outbox `OfertaExpiradaV1(oferta.Id, oferta.ReservaId, oferta.PostulacionId, oferta.ProgramaId, oferta.CicloId, oferta.MontoTotal.Cantidad, oferta.Monto.Moneda)` y llama `IUnidadTrabajoOfertas.ConfirmarDecisionAsync(...)`.
    - **Carrera contra aceptación/rechazo (`HU-15.2` E5)**: si entre la lectura y el commit un postulante aceptó o rechazó la oferta en paralelo, el token de concurrencia optimista `Version` provoca `ExcepcionDeDominio("CONCURRENCIA_OFERTA")` / `DbUpdateConcurrencyException`; el handler descarta ese cambio y **no** libera la reserva en `S2` ni emite `OfertaExpiradaV1`.
    - Si la expiración en `S4` se confirma, invoca `IClienteReservasS2.LiberarReservaAsync(oferta.ReservaId, operationIdDeterministicoDeExpiracion, "EXPIRACION")` de forma idempotente (si `S2` estuviera temporalmente caído, el siguiente ciclo o la reconciliación/consumo de `OfertaExpiradaV1` completa la liberación sin perder la expiración local).

### 5. Cliente HTTP `S4 -> S2`, token por scope y conciliación `S2 -> S4` (`ADR-02`, `ADR-26`)
- **Generalización de `IProveedorTokenServicio`**:
  - El método existente `ObtenerTokenAsync(CancellationToken ct = default)` permanece compatible con `ValidadorOtpS1Http` (llamando con scope por defecto `otp.consumir` y clave estática `ServiciosInternos:S1TokenServicio`), y se añade sobrecarga `ObtenerTokenAsync(string scope, string? claveTokenEstaticoOpcional = null, CancellationToken ct = default)` con caché independiente por scope para solicitar tokens `fondos.reservar` y `fondos.liberar` en Keycloak (`ServiciosInternos:Keycloak`) o usar `ServiciosInternos:S2TokenServicio` en desarrollo.
- **`ClienteReservasS2Http`** (`Infrastructure/Integracion/ClienteReservasS2Http.cs`):
  - Lee `ServiciosInternos:S2CatalogoBaseUrl`. Timeout de `3 s`, sin reintentos en `POST` (la idempotencia en `S2` usa `operationId`), fail closed (`503` si `S2` no responde o falta configuración; propaga el `detail` de `ProblemDetails` de `S2` en `409`/`422` para `HU-15.1` E3).
- **`ReservasInternasController`** (`GET /internal/v1/reservas/{reservaId}/vinculo`):
  - Valida JWT/scope `ofertas.consultar-vinculo` o cabecera interna de servicio configurable (análogo al validador de frontera privada de `S2`, con opción de bypass controlado en tests de integración) y consulta `IOfertaRepository.ObtenerPorReservaIdAsync(reservaId)`. Responde `EstadoVinculoReservaResponse` (`reservaId`, `existeVinculo`, `tipoVinculo: "OFERTA" | "NINGUNO"`, `recursoId`, `consultadoEnUtc`) alineado con `ConsultorVinculoReservaS4Http` de `S2` y `contracts/openapi-interno.yaml`.

### 6. Puertos desacoplados / simulados y actualización de modelo en `s4_becas`
- **`IAlmacenamientoArchivos` + `AlmacenamientoArchivosSimulado`**:
  - Puerto en `Application/Ofertas`: `Task<ReferenciaArchivo> GuardarCartaOfertaAsync(SolicitudCartaOferta solicitud, CancellationToken ct)`.
  - Adaptador local `AlmacenamientoArchivosSimulado` devuelve `new ReferenciaArchivo($"ofertas/{solicitud.ProgramaId:D}/{solicitud.OfertaId:D}/carta-otorgamiento.pdf")` (ruta privada, sin URL pública) listo para sustituirse por `AdaptadorFirebaseStorage` real en infraestructura.
- **Proyección `ReferenciaPostulacionSeleccionada`** (`s4_becas.postulaciones_seleccionadas`):
  - Campos: `PostulacionId` (PK), `PostulanteId`, `ProgramaId`, `UniversidadId`, `CicloId`, `CodigoPeriodo`, `OrigenSeleccion`, `EstadoPostulacion` (`"EnEvaluacion"`, `"Retirada"`, etc.), `ActualizadoUtc`.
  - Unifica `IConsultaPostulacionSeleccionada` (`RF-15`) y reemplaza/completa `ConsultaEstadoPostulacionPorDefecto` (`RF-16`) de modo que cuando la postulación exista en `s4_becas.postulaciones_seleccionadas` verifique su estado real (bloqueando `Retirada`, `NoElegible`, etc. tanto al emitir en `RF-15` como al aceptar en `RF-16`), manteniendo compatibilidad hacia atrás en `RF-16` cuando aún no exista fila sembrada en pruebas heredadas.
- **Ampliación de `ReferenciaPrograma`** (`s4_becas.referencia_programas`):
  - Se agregan columnas `exige_compromiso` (`bool`, default `false`), `tiene_condiciones_permanencia` (`bool`, default `true` para compatibilidad con siembra previa de `RF-16`, explícito en nuevas proyecciones), `promedio_minimo` (`string?`), `horas_servicio` (`int?`) y `reportes_exigidos` (`string?`).
- **Migración EF Core**: nueva migración `AgregarEmisionYProyeccionOfertas` sobre `BecaDbContext` con tabla `postulaciones_seleccionadas`, columnas nuevas de `referencia_programas`, e índice único parcial `ux_ofertas_postulacion_ciclo_pendiente` (`estado = 'Pendiente'`).

### 7. Eventos de integración
| Evento | Versión | Productor | Consumidores esperados | Cuándo se emite |
|---|---|---|---|---|
| `OfertaEmitida.v1` (`OfertaEmitidaV1`) | `1` | `S4` | `S6` (correo al postulante `HU-15.1` E5 y proyección) | En la misma transacción que persiste la `Oferta` en `Pendiente` |
| `OfertaExpirada.v1` (`OfertaExpiradaV1`) | `1` | `S4` | `S3` (pasar postulación a *Retirada* y sugerir lista de espera `HU-10.2`), `S6` (auditoría/aviso), `S2` (respaldo de liberación) | En la misma transacción en que `Oferta.Expirar` transiciona a `Expirada` |
| `DecisionRegistrada.v1` | `1` | `S4` | `S6` (auditoría `RF-36`) | Con cada `RegistroDecision` (`OFERTA_EMITIDA` y `OFERTA_EXPIRADA` con actor `Sistema`) |

### 8. Mapa de integración directa vs simulación (`INTEGRACION_EQUIPO.md`)
- **Conexión directa ya operativa**: `S4 -> S2` (`POST /internal/v1/fondos/reservas` y `POST .../liberar`), `S2 -> S4` (`GET /internal/v1/reservas/{reservaId}/vinculo`), `Hangfire` en `s4_becas` y esquemas `Ascenso.Contracts`.
- **Pendiente / desacoplado por compañeros**:
  - *Infraestructura externa*: implementar `AdaptadorFirebaseStorage` real detrás de `IAlmacenamientoArchivos`.
  - *Diego y Daniel (`S3`)*: publicar `PostulacionSeleccionada.v1` y cambios de estado hacia consumidor Inbox en `s4_becas.postulaciones_seleccionadas`; consumir `OfertaExpiradaV1` en `S3` para transicionar la postulación a *Retirada* y ejecutar la evaluación de lista de espera (`HU-15.2` Escenarios 2, 3 y 7: siguiente candidato o cierre por fecha de inicio de inscripciones de su universidad).
  - *Jesús (`S2`)*: sincronizar `referencia_programas` (`ExigeCompromiso` y condiciones de permanencia) vía eventos de `Programa`.
  - *Daniel (`S6`)*: consumir `OfertaEmitidaV1` y `OfertaExpiradaV1`.

## Risks / Trade-offs

- **Riesgo de caída entre `S2.ReservarOferta` y `S4.ConfirmarDecision` sin compensación inmediata**: si el proceso cae justo después de guardar la carta o antes de compensar la reserva en `S2`, el reconciliador `ConsultorVinculoReservaS4Http` de `S2` consultará `GET /internal/v1/reservas/{reservaId}/vinculo` tras el plazo de gracia (`30 min`), recibirá `existeVinculo = false` y liberará la reserva huérfana de forma segura (`ADR-26`).
- **Trade-off en `ConsultaEstadoPostulacionPorDefecto`**: para no romper pruebas integradas de `RF-16` que siembran únicamente `Oferta` sin fila en `postulaciones_seleccionadas`, el adaptador combinado devolverá el estado real si la fila existe en `postulaciones_seleccionadas`, y solo asumirá `EnEvaluacion = true` para `RF-16` cuando no exista fila; en cambio, **`EmitirOferta` (`RF-15`) exigirá explícitamente** la existencia de la selección en `postulaciones_seleccionadas`.
- **Preguntas abiertas del Anexo B (no bloqueantes para implementación)**:
  - *HU-15.1 #1*: nivel de configuración de la fecha límite → la recibe el comando/endpoint (`OfertaRequest.fechaLimite`, formato `date` interpretado a las `23:59 UTC-4`).
  - *HU-15.1 #2*: obligatoriedad previa de condiciones en `S2` → `S4` valida igualmente y responde el literal de `FA-1` por defensa en profundidad.
  - *HU-15.1 #3*: alcance del compromiso presupuestario → ya resuelto por `R32`/`A2` (toda la duración de la beca en `S2`).
  - *HU-15.1 #4*: dos ofertas pendientes simultáneas de programas completos → la emisión no bloquea entre programas distintos; la regla de no doble beneficio (`C2`) se aplica de forma atómica al aceptar en `RF-16`.
  - *HU-15.2 #1*: mecanismo de expiración → tarea programada `Hangfire` + evaluación perezosa en consulta (`GET /api/v1/ofertas/{ofertaId}` e intentos tardíos de `Aceptar`/`Rechazar`).
  - *HU-15.2 #2*: omitir o proponer siguiente en lista de espera si ya tiene beca completa → pertenece a la lógica de lista de espera en `S3` (`HU-10.2`), sin impedir que `S4` expire e informe.
  - *HU-15.2 #3*: expiración manual antes de fecha límite → fuera de alcance del PRD; no se habilita endpoint manual.
