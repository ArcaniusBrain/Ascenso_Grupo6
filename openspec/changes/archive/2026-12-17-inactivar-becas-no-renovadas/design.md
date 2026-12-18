# Design

## Context

Tercero de los tres cambios de **RF-26** (división y preguntas 1–9 en `openspec/changes/solicitar-renovacion-beca/design.md`; 10–14 en `resolver-solicitud-renovacion/design.md`). Parte de `VentanaRenovacion` y `SolicitudRenovacion` (cambio 1) y de la resolución de solicitudes (cambio 2).

**Fuentes en tensión y cómo se resuelven:**

| Fuente | Dice | Precedencia |
|---|---|---|
| HU-26.2 pasos 6–8, E4, regla "Sin definir en el PRD" | El coordinador confirma caso por caso; no hay disparador automático porque el momento estaba sin definir | 1 (HU), escrita antes de la Ronda 5 |
| **R38** (Ronda 5, 21/11/2026) | La beca no renovada pasa a *Inactiva* **en la fecha de cierre** de la ventana | 1 (decisión del cliente), posterior y específica |
| DDD v3.3 DDD-08, §15.2, §16.2; `pendientes-v1.3.md` A8 y C2 (cerrados) | Único disparador: proceso programado en la fecha de cierre (`Beca.InactivarPorNoRenovacion`); `IniciarNuevoPeriodo()` solo activa *Renovada* | 2 |

R38 responde justo la pregunta que la HU dejaba abierta ("en qué momento queda *Inactiva*"), así que manda R38. Lo que la HU fija y R38 no contradice se conserva: la lista de becas sin solicitud (E6), la excepción con justificación (E5, E12), el literal de la justificación (paso 8) y el control por programa (E14). Lo que deja de aplicar es la confirmación manual; E4 se especifica con el disparador de R38. **Pregunta 15.**

**Estado de S4:** `TransicionesBeca` ya permite *Activa* → *Inactiva*. `TareasProgramadasS4` registra trabajos recurrentes con cron configurable (`*/5 * * * *` para la expiración de ofertas). `ConsumidorEventosBecaRabbitMqWorker` ya anuncia que RF-26 agregará `BecaInactivada.v1` a sus routing keys, y `PoliticaEstadoBeca.CuentaComoActiva(Inactiva)` ya devuelve `false`. `TipoDecision` tiene `INACTIVACION`, pero no un tipo para la excepción.

## Goals / Non-Goals

**Goals:**
- Un solo disparador de la inactivación por no renovación, asíncrono, paginado, reanudable e idempotente (Anexo A HU-26.2).
- Excepción del programa con justificación, sin inventar su configuración.
- La beca inactivada sale del doble beneficio.

