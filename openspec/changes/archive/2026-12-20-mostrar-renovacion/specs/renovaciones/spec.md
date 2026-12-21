# Spec Delta — renovaciones

## ADDED Requirements

### Requirement: El becario ve la ventana abierta y solicita la renovación desde su beca (HU-26.1)

Cuando la ventana de renovación del programa de su beca está abierta y la beca aún no tiene solicitud para ese periodo, la plataforma SHALL mostrar al becario titular, al abrir su beca, un aviso con la fecha de cierre de la ventana, que se incluye hasta las 23:59, y la acción «Solicitar renovación» como única acción principal de la vista. Al solicitarla, la plataforma SHALL mostrar la solicitud como pendiente sin recargar la página (HU-26.1 pasos 5 a 7, R20).

#### Scenario: Solicitud dentro de la ventana desde la plataforma (HU-26.1 Escenario 4)
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 va del 01/12/2026 al 15/12/2026 y la beca de Pedro está *Activa*
- **WHEN** Pedro abre su beca el 05/12/2026 y elige "Solicitar renovación"
- **THEN** ve el aviso de que la ventana está abierta hasta el 15/12/2026 a las 23:59 y, tras solicitarla, su solicitud aparece como pendiente para 2027-1

#### Scenario: Solicitud en la última hora del día de cierre (HU-26.1 Escenario 7)
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 cierra el 15/12/2026 y la beca de Pedro está *Activa*
- **WHEN** Pedro solicita la renovación desde la plataforma el 15/12/2026 a las 23:59 (UTC-4)
- **THEN** la plataforma muestra su solicitud como pendiente, sin importar la zona horaria de su dispositivo

#### Scenario: Ventana cerrada (HU-26.1 Escenarios 5 y 11)
- **GIVEN** que la ventana para 2027-1 cerró el 15/12/2026
- **WHEN** Pedro abre la renovación de su beca el 18/12/2026
- **THEN** no se le ofrece "Solicitar renovación" y ve "La ventana de renovación para 2027-1 no está abierta."

### Requirement: La renovación de la beca muestra cada situación con el mensaje del sistema (HU-26.1, HU-26.2)

La plataforma SHALL mostrar en la sección de renovación de la beca la ventana del programa de esa beca, con sus fechas y su estado, y la solicitud del becario para ese periodo con su estado. Cuando no puede solicitarse, SHALL indicar el motivo con el mensaje literal del sistema. MUST NOT ofrecer la ventana de otro programa (HU-26.1 FA-3, FA-4 y FA-5; HU-26.2 FA-5).

#### Scenario: Programa sin ventana (HU-26.1 Escenario 3)
- **GIVEN** que "Becas Salud" no tiene ventana de renovación para 2027-1
- **WHEN** un becario de "Becas Salud" abre la renovación de su beca
- **THEN** la plataforma indica que aún no hay una ventana de renovación definida y no ofrece "Solicitar renovación"

#### Scenario: Beca suspendida (HU-26.1 Escenario 6)
- **GIVEN** que la beca de Lucía está *Suspendida* y la ventana está abierta
- **WHEN** Lucía abre la renovación de su beca
- **THEN** ve "Solo puedes solicitar la renovación con una beca activa." y no se registra ninguna solicitud

#### Scenario: Beca ya Inactiva (HU-26.2 Escenario 11)
- **GIVEN** que la beca de Ana en "Becas Ingeniería" ya está *Inactiva* por no haber solicitado la renovación a tiempo
- **WHEN** Ana abre la renovación de esa beca
- **THEN** no se le ofrece "Solicitar renovación" y no se registra ninguna solicitud

#### Scenario: Becario de otro programa (HU-26.1 Escenario 9)
- **GIVEN** que Lucía es becaria de "Becas Salud" y la ventana abierta es la de "Becas Ingeniería"
- **WHEN** Lucía abre la renovación de su beca
- **THEN** la plataforma no le muestra la ventana de "Becas Ingeniería"

### Requirement: Las fechas de la ventana se muestran tal como las definió el programa (HU-26.1)

