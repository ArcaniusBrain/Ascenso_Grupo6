# desembolsos-pagos Specification

## Purpose

Definir, editar y consultar el calendario de desembolsos de cada beca activa por periodo sin superar el monto aprobado, aplicando la modalidad y el destinatario fijados por el programa, control de acceso, consistencia ante concurrencia y transiciones ante cambios de estado de la beca (`RF-19`, `HU-19.1`).

## Requirements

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

### Requirement: Registro de un desembolso realizado pendiente de confirmación (HU-20.1)

El sistema SHALL permitir al personal financiero autorizado registrar un desembolso efectivamente realizado sobre un ítem del calendario de una beca *Activa*, indicando fecha, monto, método y destinatario, dejándolo pendiente de confirmación cuando la beca tenga firmado el compromiso exigido por el programa, el destinatario coincida con la modalidad del programa y el acumulado del periodo no supere lo aprobado en la oferta (HU-20.1).

#### Scenario: Pago directo al becario registrado y pendiente de confirmar (HU-20.1 Escenario 1)
- **GIVEN** que Luis es becario activo y tiene programado un desembolso de 300 el 01/10/2026 con destinatario becario
- **WHEN** el administrador financiero registra la fecha 01/10/2026, el monto 300, el método "transferencia bancaria" y el destinatario "becario"
- **THEN** el desembolso queda registrado, pendiente de confirmar, con Luis como destinatario

#### Scenario: Rechazo de registro cuando supera lo aprobado para el periodo (HU-20.1 Escenario 3)
- **GIVEN** que la oferta de María aprueba 1.200 para 2026-2 y ya se le desembolsaron 1.200 en ese periodo
- **WHEN** el administrador financiero registra otro desembolso de 100 en 2026-2
- **THEN** el sistema no lo registra y muestra "Este desembolso supera lo aprobado en la oferta para 2026-2 (1.200)."

#### Scenario: Rechazo de registro por compromiso exigido no firmado (HU-20.1 Escenario 8)
- **GIVEN** que "Becas Ingeniería" exige compromiso firmado y María no lo ha firmado
- **WHEN** el administrador financiero intenta registrar un desembolso de su beca
- **THEN** el sistema no lo registra y muestra "El becario no ha firmado el compromiso que exige el programa."

#### Scenario: Rechazo de registro cuando falta el método del desembolso (HU-20.1 Escenario 10)
- **GIVEN** que el administrador financiero está registrando un desembolso para Luis
- **WHEN** intenta guardar sin indicar el método del desembolso
- **THEN** el sistema no guarda y muestra "Indica el método del desembolso."

#### Scenario: Coincidencia obligatoria entre destinatario registrado y modalidad del calendario (HU-20.1)
- **GIVEN** que el calendario de una beca fija un desembolso con pago directo a la universidad o al becario según la modalidad del programa
- **WHEN** el administrador financiero intenta registrar ese pago indicando un destinatario distinto al fijado en el desembolso programado
- **THEN** el sistema rechaza el registro e informa que el destinatario debe coincidir con el definido en el calendario de la beca

### Requirement: Confirmación de un desembolso con código de un solo uso y control de presupuesto (HU-20.1)

El sistema MUST exigir un código de verificación de un solo uso vigente (15 minutos, máximo 3 intentos fallidos antes de bloquear 1 hora y utilizable una sola vez) enviado al usuario financiero para confirmar un desembolso registrado, validando en la misma transacción que no exceda el presupuesto aprobado del programa antes de marcarlo como pagado (HU-20.1).

#### Scenario: Pago a la universidad confirmado con código válido (HU-20.1 Escenario 2)
- **GIVEN** que María es becaria activa en UCAB, tiene programado un pago directo a la universidad y "Becas Ingeniería" cuenta con presupuesto disponible
- **WHEN** el administrador financiero lo registra con destinatario "universidad" y lo confirma con el código válido recibido
- **THEN** el desembolso queda confirmado y pagado, con UCAB como destinataria, distinguiéndose del pago directo al becario

#### Scenario: Código reutilizado es rechazado al confirmar (HU-20.1 Escenario 4)
- **GIVEN** que el administrador financiero ya utilizó el código 482913 para confirmar otro desembolso
- **WHEN** ingresa 482913 para confirmar el desembolso de Luis
- **THEN** el sistema no confirma y muestra "El código no es válido. No se confirmó el desembolso."

