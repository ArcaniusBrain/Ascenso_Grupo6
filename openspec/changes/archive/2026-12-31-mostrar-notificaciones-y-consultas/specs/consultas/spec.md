# consultas Specification

## Purpose

Definir el comportamiento observable de la interfaz web de mensajería y seguimiento de consultas entre postulantes, becarios y coordinadores de programa (RF-32: HU-32.1 y HU-32.2), incluyendo asociación opcional a postulaciones o becas propias (R30 y excepción v1.3 de R44), protección contra contenido malicioso en texto plano, manejo de concurrencia y actualización en tiempo real.

## ADDED Requirements

### Requirement: Creación de consultas con referencias propias o sin sujeto obligatorio (HU-32.1, R30, R44)

La interfaz web SHALL permitir a postulantes y becarios crear una consulta en texto plano asociándola a cualquiera de sus propias postulaciones o becas —incluidas becas en estado Inactiva— o enviarla como consulta general sin sujeto, bloqueando mensajes vacíos y mostrando el aviso literal cuando no poseen postulación ni beca al requerirse vínculo.

#### Scenario: Consulta asociada a una postulación o beca propia incluida Inactiva (HU-32.1 Escenarios 1, 7 y 8)
- **GIVEN** que una persona posee postulaciones y becas propias, incluida una beca en estado Inactiva
- **WHEN** abre la creación de consulta, selecciona una de sus referencias propias, escribe su mensaje y envía
- **THEN** la consulta se registra en estado abierta asociada únicamente a la referencia elegida y aparece en su bandeja

#### Scenario: Consulta general sin sujeto obligatorio (R44)
- **GIVEN** que una persona desea consultar sin vincular un expediente específico
- **WHEN** elige la opción sin postulación ni beca asociada, escribe su asunto y mensaje y envía
- **THEN** la consulta se registra en estado abierta sin sujeto asociado y aparece en su bandeja

#### Scenario: Validación de mensaje vacío y ausencia de referencias propias (HU-32.1 Escenarios 3 y 6)
- **GIVEN** que una persona abre el formulario de nueva consulta
- **WHEN** intenta enviar sin escribir mensaje, o no posee ninguna postulación ni beca propia al elegir vincular una
- **THEN** la interfaz impide el envío pidiendo escribir el mensaje o muestra "Para enviar una consulta necesitas tener una postulación o una beca." según corresponda

#### Scenario: Tolerancia a fuentes parciales de referencias sin bloquear la pantalla (HU-32.1 Escenario 4)
- **GIVEN** que el usuario tiene acceso solo a sus postulaciones o solo a sus becas propias
- **WHEN** una de las fuentes responde vacía o sin permiso para su rol
- **THEN** la interfaz muestra únicamente las referencias propias disponibles sin bloquear la creación de la consulta

### Requirement: Representación estricta en texto plano anti-XSS (HU-32.1)

La interfaz web MUST mostrar el asunto y todos los mensajes de una consulta estrictamente como texto plano, sin interpretar ni ejecutar etiquetas HTML ni guiones embebidos, tanto para el postulante o becario como para el coordinador.

#### Scenario: Mensaje con etiqueta de script se renderiza literalmente (HU-32.1 Escenario 5)
- **GIVEN** que una consulta contiene el texto `<script>alert('xss')</script>` en su asunto o mensaje
- **WHEN** el postulante, el becario o el coordinador abre la bandeja o el detalle de la consulta
- **THEN** la interfaz muestra los caracteres literales del texto sin interpretar HTML ni ejecutar código

### Requirement: Bandeja paginada, respuesta y cierre de consultas por coordinación con concurrencia (HU-32.2)

La interfaz web SHALL mostrar la bandeja paginada de consultas autorizadas según el rol, permitir al coordinador responder y cerrar consultas de sus programas rechazando respuestas vacías con el aviso literal, bloquear programas ajenos con el mensaje literal y resolver conflictos de concurrencia recargando la conversación.

#### Scenario: Responder y cerrar una consulta de un programa coordinado (HU-32.2 Escenarios 1, 3 y 8)
- **GIVEN** que un coordinador accede a su bandeja de consultas y abre una consulta abierta de su programa
- **WHEN** envía una respuesta válida y luego marca la consulta como cerrada
- **THEN** la consulta pasa a respondida con la nueva entrada en el hilo y posteriormente queda marcada como cerrada para ambas partes

#### Scenario: Respuesta vacía y acceso denegado a otro programa (HU-32.2 Escenarios 4 y 5)
- **GIVEN** que un coordinador intenta enviar una respuesta vacía o abrir una consulta de un programa que no coordina
- **WHEN** ejecuta la acción
- **THEN** la interfaz muestra "Escribe una respuesta antes de enviarla." o "No tienes permiso para gestionar este programa." respectivamente sin modificar la consulta

#### Scenario: Conflicto de concurrencia al responder o cerrar (HU-32.2 Escenario 7)
- **GIVEN** que dos coordinadores del mismo programa tienen abierta la misma consulta y uno envía un cambio antes que el otro
- **WHEN** el segundo coordinador intenta responder o cerrar con una versión desactualizada
- **THEN** la interfaz informa el conflicto, recarga el estado actualizado de la conversación y conserva el borrador para evitar perder la respuesta

### Requirement: Actualización en tiempo real con reconexión y degradación limpia (HU-32.2)

La interfaz web SHALL recibir actualizaciones de mensajes y cambios de estado en la vista de consulta sin recargar la página, reconsultar el estado autoritativo automáticamente al reconectar tras una caída y degradar limpiamente a consulta manual o periódica cuando el canal en tiempo real no esté disponible, sin almacenar credenciales en el navegador.

#### Scenario: Recepción de respuesta sin recargar la página (HU-32.2 Escenario 2)
- **GIVEN** que un postulante o becario mantiene abierto el detalle de su consulta con el canal en tiempo real activo
- **WHEN** el coordinador registra una respuesta o cierra la consulta
- **THEN** la nueva respuesta o el cambio de estado aparecen en pantalla sin recargar la página

#### Scenario: Reconexión y degradación limpia cuando el canal en tiempo real no está disponible
- **GIVEN** que la conexión en tiempo real se interrumpe o no está habilitada en el entorno actual
- **WHEN** el canal reconecta o permanece no disponible
- **THEN** al reconectar la interfaz reconsulta el estado autoritativo de la consulta y, si no está disponible, permite seguir consultando y enviando mensajes sin errores bloqueantes

### Requirement: Acceso por rol y adaptabilidad de la sección de consultas (RF-32)

La navegación principal SHALL ofrecer la sección de consultas a postulantes, becarios y coordinadores, y todas sus vistas SHALL ser completamente utilizables desde 20 rem (320 px) de ancho con medidas relativas y sin desplazamiento horizontal.

#### Scenario: Visibilidad en navegación y uso en teléfono
- **GIVEN** que un postulante, becario o coordinador abre la plataforma desde un dispositivo de 320 px de ancho
- **WHEN** navega a la sección de consultas y abre una conversación
- **THEN** la sección es accesible desde la navegación principal y toda la bandeja y el hilo se operan sin desplazamiento horizontal
