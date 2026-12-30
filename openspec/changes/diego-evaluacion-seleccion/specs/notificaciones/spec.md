## ADDED Requirements

### Requirement: Avisar al comité de nuevas asignaciones y del cierre de la evaluación (HU-31.1)

El sistema SHALL avisar al evaluador asignado y recordar el cierre a miembros con asignaciones vigentes del ciclo, respetando sustituciones y manteniendo la consulta si falla el envío.

#### Scenario: HU-31.1 E1 — Aviso al asignar

- **GIVEN** Luis es miembro del comité de "Becas Ingeniería 2026-2"
- **WHEN** el coordinador le asigna la postulación de María Pérez
- **THEN** Luis recibe un aviso que identifica el programa "Becas Ingeniería 2026-2" y la postulación de María Pérez

#### Scenario: HU-31.1 E2 — Cada evaluador asignado recibe su aviso

- **GIVEN** Luis y Ana son miembros del comité de "Becas Ingeniería 2026-2"
- **WHEN** el coordinador asigna la postulación de María Pérez a ambos
- **THEN** Luis y Ana reciben cada uno su aviso

#### Scenario: HU-31.1 E3 — Sin aviso para quien no fue asignado

- **GIVEN** Pedro es miembro del mismo comité pero no fue asignado a la postulación de María Pérez
- **WHEN** el coordinador asigna esa postulación a Luis y Ana
- **THEN** Pedro no recibe ningún aviso sobre esa postulación

#### Scenario: HU-31.1 E4 — Recordatorio antes del cierre

- **GIVEN** la evaluación de "Becas Ingeniería 2026-2" cierra el 20-oct-2026, la anticipación configurada es 2 días y Luis tiene postulaciones asignadas sin evaluar en ese ciclo
- **WHEN** llega el 18-oct-2026
- **THEN** Luis recibe un recordatorio que indica el programa "Becas Ingeniería 2026-2" y la fecha de cierre 20-oct-2026 hasta las 23:59 (UTC-4)

#### Scenario: HU-31.1 E5 — Sin asignaciones, sin recordatorio

- **GIVEN** Pedro es miembro del comité de "Becas Ingeniería 2026-2" pero no tiene postulaciones asignadas en ese ciclo
- **WHEN** llega el momento del recordatorio
- **THEN** Pedro no recibe recordatorio de ese ciclo

#### Scenario: HU-31.1 E6 — Un recordatorio por ciclo

- **GIVEN** Luis tiene asignaciones sin evaluar en "Becas Ingeniería 2026-2" (cierre 20-oct-2026) y en "Becas Salud 2026-2" (cierre 27-oct-2026)
- **WHEN** llega el momento de cada recordatorio
- **THEN** Luis recibe dos recordatorios, cada uno con su programa y su fecha de cierre

#### Scenario: HU-31.1 E7 — Evaluador retirado del comité

- **GIVEN** Luis tenía asignada la postulación de María Pérez en "Becas Ingeniería 2026-2" y el coordinador lo retiró del comité antes del momento del recordatorio
- **WHEN** llega el momento del recordatorio de cierre
- **THEN** Luis no recibe el recordatorio de ese ciclo

#### Scenario: HU-31.1 E8 — Aislamiento entre ciclos del mismo programa

- **GIVEN** Luis tuvo asignaciones en el ciclo 2026-1 de "Becas Ingeniería" y no tiene ninguna en el ciclo 2026-2
- **WHEN** se envían los recordatorios del ciclo 2026-2
- **THEN** Luis no recibe recordatorio de ese ciclo

#### Scenario: HU-31.1 E9 — Falla el envío del aviso de asignación

- **GIVEN** el coordinador asigna la postulación de María Pérez a Luis en "Becas Ingeniería 2026-2"
- **WHEN** el envío del aviso a Luis falla
- **THEN** el envío queda registrado como fallido, la asignación se mantiene y la postulación aparece en la lista de postulaciones asignadas de Luis (HU-08.1)

#### Scenario: HU-31.1 E10 — Falla el envío del recordatorio de cierre

- **GIVEN** llega el momento del recordatorio de cierre para Luis en "Becas Ingeniería 2026-2" (cierre 20-oct-2026)
- **WHEN** el envío del recordatorio falla
- **THEN** el envío queda registrado como fallido, la fecha de cierre sigue siendo 20-oct-2026 y sigue visible para Luis en la plataforma

#### Scenario: HU-31.1 E11 — El recordatorio de cierre no se envía dos veces

- **GIVEN** Luis ya recibió el recordatorio de cierre de "Becas Ingeniería 2026-2" para el momento de anticipación configurado
- **WHEN** el proceso de recordatorios corre de nuevo para ese mismo momento
- **THEN** Luis no recibe un segundo recordatorio de ese ciclo

#### Scenario: HU-31.1 E12 — El aviso va al evaluador que toma el lugar del que declaró conflicto

- **GIVEN** Luis tenía asignada la postulación de María Pérez en "Becas Ingeniería 2026-2" y declaró un conflicto de interés con ella, por lo que la postulación quedó pendiente de reasignación (HU-06.2)
- **WHEN** el coordinador asigna a Elena, miembro del mismo comité sin conflicto declarado, en lugar de Luis
- **THEN** Elena recibe el aviso con el programa "Becas Ingeniería 2026-2" y la postulación de María Pérez, y Luis no recibe ningún aviso sobre esa postulación

#### Scenario: HU-31.1 E13 — El evaluador reemplazado no recibe el recordatorio del ciclo

- **GIVEN** la única postulación asignada a Luis en "Becas Ingeniería 2026-2" pasó a Elena tras el conflicto de interés de Luis, y Elena no ha enviado su evaluación
- **WHEN** llega el momento del recordatorio de cierre del ciclo
- **THEN** Elena recibe el recordatorio y Luis no, porque ya no tiene asignaciones vigentes en ese ciclo
