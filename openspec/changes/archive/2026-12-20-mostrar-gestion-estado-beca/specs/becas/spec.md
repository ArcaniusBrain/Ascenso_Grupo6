# Spec Delta — becas

## ADDED Requirements

### Requirement: El coordinador ve en el detalle de la beca solo las acciones de estado que proceden (HU-21.1, HU-21.2, HU-22.1)

La plataforma SHALL ofrecer al coordinador del programa de la beca, en el detalle de esa beca, las acciones de suspender, reanudar y revocar que el estado actual de la beca permite, y MUST NOT ofrecer las que no proceden. Cuando ninguna procede, o cuando la reanudación no procede porque la beca está en pausa, la plataforma SHALL indicar el motivo. Quien no tenga la función de coordinación de ese programa MUST NOT ver estas acciones (RF-37; ver HU-37.1).

#### Scenario: Beca activa (HU-21.1 flujo paso 1, HU-22.1 flujo paso 1)
- **GIVEN** que la beca de Pedro está *Activa* y Laura coordina su programa
- **WHEN** Laura abre la beca
- **THEN** ve las opciones "Suspender" y "Revocar", y no ve "Reanudar"

#### Scenario: Beca que aún no está activa (HU-21.1 Escenario 4, HU-22.1 Escenario 8)
- **GIVEN** que la beca de Ana está *Otorgada* y aún no está *Activa*
- **WHEN** el coordinador consulta sus acciones
- **THEN** las opciones "Suspender" y "Revocar" no están disponibles

#### Scenario: Beca ya suspendida (HU-21.1 Escenario 8)
- **GIVEN** que la beca de Pedro ya está *Suspendida* con el motivo "Constancia de matrícula pendiente"
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Suspender" no está disponible, se ofrecen "Reanudar" y "Revocar", y ve el motivo y la fecha de revisión originales

#### Scenario: Beca en pausa (HU-21.2 Escenario 3)
- **GIVEN** que la beca de Lucía está *Suspendida* con el motivo "Pausa"
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Reanudar" no está disponible y la plataforma indica que debe usarse la reactivación tras pausa

#### Scenario: Beca concluida o revocada (HU-21.2 Escenarios 4 y 5, HU-22.1 Escenarios 5 y 9)
- **GIVEN** que la beca de Ana está *Concluida* y la de Juan está *Revocada*
- **WHEN** el coordinador consulta sus acciones
- **THEN** no se ofrecen "Suspender", "Reanudar" ni "Revocar", y la plataforma indica que una beca concluida no se reactiva

#### Scenario: Usuario sin función de coordinación del programa (HU-21.1 FA-7, HU-22.1 FA-6)
- **GIVEN** que Carla coordina "Becas Salud" y la beca de Pedro es de "Becas Ingeniería"
- **WHEN** Carla intenta consultar las acciones de la beca de Pedro
- **THEN** la plataforma no le ofrece ninguna acción ni le muestra datos de la beca

### Requirement: Suspensión desde la plataforma con motivo, lo que debe resolverse y fecha de revisión o indefinida (HU-21.1)

La plataforma SHALL permitir al coordinador suspender una beca escribiendo el motivo y lo que el becario debe resolver, e indicando una fecha de revisión o marcando la suspensión como indefinida, sin admitir ambas a la vez. Si falta un dato, la plataforma MUST mostrar tal cual el mensaje del sistema y la beca MUST seguir *Activa*.

#### Scenario: Suspensión con fecha de revisión (HU-21.1 Escenario 1)
- **GIVEN** que la beca de Pedro está *Activa*
- **WHEN** el coordinador la suspende con el motivo "Constancia de matrícula pendiente", lo que debe resolver "Entregar la constancia de matrícula" y la fecha de revisión 15/11/2026
- **THEN** la beca se muestra *Suspendida*, con ese motivo y la fecha de revisión 15/11/2026

#### Scenario: Falta la fecha de revisión (HU-21.1 Escenario 2)
- **GIVEN** que el coordinador está suspendiendo la beca *Activa* de Pedro con un motivo
- **WHEN** confirma sin fecha de revisión y sin marcarla como indefinida
- **THEN** la beca sigue *Activa* y la plataforma muestra "Indica una fecha de revisión o marca la suspensión como indefinida."