#### Scenario: Rechazo de confirmación cuando excede el presupuesto aprobado del programa (HU-20.1 Escenario 5)
- **GIVEN** que "Becas Arte" tiene un presupuesto aprobado de 50.000 y ya desembolsó 49.500
- **WHEN** el administrador financiero intenta confirmar un desembolso de 800 con un código válido
- **THEN** el sistema no confirma el pago y muestra "El desembolso excede el presupuesto aprobado del programa."

#### Scenario: Código expirado después de 15 minutos no confirma el desembolso (HU-20.1 Escenario 12)
- **GIVEN** que el administrador financiero recibió un código para confirmar el desembolso de Luis y han transcurrido 16 minutos desde su envío
- **WHEN** ingresa ese código para confirmar
- **THEN** el sistema no confirma el desembolso y muestra "El código no es válido. No se confirmó el desembolso."

#### Scenario: Tercer intento fallido bloquea la confirmación durante una hora (HU-20.1 Escenario 13)
- **GIVEN** que el administrador financiero ya erró dos veces el código del desembolso de Luis
- **WHEN** ingresa un tercer código incorrecto
- **THEN** el sistema no confirma el desembolso, bloquea la confirmación de ese desembolso y no acepta nuevos códigos hasta que pase 1 hora

### Requirement: Consistencia concurrente y bloqueo por estado de beca al confirmar desembolsos (HU-20.1)

El sistema MUST garantizar atomicidad mediante control de versión optimista para impedir confirmaciones duplicadas o pagos sobre becas que hayan pasado a estado *Revocada*, *Suspendida*, *Inactiva* o *Concluida* (HU-20.1).

#### Scenario: Revocación concurrente impide confirmar el desembolso (HU-20.1 Escenario 6)
- **GIVEN** que el coordinador revoca la beca de Luis mientras el administrador financiero intenta confirmar un desembolso de esa beca
- **WHEN** la revocación queda confirmada primero
- **THEN** el desembolso no se confirma, el administrador recibe "La beca fue revocada. No se puede confirmar el desembolso."
- **AND** la beca nunca queda simultáneamente *Revocada* y con ese desembolso pagado

#### Scenario: Confirmación doble simultánea solo permite un ganador (HU-20.1 Escenario 7)
- **GIVEN** que dos administradores financieros abren el mismo desembolso pendiente de confirmar
- **WHEN** ambos intentan confirmarlo casi al mismo tiempo con un código válido
- **THEN** únicamente la primera confirmación deja el desembolso pagado y la segunda se rechaza con "Este desembolso ya fue confirmado.", sin generar un doble pago

#### Scenario: Beca suspendida impide confirmar el desembolso (HU-20.1 Escenario 11)
- **GIVEN** que la beca de Pedro está *Suspendida* y tiene un desembolso pendiente de confirmar
- **WHEN** el administrador financiero intenta confirmarlo con un código válido
- **THEN** el sistema no confirma el desembolso y muestra "La beca está suspendida. Sus desembolsos están en pausa."

#### Scenario: Beca inactiva impide confirmar el desembolso del periodo siguiente (HU-20.1 Escenario 14)
- **GIVEN** que la beca de Rosa quedó *Inactiva* para 2027-1 y tiene un desembolso de ese periodo pendiente de confirmar
- **WHEN** el administrador financiero intenta confirmarlo con un código válido
- **THEN** el sistema no confirma el desembolso y muestra que la beca está *Inactiva* y no recibe dinero en ese periodo

### Requirement: Control de acceso y visibilidad de desembolsos registrados y confirmados (HU-20.1)

El sistema MUST restringir las operaciones de registro y confirmación de desembolsos al personal financiero autorizado y limitar la consulta de desembolsos del becario exclusivamente a su propia beca (HU-20.1).

#### Scenario: Un becario no ve los desembolsos de otro becario (HU-20.1 Escenario 9)
- **GIVEN** que Luis y María son becarios del mismo programa
- **WHEN** Luis consulta sus desembolsos o intenta consultar los de María
- **THEN** solo ve sus propios desembolsos y se le niega el acceso a los de María

#### Scenario: Usuario sin función financiera o sin alcance asignado no registra ni confirma desembolsos (HU-20.1)
- **GIVEN** que existe una beca activa con desembolsos programados
- **WHEN** un usuario sin rol financiero, o un usuario financiero con programas asignados que no incluyen el de esa beca, intenta registrar o confirmar un pago
- **THEN** el sistema deniega el acceso y no altera el estado de los desembolsos

