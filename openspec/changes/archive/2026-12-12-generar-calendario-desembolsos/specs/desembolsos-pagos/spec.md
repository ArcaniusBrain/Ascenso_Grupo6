# desembolsos-pagos Specification

## Purpose

Definir, editar y consultar el calendario de desembolsos de cada beca activa por periodo sin superar el monto aprobado, aplicando la modalidad y el destinatario fijados por el programa, control de acceso, consistencia ante concurrencia y transiciones ante cambios de estado de la beca (`RF-19`, `HU-19.1`).

## ADDED Requirements

### Requirement: Definición del calendario según modalidad y destinatario del programa (HU-19.1)

El sistema SHALL permitir al personal financiero definir y editar los desembolsos programados de un periodo para una beca activa, con montos individuales positivos, derivando el destinatario desde la modalidad fijada por el programa (becario o universidad) y conservando desembolsos ya ejecutados o resueltos (HU-19.1).

#### Scenario: Calendario mensual con el monto del periodo (HU-19.1 Escenario 1)
- **GIVEN** que Luis es becario activo de "Becas Arte", cuyo programa fija un monto de 1.800 para el periodo 2026-2 y la modalidad mensual
- **WHEN** el administrador financiero registra las seis fechas mensuales del periodo 2026-2 con 300 en cada una
- **THEN** el calendario muestra cada desembolso de 300 en su fecha, con Luis como destinatario, y el total programado de 1.800 coincide con el monto del periodo

#### Scenario: Pago directo a la universidad igual a lo aprobado (HU-19.1 Escenario 2)
- **GIVEN** que María es becaria activa de "Becas Ingeniería", estudia en UCAB, el programa fija modalidad de pago directo a la universidad y su oferta aprueba 1.200 para 2026-2
- **WHEN** el administrador financiero registra un desembolso de 1.200 para 2026-2
- **THEN** el calendario se guarda y muestra ese desembolso de 1.200 con UCAB como destinataria

#### Scenario: Rechazo de desembolsos con monto menor o igual a cero (HU-19.1)
- **GIVEN** que el administrador financiero define el calendario de una beca activa
- **WHEN** intenta registrar un desembolso con monto igual a cero o negativo
- **THEN** el sistema rechaza la operación sin guardar cambios porque cada desembolso programado debe tener monto mayor que cero

#### Scenario: Conservación de desembolsos ya pagados o con incidencia al editar el calendario (HU-19.1)
- **GIVEN** que una beca activa tiene en el periodo 2026-2 un desembolso ya pagado de 600 y un desembolso programado de 600 para un total aprobado de 1.200
- **WHEN** el administrador financiero edita el calendario del periodo 2026-2 reprogramando la porción pendiente en dos cuotas de 300
- **THEN** el sistema conserva intacto el desembolso pagado de 600, actualiza los programados a dos cuotas de 300 y mantiene el total del periodo en 1.200

### Requirement: Validación de configuración de monto y modalidad del programa (HU-19.1)

El sistema MUST impedir la definición o edición del calendario de desembolsos cuando el programa de la beca no tenga configurados el monto fijo por periodo ni la modalidad de pago (HU-19.1).

#### Scenario: Programa sin monto ni modalidad definidos (HU-19.1 Escenario 10)
- **GIVEN** que el programa "Becas Nuevas" no tiene configurados el monto del periodo ni la modalidad de pago
- **WHEN** el administrador financiero abre o intenta definir el calendario de desembolsos de un becario de ese programa
- **THEN** el sistema no permite continuar y muestra "El programa no tiene monto ni modalidad de pago definidos."

### Requirement: Límite de monto aprobado por periodo en el calendario (HU-19.1)

El sistema MUST validar en una sola transacción que la suma de los desembolsos del periodo no supere el monto aprobado para ese periodo en la oferta o renovación, conservando el calendario anterior ante cualquier exceso (HU-19.1).

#### Scenario: Total programado supera lo aprobado en la oferta (HU-19.1 Escenario 5)
- **GIVEN** que la oferta de María aprueba 1.200 para el periodo 2026-2
- **WHEN** el administrador financiero programa 1.500 para el periodo 2026-2
- **THEN** el sistema no guarda y muestra "El total programado para 2026-2 (1.500) supera lo aprobado en la oferta (1.200)."

#### Scenario: Edición que supera lo aprobado conserva el calendario anterior (HU-19.1 Escenario 6)
- **GIVEN** que el calendario de María tiene 1.200 programados para 2026-2, igual a lo aprobado
- **WHEN** el administrador financiero intenta agregar un desembolso adicional de 100 en 2026-2
- **THEN** el sistema rechaza el cambio, informa ambos montos y el calendario sigue con 1.200

### Requirement: Restricción del calendario según el estado de la beca (HU-19.1)

El sistema SHALL permitir definir o editar el calendario de desembolsos únicamente cuando la beca se encuentre en estado *Activa*, rechazando el cambio e informando el estado como motivo en cualquier otro estado (HU-19.1).

