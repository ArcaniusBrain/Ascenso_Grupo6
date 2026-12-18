# Spec Delta

## Purpose

Gestiona la renovación de las becas: las ventanas de renovación que cada programa define por periodo académico, las solicitudes de renovación de los becarios con su compromiso de presupuesto, su evaluación por el coordinador y la resolución de las becas no renovadas (RF-26).

## ADDED Requirements

### Requirement: Definición de la ventana de renovación por programa y periodo (HU-26.1)

El sistema SHALL permitir que el coordinador del programa defina, para un periodo académico, la ventana de renovación con su fecha de apertura y su fecha de cierre. La ventana queda registrada para ese programa y ese periodo, y los becarios del programa la ven (HU-26.1).

#### Scenario: Ventana definida
- **GIVEN** que el periodo 2027-1 está registrado
- **WHEN** el coordinador de "Becas Ingeniería" define la ventana del 01/12/2026 al 15/12/2026 para 2027-1
- **THEN** la ventana queda registrada y los becarios del programa la ven

#### Scenario: Fechas incoherentes
- **GIVEN** que el coordinador está definiendo la ventana para 2027-1
- **WHEN** indica apertura el 15/12/2026 y cierre el 01/12/2026
- **THEN** el sistema no guarda y muestra "La fecha de cierre debe ser posterior a la de apertura."

### Requirement: Una sola ventana por programa y periodo (HU-26.1)

El sistema SHALL mantener una única ventana de renovación por programa y periodo. Cuando el coordinador vuelve a abrir la ventana de un programa y periodo que ya la tienen, el sistema le muestra la ventana existente en vez de pedir una nueva (HU-26.1 FA-2).

#### Scenario: Ventana ya definida para el programa y el periodo
- **GIVEN** que "Becas Ingeniería" ya tiene definida la ventana de renovación del 01/12/2026 al 15/12/2026 para 2027-1
- **WHEN** el coordinador vuelve a abrir "Ventana de renovación" para ese programa y ese periodo
- **THEN** el sistema le muestra la ventana ya definida (01/12/2026 al 15/12/2026) en vez de pedir una nueva

### Requirement: Consulta de la ventana de renovación por el becario (HU-26.1)

El sistema SHALL mostrar al becario únicamente la ventana de renovación del programa de su propia beca, o indicarle que aún no hay una ventana definida para su programa (HU-26.1, FA-5).

#### Scenario: Programa sin ventana
- **GIVEN** que "Becas Salud" no tiene ventana de renovación para 2027-1
- **WHEN** un becario de "Becas Salud" consulta la renovación
- **THEN** el sistema indica que aún no hay una ventana de renovación definida

#### Scenario: Becario de otro programa
- **GIVEN** que Lucía es becaria de "Becas Salud" y la ventana abierta es la de "Becas Ingeniería"
- **WHEN** Lucía abre la renovación de su beca
- **THEN** el sistema no le ofrece la ventana de "Becas Ingeniería" y no registra ninguna solicitud de renovación en ese programa

### Requirement: Solicitud de renovación dentro de la ventana en UTC-4 (HU-26.1)

El sistema SHALL registrar como pendiente, con su fecha, la solicitud de renovación de una beca *Activa* hecha dentro de la ventana del programa de esa beca. La ventana se evalúa en UTC-4, desde las 00:00 del día de apertura hasta las 23:59 del día de cierre; fuera de ella la solicitud no se registra (HU-26.1, R20).

#### Scenario: Solicitud dentro de la ventana
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 va del 01/12/2026 al 15/12/2026 y la beca de Pedro está *Activa*
- **WHEN** Pedro solicita la renovación el 05/12/2026
- **THEN** la solicitud queda registrada como pendiente

#### Scenario: Solicitud en la última hora del día de cierre
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 cierra el 15/12/2026 y la beca de Pedro está *Activa*
- **WHEN** Pedro solicita la renovación el 15/12/2026 a las 23:59 (UTC-4)
- **THEN** la solicitud queda registrada como pendiente, porque el día de cierre se incluye hasta las 23:59