La plataforma SHALL mostrar las fechas de apertura y de cierre de la ventana con el mismo día que definió el coordinador, cualquiera que sea la zona horaria del dispositivo de quien las consulta. El estado de la ventana (próxima, abierta o cerrada) MUST ser el que calcula el sistema en UTC-4 y no uno calculado con la hora del dispositivo (Anexo A HU-26.1, R20).

#### Scenario: Dispositivo en otra zona horaria
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 va del 01/12/2026 al 15/12/2026 y el dispositivo de Pedro usa una zona horaria distinta de UTC-4
- **WHEN** Pedro abre la renovación de su beca
- **THEN** ve la ventana del 01/12/2026 al 15/12/2026, abierta hasta las 23:59 del 15/12/2026

### Requirement: El coordinador define o consulta la ventana desde la plataforma (HU-26.1)

La plataforma SHALL permitir que el coordinador elija uno de sus programas asignados y un periodo del calendario académico (HU-38.1), y que defina la ventana con su fecha de apertura y su fecha de cierre. Si el programa ya tiene una ventana para ese periodo, la plataforma SHALL mostrarla en vez de pedir una nueva. La plataforma SHALL mostrar tal cual el mensaje del sistema cuando no se guarda la ventana.

#### Scenario: Ventana definida (HU-26.1 Escenario 1)
- **GIVEN** que el periodo 2027-1 está registrado y Laura coordina "Becas Ingeniería"
- **WHEN** Laura elige "Becas Ingeniería" y 2027-1, indica del 01/12/2026 al 15/12/2026 y guarda
- **THEN** la plataforma muestra la ventana registrada del 01/12/2026 al 15/12/2026

#### Scenario: Fechas incoherentes (HU-26.1 Escenario 2)
- **GIVEN** que el coordinador está definiendo la ventana para 2027-1
- **WHEN** indica apertura el 15/12/2026 y cierre el 01/12/2026 y guarda
- **THEN** la ventana no se guarda y la plataforma muestra "La fecha de cierre debe ser posterior a la de apertura."

#### Scenario: Ventana ya definida (HU-26.1 Escenario 10)
- **GIVEN** que "Becas Ingeniería" ya tiene definida la ventana del 01/12/2026 al 15/12/2026 para 2027-1
- **WHEN** el coordinador elige ese programa y ese periodo
- **THEN** la plataforma le muestra la ventana ya definida (01/12/2026 al 15/12/2026) en vez de pedir una nueva

### Requirement: El coordinador revisa las solicitudes de sus programas (HU-26.2)

La plataforma SHALL ofrecer solo al coordinador una bandeja con las solicitudes de renovación de sus programas asignados, por defecto las pendientes, cada una con el becario, el periodo, el monto y la última evaluación de cumplimiento. Al abrir una, SHALL mostrar además el presupuesto disponible del programa (HU-26.2 pasos 1 y 2, FA-8).

#### Scenario: Solicitud pendiente con su evaluación (HU-26.2 pasos 1 y 2)
- **GIVEN** que Pedro solicitó la renovación de su beca de "Becas Ingeniería" y su última evaluación de cumplimiento, de 2026-2, es "Cumple"
- **WHEN** el coordinador de "Becas Ingeniería" abre la bandeja de renovaciones y la solicitud de Pedro
- **THEN** ve la solicitud pendiente con el resultado "Cumple" de 2026-2 y el presupuesto disponible del programa

#### Scenario: Coordinadora de otro programa (HU-26.2 Escenario 9)
- **GIVEN** que Carla es coordinadora de "Becas Salud"
- **WHEN** abre la bandeja de renovaciones o la dirección de una solicitud de "Becas Ingeniería"
- **THEN** no ve esa solicitud ni puede aprobarla o rechazarla

### Requirement: El coordinador aprueba o rechaza con justificación desde la plataforma (HU-26.2)

La plataforma SHALL permitir aprobar o rechazar una solicitud pendiente con una justificación escrita, mostrar el nuevo estado de la solicitud y de la beca sin recargar la página, y mostrar tal cual el mensaje del sistema cuando la decisión no se registra. El monto de la solicitud MUST mostrarse como fijado al enviarla; la plataforma no ofrece cambiarlo (R31).