#### Scenario: Falta el motivo (HU-21.1 Escenario 9)
- **GIVEN** que el coordinador está suspendiendo la beca *Activa* de Pedro
- **WHEN** confirma sin escribir el motivo
- **THEN** la plataforma no confirma y muestra "Debes indicar el motivo de la suspensión."

### Requirement: El becario ve su suspensión en el detalle de su beca (HU-21.1)

Cuando su beca está suspendida, la plataforma SHALL mostrar al becario titular, en el detalle de su beca, el motivo de la suspensión, lo que debe resolver para reanudarla y la fecha de revisión o, si es indefinida, que no tiene fecha de revisión y se resolverá de forma manual. Ningún otro becario MUST ver datos de esa suspensión.

#### Scenario: Becario con fecha de revisión (HU-21.1 Escenario 1, flujo paso 8)
- **GIVEN** que la beca de Pedro quedó *Suspendida* con el motivo "Constancia de matrícula pendiente", lo que debe resolver "Entregar la constancia de matrícula" y la fecha de revisión 15/11/2026
- **WHEN** Pedro abre su beca
- **THEN** ve el motivo "Constancia de matrícula pendiente", la acción "Entregar la constancia de matrícula" y la fecha de revisión 15/11/2026

#### Scenario: Suspensión indefinida (HU-21.1 Escenario 5, FA-4)
- **GIVEN** que la suspensión de la beca de Pedro se marcó como indefinida
- **WHEN** Pedro abre su beca
- **THEN** ve que la suspensión no tiene fecha de revisión y que se resolverá de forma manual

#### Scenario: Solo el becario afectado (HU-21.1 Escenario 6)
- **GIVEN** que se suspendió la beca de Pedro
- **WHEN** Lucía, becaria del mismo programa, revisa su beca en la plataforma
- **THEN** Lucía no ve ningún dato de la suspensión de Pedro

### Requirement: Reanudación justificada desde la plataforma (HU-21.2)

La plataforma SHALL permitir al coordinador reanudar una beca suspendida escribiendo la justificación. Si falta la justificación, o si la beca ya no está suspendida porque otro coordinador la reanudó antes, la plataforma MUST mostrar tal cual el mensaje del sistema, sin registrar una segunda reanudación.

#### Scenario: Reanudación con justificación (HU-21.2 Escenario 1)
- **GIVEN** que la beca de Pedro está *Suspendida* por "Constancia de matrícula pendiente"
- **WHEN** el coordinador la reanuda con la justificación "Constancia entregada el 10/11/2026"
- **THEN** la beca se muestra *Activa*

#### Scenario: Sin justificación (HU-21.2 Escenario 2)
- **GIVEN** que la beca de Pedro está *Suspendida*
- **WHEN** el coordinador confirma "Reanudar" sin justificación
- **THEN** la beca sigue *Suspendida* y la plataforma muestra "Debes justificar la reanudación."

#### Scenario: Reanudación simultánea por dos coordinadores (HU-21.2 Escenario 6)
- **GIVEN** que dos coordinadores del mismo programa abren la opción "Reanudar" de la beca *Suspendida* de Pedro casi al mismo tiempo
- **WHEN** ambos confirman con una justificación
- **THEN** la beca queda *Activa* con una sola reanudación y el segundo coordinador ve que la beca ya no está *Suspendida*

### Requirement: Revocación desde la plataforma con validación previa y código de un solo uso (HU-22.1)

La plataforma SHALL pedir primero el motivo de la revocación y si se debe a un incumplimiento grave, y MUST NOT enviar el código de un solo uso si el sistema rechaza esos datos. Solo cuando los acepta, la plataforma SHALL enviar el código por el canal que elija el coordinador (correo o SMS) y pedirlo para confirmar. Los mensajes del sistema MUST mostrarse tal cual.

#### Scenario: Beca activa sin incumplimiento grave (HU-22.1 Escenario 4)
- **GIVEN** que la beca de Juan está *Activa*
- **WHEN** el coordinador intenta revocarla con el motivo "Retiro de la universidad" sin indicar que se debe a un incumplimiento grave
- **THEN** la plataforma no envía el código, la beca sigue *Activa* y muestra "Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero."

