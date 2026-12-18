# Spec Delta

## Purpose

Gestiona la renovación de las becas: las ventanas de renovación que cada programa define por periodo académico, las solicitudes de renovación de los becarios con su compromiso de presupuesto, su evaluación por el coordinador y la resolución de las becas no renovadas (RF-26).

## ADDED Requirements

### Requirement: Revisión de la solicitud con la última evaluación de cumplimiento (HU-26.2)

El sistema SHALL mostrar al coordinador las solicitudes de renovación pendientes de los programas de los que es responsable y, al abrir una, el resultado de la última evaluación de cumplimiento del becario o la indicación de que no tiene ninguna (HU-26.2 pasos 1 y 2).

#### Scenario: Solicitud pendiente con su evaluación
- **GIVEN** que Pedro solicitó la renovación de su beca de "Becas Ingeniería" y su última evaluación de cumplimiento, de 2026-2, es "Cumple"
- **WHEN** el coordinador de "Becas Ingeniería" abre esa solicitud pendiente
- **THEN** el sistema le muestra la solicitud con el resultado "Cumple" de 2026-2

### Requirement: Aprobación de la renovación con cumplimiento favorable (HU-26.2)

El sistema SHALL permitir que el coordinador apruebe, con justificación, una solicitud pendiente cuando la beca está *Activa* y la última evaluación de cumplimiento del becario es "Cumple". La beca pasa de *Activa* a *Renovada* con el monto comprometido para el periodo renovado, y la decisión queda registrada (HU-26.2).

#### Scenario: Renovación aprobada
- **GIVEN** que Pedro solicitó la renovación, su evaluación de 2026-2 es "Cumple" y "Becas Ingeniería" tiene presupuesto disponible
- **WHEN** el coordinador aprueba con la justificación "Cumple condiciones y hay fondos"
- **THEN** la beca de Pedro pasa de *Activa* a *Renovada* y la decisión queda registrada

### Requirement: Sin evaluación favorable no se aprueba la renovación (HU-26.2)

El sistema SHALL impedir la aprobación cuando la última evaluación de cumplimiento del becario es "No cumple" o no existe, y mostrar "El becario no tiene una evaluación de cumplimiento favorable." (HU-26.2 FA-1).

#### Scenario: Incumplimiento académico
- **GIVEN** que Lucía solicitó la renovación y su evaluación de 2026-2 es "No cumple"
- **WHEN** el coordinador intenta aprobar
- **THEN** el sistema no lo permite y muestra "El becario no tiene una evaluación de cumplimiento favorable."

#### Scenario: Sin evaluación de cumplimiento
- **GIVEN** que Pedro solicitó la renovación y no tiene ninguna evaluación de cumplimiento registrada
- **WHEN** el coordinador intenta aprobar
- **THEN** el sistema no lo permite y muestra "El becario no tiene una evaluación de cumplimiento favorable."

### Requirement: La aprobación no descuenta dos veces el presupuesto (HU-26.2, HU-12.2)

El sistema SHALL aprobar la renovación con el monto fijado al enviar la solicitud, sin descontarlo otra vez del presupuesto disponible del programa: ya quedó comprometido al otorgar la beca, si el periodo está dentro de su duración original, o al enviar la solicitud, si la excede (HU-26.2, HU-12.2, R31, R32).

#### Scenario: Presupuesto exactamente suficiente
- **GIVEN** que la beca de Pedro ya cursó su duración original, el presupuesto disponible de "Becas Ingeniería" era exactamente igual al monto de su renovación, Pedro solicitó la renovación y su evaluación es "Cumple"
- **WHEN** el coordinador aprueba su renovación
- **THEN** la beca pasa a *Renovada* y el presupuesto disponible del programa queda en cero

#### Scenario: Aprobación dentro de la duración original
- **GIVEN** que la beca de Pedro se otorgó por cuatro periodos, va por el segundo, Pedro solicitó la renovación y su evaluación es "Cumple"
- **WHEN** el coordinador aprueba su renovación
- **THEN** la beca pasa a *Renovada* y el presupuesto disponible del programa no cambia

### Requirement: Rechazo de la renovación con liberación del presupuesto (HU-26.2)

El sistema SHALL permitir que el coordinador rechace, con justificación, una solicitud pendiente. La beca no pasa a *Renovada* y sigue en su estado; el rechazo queda registrado con autor, fecha y justificación, y el presupuesto que la solicitud comprometió al enviarse vuelve a estar disponible en el programa (HU-26.2 FA-3, R31, R32).

#### Scenario: Renovación rechazada
- **GIVEN** que Lucía solicitó la renovación para 2027-1, su beca está *Activa* y ya cursó su duración original
- **WHEN** el coordinador rechaza la solicitud con la justificación "El becario concluye su carrera en 2026-2"
- **THEN** la beca de Lucía no pasa a *Renovada*, sigue *Activa*, el rechazo queda registrado con autor, fecha y justificación y el presupuesto comprometido por esa solicitud vuelve a estar disponible en el programa

#### Scenario: Rechazo dentro de la duración original
- **GIVEN** que la beca *Activa* de Lucía se otorgó por cuatro periodos, va por el segundo y Lucía solicitó la renovación para 2027-1
- **WHEN** el coordinador rechaza la solicitud con justificación
- **THEN** la beca de Lucía sigue *Activa*, el rechazo queda registrado y el presupuesto disponible del programa no cambia, porque esa solicitud no comprometió presupuesto adicional

### Requirement: Solo una beca activa se renueva (HU-26.2)

El sistema SHALL impedir aprobar la renovación de una beca que dejó de estar *Activa* mientras la solicitud estaba pendiente, porque la transición a *Renovada* solo parte de *Activa* (HU-26.2 FA-6).

#### Scenario: Beca revocada mientras la solicitud está pendiente
- **GIVEN** que Lucía tiene una solicitud de renovación pendiente y su beca es revocada antes de resolverla (HU-22.1)
- **WHEN** el coordinador intenta aprobar esa renovación
- **THEN** el sistema no lo permite porque la beca ya no está *Activa*

### Requirement: Solo el coordinador del programa resuelve sus renovaciones (HU-26.2)

El sistema SHALL mostrar y permitir aprobar o rechazar solicitudes de renovación únicamente al coordinador responsable del programa de la beca (HU-26.2 FA-8, RF-37).

#### Scenario: Coordinador de otro programa
- **GIVEN** que Carla es coordinadora de "Becas Salud"
- **WHEN** intenta aprobar o rechazar una solicitud de renovación de "Becas Ingeniería"
- **THEN** el sistema no le permite hacerlo
