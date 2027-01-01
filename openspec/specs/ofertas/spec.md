# ofertas Specification

## Purpose

Definir el comportamiento de aceptación y rechazo formal de una oferta de beca (`RF-16`, `HU-16.1`, `HU-16.2`), asegurando titularidad, vigencia hasta las `23:59` (`UTC-4`) del día límite, aplicación simultánea y consistente bajo concurrencia de la regla de no doble beneficio (`C2`), creación y activación automática de la beca cuando el programa no exige compromiso (`S10`), liberación de cupo y presupuesto ante el rechazo y registro inmutable de cada decisión (`RF-35`).

## Requirements

### Requirement: Aceptación formal de una oferta vigente por su titular (HU-16.1)

El sistema SHALL permitir únicamente al postulante titular aceptar formalmente una oferta pendiente antes de las `23:59` (`UTC-4`) del día de su fecha límite, pasando la oferta a *Aceptada*, la postulación asociada a *Otorgada* y creando la beca en estado *Otorgada* para el programa y periodo correspondientes; si el programa no exige compromiso, la beca MUST transicionar inmediatamente de *Otorgada* a *Activa* (`S10`) (HU-16.1).

#### Scenario: Aceptación a tiempo con compromiso exigido
- **GIVEN** que María es la titular de una oferta pendiente de "Becas Ingeniería" para el periodo `2026-2` que exige compromiso, no ha superado la fecha límite (`23:59 UTC-4`), su postulación sigue *En evaluación* y no tiene otras becas
- **WHEN** María elige aceptar la oferta
- **THEN** la oferta queda en estado *Aceptada*, su beca queda en estado *Otorgada* para "Becas Ingeniería" en `2026-2`, su postulación pasa a *Otorgada* y se le indica como siguiente paso firmar el compromiso (HU-16.1)

#### Scenario: Programa sin compromiso activa la beca automáticamente
- **GIVEN** que Luis es el titular de una oferta pendiente de "Becas Salud" para `2026-2` que no exige compromiso y no tiene otras becas
- **WHEN** Luis elige aceptar la oferta antes de su fecha límite
- **THEN** la oferta queda *Aceptada*, su postulación pasa a *Otorgada* y su beca pasa de *Otorgada* a *Activa* (`S10`) (HU-16.1)

#### Scenario: Solo el titular puede aceptar su oferta
- **GIVEN** que existe una oferta pendiente de "Becas Ingeniería" cuya titular es María
- **WHEN** Pedro intenta aceptarla desde su propia cuenta
- **THEN** el sistema deniega el acceso y no modifica la oferta ni crea beca alguna (HU-16.1)

#### Scenario: El coordinador no puede aceptar en nombre del postulante
- **GIVEN** que María tiene una oferta vigente de "Becas Ingeniería"
- **WHEN** el coordinador o un administrador intenta marcarla como aceptada en nombre de María
- **THEN** el sistema deniega el acceso porque solo la persona titular puede aceptar su propia oferta (HU-16.1)

#### Scenario: Doble aceptación sobre la misma oferta
- **GIVEN** que María ya aceptó su oferta de "Becas Ingeniería" y su beca quedó *Otorgada*
- **WHEN** vuelve a confirmar la aceptación sobre la misma oferta
- **THEN** el sistema MUST NOT generar un segundo otorgamiento ni una segunda beca e informa que la oferta ya fue aceptada (HU-16.1)

#### Scenario: Oferta expirada no se puede aceptar
- **GIVEN** que la oferta de María en "Becas Ingeniería" venció el `15/10/2026` a las `23:59` (`UTC-4`) sin respuesta
- **WHEN** intenta aceptarla el `16/10/2026`
- **THEN** el sistema rechaza la aceptación y muestra exactamente `"Esta oferta expiró el 15/10/2026. No se puede aceptar."` (HU-16.1)

#### Scenario: La postulación ya no está En evaluación
- **GIVEN** que la postulación de María en "Becas Ingeniería" pasó a *Retirada* por otra vía antes de responder su oferta
- **WHEN** María intenta aceptar esa oferta
- **THEN** el sistema rechaza la aceptación y muestra exactamente `"Esta oferta ya no está disponible."` (HU-16.1)

### Requirement: Regla simultánea de no doble beneficio y consistencia bajo concurrencia (HU-16.1)

Al aceptar una oferta, el sistema MUST verificar simultáneamente que el postulante no tenga otra beca activa (*Otorgada*, *Activa*, *Suspendida* o *Renovada*; *Inactiva* y *Revocada* no cuentan) de un programa distinto "completo" si la oferta también lo es, y que la suma de sus becas del periodo no supere el costo de matrícula vigente, manteniendo consistencia bajo concurrencia (HU-16.1, S6, HU-22.1).

