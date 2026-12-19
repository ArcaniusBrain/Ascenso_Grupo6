## ADDED Requirements

### Requirement: Solicitud de pausa con motivo y duración (HU-27.1)

El sistema SHALL permitir que el becario solicite una pausa de su beca *Activa* indicando el motivo (licencia médica o retiro temporal autorizado por su universidad), la duración en meses y una explicación. La solicitud queda pendiente, se envía al coordinador del programa y la beca sigue *Activa* hasta que se apruebe (HU-27.1).

#### Scenario: Solicitud válida
- **GIVEN** que la beca de Pedro está *Activa* y la duración máxima de pausa de su programa es 4 meses
- **WHEN** solicita una pausa de 3 meses por licencia médica
- **THEN** la solicitud queda pendiente y la beca sigue *Activa* hasta que se apruebe

#### Scenario: Motivo no seleccionado
- **GIVEN** que Pedro está llenando la solicitud de pausa
- **WHEN** la envía sin seleccionar un motivo
- **THEN** el sistema no la registra y muestra "Selecciona el motivo de la pausa."

### Requirement: La duración solicitada no supera la máxima del programa (HU-27.1)

El sistema SHALL rechazar una solicitud de pausa cuya duración supere la duración máxima de pausa configurada en el programa de la beca, y SHALL aceptarla cuando es igual a esa máxima. El mensaje indica la máxima del programa en meses (HU-27.1, HU-11.2).

#### Scenario: Supera la duración máxima
- **GIVEN** que la duración máxima de pausa del programa es 4 meses
- **WHEN** Pedro solicita una pausa de 6 meses
- **THEN** el sistema no registra la solicitud y muestra "La pausa no puede superar la duración máxima del programa (4 meses)."

#### Scenario: Duración exactamente igual a la máxima
- **GIVEN** que la duración máxima de pausa del programa es 4 meses y la beca de Pedro está *Activa*
- **WHEN** Pedro solicita una pausa de exactamente 4 meses
- **THEN** la solicitud queda pendiente, porque la duración no supera la máxima del programa

### Requirement: Solo una beca activa admite una solicitud de pausa (HU-27.1)

El sistema SHALL rechazar la solicitud de pausa de una beca que no está *Activa*, incluida una beca que ya está *Suspendida* con el motivo "Pausa", y mostrar "Solo puedes pedir una pausa con una beca activa." (HU-27.1, S5).

#### Scenario: Beca no activa
- **GIVEN** que la beca de Lucía está *Suspendida*
- **WHEN** Lucía intenta solicitar una pausa
- **THEN** el sistema no registra la solicitud y muestra "Solo puedes pedir una pausa con una beca activa."

#### Scenario: Pausa sobre una beca ya en pausa
- **GIVEN** que la beca de Pedro está *Suspendida* con el motivo "Pausa"
- **WHEN** Pedro intenta solicitar una nueva pausa
- **THEN** el sistema no registra la solicitud y muestra "Solo puedes pedir una pausa con una beca activa."

### Requirement: Aprobación de la pausa (HU-27.1)

El sistema SHALL permitir que el coordinador del programa apruebe una solicitud de pausa pendiente con una justificación. La beca pasa de *Activa* a *Suspendida* con el motivo "Pausa" y la duración aprobada, sus desembolsos programados se detienen y la decisión queda registrada con autor, fecha y justificación (HU-27.1, S5).

#### Scenario: Pausa aprobada
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente de 3 meses por licencia médica
- **WHEN** el coordinador la aprueba con la justificación "Constancia médica recibida"
- **THEN** la beca queda *Suspendida* con el motivo "Pausa" y la decisión queda registrada

### Requirement: Rechazo de la pausa (HU-27.1)

El sistema SHALL permitir que el coordinador del programa rechace una solicitud de pausa pendiente con una justificación. La beca sigue *Activa*, sus desembolsos continúan y el rechazo queda registrado con autor, fecha y justificación (HU-27.1 FA-3).

#### Scenario: Pausa rechazada
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente
- **WHEN** el coordinador la rechaza con la justificación "No presenta autorización de la universidad"
- **THEN** la beca sigue *Activa* y el rechazo queda registrado

### Requirement: La decisión sobre la pausa exige justificación (HU-27.1)

El sistema SHALL no registrar la aprobación ni el rechazo de una solicitud de pausa sin justificación, mantener la beca en su estado y mostrar "Justifica la decisión sobre la pausa." (HU-27.1 FA-4).

#### Scenario: Decisión sin justificación
- **GIVEN** que el coordinador está resolviendo la solicitud de pausa pendiente de Pedro
- **WHEN** confirma la aprobación sin escribir una justificación
- **THEN** el sistema no registra la decisión, la beca sigue *Activa* y muestra "Justifica la decisión sobre la pausa."

### Requirement: La pausa solo se aplica sobre una beca que sigue activa (HU-27.1)

