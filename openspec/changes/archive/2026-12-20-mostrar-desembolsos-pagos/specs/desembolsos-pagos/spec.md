# Spec Delta — desembolsos-pagos

## ADDED Requirements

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