#### Scenario: Bloqueo cuando ya tiene una beca Activa de otro programa completo
- **GIVEN** que María tiene una beca *Activa* en "Becas Salud", programa marcado como "completo", y recibe una oferta de "Becas Ingeniería", programa distinto también marcado como "completo"
- **WHEN** María elige aceptar la oferta de "Becas Ingeniería"
- **THEN** el sistema rechaza la aceptación indicando el motivo de doble beneficio y no crea ninguna beca en "Becas Ingeniería" (HU-16.1)

#### Scenario: Una beca Suspendida también bloquea la aceptación de otro programa completo
- **GIVEN** que la beca de María en "Becas Salud", programa marcado como "completo", está en estado *Suspendida*
- **WHEN** intenta aceptar la oferta de otro programa distinto también marcado como "completo"
- **THEN** el sistema bloquea la aceptación con el mismo motivo de no doble beneficio (HU-16.1)

#### Scenario: Dos aceptaciones de programas completos casi simultáneas
- **GIVEN** que María tiene dos ofertas vigentes de programas distintos marcados como "completos", una de "Becas Ingeniería" y otra de "Becas Salud"
- **WHEN** ambas aceptaciones se ejecutan casi al mismo instante
- **THEN** solo una de las dos becas queda *Otorgada* y la otra es bloqueada por no doble beneficio, sin que queden nunca ambas otorgadas ni la persona con dos becas activas de programas "completos" (HU-16.1)

#### Scenario: La suma de becas supera el costo de matrícula vigente del periodo
- **GIVEN** que María tiene una beca *Activa* en "Becas Arte" (programa marcado como "parcial") y aceptar la oferta de "Becas Ingeniería" haría que la suma de los montos fijos de ambas becas en `2026-2` supere el costo de matrícula vigente definido para su universidad en ese periodo
- **WHEN** elige aceptar la oferta de "Becas Ingeniería"
- **THEN** el sistema rechaza la aceptación indicando que la suma superaría el tope del periodo y no crea ninguna beca en "Becas Ingeniería" (HU-16.1)

#### Scenario: Dos becas simultáneas permitidas dentro del límite de matrícula
- **GIVEN** que María tiene una beca *Activa* en "Becas Arte" (programa marcado como "parcial") y la suma de esa beca más la oferta de "Becas Ingeniería" en `2026-2` es menor o igual al costo de matrícula vigente del periodo (y no infringe la regla de programas "completos")
- **WHEN** elige aceptar la oferta de "Becas Ingeniería"
- **THEN** el sistema acepta la oferta, la nueva beca queda *Otorgada* y María conserva su beca *Activa* de "Becas Arte" (HU-16.1)

#### Scenario: Una beca Inactiva no cuenta para el doble beneficio
- **GIVEN** que la beca previa de María en "Becas Salud", programa marcado como "completo", quedó en estado *Inactiva* porque no se renovó, y la nueva oferta de "Becas Ingeniería" es también de un programa marcado como "completo"
- **WHEN** María elige aceptar la oferta de "Becas Ingeniería"
- **THEN** el sistema acepta la oferta y otorga la beca de "Becas Ingeniería", porque la beca *Inactiva* no cuenta como beca activa para la regla de no doble beneficio (HU-16.1)

#### Scenario: Una beca Revocada no bloquea la aceptación de otro programa completo
- **GIVEN** que el coordinador revocó la beca de María en "Becas Salud", programa marcado como "completo", y la nueva oferta de "Becas Ingeniería" es también de un programa marcado como "completo"
- **WHEN** María elige aceptar la oferta de "Becas Ingeniería" después de la revocación
- **THEN** el sistema acepta la oferta y otorga la beca de "Becas Ingeniería", porque la beca *Revocada* no cuenta como beca activa para la regla de no doble beneficio (HU-16.1, S6)

#### Scenario: El monto de una beca Revocada no suma para el tope de matrícula del periodo
- **GIVEN** que la beca de María en "Becas Arte" (programa marcado como "parcial") fue revocada, y sumar su monto en `2026-2` al de la oferta de "Becas Ingeniería" superaría el costo de matrícula vigente del periodo, pero la oferta sola no lo supera
- **WHEN** María elige aceptar la oferta de "Becas Ingeniería" después de la revocación
- **THEN** el sistema acepta la oferta sin contar el monto de la beca *Revocada* en la suma del periodo (HU-16.1, S6)

### Requirement: Rechazo formal de una oferta vigente por su titular (HU-16.2)

El sistema SHALL permitir únicamente al postulante titular rechazar formalmente una oferta pendiente y no expirada tras confirmar su decisión con una justificación, manteniendo intacta la oferta si cancela antes de confirmar, impulsando el retiro de la postulación, la liberación del presupuesto comprometido y del cupo para considerar al siguiente candidato de la lista de espera, e impidiendo rechazar una oferta ya aceptada o duplicar un rechazo previo (HU-16.2).

