# Spec Delta: Ciclos de Postulación (Interfaz Web)

## Purpose

Definir el comportamiento observable en la plataforma web para que el coordinador cree, edite, publique y verifique ciclos de postulación de sus programas asignados, y para que las personas postulantes y los roles autorizados consulten convocatorias publicadas y su ventana vigente en UTC-4 (RF-02).

## ADDED Requirements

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
