# ciclos-postulacion Specification

## Purpose

Gestionar la configuración, publicación, consulta y validación de ventana de los ciclos de postulación de cada programa en S3, incluyendo fechas en UTC-4 (cierre inclusive hasta las 23:59), cupo de becarios nuevos, criterios de elegibilidad extensibles, documentos requeridos y cierre por fecha de inicio de inscripciones de cada universidad aliada (`RF-02`, `HU-02.1`, `HU-02.2`).

## Requirements

### Requirement: Creación y configuración base del ciclo de postulación (HU-02.1)

El sistema SHALL permitir al coordinador de un programa crear un ciclo de postulación en estado no publicado, asociado a un periodo académico existente, con fecha de apertura anterior a la fecha de cierre (en UTC-4) y un cupo de becarios nuevos independiente del cupo total del programa, manteniendo una ventana común sin registrar fechas propias por universidad.

#### Scenario: Ciclo creado sin publicar (HU-02.1 Escenario 1)

- **GIVEN** un coordinador asignado al programa "Becas Ingeniería" y un periodo académico "2026-2" existente
- **WHEN** crea un ciclo para el periodo "2026-2" con apertura el 1 de octubre de 2026, cierre el 31 de octubre de 2026 y cupo de 20 becarios nuevos
- **THEN** el sistema crea el ciclo en estado no publicado con esas fechas y ese cupo de becarios nuevos

#### Scenario: Cierre anterior a la apertura (HU-02.1 Escenario 2)

- **GIVEN** un coordinador creando un ciclo para su programa
- **WHEN** indica apertura el 31 de octubre de 2026 y cierre el 1 de octubre de 2026
- **THEN** el sistema rechaza la creación con el mensaje "La fecha de cierre debe ser posterior a la fecha de apertura."

#### Scenario: Fechas de apertura y cierre iguales (HU-02.1 Escenario 8)

- **GIVEN** un coordinador creando un ciclo para su programa
- **WHEN** indica apertura el 1 de octubre de 2026 y cierre el 1 de octubre de 2026
- **THEN** el sistema rechaza la creación con el mensaje "La fecha de cierre debe ser posterior a la fecha de apertura."

#### Scenario: Falta el cupo disponible (HU-02.1 Escenario 10)

- **GIVEN** un coordinador creando un ciclo para "Becas Ingeniería" con apertura el 1 de octubre de 2026 y cierre el 31 de octubre de 2026
- **WHEN** intenta guardar sin indicar el cupo disponible del ciclo
- **THEN** el sistema rechaza la creación con el mensaje "Indica el cupo disponible del ciclo."

#### Scenario: Periodo académico inexistente (HU-02.1 Escenario 12)

- **GIVEN** que el periodo académico "2027-1" no existe en el calendario académico
- **WHEN** un coordinador intenta crear un ciclo de "Becas Ingeniería" para el periodo "2027-1"
- **THEN** el sistema rechaza la creación y no registra ningún ciclo

#### Scenario: Cupo del ciclo independiente del cupo total del programa (HU-02.1 Escenario 13)

- **GIVEN** que "Becas Ingeniería" tiene un cupo total de 20 becarios en el programa y 15 becarios activos
- **WHEN** su coordinador crea el ciclo "2026-2" con un cupo de 5
- **THEN** el ciclo registra 5 becarios nuevos como cupo del ciclo sin alterar el cupo total de 20 becarios del programa

#### Scenario: Ventana común sin fechas propias por universidad (HU-02.1 Escenario 14)

- **GIVEN** que "Universidad A" inicia inscripciones del periodo "2026-2" el 10 de octubre de 2026 y "Universidad B" el 25 de octubre de 2026 en sus convenios
- **WHEN** el coordinador crea el ciclo "2026-2" de "Becas Ingeniería" con apertura el 1 de octubre y cierre el 31 de octubre de 2026
- **THEN** el ciclo almacena únicamente la ventana común del 1 al 31 de octubre sin registrar fechas por universidad

### Requirement: Criterios de elegibilidad adicionales del ciclo (HU-02.1)

El sistema SHALL permitir asociar de forma extensible cero o más criterios de elegibilidad adicionales a un ciclo de postulación, cada uno con tipo, operador y valor obligatorio, de modo que un ciclo sin criterios adicionales sea válido y aplique solo los criterios generales.

#### Scenario: Criterios adicionales definidos (HU-02.1 Escenario 4)

