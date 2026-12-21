## ADDED Requirements

### Requirement: La beca Renovada vuelve a Activa al marcarse como actual el periodo renovado (HU-38.2, HU-26.2)

Cuando Dirección marca como actual un periodo, el sistema SHALL pasar a *Activa* cada beca *Renovada* para ese periodo. Cada cambio SHALL quedar registrado por separado, por beca, con su origen (el sistema), su fecha y su motivo (HU-35.1). El cambio SHALL hacerse en segundo plano, sin bloquear la acción de Dirección.

#### Scenario: Beca renovada al iniciar el periodo
- **GIVEN** "2026-2" es el periodo actual y la beca de Pedro está *Renovada* para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** la beca de Pedro pasa a *Activa*
- **AND** el cambio queda registrado para la beca de Pedro, originado por el sistema, con su fecha y su motivo

#### Scenario: Varias becas renovadas
- **GIVEN** las becas de Pedro y de Marta están *Renovada* para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** las dos becas pasan a *Activa*
- **AND** cada cambio queda registrado por separado

### Requirement: El cambio de periodo solo mueve las becas Renovada para ese periodo (HU-38.2)

El cambio de periodo actual SHALL dejar sin cambios toda beca que no esté *Renovada* para el periodo marcado. Eso incluye las *Suspendida* (también la pausa), las *Renovada* para otro periodo y las que tienen una solicitud de renovación pendiente. Si ninguna beca califica, el sistema MUST NOT generar ningún registro de cambio de estado.

#### Scenario: Beca en pausa no cambia
- **GIVEN** la beca de Ana está *Suspendida* por pausa, su pausa no ha vencido y no tiene renovación para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** la beca de Ana permanece *Suspendida*, sin pasar a *Activa* ni a *Inactiva*

#### Scenario: Renovación en curso no se interrumpe
- **GIVEN** Carlos solicitó la renovación de su beca y la solicitud aún no se decide
- **WHEN** Dirección marca el nuevo periodo como actual
- **THEN** la beca de Carlos conserva su estado y la solicitud sigue pendiente para que el coordinador la decida

#### Scenario: Cambio de periodo sin becas que califiquen
- **GIVEN** no hay becas *Renovada* para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** el sistema no genera ningún registro de cambio de estado de beca

### Requirement: El cambio de periodo es reanudable y no duplica cambios (HU-38.2)

Si el paso de las becas a *Activa* se interrumpe, el sistema SHALL poder reanudarlo sin cambiar dos veces una beca ni duplicar su registro, y ninguna beca SHALL quedar en un estado intermedio. Si llega otra vez el aviso del mismo periodo actual, el sistema MUST NOT repetir los cambios. Si dos cambios de periodo actual ocurren casi al mismo tiempo, los cambios de estado de las becas SHALL corresponder solo al periodo que quedó como actual.

#### Scenario: Reanudar un cambio de periodo interrumpido
- **GIVEN** el cambio a "2027-1" se interrumpió después de pasar a *Activa* la beca de Pedro y antes de pasar la de Marta, y las dos estaban *Renovada* para "2027-1"
- **WHEN** el sistema reanuda el proceso
- **THEN** la beca de Pedro no se actualiza una segunda vez ni genera un registro adicional
- **AND** la beca de Marta pasa a *Activa* con un único registro

#### Scenario: Marcar otra vez el mismo periodo actual
- **GIVEN** "2027-1" ya es el periodo actual y la beca de Pedro ya pasó a *Activa* por ese cambio
- **WHEN** el sistema recibe otra vez el aviso de que "2027-1" es el periodo actual
- **THEN** ninguna beca cambia de estado y no se genera ningún registro nuevo

#### Scenario: Dos cambios de periodo actual casi simultáneos
- **GIVEN** la beca de Pedro está *Renovada* para "2026-2" y la de Marta para "2027-1"
- **WHEN** Dirección marca casi al mismo tiempo "2026-2" y luego "2027-1" como actual, y "2027-1" queda como el periodo actual
- **THEN** solo la beca de Marta pasa a *Activa*
- **AND** la beca de Pedro conserva su estado
