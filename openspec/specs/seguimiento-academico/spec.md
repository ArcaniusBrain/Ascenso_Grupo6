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

### Requirement: Lista de reportes académicos pendientes de evaluación del coordinador (HU-25.1)

Cada reporte académico recibido SHALL quedar en la lista de pendientes de evaluación del coordinador del programa de la beca hasta que se registre su evaluación. Si el coordinador no tiene reportes sin evaluar, el sistema MUST mostrar "No hay reportes académicos pendientes de evaluar." (HU-25.1).

#### Scenario: Sin reportes pendientes
- **GIVEN** que no hay reportes académicos sin evaluar en "Becas Ingeniería"
- **WHEN** el coordinador abre la lista de pendientes de evaluación
- **THEN** el sistema muestra "No hay reportes académicos pendientes de evaluar."

#### Scenario: El reporte evaluado sale de la lista de pendientes
- **GIVEN** que el reporte de 2026-2 de Pedro está en la lista de pendientes de evaluación de "Becas Ingeniería"
- **WHEN** el coordinador registra su evaluación
- **THEN** el reporte de Pedro deja de aparecer en la lista de pendientes de evaluación

### Requirement: La evaluación es igual para las tres vías de entrada del reporte (HU-25.1)

El reporte académico SHALL quedar pendiente de evaluación y MUST poder evaluarse de la misma forma sin importar si lo entregó el becario (HU-24.1), lo registró el enlace de la universidad (HU-24.2) o llegó por API desde la universidad (HU-24.3) (HU-25.1).

#### Scenario: Evaluación de un reporte recibido por API
- **GIVEN** que el reporte de 2026-2 de Lucía llegó por API desde la Universidad del Norte (HU-24.3) y "Becas Ingeniería" tiene la condición "Promedio mínimo 14"
- **WHEN** el coordinador abre la lista de pendientes de evaluación de su programa
- **THEN** el reporte de Lucía aparece en la lista y puede evaluarse igual que uno entregado por el becario

### Requirement: El reporte se evalúa frente a las condiciones de permanencia del programa (HU-25.1)

Al abrir un reporte pendiente, el sistema SHALL mostrarlo junto a las condiciones de permanencia definidas para el programa de la beca, y el coordinador MUST indicar para cada una si se cumple o no (HU-25.1).

#### Scenario: Reporte junto a las condiciones del programa
- **GIVEN** que "Becas Ingeniería" tiene la condición "Promedio mínimo 14" y Pedro entregó su reporte de 2026-2 con promedio 16,5
- **WHEN** el coordinador abre el reporte de Pedro desde la lista de pendientes
- **THEN** el sistema muestra el reporte de Pedro junto a la condición "Promedio mínimo 14" para marcarla como cumplida o no cumplida

### Requirement: Becario que cumple las condiciones de permanencia (HU-25.1)

Si el coordinador marca todas las condiciones de permanencia como cumplidas, la evaluación SHALL quedar registrada como "Cumple" con su autor y su fecha, y MUST NOT abrir ninguna consecuencia (HU-25.1).

#### Scenario: Becario que cumple
- **GIVEN** que Pedro entregó su reporte de 2026-2 con promedio 16,5 y la condición es "Promedio mínimo 14"
- **WHEN** el coordinador marca la condición como cumplida
- **THEN** la evaluación queda registrada como "Cumple" y no se abre ninguna consecuencia

### Requirement: Becario que no cumple queda pendiente de consecuencia (HU-25.1)

Si el coordinador marca al menos una condición de permanencia como no cumplida, la evaluación SHALL quedar registrada como "No cumple" con su autor y su fecha, y MUST quedar pendiente de aplicar la consecuencia según la política del programa (HU-25.1, HU-25.2). Detectar el incumplimiento MUST NOT cambiar por sí solo el estado de la beca.

#### Scenario: Becario que no cumple
- **GIVEN** que Lucía entregó su reporte de 2026-2 con promedio 12
- **WHEN** el coordinador marca "Promedio mínimo 14" como no cumplida
- **THEN** la evaluación queda registrada como "No cumple" y queda pendiente aplicar la consecuencia

#### Scenario: El incumplimiento no cambia el estado de la beca
- **GIVEN** que la beca de Lucía está *Activa* y su reporte de 2026-2 está pendiente de evaluación
- **WHEN** el coordinador registra la evaluación como "No cumple"
- **THEN** la beca de Lucía sigue *Activa* hasta que se aplique una consecuencia

### Requirement: Cada condición de permanencia debe marcarse (HU-25.1)

El sistema MUST NOT registrar una evaluación en la que alguna condición de permanencia del programa quede sin marcar como cumplida o no cumplida, y SHALL mostrar "Indica si se cumple cada condición de permanencia." (HU-25.1).

#### Scenario: Evaluación incompleta
- **GIVEN** que el programa tiene dos condiciones de permanencia
- **WHEN** el coordinador marca solo una y guarda
- **THEN** el sistema no registra la evaluación y muestra "Indica si se cumple cada condición de permanencia."

### Requirement: Una sola evaluación válida por reporte académico (HU-25.1)

Cada reporte académico SHALL tener como máximo una evaluación registrada. Si dos sesiones intentan evaluar el mismo reporte casi al mismo tiempo, el sistema MUST conservar una sola evaluación válida y rechazar el segundo intento (HU-25.1).

#### Scenario: Evaluación concurrente del mismo reporte
- **GIVEN** que el reporte académico de 2026-2 de Pedro está pendiente de evaluación
- **WHEN** dos sesiones intentan registrar evaluaciones distintas de ese mismo reporte casi al mismo tiempo
- **THEN** el sistema registra una sola evaluación válida para ese reporte y rechaza el segundo intento

### Requirement: La evaluación queda registrada de forma permanente (HU-25.1)

Cada evaluación de cumplimiento SHALL quedar registrada de forma permanente con su autor, su fecha, el resultado de cada condición y el resultado global, y MUST NOT poder editarse ni eliminarse después (HU-25.1, RF-35).

#### Scenario: Evaluación registrada con autor y fecha
- **GIVEN** que el coordinador de "Becas Ingeniería" evaluó el reporte de 2026-2 de Lucía como "No cumple"
- **WHEN** se consulta el registro de decisiones de la beca de Lucía
- **THEN** la evaluación aparece con el coordinador que la registró, la fecha, la condición "Promedio mínimo 14" no cumplida y el resultado "No cumple"

### Requirement: El coordinador evalúa solo los reportes de sus propios programas (HU-25.1)

El coordinador SHALL ver la lista de pendientes, los reportes y las condiciones de permanencia, y registrar evaluaciones, únicamente de los programas de los que es responsable. El alcance MUST aplicarse a los datos consultados, no solo a la interfaz (HU-25.1, RF-37).

#### Scenario: Evaluaciones pendientes de un programa ajeno
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la lista de evaluaciones pendientes de "Becas Ingeniería"
- **THEN** el sistema no se la muestra y Carla no ve los reportes académicos ni las condiciones de permanencia de ese programa

#### Scenario: Evaluar un reporte de un programa ajeno
- **GIVEN** que Carla es coordinadora de "Becas Salud" y el reporte de 2026-2 de Lucía pertenece a "Becas Ingeniería"
- **WHEN** Carla intenta registrar la evaluación de ese reporte
- **THEN** el sistema no registra la evaluación y no le revela el reporte de Lucía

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
