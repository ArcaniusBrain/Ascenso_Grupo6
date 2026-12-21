# Spec Delta — seguimiento-academico

## ADDED Requirements

### Requirement: El becario entrega y consulta el reporte académico desde su beca (HU-24.1)

La plataforma SHALL ofrecer al becario, dentro de su beca, una vista del reporte académico con los reportes entregados de esa beca y la opción "Entregar reporte académico". Cada reporte SHALL mostrar su periodo, su fecha y hora de entrega en UTC-4, su origen y si se entregó tarde. Para entregar, la plataforma SHALL ofrecer solo los periodos académicos registrados y MUST NOT enviar un reporte al que le falte promedio, materias aprobadas, materias reprobadas o estado de matrícula.

#### Scenario: Entrega completa desde la beca (HU-24.1 Escenario 1)
- **GIVEN** que Pedro tiene una beca *Activa* en el periodo 2026-2 y la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** el 15/02/2027 abre su beca, elige "Entregar reporte académico" y envía promedio 16,5, 6 materias aprobadas, 0 reprobadas y estado de matrícula "Inscrito"
- **THEN** el reporte aparece en la lista de su beca para 2026-2 con la fecha de entrega y sin marca de entrega tardía

#### Scenario: Falta un dato en la plataforma (HU-24.1 Escenario 2)
- **GIVEN** que Pedro está llenando su reporte de 2026-2
- **WHEN** lo envía sin el estado de matrícula
- **THEN** la plataforma no lo registra y muestra "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula."

#### Scenario: Solo periodos registrados en la plataforma (HU-24.1 Escenario 6)
- **GIVEN** que el periodo 2027-1 todavía no está registrado
- **WHEN** Pedro abre "Entregar reporte académico"
- **THEN** la lista de periodos no incluye 2027-1

#### Scenario: Beca de otra persona en la plataforma (HU-24.1 Escenario 4)
- **GIVEN** que Pedro y Lucía son becarios del mismo programa
- **WHEN** Pedro abre directamente la dirección de la beca de Lucía
- **THEN** la plataforma no muestra ningún reporte de Lucía ni le ofrece entregar en esa beca

### Requirement: Ningún reporte académico se edita ni se elimina desde la plataforma (HU-24.2, HU-24.3)

La plataforma MUST NOT ofrecer a ningún rol una opción para editar ni eliminar un reporte académico registrado, y SHALL mostrar el origen de cada reporte: el becario, la universidad o la universidad por la vía de integración.

#### Scenario: Otro enlace de la misma universidad ve el reporte (HU-24.2 Escenario 5)
- **GIVEN** que el enlace A de la Universidad del Norte registró el reporte de Lucía para 2026-2
- **WHEN** el enlace B, también de la Universidad del Norte, abre los reportes de Lucía
- **THEN** ve el reporte con origen "Universidad del Norte" y no tiene ninguna opción para editarlo ni eliminarlo

#### Scenario: Reporte recibido por integración (HU-24.3 Escenarios 1 y 7)
- **GIVEN** que el reporte de Lucía para 2026-2 llegó por API desde la Universidad del Norte el 15/02/2027
- **WHEN** el coordinador del programa abre los reportes de la beca de Lucía
- **THEN** ve el reporte con origen la Universidad del Norte, indicado como llegado por la vía de integración, con su fecha de recepción y sin opciones para editarlo ni eliminarlo

### Requirement: El coordinador consulta y registra la fecha límite de reportes desde la plataforma (HU-24.1)

La plataforma SHALL permitir al coordinador elegir uno de sus programas y un periodo académico registrado, ver la fecha límite de reportes registrada, indicando que vale hasta las 23:59 (UTC-4) de ese día, y, si no hay ninguna, registrarla.

#### Scenario: Registro de la fecha límite en la plataforma (HU-24.1 Escenario 7)
- **GIVEN** que el periodo 2026-2 está registrado y "Becas Ingeniería" no tiene fecha límite de reportes para 2026-2
- **WHEN** el coordinador elige "Becas Ingeniería" y 2026-2 y registra el 20/02/2027
- **THEN** la plataforma muestra la fecha límite del 20/02/2027 hasta las 23:59 (UTC-4) para 2026-2

### Requirement: El coordinador ve las alertas de entrega tardía de sus programas (HU-24.1, HU-24.2, HU-24.3)

La plataforma SHALL mostrar al coordinador las alertas de entrega tardía de los reportes de sus programas, sin importar por cuál de las tres vías llegó el reporte, con el texto "Reporte académico de <nombre del becario> entregado tarde (<periodo>)", y MUST NOT mostrarle alertas de programas que no coordina.

#### Scenario: Alerta de la entrega del becario (HU-24.1 Escenario 3)
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** Pedro entrega su reporte el 25/02/2027 y el coordinador abre sus alertas
- **THEN** el coordinador ve "Reporte académico de Pedro Gómez entregado tarde (2026-2)"