### Requirement: Marcación inmutable de un desembolso confirmado como fallido o devuelto (HU-20.2)

El sistema SHALL permitir al personal financiero autorizado marcar un desembolso ya confirmado como fallido o devuelto, exigiendo indicar el tipo de incidencia y dejando de contarlo como pagado mientras conserva de forma inmutable al autor y la fecha de la marca original, haciéndolo visible para el becario titular (HU-20.2).

#### Scenario: Desembolso confirmado marcado como fallido (HU-20.2 Escenario 1)
- **GIVEN** que el desembolso de 300 a Luis del 01/10/2026 está confirmado
- **WHEN** el administrador financiero lo marca como fallido
- **THEN** el desembolso pasa a estado fallido, deja de contarse como pagado, conserva el nombre del administrador y la fecha de la marca
- **AND** Luis lo ve como fallido al consultar sus desembolsos

#### Scenario: Rechazo de doble marca sobre desembolso ya marcado como fallido o devuelto (HU-20.2 Escenario 4)
- **GIVEN** que el desembolso de Luis ya está marcado como fallido
- **WHEN** otro administrador o el mismo intenta marcarlo nuevamente como fallido o devuelto
- **THEN** el sistema rechaza la operación mostrando "Este desembolso ya está marcado como fallido o devuelto." y conserva el autor y la fecha de la marca original

#### Scenario: Rechazo cuando falta indicar si el desembolso fue fallido o devuelto (HU-20.2 Escenario 7)
- **GIVEN** que el administrador financiero abre el desembolso confirmado de 300 a Luis del 01/10/2026
- **WHEN** intenta guardar la incidencia sin indicar si fue fallido o devuelto
- **THEN** el sistema no guarda cambios y muestra "Indica si el desembolso fue fallido o devuelto."

### Requirement: Resolución de un desembolso fallido o devuelto mediante nuevo pago con código de un solo uso (HU-20.2)

El sistema MUST permitir al personal financiero autorizado resolver un desembolso marcado como fallido o devuelto mediante el registro y confirmación de un nuevo pago con descripción obligatoria y código de un solo uso vigente, validando que la beca no esté *Revocada*, *Concluida*, *Suspendida* ni *Inactiva* y respetando tanto lo aprobado para el periodo (excluyendo el pago fallido/devuelto del total pagado) como el presupuesto aprobado del programa (HU-20.2).

#### Scenario: Resolución confirmada con nuevo pago y código válido (HU-20.2 Escenario 2)
- **GIVEN** que el desembolso de 300 a Luis está marcado como fallido
- **WHEN** el administrador financiero describe "Se corrigió la cuenta y se transfirió de nuevo", registra los datos del nuevo pago y lo confirma con un código válido
- **THEN** el desembolso pasa a estado pagado y la resolución queda registrada con su descripción, autor y fecha

#### Scenario: Rechazo de resolución sin descripción (HU-20.2 Escenario 3)
- **GIVEN** que el administrador financiero intenta resolver un desembolso marcado como fallido o devuelto
- **WHEN** guarda sin describir cómo se resolvió
- **THEN** el sistema rechaza la operación y muestra "Describe cómo se resolvió el desembolso."

#### Scenario: Rechazo de resolución que supera lo aprobado en la oferta para el periodo (HU-20.2 Escenario 5)
- **GIVEN** que la oferta de María aprueba 1.200 para 2026-2, se confirmaron pagos que suman 1.200 en ese periodo y uno de ellos está marcado como fallido
- **WHEN** el administrador financiero intenta resolverlo registrando un nuevo pago cuyo monto hace que lo pagado en 2026-2 supere los 1.200 aprobados
- **THEN** el sistema no registra el nuevo pago y muestra "Este desembolso supera lo aprobado en la oferta para 2026-2 (1.200)."

#### Scenario: Resolución bloqueada sobre beca revocada (HU-20.2 Escenario 6)
- **GIVEN** que la beca de Juan está *Revocada* y tenía un desembolso marcado como devuelto
- **WHEN** el administrador financiero intenta resolverlo con un nuevo pago
- **THEN** el sistema no lo permite y muestra "La beca fue revocada. No se puede confirmar el desembolso."

#### Scenario: Resolución bloqueada sobre beca concluida (HU-20.2 Escenario 8)
- **GIVEN** que la beca de Ana está *Concluida* y tenía un desembolso marcado como fallido
- **WHEN** el administrador financiero intenta resolverlo con un nuevo pago
- **THEN** el sistema no lo permite y muestra que la beca está *Concluida*

