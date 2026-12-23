## ADDED Requirements

### Requirement: Carga de documentos de soporte y completitud de postulación (HU-03.1)

El sistema SHALL permitir al postulante cargar los documentos requeridos por la convocatoria en el almacenamiento privado de la Fundación, reflejando el estado de cada documento, excluyendo documentos no obligatorios y rechazados del cálculo de completitud, y transicionando la postulación de Recibida a En verificación al completarse todos los documentos obligatorios.

#### Scenario: Documento cargado en el almacenamiento privado de la Fundación

- **GIVEN** una postulación en estado Recibida que solicita el documento obligatorio "Constancia de ingresos"
- **WHEN** el postulante adjunta el archivo correspondiente y luego el coordinador del programa accede a ese documento
- **THEN** el documento queda registrado como cargado mediante una referencia privada sin enlace público persistido y el archivo se obtiene desde el almacenamiento privado de la Fundación

#### Scenario: Falla al guardar mantiene el documento como faltante

- **GIVEN** un postulante adjuntando su documento obligatorio "Identificación"
- **WHEN** ocurre un error al guardar el archivo en el almacenamiento
- **THEN** el documento permanece como faltante y el sistema muestra `"No pudimos guardar el documento. Intenta de nuevo."`

#### Scenario: Postulación incompleta cuando falta un documento obligatorio

- **GIVEN** un postulante que cargó "Identificación" pero tiene pendiente "Constancia de ingresos", ambos obligatorios
- **WHEN** consulta su postulación
- **THEN** el sistema informa `"Tu postulación está incompleta. Falta 1 documento obligatorio: Constancia de ingresos."` y mantiene la postulación en estado Recibida

#### Scenario: Postulación completa sin cargar documentos no obligatorios

- **GIVEN** un postulante que cargó todos los documentos obligatorios del ciclo y no cargó "Carta de recomendación" por ser no obligatoria
- **WHEN** consulta su postulación tras completar la última carga obligatoria
- **THEN** el sistema informa `"Tu postulación está completa."` y la postulación pasa de Recibida a En verificación

#### Scenario: Documento obligatorio rechazado marca la postulación como incompleta

- **GIVEN** una postulación cuyo documento obligatorio "Identificación" fue rechazado con el motivo "Documento ilegible"
- **WHEN** el postulante consulta su postulación
- **THEN** visualiza "Identificación" en estado rechazado con el motivo "Documento ilegible" y la postulación como incompleta

#### Scenario: Postulación recién creada muestra todos los documentos como faltantes

- **GIVEN** un postulante que acaba de enviar su postulación y no ha cargado ningún archivo
- **WHEN** consulta la lista de documentos de su postulación
- **THEN** todos los documentos requeridos por el ciclo aparecen en estado faltante

#### Scenario: Carga tolerante a interrupción de conexión

- **GIVEN** un postulante cargando el documento "Constancia de ingresos" cuando la conexión se interrumpe antes de confirmar el guardado
- **WHEN** se restablece la conexión y el postulante continúa o reintenta la confirmación de la carga
- **THEN** el documento queda registrado como cargado sin quedar en estado inconsistente ni duplicar el registro

### Requirement: Confidencialidad y acceso autorizado a documentos de postulación (HU-03.1)

El sistema MUST restringir la consulta y descarga de documentos de soporte exclusivamente al postulante titular, al coordinador del programa y a los evaluadores asignados a esa postulación mediante enlaces temporales de corta vigencia, impidiendo el acceso horizontal y registrando trazabilidad ante intentos indebidos.

#### Scenario: Descarga autorizada mediante enlace temporal privado

- **GIVEN** una postulación con un documento cargado
- **WHEN** el postulante titular, el coordinador del programa o un evaluador asignado a esa postulación solicita descargar el documento
- **THEN** el sistema entrega un enlace temporal de corta vigencia para acceder al archivo sin exponer una ruta pública permanente

#### Scenario: Aislamiento horizontal de documentos entre postulantes

- **GIVEN** dos postulantes distintos con documentos cargados en sus respectivas postulaciones
- **WHEN** uno de ellos intenta listar o descargar los documentos del otro
- **THEN** el sistema niega el acceso sin exponer ningún documento ni metadato de archivo

#### Scenario: Evaluador no asignado bloqueado con registro de trazabilidad

- **GIVEN** un miembro del comité evaluador que no está asignado a una postulación determinada
- **WHEN** intenta listar o descargar los documentos de esa postulación
- **THEN** el sistema niega el acceso sin mostrar ni permitir descargar los documentos y registra el intento en la auditoría de accesos denegados

### Requirement: Rechazo de documento con motivo y resubida antes de fecha límite (HU-03.2)

El sistema SHALL permitir únicamente al coordinador del programa rechazar un documento cargado de una postulación en estado Recibida exigiendo motivo obligatorio y fecha límite de resubida en UTC-4 (día límite incluido hasta las 23:59, R20), conservando un registro inmutable sin sobrescribir rechazos previos y permitiendo al postulante volver a subir el documento dentro del plazo.