- **GIVEN** un ciclo "2026-2" de "Becas Ingeniería" en configuración
- **WHEN** el coordinador asocia "Promedio mínimo" con valor "14" y "Carrera específica" con valor "Ingeniería Civil", y guarda
- **THEN** el sistema persiste ambos criterios asociados al ciclo

#### Scenario: Ciclo sin criterios adicionales (HU-02.1 Escenario 5)

- **GIVEN** un ciclo "2026-2" de "Becas Ingeniería" en configuración
- **WHEN** el coordinador guarda sin definir criterios de elegibilidad adicionales
- **THEN** el sistema guarda el ciclo sin criterios adicionales asociados

#### Scenario: Criterio adicional sin valor (HU-02.1 FA-3)

- **GIVEN** un ciclo "2026-2" de "Becas Ingeniería" en configuración
- **WHEN** el coordinador intenta guardar el criterio "Promedio mínimo" con valor vacío
- **THEN** el sistema rechaza el guardado con el mensaje "Indica el valor de 'Promedio mínimo'."

### Requirement: Documentos requeridos del ciclo (HU-02.1)

El sistema SHALL permitir definir por cada ciclo el conjunto de documentos requeridos con su nombre obligatorio y su marca de obligatoriedad, manteniendo conjuntos independientes entre distintos programas.

#### Scenario: Documentos requeridos con marca de obligatorio (HU-02.1 Escenario 6)

- **GIVEN** un ciclo "2026-2" de "Becas Ingeniería" en configuración
- **WHEN** el coordinador agrega "Identificación" como obligatorio y "Carta de recomendación" como no obligatorio, y guarda
- **THEN** el ciclo conserva ambos documentos con su respectiva marca de obligatoriedad

#### Scenario: Conjuntos distintos de documentos por programa (HU-02.1 Escenario 7)

- **GIVEN** que el ciclo publicado de "Becas Ingeniería" solicita "Notas" y el ciclo publicado de "Becas Salud" no lo solicita
- **WHEN** un postulante consulta ambas convocatorias
- **THEN** el documento "Notas" aparece únicamente en la convocatoria de "Becas Ingeniería"

#### Scenario: Documento requerido sin nombre (HU-02.1 FA-4)

- **GIVEN** un ciclo "2026-2" de "Becas Ingeniería" en configuración
- **WHEN** el coordinador intenta agregar un documento sin indicar su nombre
- **THEN** el sistema rechaza la operación con el mensaje "Indica el nombre del documento."

### Requirement: Control de permisos por rol y programa asignado (HU-02.1, HU-02.2)

El sistema MUST restringir en el servidor la creación, configuración y publicación de ciclos de postulación únicamente a usuarios con rol de coordinador asignados al programa correspondiente, rechazando cualquier intento de otros roles o de coordinadores de otros programas.

#### Scenario: Coordinador de otro programa no configura un ciclo ajeno (HU-02.1 Escenario 9)

- **GIVEN** un coordinador asignado a "Becas Artes" y no a "Becas Ingeniería"
- **WHEN** intenta consultar o modificar la configuración del ciclo de "Becas Ingeniería"
- **THEN** el sistema niega el acceso y el ciclo permanece sin cambios

#### Scenario: Usuario sin rol de coordinador no configura ciclos (HU-02.1 Escenario 11)

- **GIVEN** un miembro del comité evaluador de "Becas Ingeniería" sin rol de coordinador
- **WHEN** intenta crear o configurar un ciclo para ese programa invocando la operación directamente
- **THEN** el sistema rechaza la operación y no crea ni modifica ningún ciclo

#### Scenario: Solo el coordinador del programa publica la convocatoria (HU-02.2 Escenario 7)

- **GIVEN** una evaluadora del comité de "Becas Ingeniería" y un ciclo "2026-2" sin publicar
- **WHEN** intenta publicar el ciclo "2026-2"
- **THEN** el sistema rechaza la publicación y el ciclo permanece sin publicar

### Requirement: Publicación y consulta pública de convocatorias (HU-02.1, HU-02.2)

El sistema SHALL ocultar a los postulantes todo ciclo no publicado y, al publicarlo el coordinador de su programa, exponer en la consulta de convocatorias sus fechas, cupo de becarios nuevos, criterios de elegibilidad y documentos requeridos con su marca de obligatoriedad, notificando la publicación para el registro de cupo de ciclo e indicadores.

#### Scenario: Ciclo no publicado invisible para postulantes (HU-02.1 Escenario 3, HU-02.2 Escenario 2)