#### Scenario: Código inválido al confirmar la resolución mantiene la marca de incidencia (HU-20.2 Escenario 9)
- **GIVEN** que el desembolso de 300 a Luis está marcado como fallido y el administrador financiero ingresó los datos de resolución
- **WHEN** confirma con un código inválido, ya usado o expirado
- **THEN** el sistema muestra "El código no es válido. No se confirmó el desembolso." y el desembolso continúa marcado como fallido y no pagado

### Requirement: Registro inicial y modificación de datos de pago del becario con código de un solo uso (HU-20.3)

El sistema SHALL permitir exclusivamente al becario titular registrar por primera vez o modificar sus propios datos de pago protegiendo el número de cuenta en reposo, exigiendo confirmación mediante código de un solo uso vigente (utilizable una sola vez), mostrando únicamente los últimos dígitos enmascarados y registrando quién y cuándo realizó cada operación (HU-20.3).

#### Scenario: Primer registro de datos de pago con código válido (HU-20.3 Escenario 8)
- **GIVEN** que Luis acaba de ser becario de "Becas Arte" y no tiene datos de pago registrados
- **WHEN** registra su cuenta bancaria terminada en 1234 y la confirma con el código de un solo uso recibido
- **THEN** sus datos de pago quedan registrados y protegidos, se muestran enmascarados terminados en 1234 y la operación queda asentada con el nombre de Luis y la fecha

#### Scenario: Modificación exitosa de datos de pago con código válido (HU-20.3 Escenario 1)
- **GIVEN** que Luis, becario activo, tiene registrada la cuenta bancaria terminada en 1234
- **WHEN** modifica sus datos registrando la cuenta terminada en 5678 e ingresa el código de un solo uso recibido
- **THEN** sus datos de pago muestran la cuenta enmascarada terminada en 5678 y el cambio queda registrado con el nombre de Luis y la fecha

#### Scenario: Código incorrecto mantiene los datos de pago anteriores (HU-20.3 Escenario 2)
- **GIVEN** que Luis tiene registrada la cuenta terminada en 1234 e ingresó nuevos datos de pago
- **WHEN** ingresa un código de un solo uso incorrecto
- **THEN** el sistema rechaza el cambio mostrando "El código no es válido. No se modificaron los datos de pago." y conserva la cuenta terminada en 1234

#### Scenario: Código reutilizado es rechazado al modificar datos de pago (HU-20.3 Escenario 3)
- **GIVEN** que Luis ya utilizó el código 715204 en una operación anterior
- **WHEN** lo ingresa para confirmar una nueva modificación de sus datos de pago
- **THEN** el sistema rechaza el código y los datos de pago no cambian

#### Scenario: Cancelación antes de confirmar con código conserva los datos existentes (HU-20.3 Escenario 7)
- **GIVEN** que Luis tiene registrada la cuenta terminada en 1234 e inició el ingreso de una nueva cuenta
- **WHEN** cancela la operación antes de confirmar con el código de un solo uso
- **THEN** sus datos de pago siguen mostrando la cuenta terminada en 1234 sin cambios persistidos

### Requirement: Restricción de modificación de datos de pago en becas revocadas o concluidas (HU-20.3)

El sistema MUST impedir el registro o modificación de los datos de pago cuando la beca se encuentre en estado *Revocada* o *Concluida* (HU-20.3).

#### Scenario: Beca revocada impide modificar los datos de pago (HU-20.3 Escenario 4)
- **GIVEN** que la beca de Juan está *Revocada*
- **WHEN** Juan intenta registrar o modificar sus datos de pago
- **THEN** el sistema no lo permite y muestra que la beca está *Revocada* y no recibirá más desembolsos

#### Scenario: Beca concluida impide modificar los datos de pago (HU-20.3 Escenario 5)
- **GIVEN** que la beca de Ana está *Concluida*
- **WHEN** Ana intenta registrar o modificar sus datos de pago
- **THEN** el sistema no lo permite y muestra que la beca está *Concluida* y no recibirá más desembolsos

### Requirement: Consulta enmascarada, control de acceso y auditoría de lectura de datos de pago (HU-20.3)

El sistema MUST restringir la consulta de datos de pago al becario titular y al personal financiero autorizado mostrando siempre la cuenta enmascarada, impedir que el personal financiero los registre o modifique, denegar todo acceso de un becario a los datos de otro becario y dejar constancia auditable de cada consulta realizada (HU-20.3).

