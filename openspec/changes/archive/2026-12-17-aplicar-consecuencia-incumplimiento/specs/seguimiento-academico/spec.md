# Spec Delta

## ADDED Requirements

### Requirement: El becario ve la condición incumplida, la consecuencia y el siguiente paso (HU-25.2)

Cuando se aplica una consecuencia por incumplimiento, el becario SHALL ver en el detalle de su beca la condición que no cumplió, el periodo del reporte, la consecuencia aplicada y el siguiente paso (HU-25.2).

#### Scenario: Condición incumplida visible
- **GIVEN** que a Lucía se le aplicó una suspensión por no cumplir "Promedio mínimo 14" en 2026-2
- **WHEN** Lucía abre el detalle de su beca
- **THEN** ve "Promedio mínimo 14", el periodo 2026-2, la consecuencia "Suspensión" y el siguiente paso "Presentar plan de recuperación académica"

### Requirement: El becario que cumple ve que cumple sus condiciones de permanencia (HU-25.2)

Si la evaluación del periodo fue "Cumple", el becario SHALL ver que cumple las condiciones de permanencia de ese periodo y ningún incumplimiento (HU-25.2).

#### Scenario: Becario que cumple
- **GIVEN** que la evaluación de Pedro en 2026-2 fue "Cumple"
- **WHEN** Pedro abre el detalle de su beca
- **THEN** ve que cumple las condiciones de permanencia de 2026-2 y ningún incumplimiento

### Requirement: El becario ve solo la información de su propia beca (HU-25.2)

El becario MUST ver únicamente el resultado de las evaluaciones y las consecuencias de su propia beca (HU-25.2, RNF de protección de datos personales).

#### Scenario: Solo su propia información
- **GIVEN** que a Lucía se le aplicó una consecuencia
- **WHEN** Pedro, becario del mismo programa, consulta su beca
- **THEN** no ve información del incumplimiento de Lucía

### Requirement: Una beca revocada por incumplimiento no puede reactivarse (HU-25.2)

Si la consecuencia aplicada fue la revocación, el sistema SHALL indicar al becario que la beca no puede reactivarse y que, para continuar, debe postular de nuevo (HU-25.2).

#### Scenario: Detalle de una beca revocada
- **GIVEN** que la beca de Lucía fue revocada como consecuencia de un incumplimiento
- **WHEN** Lucía abre el detalle de su beca
- **THEN** el sistema indica que la beca no puede reactivarse y que, para continuar, debe postular de nuevo