#### Scenario: Rechazo confirmado de una oferta vigente
- **GIVEN** que María es la titular de una oferta pendiente y vigente de "Becas Ingeniería"
- **WHEN** elige rechazarla y confirma con un motivo válido
- **THEN** la oferta pasa a *Rechazada*, se notifica formalmente el rechazo para pasar su postulación a *Retirada* y liberar el monto reservado junto con el cupo del programa (HU-16.2)

#### Scenario: Consideración del siguiente candidato en lista de espera tras rechazo
- **GIVEN** que Pedro figura como siguiente elegible en la lista de espera de "Becas Ingeniería"
- **WHEN** María confirma el rechazo de su oferta pendiente
- **THEN** el rechazo emitido habilita al flujo de postulación y lista de espera para ofrecer al coordinador la consideración de Pedro como siguiente candidato disponible (HU-16.2)

#### Scenario: Cancelación antes de confirmar el rechazo
- **GIVEN** que María inició el flujo para rechazar su oferta pendiente
- **WHEN** cancela sin confirmar el rechazo
- **THEN** la oferta permanece en estado *Pendiente* y su postulación continúa *En evaluación* (HU-16.2)

#### Scenario: Oferta expirada no admite rechazo
- **GIVEN** que la oferta de María venció el `15/10/2026` a las `23:59` (`UTC-4`)
- **WHEN** intenta rechazarla o consultarla el `16/10/2026`
- **THEN** el sistema rechaza la acción e informa `"Esta oferta expiró el 15/10/2026."` (HU-16.2)

#### Scenario: Solo el titular puede rechazar su oferta
- **GIVEN** que existe una oferta pendiente cuya titular es María
- **WHEN** Pedro intenta rechazarla desde su cuenta
- **THEN** el sistema deniega el acceso y la oferta permanece intacta (HU-16.2)

#### Scenario: Imposibilidad de rechazar una oferta ya aceptada
- **GIVEN** que María ya aceptó su oferta de "Becas Ingeniería"
- **WHEN** intenta rechazar posteriormente esa misma oferta
- **THEN** el sistema rechaza la operación y muestra exactamente `"Esta oferta ya fue aceptada."` (HU-16.2)

#### Scenario: Rechazo repetido sobre una oferta ya rechazada
- **GIVEN** que María ya rechazó su oferta de "Becas Ingeniería"
- **WHEN** vuelve a enviar la confirmación de rechazo sobre la misma oferta
- **THEN** el sistema MUST NOT emitir una segunda decisión ni un segundo retiro e informa que la oferta ya fue rechazada (HU-16.2)

### Requirement: Trazabilidad inmutable de las decisiones de aceptación y rechazo (HU-16.1, HU-16.2)

Toda aceptación y todo rechazo confirmado de una oferta SHALL quedar asentado de forma atómica e inmutable en el registro de decisiones con el actor titular, la fecha y hora de la operación, el tipo de decisión y el motivo correspondiente, sin posibilidad de edición ni eliminación posterior (`RF-35`) (HU-16.1, HU-16.2).

#### Scenario: La aceptación queda registrada de forma inmutable
- **GIVEN** que María aceptó su oferta de "Becas Ingeniería" `2026-2` y su beca quedó *Otorgada*
- **WHEN** se consulta el registro de decisiones del caso
- **THEN** figura la aceptación con la identidad de María, la fecha y el motivo del otorgamiento, y ese registro no puede modificarse ni eliminarse (HU-16.1)

#### Scenario: El rechazo queda registrado de forma inmutable
- **GIVEN** que María confirmó el rechazo de su oferta de "Becas Ingeniería" el `12/10/2026` con su motivo
- **WHEN** se consulta el registro de decisiones del caso
- **THEN** figura el rechazo de María con fecha `12/10/2026` y el motivo registrado, sin posibilidad de edición o borrado posterior (HU-16.2)

### Requirement: Emisión formal de una oferta de beca por el coordinador del programa (HU-15.1)

El sistema SHALL permitir únicamente al coordinador responsable del programa generar una oferta formal sin exigir código de verificación de un solo uso, validando condiciones de permanencia, estado de la postulación, ausencia de otra oferta pendiente y disponibilidad de presupuesto y cupo para toda la duración, guardando la carta de forma atómica con compensación ante fallos (HU-15.1).

#### Scenario: Oferta generada correctamente con compromiso de presupuesto y carta guardada
- **GIVEN** que María fue seleccionada en "Becas Ingeniería" con su postulación *En evaluación*, y el programa tiene condiciones de permanencia definidas, cupo y presupuesto disponible para un monto fijo de `1.200` por periodo y duración de `8` periodos
- **WHEN** el coordinador responsable genera la oferta de María indicando la fecha límite de aceptación
- **THEN** la oferta queda en estado *Pendiente* con el monto fijo por periodo, la duración total, las condiciones de permanencia y la referencia privada de la carta guardada, el presupuesto y cupo quedan comprometidos por toda la duración, la postulación de María sigue *En evaluación* y se notifica la emisión (HU-15.1)