- **GIVEN** que existe el ciclo "2026-2" de "Becas Salud" en estado no publicado
- **WHEN** un postulante consulta la lista de convocatorias publicadas
- **THEN** el ciclo "2026-2" de "Becas Salud" no aparece en los resultados

#### Scenario: Convocatoria publicada y consultada (HU-02.2 Escenario 1)

- **GIVEN** el ciclo "2026-2" de "Becas Ingeniería" configurado con fechas, cupo, criterios y documentos
- **WHEN** su coordinador lo publica y un postulante consulta la convocatoria
- **THEN** el ciclo aparece como convocatoria publicada mostrando fecha de apertura, fecha de cierre, criterios de elegibilidad, documentos requeridos con su marca de obligatorio y cupo de becarios nuevos
- **AND** el sistema emite la notificación de ciclo publicado con el cupo de becarios nuevos

#### Scenario: Sin convocatorias publicadas (HU-02.2 Escenario 3)

- **GIVEN** que no existen ciclos en estado publicado
- **WHEN** un postulante consulta las convocatorias publicadas
- **THEN** el sistema responde con una lista vacía e informa "No hay convocatorias publicadas en este momento."

### Requirement: Validación de la ventana de postulación en UTC-4 y cierre por universidad (HU-02.2)

El sistema MUST evaluar la admisión de postulaciones con una única regla de dominio usando exclusivamente la hora del servidor en UTC-4: el día de cierre se incluye hasta las 23:59 UTC-4, y si la universidad del postulante tiene fecha de inicio de inscripciones registrada para ese periodo, sus disponibilidades se cierran desde las 00:00 UTC-4 de esa fecha sin afectar a otras universidades; si no tiene fecha registrada, aplica solo la ventana común.

#### Scenario: Postulación dentro de la ventana común (HU-02.2 Escenario 4)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con apertura el 1 de octubre y cierre el 31 de octubre de 2026, y fecha del servidor el 15 de octubre de 2026 en UTC-4
- **WHEN** se evalúa la ventana de postulación para una universidad sin inscripciones iniciadas
- **THEN** el sistema determina que la ventana admite postulaciones

#### Scenario: Intento antes de la fecha de apertura (HU-02.2 Escenario 5)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con apertura el 1 de octubre de 2026 y fecha del servidor el 20 de septiembre de 2026 en UTC-4
- **WHEN** se evalúa la ventana de postulación
- **THEN** el sistema rechaza la postulación con el mensaje "Esta convocatoria abre el 1 de octubre de 2026. Aún no puedes postular."

#### Scenario: Intento después de la fecha de cierre (HU-02.2 Escenario 6)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con cierre el 31 de octubre de 2026 y fecha del servidor el 5 de noviembre de 2026 en UTC-4
- **WHEN** se evalúa la ventana de postulación
- **THEN** el sistema rechaza la postulación con el mensaje "Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones."

#### Scenario: Reloj del dispositivo del postulante no determina la ventana (HU-02.2 Escenario 9)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con cierre el 31 de octubre de 2026 y fecha del servidor el 2 de noviembre de 2026 en UTC-4
- **WHEN** se evalúa la ventana aunque el cliente reporte una fecha local del 20 de octubre de 2026
- **THEN** el sistema utiliza el reloj del servidor y rechaza con el mensaje "Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones."

#### Scenario: Día de cierre aceptado hasta las 23:59 UTC-4 (HU-02.2 Escenario 10)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con cierre el 31 de octubre de 2026 y reloj del servidor en el 31 de octubre de 2026 a las 23:45 UTC-4
- **WHEN** se evalúa la ventana de postulación para una universidad sin inscripciones iniciadas
- **THEN** el sistema determina que la ventana admite postulaciones

#### Scenario: Rechazo pasada la medianoche del día de cierre (HU-02.2 Escenario 11)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con cierre el 31 de octubre de 2026 y reloj del servidor en el 1 de noviembre de 2026 a las 00:10 UTC-4
- **WHEN** se evalúa la ventana de postulación
- **THEN** el sistema rechaza con el mensaje "Esta convocatoria cerró el 31 de octubre de 2026. Ya no se aceptan postulaciones."

#### Scenario: Universidad que ya inició sus inscripciones (HU-02.2 Escenario 12)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con cierre el 31 de octubre de 2026, "Universidad A" con inicio de inscripciones del periodo "2026-2" el 10 de octubre de 2026 y reloj del servidor el 15 de octubre de 2026 en UTC-4
- **WHEN** se evalúa la ventana de postulación para un estudiante de "Universidad A"
- **THEN** el sistema rechaza la postulación porque las disponibilidades de "Universidad A" cerraron desde las 00:00 UTC-4 del 10 de octubre de 2026

