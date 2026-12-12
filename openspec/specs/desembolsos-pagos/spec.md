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