#### Scenario: Programa sin condiciones de permanencia definidas
- **GIVEN** que "Becas Arte" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador responsable intenta generar una oferta para una postulación seleccionada de ese programa
- **THEN** el sistema no genera la oferta ni compromete fondos y muestra exactamente `"El programa no tiene condiciones de permanencia definidas."` (HU-15.1)

#### Scenario: Presupuesto o cupo insuficiente bloquea la emisión
- **GIVEN** que "Becas Ingeniería" tiene `800` disponibles y la oferta de María requiere comprometer el monto total de su duración
- **WHEN** el coordinador confirma la generación de la oferta
- **THEN** no se genera la oferta ni la carta de otorgamiento, no se registra ninguna aprobación y el sistema muestra el motivo de indisponibilidad devuelto por la verificación de fondos y cupo (HU-15.1)

#### Scenario: Falla al guardar la carta revierte el compromiso presupuestario
- **GIVEN** que el almacenamiento documental privado no responde o falla al intentar guardar la carta de otorgamiento
- **WHEN** el coordinador genera la oferta de María
- **THEN** la oferta no se emite, el sistema revierte el compromiso de presupuesto y cupo dejando la disponibilidad intacta y muestra exactamente `"No se pudo guardar la carta de otorgamiento. Intenta de nuevo."` (HU-15.1)

#### Scenario: Coordinador de otro programa no tiene permiso para emitir la oferta
- **GIVEN** que Carlos coordina "Becas Salud" y no coordina "Becas Ingeniería"
- **WHEN** intenta generar una oferta para una postulación de "Becas Ingeniería"
- **THEN** el sistema bloquea el acceso y responde exactamente `"No tienes permiso para gestionar este programa."` (HU-15.1)

#### Scenario: Oferta duplicada mientras una ya está pendiente
- **GIVEN** que María ya tiene una oferta *Pendiente* de "Becas Ingeniería" con fecha límite `15/10/2026`
- **WHEN** el coordinador intenta generar una segunda oferta para la misma postulación en el mismo ciclo
- **THEN** el sistema no genera la segunda oferta y muestra exactamente `"Esta postulación ya tiene una oferta pendiente."` (HU-15.1)

#### Scenario: Rol sin permiso intenta generar una oferta
- **GIVEN** que Luis tiene rol de becario, postulante o evaluador y no es coordinador de "Becas Ingeniería"
- **WHEN** intenta generar una oferta para una postulación de ese programa
- **THEN** el sistema le niega el acceso a la operación (HU-15.1)

#### Scenario: Postulación en un estado que no admite oferta
- **GIVEN** que la postulación de Pedro en "Becas Ingeniería" está en estado *Retirada*
- **WHEN** el coordinador intenta generar una oferta sobre esa postulación
- **THEN** el sistema no genera la oferta e informa el estado actual *Retirada* de la postulación (HU-15.1)

#### Scenario: Generar la oferta no exige código de un solo uso
- **GIVEN** que María fue seleccionada en "Becas Ingeniería" y cumple todas las validaciones de programa, presupuesto y cupo
- **WHEN** el coordinador confirma la generación de la oferta
- **THEN** la oferta queda emitida sin que el sistema solicite ningún código de verificación de un solo uso (HU-15.1)

#### Scenario: Oferta pendiente mantiene su monto comprometido ante otra emisión
- **GIVEN** que "Becas Ingeniería" tiene presupuesto disponible para una sola beca adicional y la oferta de María está *Pendiente* de respuesta
- **WHEN** el coordinador intenta generar otra oferta para Pedro en el mismo programa
- **THEN** el sistema no la genera porque el monto total de la oferta pendiente de María continúa comprometido hasta su rechazo definitivo o expiración (HU-15.1)

### Requirement: Consulta de oferta vigente o expirada por el postulante y coordinador (HU-15.1)

El sistema SHALL permitir al postulante titular y al coordinador responsable del programa consultar el detalle completo de una oferta emitida, indicando si continúa vigente con sus opciones de respuesta o si expiró tras las `23:59` (`UTC-4`) de su fecha límite sin admitir respuesta (HU-15.1).

#### Scenario: El postulante consulta su oferta vigente
- **GIVEN** que María es titular de una oferta *Pendiente* de "Becas Ingeniería" con fecha límite `15/10/2026`
- **WHEN** María abre la oferta antes de las `23:59` (`UTC-4`) del `15/10/2026`
- **THEN** ve el monto fijo por periodo, la duración, las condiciones de permanencia, la fecha límite `15/10/2026`, la referencia de su carta y las opciones habilitadas para aceptar o rechazar (HU-15.1)

#### Scenario: El postulante consulta una oferta ya expirada
- **GIVEN** que la oferta de María tuvo fecha límite `15/10/2026` a las `23:59` (`UTC-4`) sin haber sido respondida
- **WHEN** María la consulta el `16/10/2026`
- **THEN** ve exactamente `"Esta oferta expiró el 15/10/2026."` y no dispone de opciones para aceptarla ni rechazarla (HU-15.1)