#### Scenario: Consulta del administrador financiero queda registrada en el historial de consultas (HU-20.3 Escenario 6)
- **GIVEN** que Luis tiene registrada la cuenta terminada en 5678
- **WHEN** el administrador financiero autorizado consulta los datos de pago de Luis sin modificarlos
- **THEN** la cuenta se muestra enmascarada terminada en 5678
- **AND** el historial de los datos de pago de Luis incorpora una entrada de consulta con el nombre del administrador financiero y la fecha

#### Scenario: El administrador financiero solo consulta datos enmascarados y no puede modificarlos (HU-20.3 Escenario 9)
- **GIVEN** que Luis tiene registrada la cuenta terminada en 1234
- **WHEN** el administrador financiero abre o intenta registrar o modificar los datos de pago de Luis
- **THEN** únicamente puede consultarlos enmascarados, el sistema rechaza cualquier intento de registro o modificación y la cuenta de Luis sigue terminada en 1234

#### Scenario: Un becario no accede ni modifica los datos de pago de otro becario (HU-20.3 Escenario 10)
- **GIVEN** que Luis y María son becarios del mismo programa
- **WHEN** Luis intenta consultar o modificar los datos de pago de María
- **THEN** el sistema le niega el acceso y los datos de pago de María permanecen sin cambios

### Requirement: Desembolsos de una beca en la plataforma según el rol (HU-19.1, HU-20.1, HU-20.2)

La plataforma SHALL mostrar en la beca la sección de desembolsos al becario titular, al coordinador del programa y al personal financiero autorizado, con la fecha, el monto, el destinatario y el estado de cada desembolso, incluidos los marcados como fallidos o devueltos, que MUST verse como no pagados. A cualquier otra persona la plataforma MUST NOT ofrecerle la sección, y si la abre por dirección directa MUST negarle el acceso sin mostrar ningún dato del calendario.

#### Scenario: El becario ve su calendario (HU-19.1 Escenario 4)
- **GIVEN** que el administrador financiero guardó el calendario de Luis con seis desembolsos de 300 en 2026-2
- **WHEN** Luis abre los desembolsos de su beca
- **THEN** ve las seis fechas y los montos programados, con Luis como destinatario

#### Scenario: El becario ve un desembolso fallido como no pagado (HU-20.2 Escenario 1)
- **GIVEN** que el administrador financiero marcó como fallido el desembolso de 300 a Luis del 01/10/2026
- **WHEN** Luis abre los desembolsos de su beca
- **THEN** ve ese desembolso como fallido y no pagado

#### Scenario: Un becario no ve el calendario de otro (HU-19.1 Escenario 9, HU-20.1 Escenario 9)
- **GIVEN** que Luis y María son becarios del mismo programa
- **WHEN** Luis abre por dirección directa los desembolsos de la beca de María
- **THEN** la plataforma le niega el acceso y no muestra ninguna fecha ni monto de María

### Requirement: Definición del calendario desde la plataforma (HU-19.1)

La plataforma SHALL ofrecer al personal financiero autorizado definir y editar el calendario de un periodo de una beca, mostrando la modalidad que fija el programa, el monto del periodo y lo aprobado en la oferta para ese periodo. Los desembolsos pagados, con incidencia o con un pago registrado MUST mostrarse sin opción de editarlos. La opción MUST NOT ofrecerse a quien no tenga función financiera (HU-19.1 FA-9).

#### Scenario: Calendario mensual igual al monto del periodo (HU-19.1 Escenario 1)
- **GIVEN** que Luis es becario activo de "Becas Arte", con monto de 1.800 para 2026-2 y modalidad mensual
- **WHEN** el administrador financiero registra en la plataforma seis fechas de 2026-2 con 300 en cada una y guarda
- **THEN** la plataforma muestra los seis desembolsos con Luis como destinatario y un total programado de 1.800 de 1.800 aprobados

#### Scenario: Total que supera lo aprobado (HU-19.1 Escenario 5)
- **GIVEN** que la oferta de María aprueba 1.200 para 2026-2
- **WHEN** el administrador financiero programa 1.500 para 2026-2 y guarda
- **THEN** la plataforma muestra "El total programado para 2026-2 (1.500) supera lo aprobado en la oferta (1.200)." y el calendario sigue como estaba

#### Scenario: Un coordinador consulta pero no edita (HU-19.1 FA-9)
- **GIVEN** que Laura coordina "Becas Ingeniería"
- **WHEN** abre los desembolsos de una beca de ese programa
- **THEN** ve el calendario y no se le ofrece definirlo ni editarlo