#### Scenario: Rechazo exitoso de documento en estado Recibida

- **GIVEN** una postulación en estado Recibida con el documento "Identificación" cargado
- **WHEN** el coordinador del programa lo rechaza indicando el motivo "Documento ilegible" y una fecha límite de resubida
- **THEN** el documento pasa a estado rechazado con ese motivo y fecha límite, y se persiste una decisión inmutable

#### Scenario: Rechazo bloqueado sin motivo obligatorio

- **GIVEN** un coordinador de programa rechazando el documento "Identificación"
- **WHEN** confirma la operación sin indicar motivo
- **THEN** el sistema no registra el rechazo, mantiene el documento como cargado y muestra `"Indica el motivo del rechazo."`

#### Scenario: Postulante visualiza motivo de rechazo y fecha límite

- **GIVEN** un documento "Identificación" rechazado con motivo "Documento ilegible" y fecha límite 20 de octubre de 2026
- **WHEN** el postulante consulta su postulación
- **THEN** visualiza el documento en estado rechazado, el motivo "Documento ilegible" y la fecha límite de resubida

#### Scenario: Resubida a tiempo antes de la fecha límite

- **GIVEN** un documento "Identificación" rechazado con fecha límite 20 de octubre de 2026 siendo 18 de octubre de 2026 en UTC-4
- **WHEN** el postulante sube un nuevo archivo para ese documento
- **THEN** el documento vuelve a estado cargado con la nueva referencia privada de archivo

#### Scenario: Resubida aceptada el mismo día límite hasta las 23:59 UTC-4

- **GIVEN** un documento rechazado con fecha límite 20 de octubre de 2026 y reloj de negocio en 20 de octubre de 2026 a las 23:30 UTC-4
- **WHEN** el postulante sube un nuevo archivo para ese documento
- **THEN** el sistema acepta la carga y el documento pasa a estado cargado

#### Scenario: Resubida rechazada después de la medianoche del día límite en UTC-4

- **GIVEN** un documento rechazado con fecha límite 20 de octubre de 2026 y reloj de negocio en 21 de octubre de 2026 a las 00:10 UTC-4 o en fecha posterior
- **WHEN** el postulante intenta subir un nuevo archivo
- **THEN** el sistema no acepta el archivo, mantiene el documento rechazado y muestra `"La fecha límite para volver a subir este documento venció el 20 de octubre de 2026."`

#### Scenario: Resubida del último documento obligatorio completa la postulación

- **GIVEN** una postulación en estado Recibida donde "Identificación" rechazada era el único documento obligatorio pendiente
- **WHEN** el postulante vuelve a subir "Identificación" dentro de la fecha límite
- **THEN** el documento queda cargado, la postulación queda completa y transiciona a En verificación

#### Scenario: Postulante no puede rechazar su propio documento

- **GIVEN** una postulación en estado Recibida con un documento cargado
- **WHEN** el postulante titular intenta ejecutar el rechazo del documento
- **THEN** el sistema niega la operación y el documento permanece cargado

#### Scenario: Coordinador de otro programa no puede rechazar documento ajeno

- **GIVEN** una postulación perteneciente al programa "Becas Ingeniería" y un coordinador asignado únicamente a "Becas Artes"
- **WHEN** ese coordinador intenta rechazar un documento de la postulación
- **THEN** el sistema niega la operación y el documento permanece cargado

#### Scenario: Registro permanente de rechazo sin sobrescribir rechazos previos

- **GIVEN** un documento rechazado por el coordinador del programa con autor, fecha y motivo "Documento ilegible"
- **WHEN** se consulta el historial de decisiones o se registra un rechazo posterior
- **THEN** el rechazo permanece inmutable sin posibilidad de edición ni eliminación y sin sobrescribir rechazos previos

### Requirement: Verificación automática de elegibilidad básica y exposición de motivo (HU-04.1)

El sistema SHALL verificar automáticamente la elegibilidad de toda postulación en estado En verificación evaluando sobre la copia inmutable del perfil los criterios configurados del ciclo, las restricciones de universidad y carrera del programa, la condición en universidad aliada y el promedio certificado (prevaleciendo la API universitaria sobre el registro manual, C5, R35), pasando a En evaluación si cumple o a No elegible con motivo y trazabilidad permanente si incumple.

#### Scenario: Postulación completa que cumple todas las reglas pasa a En evaluación

- **GIVEN** una postulación en estado En verificación cuya copia de perfil registra "Ingeniería Civil" y cumple todos los criterios del ciclo "Becas Ingeniería 2026-2" y las restricciones del programa
- **WHEN** el sistema ejecuta la verificación de elegibilidad
- **THEN** la postulación pasa de En verificación a En evaluación sin motivo de no elegibilidad

#### Scenario: Postulación que incumple una regla pasa a No elegible y muestra el motivo al titular

