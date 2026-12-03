# ofertas Specification (Delta)

## Purpose

Definir el comportamiento de aceptación y rechazo formal de una oferta de beca (`RF-16`, `HU-16.1`, `HU-16.2`), asegurando titularidad, vigencia hasta las `23:59` (`UTC-4`) del día límite, aplicación simultánea y consistente bajo concurrencia de la regla de no doble beneficio (`C2`), creación y activación automática de la beca cuando el programa no exige compromiso (`S10`), liberación de cupo y presupuesto ante el rechazo y registro inmutable de cada decisión (`RF-35`).

## ADDED Requirements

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

Al aceptar una oferta, el sistema MUST verificar simultáneamente que el postulante no tenga otra beca activa (*Otorgada*, *Activa*, *Suspendida* o *Renovada*; *Inactiva* no cuenta) de un programa distinto "completo" si la oferta también lo es, y que la suma de sus becas del periodo no supere el costo de matrícula vigente, manteniendo consistencia bajo concurrencia (HU-16.1).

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