#### Scenario: Tercero no autorizado no puede consultar la oferta
- **GIVEN** que existe una oferta cuya titular es María en "Becas Ingeniería"
- **WHEN** un postulante distinto o un coordinador ajeno a "Becas Ingeniería" intenta consultar su detalle
- **THEN** el sistema deniega el acceso a la consulta (HU-15.1)

### Requirement: Expiración automática de ofertas vencidas y liberación de cupo (HU-15.2)

El sistema MUST expirar automáticamente toda oferta *Pendiente* una vez superadas las `23:59` (`UTC-4`) de su fecha límite de forma atómica e idempotente frente a respuestas simultáneas, liberando el presupuesto y cupo comprometidos y notificando el vencimiento para evaluar la lista de espera (HU-15.2).

#### Scenario: La oferta pendiente expira tras vencer su fecha límite
- **GIVEN** que María tiene una oferta *Pendiente* en "Becas Ingeniería" con fecha límite `15/10/2026` sin responder
- **WHEN** pasan las `23:59` (`UTC-4`) del `15/10/2026` y se ejecuta el proceso automático de expiración
- **THEN** la oferta pasa a estado *Expirada*, se libera el presupuesto y el cupo comprometidos y se emite la notificación correspondiente para pasar la postulación a *Retirada* y habilitar al módulo de postulación y lista de espera a considerar al siguiente candidato elegible cuya universidad no haya iniciado inscripciones (HU-15.2)

#### Scenario: Una oferta aceptada a tiempo nunca expira
- **GIVEN** que María aceptó su oferta el `14/10/2026` antes de la fecha límite `15/10/2026`
- **WHEN** pasan las `23:59` (`UTC-4`) del `15/10/2026`
- **THEN** la oferta conserva su estado *Aceptada* y no se emite notificación de expiración ni retiro por vencimiento (HU-15.2)

#### Scenario: Carrera entre aceptación simultánea y expiración automática
- **GIVEN** que la oferta de María sigue *Pendiente* al acercarse el instante de cierre `23:59` (`UTC-4`)
- **WHEN** María confirma aceptar la oferta en el mismo instante en que corre la expiración automática
- **THEN** solo una de las dos transiciones se aplica sobre la oferta —o queda *Aceptada* con su beca otorgada, o queda *Expirada* con liberación del cupo—, nunca ambas ni en estado contradictorio (HU-15.2)

### Requirement: Trazabilidad inmutable de emisión y expiración de ofertas (HU-15.1, HU-15.2)

Toda emisión de oferta y toda expiración automática SHALL registrarse de manera atómica e inmutable con el actor correspondiente —el coordinador responsable al emitir o el sistema al expirar—, la fecha y hora y el motivo, sin edición ni borrado posterior (`RF-35`) (HU-15.1, HU-15.2).

#### Scenario: La emisión de la oferta queda registrada con el coordinador como actor
- **GIVEN** que el coordinador Carlos genera la oferta de María en "Becas Ingeniería"
- **WHEN** la oferta queda emitida
- **THEN** el registro de decisiones asienta a Carlos como actor, la fecha de emisión y el motivo de otorgamiento de forma permanente y sin edición retroactiva (HU-15.1)

#### Scenario: La expiración automática queda registrada con el sistema como actor
- **GIVEN** que la oferta de María expiró sin respuesta tras vencer el `15/10/2026` a las `23:59` (`UTC-4`)
- **WHEN** se consulta el registro de decisiones asociado a la oferta
- **THEN** figura la expiración con su fecha, el motivo `"oferta expirada"` y el sistema como actor responsable, sin haberse requerido código de un solo uso ni segundo factor (HU-15.2)

### Requirement: El coordinador elige a quién ofertar entre las postulaciones seleccionadas de su programa (HU-15.1, HU-15.2)

La plataforma SHALL mostrar al coordinador, para cada programa que coordina, las postulaciones seleccionadas con la situación de su oferta (sin oferta, pendiente con su fecha límite, aceptada, rechazada o expirada) y SHALL ofrecer generar la oferta solo sobre una postulación sin oferta pendiente. Un coordinador MUST NOT ver las postulaciones seleccionadas de un programa que no coordina, y ningún otro rol MUST ver este listado.

#### Scenario: Coordinador ve las postulaciones seleccionadas de su programa (HU-15.1 flujo paso 1)
- **GIVEN** que Carlos coordina "Becas Ingeniería" y María fue seleccionada en ese programa sin oferta todavía
- **WHEN** Carlos abre las ofertas de "Becas Ingeniería"
- **THEN** ve a María sin oferta y con la opción "Generar oferta"

#### Scenario: Una postulación con oferta pendiente no ofrece generar otra (HU-15.1 Escenario 8)
- **GIVEN** que María ya tiene una oferta pendiente de "Becas Ingeniería" con fecha límite 15/10/2026
- **WHEN** Carlos abre las ofertas de "Becas Ingeniería"
- **THEN** ve la oferta de María pendiente hasta el 15/10/2026 y no tiene la opción de generar otra para esa postulación

