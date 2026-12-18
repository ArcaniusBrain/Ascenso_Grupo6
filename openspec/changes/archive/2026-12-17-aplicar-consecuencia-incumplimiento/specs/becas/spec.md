# Spec Delta

## ADDED Requirements

### Requirement: Aplicación de la consecuencia por incumplimiento de permanencia (HU-25.2)

Ante una evaluación de permanencia con resultado "No cumple", el coordinador del programa SHALL poder aplicar una de las consecuencias que contempla la política vigente del programa (llamado de atención, suspensión o revocación) junto con el siguiente paso para el becario. La consecuencia MUST quedar registrada en la beca con autor, fecha y motivo (HU-25.2, RF-35).

#### Scenario: Llamado de atención
- **GIVEN** que la política de "Becas Ingeniería" contempla "Llamado de atención" y Pedro no cumplió "Entrega del reporte académico"
- **WHEN** el coordinador aplica el llamado de atención con el siguiente paso "Entregar el reporte a tiempo el próximo periodo"
- **THEN** el llamado de atención queda registrado en la beca, que sigue *Activa*

#### Scenario: Suspensión
- **GIVEN** que la política de "Becas Ingeniería" contempla "Suspensión" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador aplica la suspensión con el siguiente paso "Presentar plan de recuperación académica" y fecha de revisión 15/03/2027
- **THEN** la beca queda *Suspendida* con ese motivo y la decisión queda registrada

### Requirement: El siguiente paso es obligatorio (HU-25.2)

El sistema MUST NOT aplicar una consecuencia sin el siguiente paso para el becario y SHALL mostrar "Indica el siguiente paso para el becario." (HU-25.2).

#### Scenario: Falta el siguiente paso
- **GIVEN** que el coordinador está aplicando la consecuencia a Lucía
- **WHEN** confirma sin escribir el siguiente paso
- **THEN** el sistema no aplica la consecuencia y muestra "Indica el siguiente paso para el becario."

### Requirement: Solo se ofrecen las consecuencias de la política vigente (HU-25.2)

El sistema SHALL ofrecer y aceptar únicamente las consecuencias que contempla la política vigente del programa al momento de aplicarlas, incluso si la política contemplaba otras cuando se registró la evaluación (HU-25.2).

#### Scenario: Consecuencia retirada de la política antes de aplicarla
- **GIVEN** que la evaluación "No cumple" de Lucía quedó pendiente de aplicar consecuencia y la política de "Becas Ingeniería" contemplaba "Revocación"
- **WHEN** el coordinador quita "Revocación" de la política antes de resolver el caso de Lucía
- **THEN** el sistema ya no ofrece "Revocación" como consecuencia disponible para el caso de Lucía

### Requirement: Revocación directa por incumplimiento de permanencia (HU-25.2)

El incumplimiento de una condición de permanencia SHALL contar como incumplimiento grave: si la política del programa contempla la revocación, el coordinador MUST poder revocar directamente una beca *Activa* sin suspenderla antes, con motivo documentado y un código de verificación de un solo uso válido (HU-25.2, HU-22.1, R19).

#### Scenario: Revocación directa de una beca *Activa* por incumplimiento de permanencia
- **GIVEN** que la política de "Becas Ingeniería" contempla "Revocación" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador aplica la revocación con el motivo documentado y un código de un solo uso válido, sin suspender antes la beca
- **THEN** la beca queda *Revocada* y la decisión queda registrada, porque el incumplimiento de una condición de permanencia es incumplimiento grave

### Requirement: La revocación por incumplimiento exige un código de un solo uso válido (HU-25.2)

Hasta que el código de verificación de un solo uso se valide, la beca MUST NOT cambiar de estado. El código vence a los 15 minutos de enviado y sigue las reglas y mensajes de HU-22.1 (HU-25.2).

#### Scenario: Revocación con código de un solo uso incorrecto
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Suspendida* de Lucía
- **WHEN** ingresa un código de verificación de un solo uso incorrecto
- **THEN** la beca sigue *Suspendida* y el sistema muestra "El código no es válido. Solicita uno nuevo." (mensaje definido en HU-22.1)

#### Scenario: Revocación con código de un solo uso vencido
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Activa* de Lucía y el código de un solo uso se le envió hace 20 minutos
- **WHEN** ingresa ese código
- **THEN** la beca sigue *Activa* y la revocación no se aplica, porque el código vence a los 15 minutos de enviado

### Requirement: La consecuencia respeta las transiciones vigentes de la beca (HU-25.2)

Si el estado de la beca cambió y la transición que requiere la consecuencia ya no es válida según HU-21.1 y HU-22.1, el sistema MUST NOT aplicarla y SHALL conservar el estado vigente (HU-25.2).

#### Scenario: Transición ya no válida al aplicar la consecuencia
- **GIVEN** que la evaluación "No cumple" de Lucía está pendiente de aplicar la consecuencia de suspensión y, mientras el coordinador decide, la beca de Lucía queda *Revocada* por otro motivo
- **WHEN** el coordinador intenta aplicar la suspensión
- **THEN** el sistema no la aplica y la beca conserva el estado *Revocada*, porque la transición a *Suspendida* solo parte de *Activa*