#### Scenario: Renovación aprobada (HU-26.2 Escenario 1)
- **GIVEN** que Pedro solicitó la renovación, su evaluación de 2026-2 es "Cumple" y "Becas Ingeniería" tiene presupuesto disponible
- **WHEN** el coordinador aprueba con la justificación "Cumple condiciones y hay fondos"
- **THEN** la plataforma muestra la solicitud aprobada y la beca de Pedro *Renovada*

#### Scenario: Incumplimiento académico (HU-26.2 Escenario 2)
- **GIVEN** que Lucía solicitó la renovación y su evaluación de 2026-2 es "No cumple"
- **WHEN** el coordinador intenta aprobar
- **THEN** la solicitud sigue pendiente y la plataforma muestra "El becario no tiene una evaluación de cumplimiento favorable."

#### Scenario: Beca revocada mientras la solicitud está pendiente (HU-26.2 Escenario 8)
- **GIVEN** que Lucía tiene una solicitud de renovación pendiente y su beca fue revocada antes de resolverla
- **WHEN** el coordinador intenta aprobar esa renovación
- **THEN** la solicitud sigue pendiente y la plataforma muestra el mensaje del sistema de que la beca ya no está activa

#### Scenario: Renovación rechazada (HU-26.2 Escenario 13)
- **GIVEN** que Lucía solicitó la renovación para 2027-1 y su beca está *Activa*
- **WHEN** el coordinador rechaza la solicitud con la justificación "El becario concluye su carrera en 2026-2"
- **THEN** la plataforma muestra la solicitud rechazada y la beca de Lucía sigue *Activa*

### Requirement: El coordinador ve las becas sin solicitud y registra la excepción (HU-26.2)

La plataforma SHALL mostrar al coordinador del programa, para la ventana de un periodo, las becas sin solicitud de renovación con su estado y si tienen excepción, y SHALL permitirle registrar con justificación la excepción del programa sobre cada beca *Activa* sin excepción. La plataforma SHALL indicar que las becas sin solicitud ni excepción quedan *Inactiva* al cerrar la ventana (HU-26.2 pasos 6 a 8, R38).

#### Scenario: Excepción del programa (HU-26.2 Escenario 5)
- **GIVEN** que la beca *Activa* de Ana no tiene solicitud y el programa define una excepción que el coordinador considera aplicable
- **WHEN** el coordinador registra la excepción con su justificación
- **THEN** la plataforma muestra la beca de Ana *Activa* y con excepción

#### Scenario: Excepción sin justificación (HU-26.2 Escenario 12)
- **GIVEN** que la beca *Activa* de Ana no tiene solicitud de renovación para 2027-1
- **WHEN** el coordinador registra la excepción sin escribir una justificación
- **THEN** la excepción no se registra y la plataforma muestra "Justifica la excepción."

#### Scenario: Becas inactivadas al cierre (HU-26.2 Escenario 4)
- **GIVEN** que la ventana para 2027-1 cerró y la beca *Activa* de Ana no tenía solicitud ni excepción
- **WHEN** el coordinador abre las becas sin solicitud de esa ventana
- **THEN** ve la beca de Ana *Inactiva* y sin la acción de registrar la excepción

#### Scenario: Sin casos pendientes (HU-26.2 Escenario 6)
- **GIVEN** que todos los becarios activos de "Becas Ingeniería" solicitaron la renovación
- **WHEN** el coordinador abre las becas sin solicitud de la ventana
- **THEN** la plataforma muestra "Todas las becas activas del programa solicitaron la renovación."

#### Scenario: Becas sin solicitud de un programa ajeno (HU-26.2 Escenario 14)
- **GIVEN** que Carla es coordinadora de "Becas Salud" y la ventana de "Becas Ingeniería" para 2027-1 ya cerró
- **WHEN** Carla intenta abrir las becas sin solicitud de "Becas Ingeniería"
- **THEN** la plataforma no ofrece ese programa y, si abre la dirección directamente, no le muestra las becas ni le permite registrar excepciones