#### Scenario: Edición simultánea (HU-19.1 Escenario 12)
- **GIVEN** que dos administradores financieros abrieron a la vez el calendario de María
- **WHEN** el segundo guarda después de que el primero ya guardó
- **THEN** la plataforma le muestra el aviso del sistema de que los datos cambiaron y le presenta el calendario vigente antes de que reintente

### Requirement: Motivo cuando el calendario no se puede definir (HU-19.1)

Cuando el sistema no permita definir o editar el calendario, la plataforma MUST mostrar al personal financiero tal cual el motivo que da el sistema y MUST NOT ofrecer guardar.

#### Scenario: Beca todavía Otorgada (HU-19.1 Escenario 3)
- **GIVEN** que la beca de María sigue *Otorgada* porque no ha firmado el compromiso
- **WHEN** el administrador financiero abre sus desembolsos
- **THEN** la plataforma muestra "La beca de este becario aún no está Activa." y no ofrece definir el calendario

#### Scenario: Programa sin monto ni modalidad (HU-19.1 Escenario 10)
- **GIVEN** que "Becas Nuevas" no tiene configurados el monto del periodo ni la modalidad de pago
- **WHEN** el administrador financiero abre los desembolsos de un becario de ese programa
- **THEN** la plataforma muestra "El programa no tiene monto ni modalidad de pago definidos." y no ofrece definir el calendario

### Requirement: Bandeja de desembolsos del personal financiero (HU-19.1, HU-20.1, HU-20.2)

La plataforma SHALL ofrecer al personal financiero una bandeja con los desembolsos de los programas a su alcance, filtrable por mes, programa y estado, con el becario, el programa, la fecha prevista, el monto, el destinatario y el estado de cada uno, distinguiendo el pago registrado pendiente de confirmar. Cada desembolso SHALL ofrecer solo las acciones que admite su estado. La bandeja MUST NOT ofrecerse a quien no tenga función financiera (HU-20.1 FA-7, HU-20.2 FA-7).

#### Scenario: Desembolsos del mes (HU-20.1 flujo paso 1)
- **GIVEN** que en diciembre de 2026 María tiene programados 500 de "Becas Ingeniería" el 15 dic 2026 y Lucía 375 de "Becas Salud" el 10 dic 2026
- **WHEN** el administrador financiero abre la bandeja de diciembre de 2026
- **THEN** ve ambos desembolsos con su becario, programa, fecha, monto, destinatario y estado *Programado*, y la opción de registrar el pago de cada uno

#### Scenario: Una coordinadora no encuentra la bandeja (HU-20.1 FA-7)
- **GIVEN** que Carla es coordinadora de "Becas Salud"
- **WHEN** navega por la plataforma o abre directamente la dirección de la bandeja
- **THEN** la bandeja no aparece en su navegación y, si la abre por dirección directa, el sistema le niega el acceso sin mostrar desembolsos

### Requirement: Becas por periodo para definir su calendario (HU-19.1)

La plataforma SHALL ofrecer al personal financiero la lista de becas de los programas a su alcance con lo aprobado y lo programado de un periodo, para abrir la beca y definir su calendario.

#### Scenario: Beca sin calendario (HU-19.1 flujo paso 1)
- **GIVEN** que Luis es becario activo de "Becas Arte" con 1.800 aprobados para 2026-2 y todavía no tiene desembolsos programados
- **WHEN** el administrador financiero abre la lista de calendarios de 2026-2
- **THEN** ve la beca de Luis con 0 programados de 1.800 aprobados y puede abrirla para definir su calendario

### Requirement: Registro de un pago desde la plataforma (HU-20.1)

La plataforma SHALL permitir al personal financiero registrar el pago de un desembolso programado con su fecha, monto y método, con el destinatario que fija el calendario, y MUST mostrar tal cual los rechazos del sistema.

#### Scenario: Pago directo al becario registrado (HU-20.1 Escenario 1)
- **GIVEN** que Luis tiene programado un desembolso de 300 el 01/10/2026
- **WHEN** el administrador financiero registra en la plataforma la fecha 01/10/2026, el monto 300 y el método "transferencia bancaria"
- **THEN** la plataforma muestra el desembolso registrado, pendiente de confirmar, con Luis como destinatario, y ofrece confirmarlo