#### Scenario: Beca todavía Otorgada no permite definir calendario (HU-19.1 Escenario 3)
- **GIVEN** que la beca de María en "Becas Ingeniería" sigue *Otorgada* porque no ha firmado el compromiso que exige el programa
- **WHEN** el administrador financiero abre o intenta definir su calendario de desembolsos
- **THEN** el sistema no permite definirlo y muestra "La beca de este becario aún no está Activa."

#### Scenario: Beca suspendida no permite editar el calendario (HU-19.1 Escenario 7)
- **GIVEN** que la beca de Pedro está *Suspendida*
- **WHEN** el administrador financiero intenta definir o editar su calendario de desembolsos
- **THEN** el sistema no aplica el cambio y muestra "La beca está suspendida. Sus desembolsos están en pausa."

#### Scenario: Beca revocada no permite definir ni editar el calendario (HU-19.1 Escenario 8)
- **GIVEN** que la beca de Juan está *Revocada*
- **WHEN** el administrador financiero intenta definir o editar su calendario
- **THEN** el sistema no lo permite y muestra que la beca está *Revocada* y no recibe más desembolsos

#### Scenario: Beca concluida no permite definir ni editar el calendario (HU-19.1 Escenario 11)
- **GIVEN** que la beca de Ana está *Concluida*
- **WHEN** el administrador financiero intenta definir o editar su calendario de desembolsos
- **THEN** el sistema no lo permite y muestra que la beca está *Concluida* y no recibe más desembolsos

#### Scenario: Beca inactiva no recibe calendario del periodo siguiente (HU-19.1 Escenario 13)
- **GIVEN** que la beca de Rosa quedó *Inactiva* porque no se renovó para 2027-1
- **WHEN** el administrador financiero intenta definir su calendario de desembolsos de 2027-1
- **THEN** el sistema no lo permite y muestra que la beca está *Inactiva* y no recibe dinero en ese periodo

### Requirement: Control de acceso al calendario de desembolsos (HU-19.1)

El sistema MUST restringir la definición y edición del calendario al personal con función financiera (de alcance global o acotado a sus programas asignados cuando corresponda) y limitar la consulta del becario exclusivamente a su propia beca (HU-19.1).

#### Scenario: El becario consulta su propio calendario (HU-19.1 Escenario 4)
- **GIVEN** que el administrador financiero guardó el calendario de Luis
- **WHEN** Luis consulta sus desembolsos
- **THEN** el sistema muestra las fechas, montos, destinatario y estado programado de su calendario

#### Scenario: Un becario no ve el calendario de otro becario (HU-19.1 Escenario 9)
- **GIVEN** que Luis y María son becarios distintos del mismo programa
- **WHEN** Luis intenta consultar el calendario de desembolsos de María
- **THEN** el sistema le niega el acceso sin exponer los datos del calendario de María

#### Scenario: Usuario sin función financiera ni alcance asignado no edita el calendario (HU-19.1)
- **GIVEN** que existe una beca activa en un programa
- **WHEN** un usuario sin rol financiero, o un usuario financiero con programas asignados que no incluyen el de esa beca, intenta definir o editar su calendario
- **THEN** el sistema le niega el acceso y no modifica el calendario

### Requirement: Consistencia ante edición concurrente del calendario (HU-19.1)

El sistema MUST proteger el calendario de desembolsos mediante control de versión optimista para impedir ediciones simultáneas contradictorias y avisar al usuario cuando los datos cambiaron antes de reintentar (HU-19.1).

#### Scenario: Edición simultánea del mismo calendario (HU-19.1 Escenario 12)
- **GIVEN** que dos administradores financieros abren al mismo tiempo el calendario de María, con 1.200 programados para 2026-2 y la misma versión vigente
- **WHEN** ambos guardan cambios distintos casi al mismo tiempo
- **THEN** el calendario conserva únicamente la primera edición confirmada con versión incrementada y el segundo administrador recibe el aviso de que los datos cambiaron antes de reintentar

### Requirement: Transiciones de desembolsos ante suspensión, reanudación y revocación de la beca (HU-19.1)

El sistema SHALL aplazar los desembolsos programados cuya fecha caiga dentro de una suspensión, devolverlos a programado al reanudar la beca y cancelar los desembolsos pendientes al revocar la beca (HU-19.1).

#### Scenario: Desembolsos programados dentro de una suspensión pasan a aplazado y vuelven al reanudar (HU-19.1)
- **GIVEN** que una beca activa tiene desembolsos programados con fechas dentro del rango de una suspensión
- **WHEN** se suspende la beca y posteriormente se reanuda
- **THEN** durante la suspensión los desembolsos comprendidos en ese rango pasan a *Aplazado* y al reanudarse vuelven a estado *Programado*

#### Scenario: Desembolsos pendientes pasan a cancelado al revocar la beca (HU-19.1)
- **GIVEN** que una beca tiene desembolsos en estado *Programado*, *Aplazado* o *Con incidencia*
- **WHEN** la beca es revocada
- **THEN** esos desembolsos pendientes pasan a estado *Cancelado* sin alterar los desembolsos ya pagados
