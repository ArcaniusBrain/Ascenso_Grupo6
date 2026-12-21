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

### Requirement: Recepción por API de los reportes académicos de una universidad (HU-24.3)

El sistema SHALL permitir que el sistema académico de una universidad envíe por API uno o varios reportes académicos de un periodo. Cada reporte válido SHALL quedar registrado con promedio, materias aprobadas, materias reprobadas, estado de matrícula y fecha de recepción, con origen la universidad y la indicación de que llegó por la vía de integración, y SHALL quedar disponible para la evaluación de cumplimiento.

#### Scenario: Recepción por API con convenio habilitado
- **GIVEN** que la Universidad del Norte tiene un convenio con intercambio de datos académicos y el envío por API habilitado, y Lucía es becaria de esa universidad
- **WHEN** su sistema académico envía el reporte de Lucía para 2026-2 con promedio, materias aprobadas, materias reprobadas y estado de matrícula
- **THEN** el reporte queda registrado para 2026-2 con origen la Universidad del Norte, indicando que llegó por la vía de integración
- **AND** queda disponible para la evaluación de cumplimiento

### Requirement: Reporte por API de un becario con más de una beca (HU-24.3)

Cuando el becario tenga más de una beca en la universidad que envía (C2), el sistema SHALL registrar el reporte para cada una de ellas.

#### Scenario: Becaria con dos becas en la misma universidad
- **GIVEN** que Lucía tiene dos becas como estudiante de la Universidad del Norte
- **WHEN** la universidad envía un reporte de Lucía para 2026-2
- **THEN** el reporte queda registrado para cada una de sus dos becas

### Requirement: El envío por API exige un convenio que lo habilite (HU-24.3)

El sistema SHALL rechazar el envío completo de una universidad cuyo convenio no habilite el envío de datos académicos por API, sin registrar ningún reporte y devolviendo el motivo. Si el sistema no conoce el convenio de la universidad, SHALL rechazar el envío.

#### Scenario: Convenio sin intercambio de datos
- **GIVEN** que el convenio con la Universidad del Sur no incluye intercambio de datos académicos
- **WHEN** su sistema académico envía un reporte por API
- **THEN** el sistema rechaza el envío y no registra ningún reporte
- **AND** devuelve el motivo del rechazo

### Requirement: La universidad se identifica con una credencial propia (HU-24.3)

El sistema SHALL aceptar envíos y consultas por API solo de una universidad autenticada con su propia credencial, distinta de la del enlace. La universidad SHALL determinarse por esa credencial verificada y MUST NOT determinarse por datos que el emisor pueda escribir libremente en la solicitud. Una universidad MUST NOT enviar ni consultar datos de otra.

#### Scenario: Envío sin credencial válida
- **GIVEN** que un sistema externo no presenta una credencial válida de universidad
- **WHEN** envía un reporte indicando que es la Universidad del Norte
- **THEN** el sistema rechaza el envío y no registra ningún reporte

#### Scenario: Universidad que envía en nombre de otra
- **GIVEN** que la Universidad del Sur presenta su propia credencial
- **WHEN** intenta enviar reportes como la Universidad del Norte
- **THEN** el sistema rechaza el envío y no registra ningún reporte

### Requirement: La API solo acepta reportes de becarios de la universidad que envía (HU-24.3)

El sistema SHALL rechazar cada reporte cuyo estudiante no corresponda a un becario de la universidad que envía, sin registrarlo, y SHALL devolver el motivo. El motivo MUST NOT revelar que la persona es becaria de otra universidad.

#### Scenario: Becario de otra universidad
- **GIVEN** que Pedro es becario de la Universidad del Sur
- **WHEN** la Universidad del Norte envía por API un reporte de Pedro
- **THEN** el sistema rechaza ese reporte, no lo registra y devuelve el motivo del rechazo

### Requirement: Un reporte inválido no impide registrar los demás del envío (HU-24.3)

El sistema SHALL procesar cada reporte del envío por separado. SHALL rechazar el que no indique promedio, materias aprobadas, materias reprobadas o estado de matrícula, y SHALL registrar los demás reportes válidos del mismo envío.

#### Scenario: Envío con un reporte incompleto entre varios válidos
- **GIVEN** que la Universidad del Norte envía en un mismo lote los reportes de Lucía y de Ana para 2026-2, y el de Ana no indica las materias reprobadas
- **WHEN** el sistema procesa el envío
- **THEN** registra el reporte de Lucía y no registra el de Ana
- **AND** devuelve el motivo del rechazo del reporte de Ana

### Requirement: El reporte por API se liga a un periodo registrado (HU-24.3)

El sistema SHALL rechazar los reportes enviados por API para un periodo académico que no esté registrado.

#### Scenario: Periodo no registrado
- **GIVEN** que el periodo 2027-1 todavía no está registrado
- **WHEN** la Universidad del Norte envía por API un reporte para 2027-1
- **THEN** el sistema rechaza ese reporte y no lo registra

### Requirement: Fecha límite y alerta de entrega tardía en los reportes por API (HU-24.3)

