## MODIFIED Requirements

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