#### Scenario: Falta el método (HU-20.1 Escenario 10)
- **GIVEN** que el administrador financiero está registrando un desembolso para Luis
- **WHEN** guarda sin indicar el método
- **THEN** la plataforma muestra "Indica el método del desembolso." y no registra el pago

### Requirement: Confirmación de un pago con código desde la plataforma (HU-20.1)

La plataforma SHALL pedir la confirmación del pago registrado con el código de un solo uso que el sistema envía en ese momento, mostrando el resumen del pago, la opción de reenviar el código y la nota de que la confirmación queda en el registro de decisiones con su usuario, la fecha y la hora. Los rechazos del sistema MUST mostrarse tal cual, y si la operación falla después de aceptar el código, la plataforma MUST pedir un código nuevo.

#### Scenario: Pago a la universidad confirmado (HU-20.1 Escenario 2)
- **GIVEN** que María tiene registrado un pago directo a UCAB y "Becas Ingeniería" tiene presupuesto
- **WHEN** el administrador financiero ingresa el código que recibió y confirma
- **THEN** la plataforma muestra el desembolso pagado, con UCAB como destinataria

#### Scenario: Código reutilizado o vencido (HU-20.1 Escenarios 4 y 12)
- **GIVEN** que el administrador financiero confirma el desembolso de Luis
- **WHEN** ingresa un código ya usado o recibido hace 16 minutos
- **THEN** la plataforma muestra "El código no es válido. No se confirmó el desembolso." y el desembolso sigue pendiente de confirmar

#### Scenario: Tercer intento fallido (HU-20.1 Escenario 13)
- **GIVEN** que el administrador financiero ya erró dos veces el código del desembolso de Luis
- **WHEN** ingresa un tercer código incorrecto
- **THEN** la plataforma muestra el mensaje de bloqueo del sistema y no acepta nuevos códigos para ese desembolso hasta que pase 1 hora

#### Scenario: Confirmación doble (HU-20.1 Escenario 7)
- **GIVEN** que otro administrador ya confirmó el desembolso de Luis
- **WHEN** el administrador financiero confirma el mismo desembolso con un código válido
- **THEN** la plataforma muestra "Este desembolso ya fue confirmado." y presenta el desembolso como pagado una sola vez

### Requirement: Incidencias y resolución de desembolsos desde la plataforma (HU-20.2)

La plataforma SHALL permitir al personal financiero marcar un desembolso pagado como fallido o devuelto, eligiendo uno de los dos, y resolver un desembolso marcado describiendo cómo se resolvió y registrando el nuevo pago, que se confirma con código de un solo uso. La marca MUST presentarse como irreversible antes de guardarla y, una vez guardada, MUST mostrar quién la hizo y cuándo. Los rechazos del sistema MUST mostrarse tal cual.

#### Scenario: Falta indicar el tipo (HU-20.2 Escenario 7)
- **GIVEN** que el administrador financiero abre el desembolso pagado de 300 a Luis del 01/10/2026
- **WHEN** elige "Marcar como fallido o devuelto" y guarda sin indicar si fue fallido o devuelto
- **THEN** la plataforma muestra "Indica si el desembolso fue fallido o devuelto." y no guarda la marca

#### Scenario: Doble marca (HU-20.2 Escenario 4)
- **GIVEN** que otro administrador ya marcó como fallido el desembolso de Luis
- **WHEN** el administrador financiero intenta marcarlo otra vez
- **THEN** la plataforma muestra "Este desembolso ya está marcado como fallido o devuelto." y el detalle conserva el autor y la fecha de la marca original

#### Scenario: Resolución sin descripción (HU-20.2 Escenario 3)
- **GIVEN** que el administrador financiero eligió "Resolver" en un desembolso fallido
- **WHEN** continúa sin describir la resolución
- **THEN** la plataforma muestra "Describe cómo se resolvió el desembolso." y no pide el código

#### Scenario: Resolución confirmada (HU-20.2 Escenario 2)
- **GIVEN** que el desembolso de 300 a Luis está marcado como fallido
- **WHEN** el administrador financiero describe "Se corrigió la cuenta y se transfirió de nuevo", registra el nuevo pago y lo confirma con un código válido
- **THEN** la plataforma muestra el desembolso pagado y, en su detalle, la resolución con su descripción, autor y fecha

#### Scenario: Código inválido en la resolución (HU-20.2 Escenario 9)
- **GIVEN** que el administrador financiero registró los datos de resolución del desembolso fallido de Luis
- **WHEN** ingresa un código que no coincide con el enviado
- **THEN** la plataforma muestra "El código no es válido. No se confirmó el desembolso." y el desembolso sigue fallido y no pagado

