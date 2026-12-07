## ADDED Requirements

### Requirement: Firma electrónica del compromiso del becario y activación de la beca (HU-17.2)

El sistema SHALL permitir al becario titular firmar electrónicamente en la plataforma el compromiso exigido por su programa únicamente cuando su beca se encuentre en estado *Otorgada*, pasando la beca a estado *Activa* sin exigir código de un solo uso ni duplicar una firma ya registrada (`S7`, `S10`) (HU-17.2).

#### Scenario: Firma del compromiso activa la beca
- **GIVEN** que María es becaria de "Becas Ingeniería", programa que exige compromiso, y su beca está en estado *Otorgada*
- **WHEN** lee las condiciones del compromiso y elige "Acepto y firmo"
- **THEN** el compromiso queda registrado con la identidad de María y la fecha, deja de figurar como pendiente y su beca pasa de *Otorgada* a *Activa* (HU-17.2)

#### Scenario: Programa sin compromiso no requiere paso de firma
- **GIVEN** que Luis es becario de "Becas Salud", programa que no exige compromiso
- **WHEN** se evalúa si la beca tiene un compromiso pendiente para habilitar sus desembolsos
- **THEN** el sistema indica que el programa no exige compromiso y no impone ningún paso de firma pendiente (HU-17.2)

#### Scenario: Doble firma no duplica el registro ni repite la activación
- **GIVEN** que María ya firmó el compromiso de "Becas Ingeniería" y su beca quedó en estado *Activa*
- **WHEN** intenta firmar nuevamente el mismo compromiso
- **THEN** el sistema MUST NOT registrar una segunda firma ni repetir la transición de estado e informa que el compromiso ya está firmado (HU-17.2)

#### Scenario: No se puede firmar si la beca ya no está Otorgada
- **GIVEN** que la beca de María en "Becas Ingeniería" salió de estado *Otorgada* antes de firmar el compromiso (por ejemplo, quedó *Revocada*)
- **WHEN** intenta firmar el compromiso pendiente
- **THEN** el sistema no permite la firma e informa el estado actual de la beca (HU-17.2)

### Requirement: Consulta del estado y condiciones del compromiso pendiente o firmado (HU-17.2)

El sistema SHALL permitir al becario titular y al coordinador responsable del programa consultar si la beca exige compromiso, su estado (*Pendiente*, *Firmado* o no exigido) y sus condiciones, manteniendo la beca en *Otorgada* sin habilitar desembolsos mientras falte la firma (HU-17.2).

#### Scenario: Compromiso pendiente mientras no se firma
- **GIVEN** que María es becaria de "Becas Ingeniería", que exige compromiso, y aún no lo ha firmado
- **WHEN** consulta el estado de su beca y su compromiso
- **THEN** ve el compromiso como pendiente de firma junto con sus condiciones, su beca permanece en estado *Otorgada* y los desembolsos no quedan habilitados (HU-17.2)

#### Scenario: Consulta del compromiso firmado por titular y coordinador del programa
- **GIVEN** que María firmó el compromiso de "Becas Ingeniería" el `20/10/2026`
- **WHEN** María o el coordinador responsable de "Becas Ingeniería" consultan el compromiso de la beca
- **THEN** ven la firma registrada con el identificador de María, la fecha `20/10/2026`, el estado firmado y las condiciones aceptadas, mientras que un usuario ajeno recibe denegación de acceso (HU-17.2)

### Requirement: Titularidad exclusiva del becario para firmar su compromiso (HU-17.2)

Únicamente el propio becario titular de la beca SHALL poder firmar su compromiso pendiente; ni otro becario ni el coordinador responsable del programa pueden ejecutar la firma en su nombre (`RF-37`) (HU-17.2).

#### Scenario: Otro becario no puede firmar un compromiso ajeno
- **GIVEN** que el compromiso pendiente pertenece a María en "Becas Ingeniería"
- **WHEN** Luis intenta firmarlo desde su propia cuenta
- **THEN** el sistema le niega el acceso y la beca de María conserva el compromiso pendiente en estado *Otorgada* (HU-17.2)

#### Scenario: El coordinador no puede firmar en nombre del becario
- **GIVEN** que el compromiso pendiente de "Becas Ingeniería" pertenece a María
- **WHEN** el coordinador del programa intenta firmarlo en nombre de María
- **THEN** el sistema le niega el acceso porque solo la persona titular puede firmar su propio compromiso (HU-17.2)

### Requirement: Trazabilidad inmutable de la firma del compromiso (HU-17.2)

Toda firma de compromiso de becario SHALL asentarse en la misma transacción de manera permanente e inmutable con el actor titular, la fecha y hora de firma y las condiciones firmadas, sin edición ni eliminación posterior (`RF-35`) (HU-17.2).

#### Scenario: La firma queda registrada de forma permanente sin edición retroactiva
- **GIVEN** que María firmó el compromiso de "Becas Ingeniería" el `20/10/2026`
- **WHEN** se consulta el registro de decisiones de la beca
- **THEN** figura la firma registrada con la identidad de María, la fecha `20/10/2026` y las condiciones del compromiso, sin posibilidad de editarse ni eliminarse después (HU-17.2)
