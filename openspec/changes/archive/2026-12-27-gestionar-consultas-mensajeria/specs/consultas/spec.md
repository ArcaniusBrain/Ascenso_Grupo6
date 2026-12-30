# consultas Specification

## Purpose

Definir el comportamiento observable de la mensajería de consultas entre postulantes o becarios y coordinadores de programa en la plataforma ASCENSO, incluyendo la creación de consultas asociadas de forma opcional a postulaciones o becas propias (incluidas becas en estado *Inactiva*), la respuesta, el cierre, el aislamiento por titular y programa, el control de concurrencia y la visibilidad en tiempo real (RF-32: HU-32.1, HU-32.2, R30, R44).

## ADDED Requirements

### Requirement: Creación de consulta por postulante o becario (HU-32.1)
Un postulante o becario con al menos una postulación o beca SHALL poder crear una consulta en estado abierta con mensaje obligatorio, asociada de forma opcional a cualquiera de sus propias postulaciones o becas, incluidas becas en estado *Inactiva* (R30, R44).

#### Scenario: Consulta asociada a una postulación propia (HU-32.1 Escenario 1)
- **GIVEN** María tiene una postulación en evaluación en "Becas Ingeniería 2026-2"
- **WHEN** envía la consulta "¿Cuándo sabré el resultado?" asociada a esa postulación
- **THEN** la consulta queda registrada en estado abierta, asociada a su postulación, con autor y fecha
- **AND** la consulta aparece en su lista de consultas

#### Scenario: Consulta sobre una beca en estado Inactiva (HU-32.1 Escenario 8, R30)
- **GIVEN** la beca de Pedro está en estado *Inactiva* porque no renovó a tiempo
- **WHEN** Pedro envía la consulta "¿Qué datos me faltan para reactivar mi beca?" asociada a esa beca
- **THEN** la consulta queda registrada en estado abierta, asociada a su beca *Inactiva*
- **AND** la consulta aparece en su lista de consultas

#### Scenario: Elección entre varias postulaciones y becas propias (HU-32.1 Escenario 7)
- **GIVEN** Lucía tiene dos becas activas en programas distintos y una postulación nueva en un tercer programa
- **WHEN** consulta sus opciones y envía una consulta eligiendo una de ellas
- **THEN** el sistema ofrece las tres referencias propias
- **AND** la consulta queda asociada únicamente a la referencia elegida

#### Scenario: Consulta sin especificar postulación ni beca (R44)
- **GIVEN** María tiene al menos una postulación o beca registrada en la plataforma
- **WHEN** envía una consulta con asunto y mensaje válidos sin indicar una postulación ni beca específica
- **THEN** la consulta queda registrada en estado abierta sin sujeto asociado
- **AND** aparece en su lista de consultas

### Requirement: Restricciones al crear una consulta (HU-32.1)
El sistema MUST impedir la creación de consultas si la persona no posee ninguna postulación ni beca, si el mensaje está vacío o si intenta asociar una postulación o beca perteneciente a otra persona.

#### Scenario: Bloqueo cuando la persona no tiene postulaciones ni becas (HU-32.1 Escenario 3)
- **GIVEN** Jorge tiene una cuenta registrada pero ninguna postulación ni beca
- **WHEN** intenta iniciar o enviar una consulta
- **THEN** el sistema rechaza la operación y responde `"Para enviar una consulta necesitas tener una postulación o una beca."`

#### Scenario: Bloqueo por mensaje vacío al crear consulta (HU-32.1 Escenario 6)
- **GIVEN** María eligió su postulación en "Becas Ingeniería 2026-2" para su consulta
- **WHEN** intenta enviarla sin escribir ningún mensaje
- **THEN** el sistema no crea la consulta y solicita escribir el mensaje
- **AND** no aparece ninguna consulta nueva en su lista

#### Scenario: Bloqueo de referencias ajenas (HU-32.1 Escenario 4)
- **GIVEN** María tiene una postulación y Jorge tiene otra postulación distinta
- **WHEN** María intenta consultar sus opciones o asociar una consulta a la postulación de Jorge
- **THEN** María solo puede ver sus propias postulaciones y becas
- **AND** cualquier intento de asociar una referencia ajena es rechazado por falta de permiso

### Requirement: Conservación de mensajes en texto plano (HU-32.1)
El sistema MUST almacenar y mostrar el contenido de las consultas y sus respuestas como texto plano, sin interpretar ni ejecutar etiquetas o guiones, conservando autor y fecha de cada mensaje.