#### Scenario: Universidad que aún no inicia sus inscripciones (HU-02.2 Escenario 13)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" con cierre el 31 de octubre de 2026, "Universidad B" con inicio de inscripciones del periodo "2026-2" el 25 de octubre de 2026 y reloj del servidor el 15 de octubre de 2026 en UTC-4
- **WHEN** se evalúa la ventana de postulación para un estudiante de "Universidad B"
- **THEN** el sistema determina que la ventana admite postulaciones

#### Scenario: Universidad sin fecha de inicio de inscripciones registrada (C16)

- **GIVEN** la convocatoria publicada "Becas Ingeniería 2026-2" abierta el 15 de octubre de 2026 en UTC-4 y una universidad sin fecha de inicio de inscripciones cargada para el periodo "2026-2"
- **WHEN** se evalúa la ventana de postulación para un estudiante de esa universidad
- **THEN** el sistema considera que las inscripciones no han iniciado y aplica únicamente la ventana común del ciclo

### Requirement: Gestión de ciclos de postulación desde la plataforma por el coordinador (HU-02.1)

La plataforma SHALL permitir únicamente al coordinador de programas asignados crear, editar mientras no estén publicados y publicar ciclos de postulación indicando programa, periodo académico, apertura y cierre en UTC-4, cupo de becarios nuevos, criterios opcionales y documentos requeridos con marca de obligatoriedad.

#### Scenario: Creación de ciclo en borrador y validación de fechas y cupo

- **GIVEN** un coordinador autenticado con programas asignados que accede a la sección de convocatorias
- **WHEN** intenta guardar un ciclo con fecha de cierre igual o anterior a la de apertura o sin cupo de becarios nuevos
- **THEN** la plataforma muestra el mensaje exacto de validación sin registrar el ciclo
- **AND** cuando completa datos válidos, guarda el ciclo como borrador editable sin hacerlo visible a postulantes

#### Scenario: Edición de criterios y documentos requeridos antes de publicar

- **GIVEN** un ciclo en borrador perteneciente a un programa asignado al coordinador
- **WHEN** el coordinador agrega o edita criterios de elegibilidad y documentos requeridos marcando cuáles son obligatorios
- **THEN** la plataforma persiste la configuración actualizada y exige valor para cada criterio y nombre para cada documento

#### Scenario: Publicación del ciclo desde la vista de convocatorias

- **GIVEN** un ciclo en borrador de un programa asignado al coordinador
- **WHEN** el coordinador solicita publicarlo
- **THEN** el ciclo pasa a estado publicado, bloquea la edición de borrador y queda visible en la vista pública de convocatorias

### Requirement: Consulta de convocatorias publicadas y estado de ventana UTC-4 (HU-02.2)

La plataforma SHALL mostrar a las personas postulantes y roles habilitados las convocatorias publicadas con sus fechas de apertura y cierre en UTC-4 (día límite incluido hasta las 23:59), cupo de becarios nuevos, criterios, documentos requeridos y estado efectivo de ventana considerando el inicio de inscripciones por universidad.

#### Scenario: Lista vacía de convocatorias publicadas

- **GIVEN** una persona postulante que accede a convocatorias cuando no existen ciclos publicados
- **WHEN** la plataforma carga la lista de convocatorias
- **THEN** muestra el mensaje `"No hay convocatorias publicadas en este momento."` sin exponer borradores

#### Scenario: Consulta de ventana cerrada por fecha común o por inicio de inscripciones universitarias

- **GIVEN** una convocatoria publicada cuya ventana aún no abre, ya cerró después de las 23:59 UTC-4 o alcanzó la fecha de inicio de inscripciones de la universidad de la persona
- **WHEN** la persona consulta el estado de la ventana para esa convocatoria
- **THEN** la plataforma informa el cierre o apertura según el reloj del servidor en UTC-4 con el mensaje devuelto por el sistema
- **AND** deshabilita la acción de postular mientras la ventana no admita postulaciones

#### Scenario: Consulta de solo lectura para Dirección y Comité

- **GIVEN** un usuario con rol de Dirección o Comité que accede a la sección de convocatorias
- **WHEN** la plataforma carga el listado de convocatorias
- **THEN** presenta únicamente las convocatorias publicadas en modo de solo lectura sin ofrecer acciones de creación, edición, publicación ni postulación
