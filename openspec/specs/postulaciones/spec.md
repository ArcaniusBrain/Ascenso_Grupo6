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