**Non-Goals:**
- En qué consiste la excepción del programa, dónde se configura y qué pasa después con la beca exceptuada (Anexo B HU-26.2 #1, pregunta 16).
- Salir de *Inactiva* (`SalirDeInactiva`, R28: el becario sube los datos y decide el coordinador). Su flujo no es propio de HU-26.2.
- Becas *Suspendida* u *Otorgada* al cierre (pregunta 17).
- Aviso al becario (RF-29, Daniel).

## Decisions

### 1. `Beca.InactivarPorNoRenovacion` (DDD §11b, §15.2)

`InactivarPorNoRenovacion(CodigoPeriodo periodo, DateTimeOffset ahoraUtc)` devuelve el motivo aplicado o `null` si no corresponde (idempotente, sin excepción):
- No corresponde si `Estado != Activa`, si hay solicitud *Pendiente* o *Aprobada* para `periodo`, si hay excepción para `periodo`, o si la beca ya tiene un tramo para `periodo` (por ejemplo, una beca otorgada para ese periodo: no tiene nada que renovar en él; ajuste hecho al implementar).
- Sin solicitud → motivo `SIN_SOLICITUD`, justificación literal **"No solicitó la renovación dentro de la ventana"** (HU-26.2 paso 8).
- Con solicitud *Rechazada* → motivo `RENOVACION_RECHAZADA`, justificación "Renovación rechazada para {periodo}" (técnica: la HU no fija un texto para este caso).
- Aplica `CambiarEstado(Inactiva)`, `IncrementarVersion()` y el evento de dominio `BecaInactivada`.

No toca desembolsos: lo que se programe para el periodo siguiente lo bloquea el estado (`ExigirActivaParaCalendario` y `ExigirDesembolsosPermitidos` de RF-19/RF-20, Leonel), así que la beca no recibe dinero en ese periodo. **Sin liberar** presupuesto ni cupo (R27): S2 ya ignora `BecaInactivada.v1` para liberar.

*Beca rechazada (pregunta 11).* R38 habla de la "beca no renovada" y la HU define como no renovadas tanto la que no se pidió como la rechazada. DDD-08 quitó la inactivación de `IniciarNuevoPeriodo()`, así que si el cierre no la inactiva, ningún proceso lo haría. Por eso el cierre también la inactiva. Si el rechazo llega después del cierre, la siguiente corrida del proceso la inactiva (decisión 3). Esto se aparta de HU-26.2 FA-3 ("queda *Inactiva* cuando se marca como actual el siguiente periodo", S11), que se escribió antes de R38.

### 2. Entidad `ExcepcionRenovacion` dentro de `Beca`

`ExcepcionRenovacion : Entidad<Guid>` con `Periodo`, `Justificacion`, `RegistradaPor`, `RegistradaUtc`. Va en `Beca` porque solo cambia la suerte de esa beca y debe chocar por `Version` con el cierre.

`Beca.RegistrarExcepcionRenovacion(periodo, string? justificacion, autor, ahoraUtc)`:
1. Justificación vacía o en blanco → **"Justifica la excepción."** (`JUSTIFICACION_EXCEPCION_OBLIGATORIA`, FA-4, E12), validado **antes** de construir `Justificacion`, cuyo mensaje genérico no es el de la HU.
2. `Estado != Activa` → `409` técnico "Solo una beca activa sin solicitud de renovación admite la excepción." (cubre la beca ya *Inactiva*: su salida es `SalirDeInactiva`).
3. Hay solicitud de cualquier estado o ya hay excepción para el periodo → `409` técnico.
4. Agrega la excepción e `IncrementarVersion()`. Sin cambio de estado (E5: "sigue *Activa*").

El handler exige además que exista la ventana del programa para ese periodo (`404` si no). La excepción se puede registrar mientras la beca siga *Activa* sin solicitud: durante la ventana y después del cierre hasta que el proceso la inactive (en la práctica, hasta la primera corrida posterior al cierre). **Pregunta 15.**

`RegistroDecision` de tipo nuevo **`EXCEPCION_RENOVACION`** (Shared Kernel, `TipoDecision = 39`), sujeto `BECA`, actor `COORDINADOR`, justificación, `datosJson = {codigoPeriodo, ventanaRenovacionId}`. No publica evento de integración: S6 la ve en la línea de tiempo por `DecisionRegistrada.v1`. *Alternativa descartada:* reutilizar `INACTIVACION` o `RENOVACION_RECHAZADA`, que dirían lo contrario de lo ocurrido.

### 3. Proceso programado `ProcesarCierreVentanasRenovacionJob` (Hangfire, Anexo A HU-26.2)

En `Application` (sin depender de Hangfire), registrado en `TareasProgramadasS4` con el id `s4-cierre-ventanas-renovacion` y el cron `Hangfire:CronCierreVentanasRenovacion` (por defecto `*/5 * * * *`, como la expiración de ofertas):

1. `IConsultaCierreRenovacion.ListarVentanasPorCompletarAsync(ahoraUtc)`: ventanas con `Fechas.EstaVencida(ahoraUtc)` (después de las 23:59:59.999 UTC-4 del día de cierre) y `CierreCompletadoUtc` nulo.
2. Por ventana, páginas de 100 IDs: `IConsultaCierreRenovacion.ListarIdsCandidatasInactivacionAsync(programaId, periodo, despuesDe, tamaño)` (puerto de consulta de Application; al implementar se movió de los repositorios a un puerto propio para no tocar los dobles de `IBecaRepository`) (becas *Activa* del programa sin solicitud *Pendiente*/*Aprobada* ni excepción para el periodo; el filtro se repite en el dominio).
3. Por beca, **una transacción**: recarga, `InactivarPorNoRenovacion`; si devuelve motivo, confirma `RegistroDecision` `INACTIVACION` automático (`RegistroDecision.CrearAutomatica`, actor sistema) + `BecaInactivada.v1` (`Motivo` = la justificación) con `UnidadAtomicaDecisiones`. Un conflicto de `Version` se omite y se reintenta en la siguiente corrida.
4. Si al terminar la ventana no quedan solicitudes *Pendiente* ni candidatas, `VentanaRenovacion.MarcarCierreCompletado(ahoraUtc)` (en su propia transacción). Mientras haya solicitudes pendientes, la ventana sigue en la lista y las rechazadas después del cierre se inactivan en una corrida posterior.

Es idempotente: una beca ya *Inactiva* no vuelve a marcarse ni duplica su registro (Anexo A), porque el dominio devuelve `null`. Es reanudable: el progreso es el propio estado de las becas. No se acopla a ninguna acción administrativa.

### 4. Doble beneficio (C3, HU-16.1, S6)

`ConsumidorEventosBecaRabbitMqWorker` agrega la routing key `BecaInactivada.v1` y `ProcesadorEventosBeneficios` lo trata igual que `BecaRevocada.v1`: `BeneficiosPersona.ReflejarEstadoBeca(becaId, Inactiva)`. `CuentaComoActiva(Inactiva)` ya es `false`; no hay cambio de dominio. La misma condición de broker de RF-22 aplica: sin `RabbitMq:Host` el consumidor no corre y las pruebas invocan el procesador directamente.

### 5. Lista de becas sin solicitud (HU-26.2 paso 6, E6, E14)

`GET /api/v1/becas/renovaciones/ventanas/{ventanaId}/becas-sin-solicitud` (coordinador del programa de la ventana): becas del programa sin solicitud para el periodo que están *Activa* (con o sin excepción) o que quedaron *Inactiva* por este cierre. Columnas: beca, becario, estado, `tieneExcepcion`, `inactivadaUtc?`. Si no hay ninguna *Activa* sin solicitud ni inactivada por el cierre, `mensaje = "Todas las becas activas del programa solicitaron la renovación."` (literal de E6). El filtro por programa se aplica en SQL. Funciona durante la ventana y después del cierre.

### 6. API pública (`contracts/openapi.yaml`, tag S4)

| Ruta | Actor | Respuestas |
|---|---|---|
| `GET /api/v1/becas/renovaciones/ventanas/{ventanaId}/becas-sin-solicitud` | Coordinador del programa | `200 {items, mensaje?}`, `403`, `404` |
| `POST /api/v1/becas/{becaId}/renovaciones/excepciones` `{codigoPeriodo, justificacion, operationId}` | Coordinador del programa | `201`, `403`, `404`, `409`, `422` "Justifica la excepción." |

E14 incluye "no le permite confirmar que no se renuevan": con R38 no existe esa confirmación manual, así que basta con negar la lista y la excepción.

### 7. Persistencia (migración `AgregarExcepcionesYCierreRenovacion`)

- `excepciones_renovacion` (colección de `Beca`, FK `beca_id`): `id`, `beca_id`, `codigo_periodo`, `justificacion`, `registrada_por`, `registrada_utc`; único `(beca_id, codigo_periodo)`.
- `ventanas_renovacion.cierre_completado_utc` (nullable) e índice por `(cierre, cierre_completado_utc)`.
- Índice `becas (programa_id, estado)` si no existe, para la paginación del proceso.

### 8. Eventos

| Evento | Productor | Consumidores | Versión | Cambio |
|---|---|---|---|---|
| `BecaInactivada.v1` | S4 | S3, S6, **S4 (nuevo, `s4.beneficios-persona`)** | 1 | Sin cambio de esquema; `Motivo` lleva la justificación |
| `DecisionRegistrada.v1` | S4 | S6 | 1 | Tipos `INACTIVACION` y el nuevo `EXCEPCION_RENOVACION` |

## Risks / Trade-offs

- **[Se aparta del texto de HU-26.2]** → Se aplica R38 y DDD-08 (decisión del cliente posterior) en vez de la confirmación manual; aceptado provisionalmente por el usuario (17-dic-2026). Si el cliente pidiera la confirmación manual, cambian el disparador (ruta en vez de job) y E4; el dominio no cambia. Pregunta 15.
- **[Excepción después del cierre]** → Con el proceso cada 5 minutos, el coordinador casi no tiene tiempo de exceptuar después del cierre: debe hacerlo durante la ventana. Una gracia configurable sería inventar un plazo. Pregunta 15.
- **[Shared Kernel]** → `EXCEPCION_RENOVACION` es aditivo (valor 39 al final del enum); exige acuerdo del equipo y actualizar el catálogo del DDD §14.
- **[Volumen en el cierre]** (Anexo A) → Una transacción por beca y páginas de 100; el proceso se puede interrumpir y retomar.
- **[Beca rechazada después del cierre]** → Queda *Activa* hasta la siguiente corrida (≤ 5 minutos con el cron por defecto).

## Migration Plan

1. Desplegar el Shared Kernel con `EXCEPCION_RENOVACION`.
2. Aplicar la migración de S4 y desplegarla con `Hangfire:CronCierreVentanasRenovacion`.
3. Las ventanas ya cerradas antes del despliegue se procesan en la primera corrida. Si el equipo no quiere eso en un ambiente con datos, se marca `cierre_completado_utc` a mano antes de activar el job.
4. **Rollback:** desactivar la tarea recurrente; las becas ya inactivadas quedan así (su salida es `SalirDeInactiva`), y las tablas son aditivas.

## Open Questions

Preguntas 1–14: ver los otros dos cambios de RF-26 (1 y 2 decididas por el usuario el 17-dic-2026; el resto aceptadas provisionalmente). Nuevas, todas **aceptadas provisionalmente por el usuario (17-dic-2026)** y abiertas para el cliente:

15. **Disparador y excepción.** Se aplica R38/DDD-08 (inactivación automática al cierre) en lugar de la confirmación del coordinador de HU-26.2 pasos 7–8, y la excepción solo puede registrarse mientras el proceso no haya inactivado la beca. Anexo B HU-26.2 #2 y #3.
16. Anexo B HU-26.2 #1: en qué consiste la excepción del programa, dónde se configura y qué pasa después con la beca exceptuada (¿se le pide renovar fuera de ventana? ¿pasa a *Renovada*?). Provisional: solo queda registrada y la beca sigue *Activa*.
17. ¿Qué pasa al cierre con una beca *Suspendida* (no pudo solicitar por FA-4) o *Otorgada* (aún sin compromiso) sin solicitud? Provisional: el proceso solo toca becas *Activa*.
18. Anexo B HU-26.2 #5: texto exacto al pedir la renovación de una beca *Inactiva*. Provisional: el de HU-26.1 FA-4.
19. **(Acuerdo con Leonel)** Que el calendario de desembolsos (RF-19/RF-20) no programe ni pague el periodo siguiente a una beca *Inactiva* ya lo cubren `ExigirActivaParaCalendario` y `ExigirDesembolsosPermitidos`; confirmar que los desembolsos ya programados de ese periodo no se ejecutan.
