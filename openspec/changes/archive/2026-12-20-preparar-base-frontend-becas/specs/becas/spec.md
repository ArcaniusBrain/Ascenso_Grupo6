# Spec Delta

## ADDED Requirements

### Requirement: Resumen de una beca según el rol (HU-17.2, HU-18.1, HU-21.1)

El sistema SHALL permitir consultar el resumen de una beca (programa, universidad, periodo, estado, monto aprobado y monto recibido) a su titular, al coordinador de su programa, a Dirección y a Finanzas. Para cualquier otra persona, la beca MUST tratarse como inexistente, sin revelar que existe.

#### Scenario: Titular de la beca
- **GIVEN** que María tiene una beca activa de "Becas Ingeniería" en 2026-2
- **WHEN** abre su beca
- **THEN** ve el programa, el periodo, el estado "Activa" y cuánto recibió del monto aprobado

#### Scenario: Becaria ajena
- **GIVEN** que Pedro es becario de otro programa
- **WHEN** intenta abrir la beca de María
- **THEN** el sistema responde que la beca no existe

### Requirement: Lista de becas de la persona según su rol (HU-18.1)

La plataforma SHALL mostrar al becario sus propias becas, al coordinador las de sus programas asignados y a Dirección las del programa o periodo que elija. Cada beca de la lista SHALL indicar su programa, su periodo y su estado, y SHALL abrir su detalle.

#### Scenario: Becario con dos becas
- **GIVEN** que Lucía tiene dos becas
- **WHEN** abre la sección de becas
- **THEN** ve sus dos becas y elige cuál abrir

#### Scenario: Coordinador
- **GIVEN** que Laura coordina "Becas Ingeniería"
- **WHEN** abre la sección de becas
- **THEN** ve las becas de "Becas Ingeniería" y no las de otros programas
