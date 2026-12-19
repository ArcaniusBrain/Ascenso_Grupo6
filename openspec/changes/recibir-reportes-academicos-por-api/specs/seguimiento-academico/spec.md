# Spec Delta

## ADDED Requirements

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