### Requirement: Datos de pago del becario en la plataforma (HU-20.3)

La plataforma SHALL mostrar al becario titular sus datos de pago con la cuenta enmascarada y la última actualización con su autor y fecha, y SHALL permitirle registrarlos o modificarlos confirmando con código de un solo uso; cancelar antes de confirmar MUST dejar los datos como estaban. Si el sistema no permite modificarlos, la plataforma MUST mostrar su motivo y MUST NOT ofrecer registrar ni modificar. La plataforma MUST NOT mostrar nunca el número de cuenta completo.

#### Scenario: Primer registro (HU-20.3 Escenario 8)
- **GIVEN** que Luis acaba de ser becario de "Becas Arte" y no tiene datos de pago
- **WHEN** elige "Registrar", ingresa su cuenta terminada en 1234 y el código que recibió
- **THEN** la plataforma muestra la cuenta enmascarada terminada en 1234 y la última actualización con el nombre de Luis y la fecha

#### Scenario: Código incorrecto (HU-20.3 Escenario 2)
- **GIVEN** que Luis tiene la cuenta terminada en 1234 e ingresó una cuenta nueva
- **WHEN** ingresa un código incorrecto
- **THEN** la plataforma muestra "El código no es válido. No se modificaron los datos de pago." y sigue mostrando la cuenta terminada en 1234

#### Scenario: Cancelación (HU-20.3 Escenario 7)
- **GIVEN** que Luis tiene la cuenta terminada en 1234 e ingresó una cuenta nueva
- **WHEN** cancela antes de ingresar el código
- **THEN** la plataforma sigue mostrando la cuenta terminada en 1234

#### Scenario: Beca revocada (HU-20.3 Escenario 4)
- **GIVEN** que la beca de Juan está *Revocada* y Juan tiene datos de pago registrados
- **WHEN** Juan abre sus datos de pago
- **THEN** la plataforma muestra que la beca está revocada y no recibirá más desembolsos, y no ofrece "Modificar"

### Requirement: Consulta de los datos de pago por el personal financiero (HU-20.3)

La plataforma SHALL mostrar al personal financiero autorizado los datos de pago enmascarados de un becario solo cuando pida consultarlos, junto con el historial de consultas, y MUST NOT ofrecerle registrarlos ni modificarlos.

#### Scenario: Finanzas solo consulta, y la consulta queda registrada (HU-20.3 Escenarios 6 y 9)
- **GIVEN** que Luis tiene la cuenta terminada en 5678
- **WHEN** el administrador financiero abre la beca de Luis y pide consultar sus datos de pago
- **THEN** ve la cuenta enmascarada terminada en 5678, no se le ofrece "Registrar" ni "Modificar", y el historial de consultas muestra su nombre y la fecha

### Requirement: Nombre visible de quien actúa sobre desembolsos y datos de pago (HU-20.2, HU-20.3)

Cada registro, confirmación, marca, resolución, modificación o consulta de datos de pago SHALL quedar asociado al nombre de la persona que la hizo, y la plataforma SHALL mostrar ese nombre, no un identificador interno.

#### Scenario: Marca con el nombre del administrador (HU-20.2 Escenario 1)
- **GIVEN** que el administrador financiero Ana Pérez marca como fallido el desembolso de 300 a Luis
- **WHEN** cualquier administrador abre el detalle de ese desembolso
- **THEN** la marca muestra "Ana Pérez" y la fecha en que se hizo

### Requirement: El pago registrado se conserva al editar el calendario (HU-19.1, HU-20.1)

Al editar el calendario de un periodo, el sistema MUST conservar sin cambios el desembolso que tenga un pago registrado pendiente de confirmar, igual que los pagados o con incidencia, y MUST contarlo en el total del periodo que se compara con lo aprobado.

#### Scenario: Edición con un pago pendiente de confirmar (HU-19.1 Escenario 6, HU-20.1 Escenario 1)
- **GIVEN** que María tiene 1.200 aprobados para 2026-2, un desembolso de 600 con un pago registrado pendiente de confirmar y otro de 600 programado
- **WHEN** el administrador financiero reprograma la porción pendiente en dos cuotas de 300
- **THEN** el sistema conserva el desembolso de 600 con su pago registrado, reemplaza el otro por las dos cuotas de 300 y el total del periodo sigue en 1.200
