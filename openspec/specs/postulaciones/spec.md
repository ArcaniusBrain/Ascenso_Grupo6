# postulaciones Specification

## Purpose

Definir el comportamiento observable de la capacidad `postulaciones`: gestión del perfil del postulante por secciones con guardado parcial, envío de postulaciones con copia inmutable del perfil y prevención de doble beneficio en tres capas, confidencialidad de datos sensibles y retiro voluntario antes del inicio de la evaluación con historial por ciclo (`RF-01`, `RF-05`).

## Requirements

### Requirement: Perfil de postulante por secciones con guardado parcial (HU-01.1)

El sistema SHALL permitir al postulante completar y actualizar su perfil en dos secciones independientes (personales/académicas y socioeconómicas), calculando la completitud por sección, exigiendo universidad aliada con condición Matriculado o Admitido, unicidad por número de cédula (R1) y tolerancia a guardado parcial.

#### Scenario: Completar ambas secciones del perfil con universidad aliada

- **GIVEN** un estudiante matriculado en la universidad aliada "Universidad A" con cuenta de postulante creada
- **WHEN** registra su identificación, contacto, "Universidad A", condición "Matriculada", carrera "Ingeniería Civil", periodo académico "2026-2", ingreso familiar declarado de 400 y composición familiar de 4 personas, y guarda su perfil
- **THEN** el sistema marca ambas secciones del perfil como completas

#### Scenario: Guardar parcialmente y retomar tras pérdida de conexión

- **GIVEN** un postulante que guardó su identificación y datos de contacto y perdió la conexión antes de terminar
- **WHEN** vuelve a ingresar a su perfil
- **THEN** el sistema conserva los datos ya guardados y le permite continuar completando el resto de las secciones

#### Scenario: Faltan campos mínimos al guardar una sección

- **GIVEN** un postulante editando su sección personal y académica
- **WHEN** intenta guardarla sin indicar la carrera
- **THEN** el sistema conserva los demás datos capturados, mantiene la sección incompleta y muestra `"Falta completar: carrera."`

#### Scenario: Universidad no aliada rechazada en el perfil

- **GIVEN** un estudiante cuya universidad "Universidad Z" no está registrada como universidad aliada
- **WHEN** intenta seleccionar o registrar "Universidad Z" en su perfil
- **THEN** el sistema no permite usarla y muestra `"Solo pueden postular estudiantes matriculados o admitidos en una universidad aliada."`

#### Scenario: Cédula duplicada rechazada en el perfil

- **GIVEN** que ya existe una cuenta registrada con la cédula `"V-12345678"`
- **WHEN** otra cuenta intenta registrar la misma cédula `"V-12345678"`
- **THEN** el sistema rechaza la operación y muestra `"Ya existe una cuenta registrada con esta cédula."`

### Requirement: Creación de postulación con copia inmutable del perfil (HU-01.1)

El sistema SHALL permitir a un postulante con ambas secciones del perfil completas postular a convocatorias abiertas respetando la ventana del ciclo y el cierre por universidad (C4, R20), creando la postulación en estado Recibida con una copia congelada del perfil (R22), admitiendo múltiples postulaciones a convocatorias distintas y repostulación tras rechazo (R23).

#### Scenario: Postulación recibida con perfil completo en convocatoria abierta

- **GIVEN** un postulante con ambas secciones del perfil completas y la convocatoria "Becas Ingeniería 2026-2" publicada y abierta para su universidad
- **WHEN** envía su postulación a la convocatoria
- **THEN** el sistema crea la postulación en estado Recibida con los documentos requeridos del ciclo pendientes de carga y deja registro de decisión inmutable

#### Scenario: Bloqueo de postulación con perfil incompleto

- **GIVEN** un postulante al que le falta completar el ingreso familiar declarado en su perfil
- **WHEN** intenta postular a una convocatoria abierta
- **THEN** el sistema impide crear la postulación y muestra `"Completa tu perfil antes de postular. Falta: ingreso familiar declarado."`

#### Scenario: Múltiples postulaciones simultáneas a convocatorias distintas

- **GIVEN** un postulante con perfil completo y dos convocatorias abiertas "Becas Ingeniería 2026-2" y "Becas Salud 2026-2"
- **WHEN** postula a ambas convocatorias
- **THEN** el sistema crea ambas postulaciones en estado Recibida y las muestra en su lista de postulaciones