#### Scenario: Fuera de la ventana
- **GIVEN** que la ventana para 2027-1 cerró el 15/12/2026
- **WHEN** Pedro intenta solicitar la renovación el 18/12/2026
- **THEN** el sistema no registra la solicitud y muestra "La ventana de renovación para 2027-1 no está abierta."

#### Scenario: Solicitud antes de la apertura
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 abre el 01/12/2026
- **WHEN** Pedro intenta solicitar la renovación el 28/11/2026
- **THEN** el sistema no registra la solicitud y muestra "La ventana de renovación para 2027-1 no está abierta."

#### Scenario: Solicitud pasada la medianoche del día de cierre
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 cierra el 15/12/2026 y la beca de Pedro está *Activa*
- **WHEN** Pedro intenta solicitar la renovación el 16/12/2026 a las 00:05 (UTC-4)
- **THEN** el sistema no registra la solicitud y muestra "La ventana de renovación para 2027-1 no está abierta.", porque la solicitud es posterior a las 23:59 del día de cierre

### Requirement: Solo una beca activa solicita la renovación (HU-26.1)

El sistema SHALL rechazar la solicitud de renovación de una beca que no está *Activa*, aunque la ventana esté abierta, y mostrar "Solo puedes solicitar la renovación con una beca activa." (HU-26.1 FA-4).

#### Scenario: Beca suspendida
- **GIVEN** que la beca de Lucía está *Suspendida* y la ventana está abierta
- **WHEN** Lucía intenta solicitar la renovación
- **THEN** el sistema no registra la solicitud y muestra "Solo puedes solicitar la renovación con una beca activa."

### Requirement: La solicitud compromete el monto de la renovación al enviarse (HU-26.1, R31)

El sistema SHALL fijar el monto de la renovación al enviar la solicitud y comprometerlo en ese momento como presupuesto no disponible del programa, hasta que la solicitud se apruebe o se rechace definitivamente (HU-26.1, HU-12.2, R31, C1).

#### Scenario: Monto comprometido al registrar la solicitud
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 está abierta, la beca de Pedro está *Activa* y el programa tiene presupuesto disponible para su renovación
- **WHEN** Pedro solicita la renovación
- **THEN** la solicitud queda registrada como pendiente con su monto fijado
- **AND** ese monto deja de estar disponible en el presupuesto del programa

### Requirement: Solicitud sin presupuesto disponible (HU-26.2, R31)

El sistema SHALL rechazar la solicitud de renovación cuando el programa no tiene presupuesto disponible para el monto que se fija al enviarla, sin registrar la solicitud y mostrando "El programa no tiene presupuesto disponible para renovar." (HU-26.2 FA-2 y FA-7, trasladados al envío por R31).

#### Scenario: Programa sin presupuesto
- **GIVEN** que Pedro tiene su beca *Activa*, la ventana está abierta y el presupuesto de "Becas Ingeniería" está comprometido por completo en otras becas y renovaciones
- **WHEN** Pedro solicita la renovación
- **THEN** el sistema no registra la solicitud y muestra "El programa no tiene presupuesto disponible para renovar."

#### Scenario: Solicitudes concurrentes por el mismo saldo
- **GIVEN** que el presupuesto disponible de "Becas Ingeniería" solo alcanza para una renovación y las becas de Pedro y de Lucía están *Activa*
- **WHEN** Pedro y Lucía envían su solicitud casi al mismo tiempo
- **THEN** el sistema registra una sola solicitud y la otra no se registra, mostrando "El programa no tiene presupuesto disponible para renovar."

### Requirement: Trazabilidad de la solicitud de renovación (HU-26.1, HU-35.1)

El sistema SHALL dejar registrada cada solicitud de renovación con quién la hizo, cuándo, el periodo y el monto comprometido, sin posibilidad de editar ese registro (HU-26.1, RF-35).

#### Scenario: Solicitud registrada con su fecha
- **GIVEN** que la beca de Pedro está *Activa* y la ventana de 2027-1 está abierta
- **WHEN** Pedro solicita la renovación el 05/12/2026
- **THEN** queda un registro inmutable de la solicitud con Pedro como autor, la fecha 05/12/2026, el periodo 2027-1 y el monto comprometido