#### Scenario: Alerta pasada la medianoche del día límite (HU-24.1 Escenario 8)
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** Pedro entrega su reporte el 21/02/2027 a las 00:05 (UTC-4) y el coordinador abre sus alertas
- **THEN** el coordinador ve la alerta de entrega tardía de Pedro para 2026-2

#### Scenario: Alerta del registro de la universidad (HU-24.2 Escenario 4, HU-24.3 Escenario 5)
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** el reporte de Lucía se registra el 22/02/2027 por el enlace o por la API de su universidad, y el coordinador abre sus alertas
- **THEN** el coordinador ve la alerta de entrega tardía de Lucía para 2026-2

### Requirement: El enlace registra el reporte académico desde la lista de becarios de su universidad (HU-24.2)

La plataforma SHALL mostrar al enlace la lista de los becarios de su universidad y solo de ella, y SHALL permitirle elegir un becario y un periodo académico registrado para registrar su reporte con los mismos datos que el del becario. Si el enlace no tiene una universidad aliada en su identidad, la plataforma MUST mostrar el mensaje del sistema sin mostrar becarios.

#### Scenario: Registro desde la universidad en la plataforma (HU-24.2 Escenario 1)
- **GIVEN** que la Universidad del Norte tiene un convenio con intercambio de datos y Lucía es becaria de esa universidad
- **WHEN** el enlace abre a Lucía en su lista y registra su reporte para 2026-2
- **THEN** el reporte aparece en la lista de reportes de Lucía para 2026-2 con origen "Universidad del Norte"

#### Scenario: Becario de otra universidad en la plataforma (HU-24.2 Escenario 3)
- **GIVEN** que Pedro es becario de la Universidad del Sur
- **WHEN** el enlace de la Universidad del Norte busca a Pedro en su lista o abre directamente la dirección de su beca
- **THEN** Pedro no aparece y la plataforma no le ofrece registrar su reporte

#### Scenario: Datos incompletos desde la universidad en la plataforma (HU-24.2 Escenario 6)
- **GIVEN** que el enlace de la Universidad del Norte está registrando el reporte de Lucía para 2026-2
- **WHEN** lo envía sin indicar las materias reprobadas
- **THEN** la plataforma no lo registra y muestra "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula."

### Requirement: El enlace asigna el código de estudiante desde la lista de becarios (HU-24.3, HU-24.2)

La plataforma SHALL mostrar al enlace el código de estudiante de cada becario de su universidad, o que no lo tiene, y SHALL permitirle asignarlo o corregirlo. Si el sistema rechaza el código, la plataforma MUST mostrar el mensaje del sistema y conservar el código anterior. Un código asignado SHALL verse en todas las becas de esa persona en la universidad.

#### Scenario: Código asignado desde la plataforma (HU-24.3)
- **GIVEN** que Lucía es becaria de la Universidad del Norte y no tiene código de estudiante
- **WHEN** el enlace le asigna su código desde la lista de becarios
- **THEN** la lista muestra el código de Lucía en cada una de sus becas en esa universidad

#### Scenario: Código ya usado por otra persona en la plataforma (HU-24.3)
- **GIVEN** que el código de Ana ya está asignado en la Universidad del Norte
- **WHEN** el enlace intenta asignar el mismo código a Lucía
- **THEN** la plataforma muestra el mensaje del sistema, Lucía conserva su código anterior y Ana conserva el suyo

### Requirement: Alertas de matrícula no reconocida para el coordinador y el enlace (HU-24.3)

La plataforma SHALL mostrar al coordinador las alertas de estado de matrícula no reconocido de los reportes de sus programas, indicando el programa de cada una y permitiendo filtrarlas por programa y periodo, y SHALL mostrar al enlace las de su universidad. Cada alerta SHALL mostrar el texto exacto que envió la universidad. La alerta solo informa: MUST NOT ofrecer ninguna acción sobre el reporte.

#### Scenario: El coordinador filtra por programa (HU-24.3)
- **GIVEN** que Laura coordina "Becas Ingeniería" y "Becas Salud", y la Universidad del Norte envió el reporte de Lucía, de "Becas Ingeniería", con un estado de matrícula que el sistema no reconoce
- **WHEN** Laura filtra las alertas de matrícula por "Becas Ingeniería"
- **THEN** ve la alerta de Lucía con el programa "Becas Ingeniería" y el texto original del estado de matrícula

#### Scenario: Un coordinador filtra por un programa que no coordina (HU-24.3)
- **GIVEN** que Laura coordina solo "Becas Ingeniería"
- **WHEN** pide las alertas de matrícula de "Becas Salud"
- **THEN** el sistema le niega el acceso sin mostrar alertas

#### Scenario: El enlace ve solo las de su universidad (HU-24.3)
- **GIVEN** que hay alertas de matrícula de la Universidad del Norte y de la Universidad del Sur
- **WHEN** el enlace de la Universidad del Norte abre su lista de becarios
- **THEN** ve solo las alertas de la Universidad del Norte