#### Scenario: Repostulación tras un rechazo previo

- **GIVEN** un postulante cuya postulación en el periodo 2026-1 quedó en estado Rechazada y existe una convocatoria abierta para 2026-2
- **WHEN** envía una nueva postulación al ciclo 2026-2
- **THEN** el sistema crea la nueva postulación en estado Recibida

#### Scenario: Copia del perfil conservada tras actualización posterior

- **GIVEN** un postulante que postuló con ingreso familiar declarado de 400
- **WHEN** actualiza posteriormente su perfil a ingreso familiar de 500 mientras el periodo sigue abierto
- **THEN** el perfil vivo refleja 500 y la copia asociada a la postulación enviada conserva 400

### Requirement: Confidencialidad de datos socioeconómicos y aislamiento entre postulantes (HU-01.1)

El sistema MUST restringir la visibilidad de los datos socioeconómicos exclusivamente al propio postulante y a los evaluadores o responsables asignados a esa postulación específica, impedir el acceso horizontal entre postulantes y registrar trazabilidad de los intentos de acceso indebido.

#### Scenario: Datos socioeconómicos visibles solo para quien evalúa o decide la postulación

- **GIVEN** una postulación con ingreso familiar y composición familiar registrados, una evaluadora asignada al caso y un administrador financiero
- **WHEN** ambos consultan la postulación
- **THEN** la evaluadora asignada visualiza ingreso familiar y composición familiar, y el administrador financiero no visualiza esos campos

#### Scenario: Evaluador no asignado no accede a datos socioeconómicos y queda trazabilidad

- **GIVEN** un miembro del comité que no está asignado a la postulación de un postulante
- **WHEN** intenta consultar el perfil o la postulación de ese estudiante
- **THEN** el sistema no expone el ingreso familiar ni la composición familiar y registra el intento para trazabilidad

#### Scenario: Aislamiento horizontal entre postulantes

- **GIVEN** dos postulantes distintos con sus respectivas postulaciones
- **WHEN** uno intenta acceder a la postulación o al perfil del otro
- **THEN** el sistema niega el acceso sin exponer datos personales, académicos ni socioeconómicos

### Requirement: Prevención de doble beneficio en tres capas y falla segura (HU-01.2)

Al recibir una postulación, el sistema MUST evaluar simultáneamente las tres capas de prevención de doble beneficio en el mismo periodo académico considerando activas solo las becas en estado Otorgada, Activa, Suspendida o Renovada (C2, C3, C17, S6), y rechazar la postulación si no puede comprobar los beneficios vigentes (R39).

#### Scenario: Postulación permitida sin becas activas en el periodo

- **GIVEN** un postulante sin becas activas en el periodo 2026-2 y con perfil completo
- **WHEN** postula a "Becas Ingeniería 2026-2"
- **THEN** el sistema acepta y registra la postulación en estado Recibida

#### Scenario: Bloqueo por beca activa en el mismo periodo cuando el programa no permite acumulación

- **GIVEN** un postulante con una beca en estado Activa, Suspendida, Otorgada o Renovada en el periodo 2026-2
- **WHEN** postula a un programa del periodo 2026-2 que no permite acumulación de becas
- **THEN** el sistema bloquea la postulación y muestra `"Ya tienes una beca activa en el periodo 2026-2. Este programa no permite acumular becas."`

#### Scenario: Beca activa en otro periodo o en estado no activo no bloquea

- **GIVEN** un postulante que solo registra una beca Activa en 2026-1, una beca Revocada o Inactiva en 2026-2, o una postulación previa Retirada en 2026-1
- **WHEN** postula a un programa del periodo 2026-2 que no permite acumulación
- **THEN** el sistema permite crear la postulación en estado Recibida

#### Scenario: Bloqueo por dos becas de programas completos aunque se declare acumulación

- **GIVEN** un postulante con una beca Activa en 2026-2 de un programa marcado como completo
- **WHEN** postula a otro programa del periodo 2026-2 también marcado como completo
- **THEN** el sistema bloquea la postulación y registra el incumplimiento de la regla de no acumular dos programas completos

#### Scenario: Bloqueo por superar el costo de matrícula vigente de la universidad