El sistema SHALL comparar la fecha de recepción del envío con la fecha límite del periodo, en UTC-4 y con el día de cierre incluido hasta las 23:59. Si la recepción es posterior, SHALL registrar el reporte y mostrar al coordinador la alerta de entrega tardía. El tiempo que tarde el procesamiento MUST NOT convertir en tardío un envío recibido a tiempo.

#### Scenario: Recepción tardía por API
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** la Universidad del Norte envía el reporte de Lucía el 22/02/2027
- **THEN** el reporte se registra y el coordinador ve la alerta de entrega tardía

#### Scenario: Recibido a tiempo y procesado después del cierre
- **GIVEN** que la fecha límite de reportes de 2026-2 es el 20/02/2027
- **WHEN** la universidad envía el reporte el 20/02/2027 a las 23:59 y el sistema lo procesa el 21/02/2027
- **THEN** el reporte se registra sin alerta de entrega tardía

### Requirement: Un reenvío no modifica el reporte ya registrado (HU-24.3)

Cuando ya exista un reporte recibido por API para ese becario y periodo, el sistema SHALL conservarlo con su origen y su fecha de recepción, y SHALL rechazar el nuevo con su motivo. El mismo envío repetido SHALL devolver la misma aceptación sin volver a procesarse.

#### Scenario: Reenvío del mismo reporte
- **GIVEN** que el reporte de Lucía para 2026-2 ya está registrado con origen la Universidad del Norte y fecha de recepción 15/02/2027
- **WHEN** la universidad envía de nuevo un reporte de Lucía para 2026-2
- **THEN** el registro existente conserva su origen y su fecha de recepción
- **AND** no existe ninguna opción de editarlo ni eliminarlo

#### Scenario: Mismo envío repetido por un fallo de red
- **GIVEN** que la Universidad del Norte no recibió la respuesta de un envío que el sistema ya aceptó
- **WHEN** repite exactamente el mismo envío
- **THEN** recibe la misma aceptación y cada reporte queda registrado una sola vez

### Requirement: Resultado del envío por reporte (HU-24.3)

El sistema SHALL permitir que la universidad consulte el resultado de su envío: si ya terminó de procesarse, qué reportes se registraron, cuáles se rechazaron con su motivo y cuáles llegaron tarde.

#### Scenario: Consulta del resultado
- **GIVEN** que la Universidad del Norte envió los reportes de Lucía y de Ana, y el de Ana estaba incompleto
- **WHEN** consulta el resultado del envío ya procesado
- **THEN** ve el de Lucía como registrado y el de Ana como rechazado, con su motivo

### Requirement: El enlace asigna el código de estudiante de sus becarios (HU-24.3, HU-24.2)

El sistema SHALL permitir que el enlace de la universidad asigne y corrija el código de estudiante de los becarios de su universidad, para identificar los reportes que llegan por API. Un código MUST NOT identificar a dos personas distintas en la misma universidad. Corregir un código MUST NOT cambiar los reportes ya registrados.

#### Scenario: Código asignado
- **GIVEN** que Lucía es becaria de la Universidad del Norte
- **WHEN** el enlace de esa universidad le asigna su código de estudiante
- **THEN** los reportes que la universidad envíe por API con ese código se registran para Lucía

#### Scenario: Código ya usado por otra persona
- **GIVEN** que el código de Ana ya está asignado en la Universidad del Norte
- **WHEN** el enlace intenta asignar el mismo código a Lucía
- **THEN** el sistema no lo permite y conserva el código de Ana

#### Scenario: Becario de otra universidad
- **GIVEN** que Pedro es becario de la Universidad del Sur
- **WHEN** el enlace de la Universidad del Norte intenta asignarle un código
- **THEN** el sistema no lo permite

### Requirement: Estado de matrícula no reconocido en los reportes por API (HU-24.3)

El sistema SHALL conservar el texto exacto del estado de matrícula que envía la universidad y clasificarlo con los sinónimos generales y los propios de esa universidad. Si no reconoce el texto, SHALL registrar el reporte, indicarlo en el resultado del envío y alertar al coordinador del programa y al enlace de la universidad, sin aplicar ninguna consecuencia automática.

#### Scenario: Texto no reconocido
- **GIVEN** que la Universidad del Norte envía el reporte de Lucía con un estado de matrícula que el sistema no reconoce
- **WHEN** el sistema procesa el envío
- **THEN** el reporte queda registrado con el texto original
- **AND** el coordinador del programa y el enlace ven la alerta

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
### Requirement: Bandeja de reportes por evaluar en la plataforma (HU-25.1)

La plataforma SHALL ofrecer al coordinador una bandeja con los reportes académicos pendientes de evaluación de sus programas, sin importar por cuál de las tres vías llegaron, con el becario, el programa, el periodo, la vía de entrega, la fecha de entrega y la marca de entrega tardía. Cada reporte SHALL poder abrirse para evaluarlo. La bandeja MUST NOT mostrar reportes de programas de los que el coordinador no es responsable.

