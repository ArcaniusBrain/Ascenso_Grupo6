# Spec Delta: Postulaciones (Interfaz Web)

## Purpose

Definir el comportamiento observable en la plataforma web para la edición del perfil del postulante por secciones, el envío de postulaciones con bloqueo por doble beneficio, la carga, descarga y rechazo de documentos de soporte, la verificación y anulación de elegibilidad y el retiro voluntario con historial por ciclo (RF-01, RF-03, RF-04, RF-05).

## ADDED Requirements

### Requirement: Edición del perfil de postulante por secciones desde la plataforma (HU-01.1)

La plataforma SHALL permitir a la persona postulante consultar y guardar de forma independiente su sección de datos personales/académicos y su sección socioeconómica, indicando qué campos obligatorios faltan y mostrando un estado de espera con reintento si el registro inicial de su perfil aún está en proceso.

#### Scenario: Guardado parcial de una sección del perfil

- **GIVEN** una persona postulante autenticada que accede a su perfil en la sección de postulaciones
- **WHEN** completa y guarda sus datos personales y académicos dejando pendiente la sección socioeconómica
- **THEN** la plataforma conserva los datos guardados e indica qué sección o campos faltan para habilitar la postulación

#### Scenario: Perfil en proceso de creación inicial

- **GIVEN** una persona recién registrada cuyo perfil aún se encuentra en proceso de creación en el sistema
- **WHEN** accede a su perfil
- **THEN** la plataforma informa que el registro inicial está completándose y ofrece reintentar antes de habilitar la edición

### Requirement: Envío de postulación y aviso de bloqueo por doble beneficio (HU-01.1, HU-01.2)

La plataforma SHALL permitir a la persona postulante enviar una postulación a una convocatoria abierta con su perfil completo y SHALL presentar de forma clara el motivo exacto de bloqueo cuando exista doble beneficio o cuando no sea posible comprobar beneficios activos (falla segura).

#### Scenario: Postulación exitosa a una convocatoria abierta

- **GIVEN** una persona postulante con ambas secciones del perfil completas y sin bloqueo por doble beneficio
- **WHEN** envía su postulación a una convocatoria con ventana abierta
- **THEN** la plataforma registra la postulación en estado Recibida y la muestra en su listado para cargar los documentos requeridos

#### Scenario: Bloqueo por doble beneficio o indisponibilidad de verificación

- **GIVEN** una persona postulante que ya cuenta con una beca activa incompatible en el periodo o ante indisponibilidad del servicio de beneficios
- **WHEN** intenta enviar su postulación a una convocatoria abierta
- **THEN** la plataforma impide completar la postulación y muestra tal cual el mensaje de bloqueo devuelto por el sistema

### Requirement: Carga, resubida y descarga autorizada de documentos de soporte (HU-03.1, HU-03.2)

La plataforma SHALL mostrar a la persona postulante la lista de documentos de su postulación con indicador de postulación completa o incompleta, permitir cargar o volver a subir documentos requeridos y descargar archivos cargados mediante enlace temporal autorizado, exhibiendo motivo y fecha límite UTC-4 en documentos rechazados.

#### Scenario: Indicador de completitud al cargar documentos obligatorios

- **GIVEN** una persona postulante con una postulación en estado Recibida y documentos obligatorios faltantes
- **WHEN** carga un documento obligatorio faltante
- **THEN** la plataforma actualiza el estado del documento y muestra el mensaje de completitud devuelto por el sistema hasta pasar a En verificación al completar el último obligatorio

#### Scenario: Visualización de documento rechazado y resubida dentro o fuera de plazo

- **GIVEN** un documento rechazado por el coordinador con motivo y fecha límite en UTC-4
- **WHEN** la persona postulante consulta su postulación
- **THEN** visualiza el motivo del rechazo y la fecha límite en UTC-4 (incluida hasta las 23:59)
- **AND** puede volver a subir el archivo si está en plazo o ve el mensaje de plazo vencido si la fecha límite expiró

