# seguimiento-academico Specification

## Purpose

Recibir cada periodo el rendimiento académico de los becarios por las vías permitidas, controlar su entrega frente a la fecha límite del programa y dejarlo disponible, sin edición retroactiva, para evaluar la permanencia de la beca.

## Requirements

### Requirement: Registro de la fecha límite de entrega de reportes por programa y periodo (HU-24.1)

El coordinador del programa SHALL poder registrar la fecha límite de entrega de reportes académicos de su programa para un periodo académico registrado. La fecha límite MUST quedar disponible para comparar con ella las entregas de los becarios del programa (HU-24.1).

#### Scenario: Registro de la fecha límite por el coordinador
- **GIVEN** que el periodo 2026-2 está registrado y "Becas Ingeniería" no tiene fecha límite de reportes para 2026-2
- **WHEN** el coordinador registra el 20/02/2027 como fecha límite de entrega de reportes de 2026-2
- **THEN** la fecha límite queda registrada para 2026-2 y disponible para comparar las entregas de los becarios del programa

### Requirement: Entrega del reporte académico por el becario con datos completos (HU-24.1)

El becario SHALL poder entregar el reporte académico de un periodo con promedio, materias aprobadas, materias reprobadas y estado de matrícula. El reporte MUST quedar registrado con su periodo y su fecha de entrega. Si falta alguno de esos datos, el sistema MUST rechazarlo con el mensaje "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula." (HU-24.1).

#### Scenario: Entrega completa a tiempo
- **GIVEN** que Pedro tiene una beca *Activa* en el periodo 2026-2 y la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** entrega el 15/02/2027 su reporte con promedio 16,5, 6 materias aprobadas, 0 reprobadas y estado de matrícula "Inscrito"
- **THEN** el reporte queda registrado para 2026-2 con la fecha de entrega y no se genera alerta

#### Scenario: Falta un dato
- **GIVEN** que Pedro está llenando su reporte de 2026-2
- **WHEN** lo envía sin el estado de matrícula
- **THEN** el sistema no lo registra y muestra "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula."

### Requirement: El reporte se liga solo a periodos académicos registrados (HU-24.1)

El sistema SHALL ofrecer para la entrega del reporte únicamente periodos académicos registrados y MUST NOT aceptar un reporte de un periodo que no esté registrado (HU-24.1).

#### Scenario: Periodo no registrado
- **GIVEN** que el periodo 2027-1 todavía no está registrado
- **WHEN** Pedro abre "Entregar reporte académico"
- **THEN** el sistema no ofrece 2027-1 como periodo disponible

### Requirement: Entrega tardía registrada con alerta al coordinador (HU-24.1)

El sistema SHALL comparar la fecha de entrega con la fecha límite del periodo en UTC-4, contando el día de cierre hasta las 23:59. Una entrega posterior MUST registrarse igual y generar para el coordinador del programa la alerta "Reporte académico de <nombre del becario> entregado tarde (<periodo>)" (HU-24.1).

#### Scenario: Entrega tardía
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** Pedro entrega su reporte el 25/02/2027
- **THEN** el reporte se registra y el coordinador ve la alerta "Reporte académico de Pedro Gómez entregado tarde (2026-2)"

#### Scenario: Entrega en la última hora de la fecha límite
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** Pedro entrega su reporte el 20/02/2027 a las 23:59 (UTC-4)
- **THEN** el reporte se registra y no se genera alerta de entrega tardía, porque el día de cierre se incluye hasta las 23:59

#### Scenario: Entrega pasada la medianoche del día límite
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** Pedro entrega su reporte el 21/02/2027 a las 00:05 (UTC-4)
- **THEN** el reporte se registra y se genera la alerta de entrega tardía para el coordinador, porque la entrega es posterior a las 23:59 del día de cierre

### Requirement: El becario solo entrega y consulta reportes de su propia beca (HU-24.1)

El sistema SHALL ofrecer al becario la entrega y la consulta de reportes solo sobre sus propias becas. El filtro MUST aplicarse al consultar los datos y no solo en la interfaz (HU-24.1).

#### Scenario: Solo su propia beca
- **GIVEN** que Pedro y Lucía son becarios del mismo programa
- **WHEN** Pedro entra a "Entregar reporte académico"
- **THEN** el sistema solo le ofrece la beca de Pedro y la beca de Lucía no aparece entre las opciones

### Requirement: Registro del reporte académico por el enlace de la universidad (HU-24.2)

El enlace de una universidad aliada SHALL poder registrar el reporte académico de un becario de su universidad con los mismos datos que el reporte del becario. El reporte MUST indicar que su origen es esa universidad y conservar su autor y su fecha de entrega. Si falta un dato, MUST rechazarse con "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula." (HU-24.2).

#### Scenario: Registro desde la universidad
- **GIVEN** que la Universidad del Norte tiene un convenio con intercambio de datos y Lucía es becaria de esa universidad
- **WHEN** el enlace registra el reporte de Lucía para 2026-2
- **THEN** el reporte queda registrado para 2026-2 con origen "Universidad del Norte"

#### Scenario: Datos incompletos desde la universidad
- **GIVEN** que el enlace de la Universidad del Norte está registrando el reporte de Lucía para 2026-2
- **WHEN** lo envía sin indicar las materias reprobadas
- **THEN** el sistema no lo registra y muestra "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula."

### Requirement: El enlace solo ve y registra becarios de su propia universidad (HU-24.2)

El sistema SHALL mostrar al enlace únicamente los becarios de su universidad y MUST impedirle registrar reportes de becarios de otra universidad. El filtro MUST aplicarse al consultar y escribir los datos, no solo en la interfaz (HU-24.2).

#### Scenario: Becario de otra universidad
- **GIVEN** que Pedro es becario de la Universidad del Sur
- **WHEN** el enlace de la Universidad del Norte busca a Pedro
- **THEN** Pedro no aparece en su lista y no puede registrar su reporte

### Requirement: Fecha límite y alerta de entrega tardía en el registro del enlace (HU-24.2)

La fecha límite del periodo y la alerta de entrega tardía SHALL aplicarse también al reporte que registra el enlace de la universidad, con la misma regla de UTC-4 y día de cierre hasta las 23:59 (HU-24.2).

#### Scenario: Registro tardío desde la universidad
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** el enlace de la universidad registra el reporte de Lucía el 22/02/2027
- **THEN** el reporte se registra y se genera la alerta de entrega tardía

### Requirement: Reporte académico inmutable que conserva su autor (HU-24.2)

Un reporte académico registrado MUST NOT poder editarse ni eliminarse por ningún usuario, tampoco por otro enlace de la misma universidad. El reporte MUST conservar su autor y su fecha de entrega (HU-24.2).

#### Scenario: Aislamiento entre enlaces de la misma universidad
- **GIVEN** que el enlace A de la Universidad del Norte registró el reporte de Lucía para 2026-2
- **WHEN** el enlace B, también de la Universidad del Norte, intenta modificarlo o eliminarlo
- **THEN** no existe ninguna opción para editarlo ni eliminarlo y el registro conserva como autor al enlace A