- **GIVEN** un límite de costo de matrícula vigente de 2.500 para la universidad del postulante en 2026-2 y una beca Activa de 2.000 en ese periodo
- **WHEN** postula a un programa parcial que permite acumulación con monto por periodo de 1.000
- **THEN** el sistema bloquea la postulación y registra que la suma supera el tope de matrícula vigente del periodo

#### Scenario: Acumulación permitida de programas parciales dentro del tope de matrícula

- **GIVEN** un límite de costo de matrícula vigente de 2.500 para la universidad del postulante en 2026-2 y una beca Activa parcial de 2.000 en ese periodo
- **WHEN** postula a un programa parcial que permite acumulación con monto por periodo de 400
- **THEN** el sistema crea la postulación en estado Recibida

#### Scenario: Rechazo por indisponibilidad al comprobar beneficios vigentes

- **GIVEN** un postulante con perfil completo intentando postular a una convocatoria abierta
- **WHEN** no es posible comprobar sus beneficios vigentes por indisponibilidad de la consulta
- **THEN** el sistema rechaza la postulación sin dejarla pendiente y comunica indisponibilidad del servicio

### Requirement: Retiro voluntario de postulación antes de la evaluación (HU-05.1)

El sistema SHALL permitir únicamente al postulante titular retirar su postulación con confirmación explícita solo cuando se encuentra en estado Recibida o En verificación, pasando a estado Retirada sin eliminar el registro, registrando una decisión inmutable y garantizando consistencia atómica frente a transiciones concurrentes.

#### Scenario: Retiro exitoso desde Recibida o En verificación con confirmación

- **GIVEN** una postulación propia en estado Recibida o En verificación
- **WHEN** el postulante solicita retirarla y confirma la operación
- **THEN** la postulación pasa a estado Retirada conservando la fecha de retiro y se persiste un registro de decisión inmutable

#### Scenario: Cancelación de confirmación mantiene el estado intacto

- **GIVEN** una postulación propia en estado En verificación
- **WHEN** el postulante inicia el retiro pero cancela la confirmación
- **THEN** la postulación permanece en estado En verificación sin registrar retiro

#### Scenario: Bloqueo de retiro cuando la postulación está En evaluación

- **GIVEN** una postulación propia en estado En evaluación
- **WHEN** el postulante intenta retirarla
- **THEN** el sistema impide el retiro, mantiene el estado En evaluación y muestra `"Tu postulación ya está en evaluación. No se puede retirar."`

#### Scenario: Bloqueo de retiro en estado Otorgada u otros estados no retirables

- **GIVEN** una postulación propia en estado Otorgada, No elegible, Rechazada o Retirada
- **WHEN** el postulante intenta retirarla
- **THEN** el sistema impide el retiro y conserva el estado actual de la postulación

#### Scenario: Aislamiento horizontal en el retiro de postulación

- **GIVEN** una postulación en estado Recibida perteneciente a otro postulante
- **WHEN** un postulante distinto intenta retirarla
- **THEN** el sistema niega la operación y la postulación ajena permanece en estado Recibida

#### Scenario: Consistencia ante retiro concurrente con inicio de evaluación

- **GIVEN** una postulación en estado En verificación
- **WHEN** se ejecutan simultáneamente el retiro voluntario del postulante y el paso a En evaluación
- **THEN** solo una de las dos transiciones tiene éxito y la postulación queda en un único estado consistente, Retirada o En evaluación

### Requirement: Historial y consulta de postulaciones retiradas por ciclo (HU-05.1)

El sistema SHALL conservar permanentemente las postulaciones retiradas con su fecha de retiro para consulta del coordinador en el ciclo actual y en periodos posteriores, informando explícitamente cuando un ciclo no registra retiros.

#### Scenario: Coordinador consulta postulaciones retiradas con fecha y trazabilidad permanente

- **GIVEN** que un postulante retiró su postulación en un ciclo en una fecha determinada
- **WHEN** el coordinador consulta las postulaciones retiradas de ese ciclo durante el periodo vigente o en un periodo posterior
- **THEN** el sistema muestra la postulación en estado Retirada con su fecha de retiro intacta

#### Scenario: Consulta de ciclo sin postulaciones retiradas

- **GIVEN** una convocatoria donde ningún postulante ha retirado su postulación
- **WHEN** el coordinador consulta las postulaciones retiradas de ese ciclo
- **THEN** el sistema informa `"No hay postulaciones retiradas en este ciclo."`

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