Si la beca dejó de estar *Activa* mientras la solicitud de pausa estaba pendiente, el sistema SHALL no aplicar la pausa al aprobarla y la beca SHALL conservar su estado vigente, porque la transición a *Suspendida* solo parte de *Activa* (HU-27.1 FA-6).

#### Scenario: La beca deja de estar activa mientras la solicitud está pendiente
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente y, antes de que el coordinador decida, su beca queda *Suspendida* por otro motivo
- **WHEN** el coordinador intenta aprobar la pausa de Pedro
- **THEN** el sistema no aplica la pausa y la beca conserva su estado vigente

### Requirement: Desembolsos detenidos durante la pausa sin concluir la beca (HU-27.1)

Mientras la beca esté *Suspendida* con el motivo "Pausa", el sistema SHALL impedir registrar sus desembolsos programados, y la beca SHALL no figurar como *Concluida* (HU-27.1).

#### Scenario: Desembolsos detenidos, beca no concluida
- **GIVEN** que la beca de Pedro está *Suspendida* con el motivo "Pausa"
- **WHEN** el administrador financiero intenta registrar un desembolso programado de Pedro
- **THEN** el sistema no lo permite y la beca no figura como *Concluida*

### Requirement: Solo el becario titular solicita y solo el coordinador del programa resuelve (HU-27.1, HU-27.2)

El sistema SHALL permitir solicitar la pausa únicamente al becario titular de la beca, y resolver la solicitud o reactivar la beca únicamente al coordinador responsable del programa de esa beca (HU-27.1, HU-27.2).

#### Scenario: Otro becario intenta solicitar la pausa
- **GIVEN** que la beca *Activa* de Pedro pertenece a "Becas Ingeniería"
- **WHEN** Lucía, becaria del mismo programa, intenta solicitar una pausa sobre la beca de Pedro
- **THEN** el sistema no registra la solicitud y Lucía no ve datos de la beca de Pedro

#### Scenario: Coordinador de otro programa
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente en "Becas Ingeniería"
- **WHEN** un coordinador que no coordina "Becas Ingeniería" intenta aprobarla
- **THEN** el sistema no registra la decisión y la beca sigue *Activa*

### Requirement: Aviso al becario de la decisión sobre la pausa (HU-27.1)

Al aprobar o rechazar una solicitud de pausa, el sistema SHALL dejar la decisión disponible para avisar al becario por el módulo de notificaciones. Cuando la pausa se aprueba y la beca queda *Suspendida*, el aviso incluye el motivo de la suspensión (HU-27.1, HU-29.1, R26).

#### Scenario: Aviso de la pausa aprobada con el motivo
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente de 3 meses por licencia médica
- **WHEN** el coordinador la aprueba con una justificación
- **THEN** queda emitido el aviso de que la beca de Pedro quedó *Suspendida* con el motivo "Pausa", dirigido solo a Pedro

### Requirement: Reactivación tras verificar el estatus académico (HU-27.2)

El sistema SHALL permitir que el coordinador del programa reactive una beca *Suspendida* con el motivo "Pausa" registrando el resultado de la verificación del estatus académico y su justificación. Con una verificación favorable, la beca pasa a *Activa* y la decisión queda registrada (HU-27.2, S5).

#### Scenario: Reactivación tras verificar
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa" y hay un reporte académico reciente de Pedro
- **WHEN** el coordinador registra la verificación como favorable con la justificación "Reinscrito en 2027-1"
- **THEN** la beca queda *Activa* y la decisión queda registrada

### Requirement: La reactivación exige registrar la verificación académica (HU-27.2)

El sistema SHALL no reactivar una beca en pausa si el coordinador no registra el resultado de la verificación del estatus académico, y mostrar "Debes verificar el estatus académico antes de reactivar." (HU-27.2 FA-1).

#### Scenario: Sin verificación
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa"
- **WHEN** el coordinador intenta reactivarla sin registrar la verificación del estatus académico
- **THEN** la beca sigue *Suspendida* y el sistema muestra "Debes verificar el estatus académico antes de reactivar."

### Requirement: La reactivación exige justificación (HU-27.2)

El sistema SHALL no registrar el resultado de la verificación ni reactivar la beca si el coordinador no escribe una justificación; la beca sigue *Suspendida* (HU-27.2, regla transversal RF-35).

#### Scenario: Verificación sin justificación
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa"
- **WHEN** el coordinador registra la verificación como favorable sin escribir una justificación
- **THEN** la beca sigue *Suspendida* y no se registra ninguna decisión

### Requirement: Verificación académica no favorable (HU-27.2)

Cuando el coordinador registra la verificación del estatus académico como no favorable con una justificación, el sistema SHALL mantener la beca *Suspendida* con el motivo "Pausa" y dejar registrado el resultado con autor, fecha y justificación (HU-27.2 FA-2).