#### Scenario: Descarga autorizada de un documento cargado

- **GIVEN** un usuario autorizado (titular de la postulación o coordinador del programa asignado)
- **WHEN** solicita descargar un documento previamente cargado
- **THEN** la plataforma obtiene un enlace temporal de corta vigencia y abre o descarga el archivo sin exponer rutas permanentes

### Requirement: Visualización de elegibilidad y anulación justificada desde la plataforma (HU-04.1, HU-04.2)

La plataforma SHALL mostrar a la persona postulante el estado de verificación de su postulación junto con el motivo detallado cuando sea No elegible, y SHALL permitir al coordinador de programas asignados ejecutar la verificación de elegibilidad y anular un resultado No elegible ingresando una justificación obligatoria.

#### Scenario: Visualización de motivo de no elegibilidad para la persona postulante

- **GIVEN** una postulación en estado No elegible perteneciente a la persona postulante
- **WHEN** consulta el detalle de su postulación
- **THEN** la plataforma muestra el estado No elegible y el motivo detallado de los criterios incumplidos

#### Scenario: Ejecución de verificación y anulación justificada por el coordinador

- **GIVEN** un coordinador autenticado en la bandeja de postulaciones de sus programas asignados
- **WHEN** ejecuta la verificación sobre una postulación en estado En verificación o anula un resultado No elegible
- **THEN** la plataforma exige una justificación obligatoria antes de anular (`"Indica la justificación para anular este resultado."`)
- **AND** al confirmar con justificación válida actualiza el estado de la postulación a En evaluación

### Requirement: Bandeja de postulaciones y rechazo de documentos por el coordinador (HU-03.2)

La plataforma SHALL ofrecer al coordinador una bandeja acotada a sus programas asignados filtrable por ciclo y estado, permitiéndole revisar y descargar documentos cargados y rechazar un documento de una postulación Recibida indicando motivo obligatorio y fecha límite de resubida en UTC-4.

#### Scenario: Rechazo de documento con motivo obligatorio y fecha límite UTC-4

- **GIVEN** un coordinador revisando un documento cargado de una postulación en estado Recibida de uno de sus programas asignados
- **WHEN** rechaza el documento ingresando un motivo y una fecha límite de resubida en UTC-4
- **THEN** la plataforma valida que el motivo no esté vacío (`"Indica el motivo del rechazo."`) y registra el rechazo mostrando el estado actualizado del documento

### Requirement: Retiro voluntario con confirmación explícita e historial de retiros por ciclo (HU-05.1)

La plataforma SHALL exigir confirmación explícita en un diálogo antes de registrar el retiro voluntario de una postulación en estado Recibida o En verificación, impedir retirar postulaciones ya en evaluación, y permitir al coordinador consultar el listado histórico de postulaciones retiradas por ciclo.

#### Scenario: Retiro voluntario confirmado por la persona postulante

- **GIVEN** una persona postulante con una postulación en estado Recibida o En verificación
- **WHEN** solicita retirarla y confirma la acción en el diálogo de confirmación
- **THEN** la plataforma registra el retiro, cambia el estado a Retirada y conserva la postulación con su fecha de retiro

#### Scenario: Intento de retiro cuando la postulación ya está en evaluación

- **GIVEN** una persona postulante cuya postulación ya pasó a estado En evaluación
- **WHEN** visualiza el detalle o intenta ejecutar el retiro
- **THEN** la plataforma impide retirar y muestra el mensaje `"Tu postulación ya está en evaluación. No se puede retirar."`

#### Scenario: Consulta del listado de retiros por ciclo para el coordinador

- **GIVEN** un coordinador que consulta los retiros de un ciclo de uno de sus programas asignados
- **WHEN** el ciclo no registra postulaciones retiradas
- **THEN** la plataforma muestra `"No hay postulaciones retiradas en este ciclo."` y, cuando existen retiros, los presenta con su fecha de retiro
