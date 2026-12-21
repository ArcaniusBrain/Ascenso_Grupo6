# Spec Delta — becas

## ADDED Requirements

### Requirement: El becario pide la pausa desde su beca en la plataforma (HU-27.1)

La plataforma SHALL ofrecer al becario titular de una beca *Activa* la acción «Solicitar pausa» en su beca. La acción SHALL pedir el motivo (licencia médica o retiro temporal autorizado por la universidad), la duración solicitada en meses y la explicación. Si el sistema no registra la solicitud, la plataforma MUST mostrar su mensaje tal cual y MUST conservar lo que la persona escribió.

#### Scenario: Solicitud válida queda pendiente (HU-27.1 Escenario 1)
- **GIVEN** que la beca de Pedro está *Activa* y la duración máxima de pausa de su programa es 4 meses
- **WHEN** Pedro elige «Solicitar pausa» y envía una pausa de 3 meses por licencia médica
- **THEN** la plataforma muestra la solicitud como pendiente y la beca sigue *Activa*

#### Scenario: Duración igual a la máxima (HU-27.1 Escenario 7)
- **GIVEN** que la duración máxima de pausa del programa es 4 meses y la beca de Pedro está *Activa*
- **WHEN** Pedro envía una pausa de exactamente 4 meses
- **THEN** la plataforma muestra la solicitud como pendiente

#### Scenario: Supera la duración máxima (HU-27.1 Escenario 2)
- **GIVEN** que la duración máxima de pausa del programa es 4 meses
- **WHEN** Pedro envía una pausa de 6 meses
- **THEN** la plataforma muestra "La pausa no puede superar la duración máxima del programa (4 meses)." y no muestra ninguna solicitud nueva

#### Scenario: Motivo no seleccionado (HU-27.1 Escenario 9)
- **GIVEN** que Pedro está llenando la solicitud de pausa
- **WHEN** la envía sin seleccionar un motivo
- **THEN** la plataforma muestra "Selecciona el motivo de la pausa." y conserva la duración y la explicación que escribió

### Requirement: La pausa no se ofrece sobre una beca que no está activa (HU-27.1)

La plataforma MUST NOT ofrecer «Solicitar pausa» cuando la beca no está *Activa*, y SHALL explicar el motivo con el mensaje de la HU. Si la beca dejó de estar *Activa* mientras la persona llenaba la solicitud, la plataforma MUST mostrar tal cual el mensaje del sistema.

#### Scenario: Beca suspendida (HU-27.1 Escenario 3)
- **GIVEN** que la beca de Lucía está *Suspendida*
- **WHEN** Lucía abre su beca
- **THEN** no ve la acción «Solicitar pausa» y ve "Solo puedes pedir una pausa con una beca activa."

#### Scenario: Beca ya en pausa (HU-27.1 Escenario 8)
- **GIVEN** que la beca de Pedro está *Suspendida* con el motivo "Pausa"
- **WHEN** Pedro abre su beca
- **THEN** no ve la acción «Solicitar pausa», ve "Solo puedes pedir una pausa con una beca activa." y ve hasta qué fecha dura su pausa

### Requirement: El becario sigue el estado de sus solicitudes de pausa (HU-27.1, HU-27.2)

La plataforma SHALL mostrar al becario titular, en su beca, cada solicitud de pausa con su motivo, su duración, su fecha y su estado (pendiente, aprobada o rechazada) y, si ya se resolvió, la justificación del coordinador. Mientras la pausa está vigente, SHALL mostrar su fecha de vencimiento, incluido ese día hasta las 23:59 (R20).

#### Scenario: Pausa aprobada (HU-27.1 Escenario 4)
- **GIVEN** que el coordinador aprobó la pausa de 3 meses de Pedro con la justificación "Constancia médica recibida"
- **WHEN** Pedro abre su beca
- **THEN** ve la beca *Suspendida* con el motivo "Pausa", la fecha de vencimiento de la pausa y la justificación "Constancia médica recibida"

#### Scenario: Pausa rechazada (HU-27.1 Escenario 6)
- **GIVEN** que el coordinador rechazó la solicitud de Pedro con la justificación "No presenta autorización de la universidad"
- **WHEN** Pedro abre su beca
- **THEN** ve la beca *Activa* y la solicitud rechazada con esa justificación

### Requirement: El coordinador resuelve las solicitudes de pausa de sus programas (HU-27.1)

La plataforma SHALL mostrar al coordinador, en una sección propia, las solicitudes de pausa pendientes de los programas que coordina, con el becario, el programa, el motivo, la duración solicitada, la explicación y la fecha de la solicitud. Desde cada una SHALL permitir aprobar o rechazar con una justificación. Si el sistema no registra la decisión, la plataforma MUST mostrar su mensaje tal cual y la solicitud MUST seguir pendiente en la lista.

#### Scenario: Aprobar la pausa (HU-27.1 Escenario 4)
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente de 3 meses por licencia médica
- **WHEN** el coordinador la aprueba con la justificación "Constancia médica recibida"
- **THEN** la solicitud sale de la lista de pendientes y la beca de Pedro aparece entre las becas en pausa

