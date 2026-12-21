# renovaciones Specification

## Purpose

Gestiona la renovación de las becas: las ventanas de renovación que cada programa define por periodo académico, las solicitudes de renovación de los becarios con su compromiso de presupuesto, su evaluación por el coordinador y la resolución de las becas no renovadas (RF-26).

## Requirements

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

### Requirement: El monto de la renovación se fija al enviar la solicitud (HU-26.1, R31)

El sistema SHALL fijar el monto de la renovación al enviar la solicitud, igual al monto del último periodo aprobado de la beca, y conservarlo sin recalcular mientras la solicitud esté pendiente (HU-26.1, R31, C1).

#### Scenario: Monto fijado con el último periodo de la beca
- **GIVEN** que la beca *Activa* de Pedro tuvo 2.000 $ aprobados para 2026-2 y la ventana de "Becas Ingeniería" para 2027-1 está abierta
- **WHEN** Pedro solicita la renovación
- **THEN** la solicitud queda registrada como pendiente con un monto de 2.000 $ para 2027-1

### Requirement: Compromiso de presupuesto de la renovación sin contarlo dos veces (HU-26.1, HU-12.2, R31, R32)

El sistema SHALL comprometer el monto de la renovación al enviar la solicitud solo cuando el periodo renovado excede la duración original de la beca, cuyo presupuesto ya quedó comprometido al otorgarla. Dentro de esa duración, la solicitud no compromete presupuesto adicional (HU-12.2, R31, R32).

#### Scenario: Renovación dentro de la duración original
- **GIVEN** que la beca *Activa* de Pedro se otorgó por cuatro periodos, va por el segundo y la ventana de 2027-1 está abierta
- **WHEN** Pedro solicita la renovación
- **THEN** la solicitud queda registrada como pendiente
- **AND** el presupuesto disponible del programa no cambia

#### Scenario: Renovación que excede la duración original
- **GIVEN** que la beca *Activa* de Pedro se otorgó por dos periodos, ya cursó los dos y el programa tiene presupuesto disponible para su renovación
- **WHEN** Pedro solicita la renovación para 2027-1
- **THEN** la solicitud queda registrada como pendiente
- **AND** su monto deja de estar disponible en el presupuesto del programa hasta que la solicitud se apruebe o se rechace definitivamente

### Requirement: Solicitud sin presupuesto disponible (HU-26.2, R31)

El sistema SHALL rechazar la solicitud de una renovación que excede la duración original de la beca cuando el programa no tiene presupuesto disponible para su monto, sin registrarla y mostrando "El programa no tiene presupuesto disponible para renovar." (HU-26.2 FA-2 y FA-7, trasladados al envío por R31).

#### Scenario: Programa sin presupuesto
- **GIVEN** que la beca *Activa* de Pedro ya cursó su duración original, la ventana está abierta y el presupuesto de "Becas Ingeniería" está comprometido por completo en otras becas y renovaciones
- **WHEN** Pedro solicita la renovación
- **THEN** el sistema no registra la solicitud y muestra "El programa no tiene presupuesto disponible para renovar."

#### Scenario: Solicitudes concurrentes por el mismo saldo
- **GIVEN** que las becas *Activa* de Pedro y de Lucía ya cursaron su duración original y el presupuesto disponible de "Becas Ingeniería" solo alcanza para una renovación
- **WHEN** Pedro y Lucía envían su solicitud casi al mismo tiempo
- **THEN** el sistema registra una sola solicitud y la otra no se registra, mostrando "El programa no tiene presupuesto disponible para renovar."

### Requirement: Trazabilidad de la solicitud de renovación (HU-26.1, HU-35.1)

El sistema SHALL dejar registrada cada solicitud de renovación con quién la hizo, cuándo, el periodo y el monto comprometido, sin posibilidad de editar ese registro (HU-26.1, RF-35).

#### Scenario: Solicitud registrada con su fecha
- **GIVEN** que la beca de Pedro está *Activa* y la ventana de 2027-1 está abierta
- **WHEN** Pedro solicita la renovación el 05/12/2026
- **THEN** queda un registro inmutable de la solicitud con Pedro como autor, la fecha 05/12/2026, el periodo 2027-1 y el monto comprometido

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

### Requirement: Inactivación al cierre de la ventana de las becas sin solicitud (HU-26.2, R38)

El sistema SHALL pasar a *Inactiva*, al cerrar la ventana de renovación de un programa (después de las 23:59 UTC-4 del día de cierre), cada beca *Activa* del programa sin solicitud de renovación ni excepción para ese periodo, registrando la decisión con la justificación "No solicitó la renovación dentro de la ventana". La beca no recibe dinero en ese periodo (HU-26.2, R38, C3).

#### Scenario: La beca no renovada queda Inactiva
- **GIVEN** que la ventana para 2027-1 cerró y la beca *Activa* de Ana no tiene solicitud de renovación ni excepción
- **WHEN** el sistema procesa el cierre de la ventana
- **THEN** la beca queda *Inactiva*, no recibe dinero en 2027-1 y la decisión queda registrada con la justificación "No solicitó la renovación dentro de la ventana"