#### Scenario: Falta el motivo (HU-22.1 Escenario 7)
- **GIVEN** que el coordinador está revocando la beca *Suspendida* de Juan
- **WHEN** intenta continuar sin documentar el motivo
- **THEN** la plataforma no envía el código y muestra "Debes documentar el motivo de la revocación."

#### Scenario: Revocación de una beca suspendida (HU-22.1 Escenario 1)
- **GIVEN** que la beca de Juan está *Suspendida*
- **WHEN** el coordinador la revoca con el motivo "Retiro de la universidad" e ingresa el código de un solo uso recibido
- **THEN** la beca se muestra *Revocada* y ya no ofrece acciones

#### Scenario: Código inválido (HU-22.1 Escenario 3)
- **GIVEN** que el coordinador está revocando la beca *Suspendida* de Juan
- **WHEN** ingresa un código que no coincide con el enviado
- **THEN** la beca sigue *Suspendida* y la plataforma muestra "El código no es válido. Solicita uno nuevo."

#### Scenario: Tercer intento fallido (HU-22.1 FA-7)
- **GIVEN** que el coordinador ya falló dos veces el código de la revocación
- **WHEN** falla el tercer intento
- **THEN** la beca no cambia de estado, la plataforma muestra el mensaje del sistema y no permite confirmar ni pedir otro código hasta que pase 1 hora

### Requirement: La revocación se presenta como definitiva (HU-22.1)

La plataforma SHALL presentar la revocación como una acción irreversible: la opción y su confirmación MUST distinguirse como acción de peligro, y antes de pedir el código la plataforma SHALL advertir que la beca no vuelve a activarse.

#### Scenario: Advertencia antes de revocar (HU-22.1 reglas de negocio)
- **GIVEN** que el coordinador elige "Revocar" en la beca *Suspendida* de Juan
- **WHEN** se abre la revocación
- **THEN** ve la advertencia de que la revocación es definitiva y la confirmación se distingue como acción de peligro

### Requirement: El coordinador ve las suspensiones de sus programas que llegaron a su fecha de revisión (HU-21.3)

La plataforma SHALL mostrar al coordinador las becas suspendidas de sus programas, señalando las que ya llegaron a su fecha de revisión en UTC-4, con el día completo, y permitiéndole abrir cada una para decidir si la reanuda o la revoca. Una suspensión indefinida MUST NOT señalarse como pendiente de revisión, y una beca que ya salió de *Suspendida* MUST NOT aparecer. El coordinador MUST ver solo las becas de sus programas.

#### Scenario: Fecha de revisión alcanzada (HU-21.3 Escenario 1)
- **GIVEN** que la beca de Pedro está *Suspendida* con el motivo "Constancia de matrícula pendiente" y fecha de revisión 15/11/2026
- **WHEN** el 15/11/2026 el coordinador abre sus suspensiones
- **THEN** ve la beca de Pedro con el motivo, la fecha de revisión y la señal de revisión pendiente, y puede abrirla

#### Scenario: El día se cuenta en UTC-4 (HU-21.3 Escenario 5)
- **GIVEN** que la beca de Pedro está *Suspendida* con fecha de revisión 15/11/2026
- **WHEN** son las 23:00 del 14/11/2026 en UTC-4
- **THEN** la beca de Pedro aparece sin la señal de revisión pendiente, y la tiene dentro del día 15/11/2026 en UTC-4

#### Scenario: Suspensión indefinida (HU-21.3 Escenario 3)
- **GIVEN** que la suspensión de la beca de Lucía se marcó como indefinida
- **WHEN** pasan los meses y el coordinador abre sus suspensiones
- **THEN** la beca de Lucía aparece como indefinida y nunca con la señal de revisión pendiente

#### Scenario: Beca reanudada antes de la fecha (HU-21.3 Escenario 4)
- **GIVEN** que la beca de Pedro tenía fecha de revisión 15/11/2026 y el coordinador la reanudó el 10/11/2026
- **WHEN** el 15/11/2026 el coordinador abre sus suspensiones
- **THEN** la beca de Pedro no aparece

#### Scenario: Solo las becas de sus programas (HU-21.3 Escenario 6)
- **GIVEN** que la beca *Suspendida* de Pedro pertenece a "Becas Arte" y llegó su fecha de revisión
- **WHEN** el coordinador de otro programa abre sus suspensiones
- **THEN** no ve la beca de Pedro