#### Scenario: La oferta expirada aparece como expirada (HU-15.2 Escenario 1)
- **GIVEN** que la oferta de María venció el 15/10/2026 sin respuesta
- **WHEN** Carlos abre las ofertas de "Becas Ingeniería" el 16/10/2026
- **THEN** ve la oferta de María como expirada

#### Scenario: Coordinador de otro programa (HU-15.1 Escenario 7)
- **GIVEN** que Carlos coordina "Becas Salud" y no coordina "Becas Ingeniería"
- **WHEN** intenta abrir las ofertas de "Becas Ingeniería"
- **THEN** el sistema bloquea el acceso, responde "No tienes permiso para gestionar este programa." y no muestra ninguna postulación

### Requirement: Generación de la oferta desde la plataforma con revisión previa (HU-15.1)

Antes de confirmar la generación, la plataforma SHALL mostrar al coordinador el monto fijo por periodo que define el programa, la duración, las condiciones de permanencia y la fecha límite de aceptación que indica. La generación MUST NOT pedir código de un solo uso, y la plataforma SHALL mostrar tal cual el motivo cuando el sistema no genera la oferta.

#### Scenario: Oferta generada desde la plataforma (HU-15.1 Escenarios 1 y 12)
- **GIVEN** que María fue seleccionada en "Becas Ingeniería", el programa tiene presupuesto, cupo y condiciones de permanencia, y define un monto fijo de 1.200 por periodo
- **WHEN** el coordinador revisa el monto, la duración de 8 periodos y las condiciones, indica la fecha límite y confirma
- **THEN** la oferta de María queda pendiente con esa fecha límite, la postulación sigue *En evaluación* y no se le pidió ningún código de un solo uso

#### Scenario: Programa sin condiciones de permanencia (HU-15.1 Escenario 2)
- **GIVEN** que "Becas Arte" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador intenta generar una oferta
- **THEN** la plataforma muestra "El programa no tiene condiciones de permanencia definidas." y la postulación sigue sin oferta

#### Scenario: Presupuesto insuficiente (HU-15.1 Escenarios 3 y 13)
- **GIVEN** que "Becas Ingeniería" tiene 800 disponibles y la oferta de María requiere 1.200
- **WHEN** el coordinador confirma la generación
- **THEN** la plataforma muestra el motivo de indisponibilidad que devuelve el sistema y la postulación sigue sin oferta

#### Scenario: Falla al guardar la carta (HU-15.1 Escenario 4)
- **GIVEN** que el almacenamiento de la carta no responde
- **WHEN** el coordinador genera la oferta de María
- **THEN** la plataforma muestra "No se pudo guardar la carta de otorgamiento. Intenta de nuevo." y la postulación sigue sin oferta

#### Scenario: Postulación en un estado que no admite oferta (HU-15.1 Escenario 11)
- **GIVEN** que la postulación de Pedro en "Becas Ingeniería" está *Retirada*
- **WHEN** el coordinador intenta generar una oferta sobre ella
- **THEN** la plataforma muestra el estado actual de la postulación, *Retirada*, y no se genera la oferta

### Requirement: El postulante encuentra sus ofertas en la plataforma (HU-15.1)

La plataforma SHALL mostrar al postulante todas sus ofertas, con el programa, el periodo, la situación y la fecha límite, y SHALL abrir el detalle de cada una. Un postulante MUST NOT ver ofertas de otra persona.

#### Scenario: Postulante con una oferta pendiente (HU-15.1 flujo paso 8)
- **GIVEN** que el coordinador generó la oferta de María de "Becas Ingeniería" con fecha límite 15/10/2026
- **WHEN** María entra a sus ofertas
- **THEN** ve la oferta de "Becas Ingeniería" pendiente hasta el 15/10/2026 y puede abrirla

#### Scenario: Postulante sin ofertas
- **GIVEN** que Pedro no tiene ninguna oferta
- **WHEN** entra a sus ofertas
- **THEN** la plataforma le indica que no tiene ofertas y no muestra ofertas de otras personas

### Requirement: Detalle de la oferta y respuesta del titular desde la plataforma (HU-15.1, HU-16.1, HU-16.2)

La plataforma SHALL mostrar en el detalle de la oferta el programa, el periodo, el monto fijo por periodo, la duración, las condiciones de permanencia, si el programa exige compromiso, la fecha límite y la carta. Solo al titular de una oferta pendiente y vigente SHALL ofrecerle "Aceptar" y "Rechazar"; el coordinador del programa SHALL verla sin opciones de respuesta. El rechazo SHALL pedir confirmación con una justificación, y la plataforma SHALL mostrar tal cual los mensajes del sistema.

