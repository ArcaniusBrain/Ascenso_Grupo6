## ADDED Requirements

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