- **GIVEN** una postulación en estado En verificación cuya copia de perfil registra la carrera "Derecho" frente a una convocatoria que exige "Ingeniería Civil"
- **WHEN** el sistema ejecuta la verificación de elegibilidad y el postulante consulta su postulación
- **THEN** la postulación pasa a No elegible, se registra la decisión inmutable y el postulante visualiza `"La carrera Derecho no está entre las carreras elegibles de esta convocatoria."`

#### Scenario: Postulación incompleta permanece en Recibida y no se verifica

- **GIVEN** una postulación en estado Recibida a la que le falta al menos un documento obligatorio
- **WHEN** se intenta ejecutar la verificación de elegibilidad
- **THEN** el sistema no la verifica y la postulación permanece en estado Recibida

#### Scenario: Prohibición de saltar etapas de la máquina de estados

- **GIVEN** una postulación en estado Recibida
- **WHEN** se intenta transicionarla directamente a En evaluación o a Otorgada sin pasar por la verificación
- **THEN** el sistema impide la transición y la postulación permanece en estado Recibida

#### Scenario: Postulación elegible no muestra motivo de no elegibilidad

- **GIVEN** una postulación en estado En evaluación
- **WHEN** el postulante titular consulta su postulación
- **THEN** visualiza el estado En evaluación y ningún motivo de no elegibilidad

#### Scenario: Aislamiento horizontal del motivo de no elegibilidad

- **GIVEN** una postulación en estado No elegible perteneciente a un postulante
- **WHEN** otro postulante intenta consultarla
- **THEN** el sistema niega el acceso sin exponer la postulación ni su motivo de no elegibilidad

#### Scenario: Verificación con promedio proveniente de API universitaria y prevalencia sobre manual

- **GIVEN** un ciclo que exige promedio mínimo 14 y una postulación en En verificación de una universidad con promedio 16 reportado por API (aun si existiera un registro manual previo)
- **WHEN** el sistema ejecuta la verificación de elegibilidad
- **THEN** prevalece el promedio de la API, la postulación pasa a En evaluación y queda registrada la vía de entrada por API y el origen

#### Scenario: Verificación con promedio por registro manual cuando la universidad no tiene API

- **GIVEN** un ciclo que exige promedio mínimo 14 y una postulación en En verificación de una universidad sin API cuyo promedio registrado manualmente es 12
- **WHEN** el sistema ejecuta la verificación de elegibilidad
- **THEN** la postulación pasa a No elegible con motivo de promedio mínimo y el registro inmutable consigna la vía de entrada manual

### Requirement: Anulación justificada de resultado No elegible por coordinador (HU-04.2)

El sistema SHALL permitir únicamente al coordinador del programa anular una postulación en estado No elegible mediante justificación obligatoria, transicionándola a En evaluación, impidiendo la anulación desde cualquier otro estado o la doble anulación, y persistiendo una decisión inmutable.

#### Scenario: Coordinador del programa anula No elegible con justificación

- **GIVEN** una postulación en estado No elegible del programa asignado al coordinador
- **WHEN** el coordinador anula el resultado indicando la justificación "Cambio de carrera aprobado por su universidad"
- **THEN** la postulación pasa de No elegible a En evaluación y queda registrada una decisión inmutable con autor, fecha y justificación

#### Scenario: Anulación rechazada sin justificación obligatoria

- **GIVEN** una postulación en estado No elegible del programa asignado al coordinador
- **WHEN** el coordinador intenta anular el resultado sin indicar justificación
- **THEN** el sistema impide la operación, mantiene el estado No elegible y muestra `"Indica la justificación para anular este resultado."`

#### Scenario: Miembro del comité evaluador no puede anular No elegible

- **GIVEN** una postulación en estado No elegible y un usuario con rol de miembro del comité evaluador
- **WHEN** el evaluador intenta anular el resultado
- **THEN** el sistema niega la operación y la postulación permanece en estado No elegible

#### Scenario: Coordinador de otro programa no puede anular resultado ajeno

- **GIVEN** una postulación en estado No elegible de "Becas Ingeniería" y un coordinador asignado únicamente a "Becas Salud"
- **WHEN** ese coordinador intenta anular el resultado
- **THEN** el sistema niega la operación y la postulación permanece en estado No elegible

#### Scenario: Prohibición de anular postulación elegible o ejecutar doble anulación

- **GIVEN** una postulación que ya se encuentra en estado En evaluación (por haber sido elegible o por una anulación previa)
- **WHEN** el coordinador del programa intenta anular el resultado No elegible
- **THEN** el sistema impide la operación y la postulación permanece en estado En evaluación

#### Scenario: Registro inmutable de la anulación en el historial

- **GIVEN** una anulación de resultado No elegible registrada por el coordinador con fecha y justificación
- **WHEN** se consulta el historial de decisiones de la postulación
- **THEN** se visualiza la anulación con autor, fecha y justificación sin posibilidad de editarla ni eliminarla