#### Scenario: Antes de terminar el día de cierre no se inactiva
- **GIVEN** que la ventana de "Becas Ingeniería" para 2027-1 cierra el 15/12/2026 y la beca *Activa* de Ana no tiene solicitud
- **WHEN** el sistema revisa las ventanas el 15/12/2026 a las 23:59 (UTC-4)
- **THEN** la beca de Ana sigue *Activa*, porque el día de cierre se incluye hasta las 23:59

### Requirement: La beca inactivada conserva su presupuesto y su cupo (HU-26.2, R27)

El sistema SHALL mantener ocupados el presupuesto y el cupo del programa de una beca que queda *Inactiva* por no renovarse, porque puede volver a *Activa* (HU-26.2, HU-12.1, R27).

#### Scenario: Inactivación sin liberar presupuesto ni cupo
- **GIVEN** que la beca *Activa* de Ana en "Becas Ingeniería" no tiene solicitud al cierre de la ventana de 2027-1
- **WHEN** la beca queda *Inactiva*
- **THEN** el presupuesto y el cupo del programa que ocupaba la beca siguen ocupados

### Requirement: La beca con renovación rechazada queda Inactiva al cierre (HU-26.2, R38)

El sistema SHALL pasar a *Inactiva* la beca *Activa* cuya solicitud de renovación del periodo fue rechazada, una vez cerrada la ventana de ese periodo, porque es una beca no renovada (HU-26.2, R38, C3).

#### Scenario: Rechazo resuelto antes del cierre
- **GIVEN** que la solicitud de Lucía para 2027-1 fue rechazada y su beca sigue *Activa*
- **WHEN** el sistema procesa el cierre de la ventana de 2027-1
- **THEN** la beca de Lucía queda *Inactiva* y la decisión queda registrada

### Requirement: Las solicitudes pendientes al cierre no se interrumpen (HU-26.2)

El sistema SHALL mantener *Activa* la beca cuya solicitud de renovación sigue pendiente al cerrar la ventana, hasta que el coordinador la resuelva (HU-26.2, RF-38).

#### Scenario: Solicitud pendiente al cerrar la ventana
- **GIVEN** que Pedro solicitó la renovación para 2027-1 y su solicitud sigue pendiente
- **WHEN** el sistema procesa el cierre de la ventana de 2027-1
- **THEN** la beca de Pedro sigue *Activa* y su solicitud sigue pendiente

### Requirement: Excepción del programa con justificación (HU-26.2)

El sistema SHALL permitir que el coordinador registre, con justificación, que aplica la excepción del programa a una beca *Activa* sin solicitud de renovación para el periodo. La beca exceptuada sigue *Activa* y no se inactiva al cierre. Sin justificación, la excepción no se registra y el sistema muestra "Justifica la excepción." (HU-26.2 FA-4).

#### Scenario: Excepción del programa
- **GIVEN** que la beca *Activa* de Ana no tiene solicitud y el programa define una excepción que el coordinador considera aplicable
- **WHEN** el coordinador registra la excepción con su justificación
- **THEN** la beca sigue *Activa* y la excepción queda registrada

#### Scenario: Excepción registrada sin justificación
- **GIVEN** que la beca *Activa* de Ana no tiene solicitud de renovación al cierre de la ventana de 2027-1
- **WHEN** el coordinador marca que aplica la excepción del programa sin escribir una justificación
- **THEN** el sistema no registra la excepción y muestra "Justifica la excepción."

### Requirement: Becas del programa sin solicitud de renovación (HU-26.2)

El sistema SHALL mostrar al coordinador las becas de su programa que no tienen solicitud de renovación para el periodo de la ventana, con su estado y si tienen excepción. Si todas las becas activas la solicitaron, muestra "Todas las becas activas del programa solicitaron la renovación." (HU-26.2 paso 6).

#### Scenario: Sin casos pendientes
- **GIVEN** que todos los becarios activos de "Becas Ingeniería" solicitaron la renovación
- **WHEN** cierra la ventana
- **THEN** el sistema muestra "Todas las becas activas del programa solicitaron la renovación."

### Requirement: Solo el coordinador del programa ve y exceptúa sus becas sin solicitud (HU-26.2)

El sistema SHALL mostrar las becas sin solicitud de renovación y permitir registrar excepciones únicamente al coordinador responsable del programa (HU-26.2 FA-8, RF-37).

#### Scenario: Becas sin solicitud de un programa ajeno
- **GIVEN** que Carla es coordinadora de "Becas Salud" y la ventana de renovación de "Becas Ingeniería" para 2027-1 ya cerró
- **WHEN** Carla intenta abrir las becas sin solicitud de renovación de "Becas Ingeniería"
- **THEN** el sistema no se las muestra y no le permite confirmar que no se renuevan ni registrar excepciones

### Requirement: Una beca Inactiva no solicita la renovación (HU-26.2)

El sistema SHALL rechazar la solicitud de renovación de una beca *Inactiva*, porque solo una beca *Activa* puede solicitarla (HU-26.2 FA-5, HU-26.1 FA-4).