#### Scenario: El postulante recibe la oferta (HU-15.1 Escenario 5)
- **GIVEN** que el coordinador generó la oferta de María con fecha límite 15/10/2026
- **WHEN** María abre la oferta
- **THEN** ve el monto, la duración, las condiciones de permanencia, la fecha límite 15/10/2026 y las opciones "Aceptar" y "Rechazar"

#### Scenario: Oferta expirada al abrirla (HU-15.1 Escenario 6, HU-16.2 Escenario 4)
- **GIVEN** que la fecha límite de la oferta de María fue el 15/10/2026
- **WHEN** María la abre el 16/10/2026
- **THEN** ve "Esta oferta expiró el 15/10/2026." y no tiene las opciones "Aceptar" ni "Rechazar"

#### Scenario: El coordinador ve la oferta sin poder responderla (HU-16.1 Escenario 6)
- **GIVEN** que María tiene una oferta vigente de "Becas Ingeniería"
- **WHEN** el coordinador del programa abre esa oferta
- **THEN** ve su detalle y su situación, pero no tiene las opciones "Aceptar" ni "Rechazar"

#### Scenario: Otra persona no abre la oferta (HU-16.1 Escenario 5)
- **GIVEN** que la oferta pendiente de "Becas Ingeniería" es de María
- **WHEN** Pedro intenta abrirla desde su propia cuenta
- **THEN** la plataforma le niega el acceso y no muestra ningún dato de la oferta

#### Scenario: No confirma el rechazo (HU-16.2 Escenario 3)
- **GIVEN** que María eligió "Rechazar"
- **WHEN** cancela en la confirmación
- **THEN** la oferta sigue pendiente con sus opciones "Aceptar" y "Rechazar"

#### Scenario: Rechazo confirmado (HU-16.2 Escenario 1)
- **GIVEN** que María tiene una oferta vigente de "Becas Ingeniería"
- **WHEN** elige "Rechazar", escribe su justificación y confirma
- **THEN** la oferta aparece rechazada y ya no tiene opciones para responderla

#### Scenario: Oferta ya aceptada (HU-16.2 Escenario 6, HU-16.1 Escenario 7)
- **GIVEN** que María ya aceptó su oferta de "Becas Ingeniería"
- **WHEN** intenta responderla otra vez desde una pantalla abierta antes de aceptar
- **THEN** la plataforma muestra "Esta oferta ya fue aceptada." y no se crea una segunda beca

#### Scenario: Aceptación bloqueada por no doble beneficio (HU-16.1 Escenarios 3 y 12)
- **GIVEN** que María tiene una beca *Activa* de un programa marcado como "completo" y la oferta es de otro programa también "completo"
- **WHEN** elige "Aceptar"
- **THEN** la plataforma muestra tal cual el motivo que devuelve el sistema y la oferta sigue pendiente

#### Scenario: La postulación ya no está En evaluación (HU-16.1 Escenario 9)
- **GIVEN** que la postulación de María pasó a *Retirada* por otra vía antes de responder
- **WHEN** María elige "Aceptar"
- **THEN** la plataforma muestra "Esta oferta ya no está disponible."

### Requirement: Siguiente paso visible tras aceptar la oferta (HU-16.1)

Al aceptar, la plataforma SHALL indicar al titular el estado de su beca y su siguiente paso: firmar el compromiso, si el programa lo exige, o abrir su beca ya *Activa*, si no lo exige (`S10`). Un nuevo intento de la misma aceptación MUST NOT crear una segunda beca.

#### Scenario: Aceptación con compromiso exigido (HU-16.1 Escenario 1)
- **GIVEN** que María tiene una oferta vigente de "Becas Ingeniería" 2026-2, que exige compromiso, y no tiene otras becas
- **WHEN** elige "Aceptar"
- **THEN** ve su beca *Otorgada* y, como siguiente paso, firmar el compromiso

#### Scenario: Aceptación sin compromiso (HU-16.1 Escenario 2)
- **GIVEN** que Luis tiene una oferta vigente de "Becas Salud" 2026-2, que no exige compromiso
- **WHEN** elige "Aceptar"
- **THEN** ve su beca *Activa* y puede abrirla, sin ningún paso de firma

#### Scenario: Reintento de la misma aceptación (HU-16.1 Escenario 7)
- **GIVEN** que la respuesta a la aceptación de María no llegó a su pantalla por un corte de conexión
- **WHEN** María vuelve a elegir "Aceptar" sobre la misma oferta
- **THEN** ve la misma beca y el mismo siguiente paso, sin un segundo otorgamiento

### Requirement: Sincronización automática del costo de matrícula vigente desde Catálogo (HU-16.1, HU-14.2)

El sistema SHALL proyectar automáticamente el costo de matrícula vigente publicado por universidad y periodo para validar el tope de no doble beneficio (`C2`) al aceptar ofertas, de forma idempotente y conservando siempre la versión más reciente aunque los avisos lleguen duplicados o desordenados.