#### Scenario: Verificación no favorable
- **GIVEN** que la beca de Lucía está *Suspendida* por "Pausa"
- **WHEN** el coordinador registra la verificación como no favorable con la justificación "Sin matrícula vigente"
- **THEN** la beca sigue *Suspendida* y el resultado queda registrado

### Requirement: El flujo de reactivación solo ofrece becas en pausa (HU-27.2)

El flujo de reactivación tras pausa SHALL ofrecer al coordinador únicamente las becas *Suspendida* con el motivo "Pausa" de los programas que coordina. No ofrece las becas *Suspendida* por otro motivo ni las que no están *Suspendida* (HU-27.2 FA-3, FA-4).

#### Scenario: Suspensión por un motivo distinto a "Pausa"
- **GIVEN** que la beca de Lucía está *Suspendida* con un motivo distinto a "Pausa" (HU-25.2)
- **WHEN** el coordinador abre este flujo de reactivación por pausa
- **THEN** la beca de Lucía no aparece en él

#### Scenario: Beca que no está suspendida
- **GIVEN** que la beca de Pedro está *Activa*
- **WHEN** el coordinador abre este flujo de reactivación por pausa
- **THEN** la beca de Pedro no aparece en él, porque la única transición válida aquí es *Suspendida* → *Activa*

### Requirement: Desembolsos posteriores a la reactivación (HU-27.2)

Tras reactivar la beca, el sistema SHALL permitir registrar los desembolsos programados con fecha posterior a la reactivación (HU-27.2, HU-19.1).

#### Scenario: Desembolso posterior a la reactivación
- **GIVEN** que la beca de Pedro fue reactivada el 01/03/2027 tras una pausa
- **WHEN** el administrador financiero registra un desembolso programado de Pedro con fecha 05/03/2027
- **THEN** ese desembolso puede registrarse, porque la beca está *Activa* desde la reactivación

### Requirement: Aviso al coordinador al llegar el vencimiento de la pausa (HU-27.2)

Al comenzar en UTC-4 el día en que vence la duración aprobada de la pausa, si la beca sigue *Suspendida* con el motivo "Pausa", el sistema SHALL avisar una sola vez al coordinador del programa de que debe resolver la pausa, sin cambiar el estado de la beca (HU-27.2, R20).

#### Scenario: Aviso al coordinador al llegar la fecha de revisión de la pausa
- **GIVEN** que la pausa de la beca de Pedro tiene su duración aprobada vencida el 01/03/2027
- **WHEN** llega esa fecha
- **THEN** el coordinador del programa recibe el aviso de que debe resolver la pausa de Pedro

#### Scenario: El día del vencimiento se cuenta en UTC-4
- **GIVEN** que la pausa de la beca de Pedro vence el 01/03/2027
- **WHEN** son las 23:00 del 28/02/2027 en UTC-4
- **THEN** el coordinador todavía no ha recibido el aviso y la beca sigue *Suspendida* con el motivo "Pausa"

### Requirement: Pausa vencida sin reactivar (HU-27.2)

Cuando termina en UTC-4 el día de vencimiento de la duración aprobada de la pausa sin que la beca se haya reactivado, el sistema SHALL dejar la beca *Inactiva* y sin ingresos para el periodo siguiente, registrar el cambio de estado y sacarla del flujo de reactivación por pausa. La beca *Inactiva* conserva su cupo y su presupuesto (HU-27.2, C3, R18b, R20, R27).

#### Scenario: Pausa vencida sin reactivar
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa" con una duración aprobada de 3 meses que vence el 01/03/2027 y nadie la reactiva
- **WHEN** pasa esa fecha de vencimiento
- **THEN** la beca queda *Inactiva*, no recibe ingresos en el periodo siguiente, el cambio de estado queda registrado y la beca deja de aparecer en el flujo de reactivación por pausa

#### Scenario: El día del vencimiento todavía admite la reactivación
- **GIVEN** que la pausa de la beca de Pedro vence el 01/03/2027
- **WHEN** el coordinador registra una verificación favorable a las 23:00 del 01/03/2027 en UTC-4
- **THEN** la beca queda *Activa* y no pasa a *Inactiva* al terminar ese día

### Requirement: La beca inactiva por pausa vencida no cuenta para el doble beneficio (HU-27.2)

Cuando la beca pasa a *Inactiva* por pausa vencida, el sistema SHALL dejar de contarla como beca activa en la regla de no doble beneficio de la persona (C3, S6, HU-16.1).

#### Scenario: Beca inactiva excluida del doble beneficio
- **GIVEN** que la única beca de Pedro, de un programa "completo", quedó *Inactiva* porque su pausa venció sin reactivarse
- **WHEN** Pedro acepta la oferta de otro programa "completo"
- **THEN** la beca *Inactiva* no bloquea la aceptación por la regla de no doble beneficio
