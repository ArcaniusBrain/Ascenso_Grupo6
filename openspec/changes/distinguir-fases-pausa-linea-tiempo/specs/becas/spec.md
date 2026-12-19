# Spec Delta

## ADDED Requirements

### Requirement: La línea de tiempo distingue las fases de una pausa (HU-28.1, HU-27.1)

La línea de tiempo de una beca SHALL mostrar con un tipo distinto la pausa solicitada, la pausa aprobada y la pausa rechazada, tanto al coordinador como al becario. Una pausa solicitada o rechazada MUST NOT mostrarse como una pausa vigente. Si el registro no indica la fase, o la fase no se reconoce, el evento SHALL mostrarse como «Pausa».

#### Scenario: Pausa solicitada y aprobada
- **GIVEN** que Pedro solicitó una pausa y el coordinador la aprobó
- **WHEN** Pedro abre la línea de tiempo de su beca
- **THEN** ve dos eventos, «Pausa solicitada» y «Pausa aprobada», cada uno con su fecha

#### Scenario: Pausa rechazada
- **GIVEN** que Pedro solicitó una pausa y el coordinador la rechazó
- **WHEN** Pedro abre la línea de tiempo de su beca
- **THEN** ve «Pausa solicitada» y «Pausa rechazada»
- **AND** ningún evento indica que la beca esté en pausa

#### Scenario: Registro de pausa sin fase
- **GIVEN** que la beca tiene un registro de pausa que no indica su fase
- **WHEN** el coordinador abre la línea de tiempo
- **THEN** ve el evento como «Pausa»

### Requirement: La línea de tiempo distingue la reactivación de una verificación no favorable (HU-28.1, HU-27.2)

La línea de tiempo de una beca SHALL mostrar como «Reactivación» solo la verificación académica favorable que reactivó la beca. La verificación no favorable, que deja la beca *Suspendida*, SHALL mostrarse como «Verificación académica no favorable». Si el registro no indica el resultado, o el resultado no se reconoce, el evento SHALL mostrarse como «Reactivación».

#### Scenario: Verificación no favorable
- **GIVEN** que la beca de Lucía está *Suspendida* por «Pausa» y el coordinador registró la verificación académica como no favorable
- **WHEN** Lucía abre la línea de tiempo de su beca
- **THEN** ve el evento «Verificación académica no favorable»
- **AND** no ve ningún evento «Reactivación»

#### Scenario: Verificación favorable
- **GIVEN** que la beca de Lucía estaba en pausa y el coordinador la reactivó con una verificación favorable
- **WHEN** Lucía abre la línea de tiempo de su beca
- **THEN** ve el evento «Reactivación»