#### Scenario: Intento de renovar una beca ya Inactiva
- **GIVEN** que la beca de Ana en "Becas Ingeniería" ya está *Inactiva* por no haber solicitado la renovación a tiempo
- **WHEN** Ana intenta solicitar la renovación de esa beca
- **THEN** el sistema no registra la solicitud, porque solo una beca *Activa* puede solicitar la renovación

### Requirement: La beca inactivada no cuenta para el no doble beneficio (HU-26.2, C3)

El sistema SHALL dejar de contar como beca activa, para la regla de no doble beneficio, la beca que queda *Inactiva* por no renovarse (HU-26.2, HU-16.1, C3).

#### Scenario: Beca inactivada fuera del doble beneficio
- **GIVEN** que la beca de Ana en un programa "completo" quedó *Inactiva* al cierre de la ventana de 2027-1
- **WHEN** Ana acepta una oferta de otro programa "completo"
- **THEN** la beca *Inactiva* no bloquea la aceptación por la regla de no doble beneficio

### Requirement: La beca Renovada vuelve a Activa al marcarse como actual el periodo renovado (HU-38.2, HU-26.2)

Cuando Dirección marca como actual un periodo, el sistema SHALL pasar a *Activa* cada beca *Renovada* para ese periodo. Cada cambio SHALL quedar registrado por separado, por beca, con su origen (el sistema), su fecha y su motivo (HU-35.1). El cambio SHALL hacerse en segundo plano, sin bloquear la acción de Dirección.

#### Scenario: Beca renovada al iniciar el periodo
- **GIVEN** "2026-2" es el periodo actual y la beca de Pedro está *Renovada* para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** la beca de Pedro pasa a *Activa*
- **AND** el cambio queda registrado para la beca de Pedro, originado por el sistema, con su fecha y su motivo

#### Scenario: Varias becas renovadas
- **GIVEN** las becas de Pedro y de Marta están *Renovada* para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** las dos becas pasan a *Activa*
- **AND** cada cambio queda registrado por separado

### Requirement: El cambio de periodo solo mueve las becas Renovada para ese periodo (HU-38.2)

El cambio de periodo actual SHALL dejar sin cambios toda beca que no esté *Renovada* para el periodo marcado. Eso incluye las *Suspendida* (también la pausa), las *Renovada* para otro periodo y las que tienen una solicitud de renovación pendiente. Si ninguna beca califica, el sistema MUST NOT generar ningún registro de cambio de estado.

#### Scenario: Beca en pausa no cambia
- **GIVEN** la beca de Ana está *Suspendida* por pausa, su pausa no ha vencido y no tiene renovación para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** la beca de Ana permanece *Suspendida*, sin pasar a *Activa* ni a *Inactiva*

#### Scenario: Renovación en curso no se interrumpe
- **GIVEN** Carlos solicitó la renovación de su beca y la solicitud aún no se decide
- **WHEN** Dirección marca el nuevo periodo como actual
- **THEN** la beca de Carlos conserva su estado y la solicitud sigue pendiente para que el coordinador la decida

#### Scenario: Cambio de periodo sin becas que califiquen
- **GIVEN** no hay becas *Renovada* para "2027-1"
- **WHEN** Dirección marca "2027-1" como actual
- **THEN** el sistema no genera ningún registro de cambio de estado de beca

### Requirement: El cambio de periodo es reanudable y no duplica cambios (HU-38.2)

Si el paso de las becas a *Activa* se interrumpe, el sistema SHALL poder reanudarlo sin cambiar dos veces una beca ni duplicar su registro, y ninguna beca SHALL quedar en un estado intermedio. Si llega otra vez el aviso del mismo periodo actual, el sistema MUST NOT repetir los cambios. Si dos cambios de periodo actual ocurren casi al mismo tiempo, los cambios de estado de las becas SHALL corresponder solo al periodo que quedó como actual.

#### Scenario: Reanudar un cambio de periodo interrumpido
- **GIVEN** el cambio a "2027-1" se interrumpió después de pasar a *Activa* la beca de Pedro y antes de pasar la de Marta, y las dos estaban *Renovada* para "2027-1"
- **WHEN** el sistema reanuda el proceso
- **THEN** la beca de Pedro no se actualiza una segunda vez ni genera un registro adicional
- **AND** la beca de Marta pasa a *Activa* con un único registro

#### Scenario: Marcar otra vez el mismo periodo actual
- **GIVEN** "2027-1" ya es el periodo actual y la beca de Pedro ya pasó a *Activa* por ese cambio
- **WHEN** el sistema recibe otra vez el aviso de que "2027-1" es el periodo actual
- **THEN** ninguna beca cambia de estado y no se genera ningún registro nuevo

#### Scenario: Dos cambios de periodo actual casi simultáneos
- **GIVEN** la beca de Pedro está *Renovada* para "2026-2" y la de Marta para "2027-1"
- **WHEN** Dirección marca casi al mismo tiempo "2026-2" y luego "2027-1" como actual, y "2027-1" queda como el periodo actual
- **THEN** solo la beca de Marta pasa a *Activa*
- **AND** la beca de Pedro conserva su estado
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