#### Scenario: Aceptación exitosa tras recibir el costo de matrícula vigente
- **GIVEN** que no existía un costo de matrícula registrado localmente para la universidad y el periodo `2026-2`
- **WHEN** Catálogo publica el costo de matrícula vigente de esa universidad para `2026-2` y el titular acepta una oferta vigente cuyo monto no supera el tope
- **THEN** la aceptación utiliza ese costo vigente proyectado automáticamente y no falla por falta de costo de matrícula configurado

#### Scenario: Actualización del costo vigente y descarte de avisos desordenados o duplicados
- **GIVEN** que existe un costo de matrícula vigente registrado para la universidad y el periodo `2026-2` en la versión `2`
- **WHEN** se recibe un aviso duplicado, un aviso con versión `1` (anterior) o un aviso con versión `3` (posterior)
- **THEN** el sistema ignora el duplicado y la versión `1` sin retroceder el valor vigente, y actualiza el tope únicamente con la versión `3`

### Requirement: Frontera privada de beneficios vigentes por persona para S3 (HU-01.2, C2, S6, R39)

El servicio de Becas SHALL exponer `GET /internal/v1/beneficios-persona/{personaId}/vigentes` autenticado por Bearer con el scope `beneficios.consultar`, devolviendo las becas que cuentan como activas según `PoliticaEstadoBeca.CuentaComoActiva` y las ofertas pendientes de la persona para el periodo consultado, excluyendo siempre `Inactiva`, `Revocada` y `Concluida`.

#### Scenario: Consulta interna autorizada devuelve becas vigentes y ofertas pendientes
- **GIVEN** una persona con una beca `Activa`, una beca `Revocada` y una oferta `Pendiente` en el periodo `2026-2`
- **WHEN** `S3` consulta `GET /internal/v1/beneficios-persona/{personaId}/vigentes?codigoPeriodo=2026-2` con scope `beneficios.consultar`
- **THEN** `S4` responde `200` con `tieneBecaActiva = true`, incluyendo la beca `Activa` y la oferta `Pendiente` y excluyendo la beca `Revocada`

#### Scenario: Acceso denegado sin token o sin scope beneficios.consultar
- **GIVEN** una invocación a `GET /internal/v1/beneficios-persona/{personaId}/vigentes` sin token Bearer o con un scope distinto de `beneficios.consultar`
- **WHEN** `S4` valida las credenciales internas
- **THEN** responde `401` si falta el token o `403` si carece del scope requerido

### Requirement: Proyección Inbox de referencias externas en S4 (Postulación, Identidad y Catálogo)

El servicio de Becas SHALL consumir de manera idempotente mediante Inbox (`s4.referencias-externas`) los eventos `PostulacionSeleccionada.v1`, `UsuarioRegistrado.v1` y `ConvenioUniversidadActualizado.v1`, manteniendo sincronizadas sus tablas de referencia locales (`postulaciones_seleccionadas`, `referencias_personas` y `referencias_universidades`).

#### Scenario: Proyección idempotente de eventos externos en S4
- **GIVEN** que `S3`, `S1` y `S2` publican `PostulacionSeleccionada.v1`, `UsuarioRegistrado.v1` y `ConvenioUniversidadActualizado.v1`
- **WHEN** `S4` procesa dichos eventos y recibe un duplicado del mismo `eventId`
- **THEN** proyecta las referencias locales una sola vez, actualiza el nombre de la universidad ante versiones nuevas y omite el duplicado mediante el Inbox

### Requirement: Verificación criptográfica fail-closed y sincronización de programas en S4 (H-8, H-1)

El servicio de Becas MUST verificar criptográficamente la firma (`HS256` o `RS256`) y la vigencia (`exp`/`nbf`) de los tokens M2M en `/internal/v1/*` en modo *fail-closed*, SHALL sincronizar `referencia_programas` desde `ProgramaActualizado.v1`, `CompromisoRequerido.v1`, `CondicionesPermanenciaConfiguradas.v1` y `AporteRegistrado.v1` vía Inbox, y MUST fallar al arrancar en `Production` sin `Seguridad:DatosPagoClaveBase64`.

#### Scenario: Rechazo de token interno con firma inválida o expirado en S4
- **GIVEN** un endpoint interno de `S4` protegido con `SeguridadInterna`
- **WHEN** se invoca con un JWT firmado con otra clave o con `exp` vencido
- **THEN** `S4` responde `401 Unauthorized`

#### Scenario: Sincronización automática de referencia de programa en S4 y fail-fast AES en producción
- **GIVEN** que `S2` publica `ProgramaActualizado.v1`, `CompromisoRequerido.v1`, `CondicionesPermanenciaConfiguradas.v1` y `AporteRegistrado.v1`
- **WHEN** `S4` procesa dichos eventos por Inbox y se intenta instanciar `CifradorDatosPagoAesGcm` en `Production` sin clave
- **THEN** `referencia_programas` queda sincronizada con nombre, alcance, modalidad, monto, compromiso, permanencia y presupuesto, y el cifrador lanza `InvalidOperationException` en `Production`