#### Scenario: El mensaje con etiquetas se guarda y muestra como texto plano (HU-32.1 Escenario 5)
- **GIVEN** María redacta una consulta cuyo texto incluye una etiqueta `<script>`
- **WHEN** envía la consulta
- **THEN** el sistema guarda y entrega el contenido literalmente como texto plano, sin interpretar ni ejecutar la etiqueta, tanto para María como para el coordinador

### Requirement: Bandeja y detalle autorizados de consultas (HU-32.1, HU-32.2)
El sistema SHALL mostrar a cada postulante o becario únicamente sus propias consultas y a cada coordinador únicamente las consultas pertenecientes a los programas que coordina, bloqueando el acceso a consultas de otros programas.

#### Scenario: Coordinador no ve consultas de programas ajenos en su lista (HU-32.2 Escenario 6)
- **GIVEN** la consulta de María pertenece a "Becas Ingeniería" y Carla coordina únicamente "Becas Salud"
- **WHEN** Carla consulta su lista de consultas
- **THEN** la consulta de María no aparece en su lista

#### Scenario: Coordinador sin consultas pendientes en sus programas (HU-32.2 Escenario 8)
- **GIVEN** Carla coordina "Becas Salud" y ningún postulante ni becario de ese programa ha enviado consultas
- **WHEN** Carla consulta su lista de consultas
- **THEN** el sistema devuelve una lista vacía indicando que no hay consultas pendientes

#### Scenario: Coordinador de otro programa bloqueado al abrir o gestionar consulta (HU-32.2 Escenario 5)
- **GIVEN** la consulta de María pertenece a "Becas Ingeniería" y Carla coordina "Becas Salud"
- **WHEN** Carla intenta abrir, responder o cerrar esa consulta
- **THEN** el sistema bloquea el acceso y responde `"No tienes permiso para gestionar este programa."`

### Requirement: Respuesta y cierre de consultas por coordinador (HU-32.2)
El coordinador de un programa SHALL poder responder consultas de sus programas pasando su estado a respondida y cerrarlas pasando a cerrada, rechazando respuestas vacías.

#### Scenario: Responder una consulta abierta (HU-32.2 Escenario 1)
- **GIVEN** la consulta de María sobre su postulación en "Becas Ingeniería 2026-2" está en estado abierta
- **WHEN** el coordinador de "Becas Ingeniería" envía una respuesta válida
- **THEN** la consulta cambia a estado respondida
- **AND** la respuesta queda registrada en la conversación con su autor y fecha

#### Scenario: Rechazar respuesta vacía del coordinador (HU-32.2 Escenario 4)
- **GIVEN** el coordinador de "Becas Ingeniería" abre una consulta en estado abierta
- **WHEN** intenta enviar una respuesta vacía o solo con espacios
- **THEN** el sistema no registra la respuesta, la consulta permanece abierta y responde `"Escribe una respuesta antes de enviarla."`

#### Scenario: Cerrar una consulta respondida (HU-32.2 Escenario 3)
- **GIVEN** la consulta de María está en estado respondida
- **WHEN** el coordinador de "Becas Ingeniería" marca la consulta como cerrada
- **THEN** la consulta cambia a estado cerrada y aparece como cerrada tanto para el coordinador como para María

### Requirement: Visibilidad en tiempo real y consistencia bajo concurrencia (HU-32.2)
El sistema MUST notificar nuevas respuestas y cambios de estado en tiempo real sin recargar la página y proteger las escrituras concurrentes sobre una misma consulta para evitar estados contradictorios o pérdida de respuestas.

#### Scenario: Visualización de respuesta en tiempo real sin recargar (HU-32.2 Escenario 2)
- **GIVEN** María mantiene abierta la vista de su consulta
- **WHEN** el coordinador envía una respuesta válida
- **THEN** el sistema emite un aviso en tiempo real que permite a María ver la nueva respuesta sin recargar la página

#### Scenario: Protección ante escrituras simultáneas sobre la misma consulta (HU-32.2 Escenario 7)
- **GIVEN** dos coordinadores de "Becas Ingeniería" consultan la misma consulta en estado abierta con la misma versión
- **WHEN** ambos intentan enviar su respuesta de forma simultánea
- **THEN** el sistema procesa la primera escritura e incrementa la versión, rechazando por conflicto la escritura obsoleta para que ninguna respuesta se pierda ni quede un estado contradictorio