#### Scenario: Rechazar la pausa (HU-27.1 Escenario 6)
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente
- **WHEN** el coordinador la rechaza con la justificación "No presenta autorización de la universidad"
- **THEN** la solicitud sale de la lista de pendientes y la beca de Pedro no aparece entre las becas en pausa

#### Scenario: Decisión sin justificación (HU-27.1 Escenario 10)
- **GIVEN** que el coordinador está resolviendo la solicitud de pausa pendiente de Pedro
- **WHEN** confirma la aprobación sin escribir una justificación
- **THEN** la plataforma muestra "Justifica la decisión sobre la pausa." y la solicitud sigue pendiente

#### Scenario: La beca dejó de estar activa (HU-27.1 Escenario 11)
- **GIVEN** que, antes de que el coordinador decida, la beca de Pedro quedó *Suspendida* por otro motivo
- **WHEN** el coordinador intenta aprobar la pausa de Pedro
- **THEN** la plataforma muestra "La beca ya no está activa. No se puede aplicar la pausa." y la beca no aparece entre las becas en pausa

### Requirement: El coordinador ve la información académica antes de reactivar (HU-27.2)

Al elegir «Reactivar» sobre una beca en pausa, la plataforma SHALL mostrar al coordinador la información académica más reciente del becario (periodo, promedio, materias aprobadas y reprobadas, estado de matrícula y de dónde provino) antes de pedirle el resultado de la verificación y la justificación. Si la información académica no se puede consultar, la plataforma MUST NOT permitir registrar la verificación hasta que se pueda consultar.

#### Scenario: Reactivación tras verificar (HU-27.2 Escenario 1)
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa" y hay un reporte académico reciente de Pedro
- **WHEN** el coordinador elige «Reactivar», revisa ese reporte y registra la verificación como favorable con la justificación "Reinscrito en 2027-1"
- **THEN** la plataforma muestra la beca *Activa* y la beca deja de aparecer entre las becas en pausa

#### Scenario: Sin verificación (HU-27.2 Escenario 2)
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa"
- **WHEN** el coordinador intenta reactivarla sin elegir el resultado de la verificación
- **THEN** la plataforma muestra "Debes verificar el estatus académico antes de reactivar." y la beca sigue entre las becas en pausa

#### Scenario: Verificación no favorable (HU-27.2 Escenario 3)
- **GIVEN** que la beca de Lucía está *Suspendida* por "Pausa"
- **WHEN** el coordinador registra la verificación como no favorable con la justificación "Sin matrícula vigente"
- **THEN** la plataforma confirma que el resultado quedó registrado y la beca de Lucía sigue *Suspendida* entre las becas en pausa

### Requirement: La lista de becas en pausa solo ofrece becas suspendidas por pausa (HU-27.2)

La lista de becas en pausa del coordinador SHALL incluir solo las becas *Suspendida* con el motivo "Pausa" de sus programas, con su fecha de vencimiento, y SHALL destacar las que vencen ese día (UTC-4). La acción «Reactivar» MUST NOT ofrecerse en el detalle de una beca que no esté en pausa.

#### Scenario: Suspensión por otro motivo (HU-27.2 Escenario 4)
- **GIVEN** que la beca de Lucía está *Suspendida* con un motivo distinto a "Pausa"
- **WHEN** el coordinador abre la lista de becas en pausa
- **THEN** la beca de Lucía no aparece en ella

#### Scenario: Beca que no está suspendida (HU-27.2 Escenario 5)
- **GIVEN** que la beca de Pedro está *Activa*
- **WHEN** el coordinador abre la lista de becas en pausa o el detalle de la beca de Pedro
- **THEN** la beca no aparece en la lista y el detalle no ofrece «Reactivar»

#### Scenario: Pausa vencida sin reactivar (HU-27.2 Escenario 7)
- **GIVEN** que la pausa de Pedro venció el 01/03/2027 sin que nadie la reactivara
- **WHEN** el coordinador abre la lista de becas en pausa después de esa fecha
- **THEN** la beca de Pedro no aparece en ella y su detalle la muestra *Inactiva*

#### Scenario: Pausa que vence hoy (HU-27.2 Escenario 8)
- **GIVEN** que la pausa de Pedro vence hoy
- **WHEN** el coordinador abre la lista de becas en pausa
- **THEN** la beca de Pedro aparece destacada como próxima a vencer y todavía ofrece «Reactivar»

### Requirement: Solo el coordinador ve las bandejas de pausa (HU-27.1, HU-27.2)

La sección de pausas SHALL ofrecerse solo al coordinador de programa con su sesión verificada en dos pasos. Si otra persona la abre por dirección directa, la plataforma MUST mostrar el acceso denegado sin datos de becarios.

#### Scenario: Un becario no encuentra la sección
- **GIVEN** que Pedro es becario
- **WHEN** navega por la plataforma o abre directamente la dirección de la sección de pausas
- **THEN** la sección no aparece en su navegación y, si la abre por dirección directa, ve el acceso denegado sin solicitudes ni becas
