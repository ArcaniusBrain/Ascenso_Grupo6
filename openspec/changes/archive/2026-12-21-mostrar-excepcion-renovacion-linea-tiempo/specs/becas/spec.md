## ADDED Requirements

### Requirement: La línea de tiempo muestra la excepción de renovación (HU-28.1, HU-26.2)

Cuando el coordinador registra la excepción del programa a una beca sin solicitud de renovación (HU-26.2), la línea de tiempo de esa beca SHALL mostrar el evento como «Excepción de renovación», dentro de los eventos de renovación, con su fecha y el periodo al que aplica. La línea de tiempo MUST NOT mostrar el nombre interno del tipo de decisión, tampoco en una excepción registrada antes de este cambio.

#### Scenario: El coordinador ve la excepción con su periodo
- **GIVEN** la beca *Activa* de Ana no tiene solicitud de renovación para 2027-1 y el coordinador registró la excepción del programa con su justificación
- **WHEN** el coordinador abre la línea de tiempo de la beca de Ana
- **THEN** ve el evento «Excepción de renovación» con su fecha
- **AND** al abrirlo ve el periodo 2027-1

#### Scenario: Excepción registrada antes de la corrección
- **GIVEN** la línea de tiempo de la beca de Ana ya tenía guardada una excepción de renovación que se mostraba con el nombre interno del tipo
- **WHEN** el coordinador abre la línea de tiempo después de la corrección
- **THEN** ve ese evento como «Excepción de renovación», dentro de los eventos de renovación

### Requirement: Justificación de la excepción de renovación solo para el personal interno (HU-28.1, HU-26.2)

La justificación de la excepción de renovación y quién la registró SHALL verse en el detalle del coordinador y MUST NOT verse en el detalle del becario, igual que en los demás eventos que no son una suspensión.

#### Scenario: El coordinador ve la excepción con su justificación
- **GIVEN** el coordinador registró la excepción del programa para la beca de Ana en 2027-1 con su justificación
- **WHEN** el coordinador abre ese evento en la línea de tiempo
- **THEN** ve la justificación y quién la registró

#### Scenario: La becaria ve la excepción sin la justificación
- **GIVEN** el coordinador registró la excepción del programa para la beca de Ana en 2027-1
- **WHEN** Ana abre ese evento en la línea de tiempo de su beca
- **THEN** ve el evento «Excepción de renovación» con su fecha y el periodo 2027-1
- **AND** no ve la justificación ni quién la registró