#### Scenario: Sin reportes pendientes (HU-25.1 Escenario 6)
- **GIVEN** que no hay reportes académicos sin evaluar en "Becas Ingeniería"
- **WHEN** el coordinador abre la lista de pendientes de evaluación
- **THEN** la plataforma muestra "No hay reportes académicos pendientes de evaluar."

#### Scenario: Reporte recibido por API en la bandeja (HU-25.1 Escenario 11)
- **GIVEN** que el reporte de 2026-2 de Lucía llegó por API desde la Universidad del Norte y "Becas Ingeniería" tiene la condición "Promedio mínimo 14"
- **WHEN** el coordinador abre la lista de pendientes de evaluación de su programa
- **THEN** el reporte de Lucía aparece en la lista y puede abrirse para evaluarlo igual que uno entregado por el becario

#### Scenario: Pendientes de un programa ajeno (HU-25.1 Escenario 10)
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la lista de evaluaciones pendientes de "Becas Ingeniería" o un reporte de ese programa
- **THEN** la plataforma no se los muestra y Carla no ve los reportes académicos ni las condiciones de permanencia de ese programa

### Requirement: Evaluación de cada condición de permanencia en la plataforma (HU-25.1)

Al abrir un reporte pendiente, la plataforma SHALL mostrarlo junto a las condiciones de permanencia vigentes del programa y SHALL pedir que cada condición se marque como cumplida o no cumplida, sin marca previa. Al registrar, la plataforma SHALL mostrar el resultado («Cumple» o «No cumple») y, si alguna condición no se cumple, SHALL indicar que queda pendiente aplicar la consecuencia. Los mensajes del sistema MUST mostrarse tal cual.

#### Scenario: Becario que cumple (HU-25.1 Escenario 3)
- **GIVEN** que Pedro entregó su reporte de 2026-2 con promedio 16,5 y la condición es "Promedio mínimo 14"
- **WHEN** el coordinador marca la condición como cumplida y registra la evaluación
- **THEN** la plataforma muestra la evaluación registrada como "Cumple" y no indica ninguna consecuencia pendiente

#### Scenario: Becario que no cumple (HU-25.1 Escenario 4)
- **GIVEN** que Lucía entregó su reporte de 2026-2 con promedio 12
- **WHEN** el coordinador marca "Promedio mínimo 14" como no cumplida y registra la evaluación
- **THEN** la plataforma muestra la evaluación registrada como "No cumple" e indica que queda pendiente aplicar la consecuencia

#### Scenario: Evaluación incompleta (HU-25.1 Escenario 5)
- **GIVEN** que el programa tiene dos condiciones de permanencia
- **WHEN** el coordinador marca solo una y registra
- **THEN** la plataforma no registra la evaluación y muestra "Indica si se cumple cada condición de permanencia."

#### Scenario: Evaluación concurrente del mismo reporte (HU-25.1 Escenario 8)
- **GIVEN** que el reporte académico de 2026-2 de Pedro está pendiente de evaluación y dos sesiones lo tienen abierto
- **WHEN** ambas registran evaluaciones distintas casi al mismo tiempo
- **THEN** la plataforma muestra en la segunda sesión que el reporte ya fue evaluado y presenta la única evaluación válida

### Requirement: Condiciones de permanencia en el detalle de la beca del becario (HU-25.2)

En el detalle de su propia beca, la plataforma SHALL mostrar al becario el resultado de su última evaluación de permanencia con una fila por condición evaluada y su resultado, el periodo, y, si no cumplió, la condición incumplida, la consecuencia aplicada y el siguiente paso. SHALL mostrar también las evaluaciones de periodos anteriores. La plataforma MUST NOT mostrar la justificación interna del coordinador ni información de becas ajenas.

#### Scenario: Condición incumplida visible (HU-25.2 Escenario 4)
- **GIVEN** que a Lucía se le aplicó una suspensión por no cumplir "Promedio mínimo 14" en 2026-2
- **WHEN** Lucía abre el detalle de su beca
- **THEN** ve "Promedio mínimo 14", el periodo 2026-2, la consecuencia "Suspensión" y el siguiente paso "Presentar plan de recuperación académica"

#### Scenario: Becario que cumple (HU-25.2 Escenario 5)
- **GIVEN** que la evaluación de Pedro en 2026-2 fue "Cumple"
- **WHEN** Pedro abre el detalle de su beca
- **THEN** ve que cumple las condiciones de permanencia de 2026-2, cada condición marcada como cumplida y ningún incumplimiento

#### Scenario: Solo su propia información (HU-25.2 Escenario 6)
- **GIVEN** que a Lucía se le aplicó una consecuencia
- **WHEN** Pedro, becario del mismo programa, consulta su beca
- **THEN** no ve información del incumplimiento de Lucía

#### Scenario: Detalle de una beca revocada (HU-25.2 Escenario 9)
- **GIVEN** que la beca de Lucía fue revocada como consecuencia de un incumplimiento
- **WHEN** Lucía abre el detalle de su beca
- **THEN** la plataforma indica que la beca no puede reactivarse y que, para continuar, debe postular de nuevo
