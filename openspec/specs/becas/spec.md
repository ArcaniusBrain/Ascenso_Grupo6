# becas Specification

## Purpose

Gestionar la consulta del historial completo de becas en S4 (`RF-18`, `HU-18.1`), permitiendo consultar becas por cédula de persona, programa o periodo académico con clasificación consistente de beca activa (`S6`), confidencialidad socioeconómica y control de acceso por rol.

## Requirements

### Requirement: Consulta del historial completo de becas de una persona por cédula (HU-18.1)

El sistema SHALL permitir consultar el historial completo de becas de una persona mediante su número de cédula, en cualquier estado (incluidas *Concluida*, *Revocada* e *Inactiva*), mostrando programa, periodo, monto fijo del periodo, marca "completo" o "parcial" y estado, señalando como activas únicamente las becas en estado *Otorgada*, *Activa*, *Suspendida* o *Renovada* e informando explícitamente cuando la persona no exista o no tenga becas (HU-18.1).

#### Scenario: Becas en varios programas y periodos, con señal de beca activa
- **GIVEN** que María tuvo una beca *Concluida* en "Becas Arte" 2025-2 y tiene una beca *Suspendida* en "Becas Ingeniería" 2026-2
- **WHEN** el coordinador consulta su historial por cédula
- **THEN** ve ambas becas con programa, periodo, monto del periodo, marca "completo" o "parcial" del programa y estado
- **AND** la beca *Suspendida* aparece señalada como activa y la *Concluida* no

#### Scenario: Persona sin becas
- **GIVEN** que María Gómez es postulante y nunca tuvo una beca
- **WHEN** el coordinador consulta su historial por cédula
- **THEN** el sistema muestra "María Gómez no tiene becas registradas."

#### Scenario: Persona no encontrada
- **GIVEN** que no existe ninguna persona con la identificación V-12345678
- **WHEN** el coordinador la busca por su número de cédula
- **THEN** el sistema muestra "No se encontró a una persona con la identificación V-12345678."

#### Scenario: El historial incluye becas revocadas
- **GIVEN** que Pedro tuvo una beca *Revocada* en "Becas Arte" 2025-2
- **WHEN** el coordinador consulta su historial por cédula
- **THEN** ve esa beca con su programa, periodo, monto del periodo, marca del programa y estado *Revocada*
- **AND** la beca no aparece señalada como activa

#### Scenario: El historial incluye becas inactivas, sin señal de activa
- **GIVEN** que la beca de Luis en "Becas Salud" 2025-2 quedó *Inactiva* porque no se renovó
- **WHEN** el coordinador consulta su historial por cédula
- **THEN** ve esa beca con su programa, periodo, monto del periodo, marca del programa y estado *Inactiva*
- **AND** no aparece señalada como activa porque *Inactiva* no cuenta como beca activa

### Requirement: Consulta del historial de becas por programa o por periodo (HU-18.1)

El sistema SHALL permitir a usuarios autorizados consultar de forma agregada todas las becas registradas de un programa o de un periodo académico, incluidos periodos anteriores, mostrando persona, programa, periodo y estado, e informando explícitamente cuando no existan resultados (HU-18.1).

#### Scenario: Consulta por programa
- **GIVEN** que "Becas Ingeniería" tiene becas de María y de Pedro
- **WHEN** el coordinador consulta el historial por "Becas Ingeniería"
- **THEN** ve las becas de María y de Pedro con su periodo y estado

#### Scenario: Consulta por un periodo anterior
- **GIVEN** que el periodo actual es 2026-2 y en 2026-1 hubo becas en "Becas Ingeniería" y "Becas Arte"
- **WHEN** el coordinador consulta el historial por 2026-1
- **THEN** ve las becas de ambos programas en ese periodo y ninguna de otro periodo

#### Scenario: Periodo sin becas
- **GIVEN** que no hubo becas en 2025-1
- **WHEN** el coordinador consulta el historial por 2025-1
- **THEN** el sistema muestra "No hay becas para el periodo 2025-1."

#### Scenario: Programa sin becas registradas
- **GIVEN** que "Becas Música" no tiene ninguna beca registrada
- **WHEN** el coordinador consulta el historial por "Becas Música"
- **THEN** el sistema muestra "No hay becas en el programa Becas Música."

### Requirement: Confidencialidad de información socioeconómica en el historial de becas (HU-18.1)

El sistema SHALL omitir cualquier dato socioeconómico del postulante o becario, incluyendo el ingreso familiar declarado y la composición familiar, en todas las vistas y respuestas del historial de becas (HU-18.1).

#### Scenario: El historial no expone datos socioeconómicos
- **GIVEN** que el coordinador consulta el historial de becas de María
- **WHEN** el sistema muestra sus becas con programa, periodo, monto del periodo, marca del programa y estado
- **THEN** no se muestra su ingreso familiar declarado ni su composición familiar en esa vista

### Requirement: Control de acceso por función al historial de becas (HU-18.1)

El sistema MUST restringir la consulta del historial de becas según el rol del usuario: los roles Coordinador y Dirección pueden consultar por persona, programa o periodo; un becario solo puede consultar su propio historial por persona; y los roles de becario y postulante tienen denegado el acceso a historiales ajenos y a la búsqueda agregada (HU-18.1).

#### Scenario: Un becario no consulta el historial de otra persona
- **GIVEN** que Luis es becario de "Becas Salud"
- **WHEN** intenta consultar el historial de becas de María
- **THEN** el sistema le niega el acceso y solo le permite ver su propio historial

#### Scenario: Un becario no usa la búsqueda por programa
- **GIVEN** que Luis tiene el rol de becario
- **WHEN** intenta consultar el historial agregado de "Becas Ingeniería" por programa
- **THEN** el sistema le niega el acceso a esa vista

#### Scenario: Un postulante no usa la búsqueda por programa
- **GIVEN** que María tiene el rol de postulante
- **WHEN** intenta consultar el historial agregado de "Becas Ingeniería" por programa
- **THEN** el sistema le niega el acceso a esa vista

#### Scenario: Dirección consulta el historial por persona y por programa
- **GIVEN** que Elena tiene el rol de Dirección y existen becas registradas en "Becas Ingeniería"
- **WHEN** consulta el historial de becas de María por cédula o el historial agregado de "Becas Ingeniería"
- **THEN** el sistema le concede acceso y devuelve las becas correspondientes sin datos socioeconómicos

### Requirement: Suspensión de una beca activa con motivo, acción requerida y fecha de revisión (HU-21.1)

El sistema SHALL permitir que el coordinador del programa suspenda una beca *Activa* indicando el motivo, lo que el becario debe resolver para reanudar y una fecha de revisión o la marca de indefinida. La beca queda *Suspendida* sin cancelarse, y la decisión queda registrada con autor, fecha, motivo y fecha de revisión (HU-21.1).

#### Scenario: Suspensión con fecha de revisión
- **GIVEN** que la beca de Pedro está *Activa*
- **WHEN** el coordinador la suspende con el motivo "Constancia de matrícula pendiente", lo que debe resolver "Entregar la constancia de matrícula" y la fecha de revisión 15/11/2026
- **THEN** la beca queda *Suspendida*, con motivo, fecha de revisión, autor y fecha de la decisión registrados
- **AND** Pedro ve el motivo, lo que debe resolver y la fecha de revisión 15/11/2026 en el detalle de su beca

#### Scenario: Falta la fecha de revisión
- **GIVEN** que el coordinador está suspendiendo la beca *Activa* de Pedro con un motivo
- **WHEN** confirma sin fecha de revisión y sin marcarla como indefinida
- **THEN** la beca sigue *Activa* y el sistema muestra "Indica una fecha de revisión o marca la suspensión como indefinida."

#### Scenario: Falta el motivo de la suspensión
- **GIVEN** que el coordinador está suspendiendo la beca *Activa* de Pedro
- **WHEN** confirma sin escribir el motivo
- **THEN** el sistema no permite confirmar y muestra "Debes indicar el motivo de la suspensión."

### Requirement: Solo una beca activa puede suspenderse (HU-21.1)

El sistema SHALL ofrecer "Suspender" únicamente para becas en estado *Activa*. Una beca ya *Suspendida* no se vuelve a suspender y conserva el motivo y la fecha de revisión originales (HU-21.1).

#### Scenario: Beca que no está activa
- **GIVEN** que la beca de Ana está *Otorgada* y aún no está *Activa*
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Suspender" no está disponible

#### Scenario: Beca ya suspendida
- **GIVEN** que la beca de Pedro ya está *Suspendida* con el motivo "Constancia de matrícula pendiente"
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Suspender" no está disponible y el motivo y la fecha de revisión originales se conservan

### Requirement: Solo el coordinador del programa suspende o reanuda (HU-21.1, HU-21.2)

El sistema SHALL permitir suspender y reanudar una beca únicamente al coordinador responsable del programa de esa beca. A cualquier otro usuario no le ofrece "Suspender" ni "Reanudar" (HU-21.1 FA-7, HU-21.2 FA-4).

#### Scenario: Usuario sin función de coordinación del programa
- **GIVEN** que la beca *Activa* de Pedro pertenece a "Becas Ingeniería"
- **WHEN** un usuario que no coordina "Becas Ingeniería" consulta las acciones de esa beca
- **THEN** las opciones "Suspender" y "Reanudar" no están disponibles

### Requirement: Aviso de suspensión al becario con el motivo (HU-21.1)

Al suspender una beca, el sistema SHALL avisar automáticamente al becario afectado, por correo como canal mínimo. El aviso incluye el motivo, lo que debe resolver y la fecha de revisión, o indica que la suspensión es indefinida y se resolverá de forma manual. Ningún otro becario recibe datos de esa suspensión (HU-21.1).

#### Scenario: Aviso al becario con el motivo
- **GIVEN** que la beca de Pedro está *Activa*
- **WHEN** el coordinador la suspende con el motivo "Constancia de matrícula pendiente" y la fecha de revisión 15/11/2026
- **THEN** Pedro recibe por correo el aviso de que su beca quedó *Suspendida*, con el motivo "Constancia de matrícula pendiente" y la acción que se espera de él

#### Scenario: Suspensión indefinida
- **GIVEN** que la suspensión de la beca de Pedro se marcó como indefinida
- **WHEN** Pedro recibe la notificación
- **THEN** el mensaje indica que no hay fecha de revisión y que la suspensión se resolverá de forma manual

#### Scenario: Solo el becario afectado
- **GIVEN** que se suspendió la beca de Pedro
- **WHEN** Lucía, becaria del mismo programa, revisa su correo y su beca
- **THEN** Lucía no recibe ningún aviso ni ve datos de la suspensión de Pedro

### Requirement: Desembolsos en pausa mientras la beca está suspendida (HU-21.1)

Mientras una beca esté *Suspendida*, el sistema SHALL impedir registrar o confirmar sus desembolsos y mostrar "La beca está suspendida. Sus desembolsos están en pausa.". Una beca nunca queda a la vez *Suspendida* y con un desembolso pagado durante la suspensión (HU-21.1).

#### Scenario: Desembolsos en pausa
- **GIVEN** que la beca de Pedro está *Suspendida* y tiene un desembolso programado para el 30/10/2026
- **WHEN** el administrador financiero intenta registrar ese desembolso
- **THEN** el sistema no lo permite y muestra "La beca está suspendida. Sus desembolsos están en pausa."

#### Scenario: Suspensión simultánea con la confirmación de un desembolso
- **GIVEN** que el administrador financiero está confirmando con un código válido un desembolso de la beca *Activa* de Pedro
- **WHEN** el coordinador registra la suspensión de esa misma beca antes de que la confirmación se complete
- **THEN** el desembolso no se confirma y el administrador ve "La beca está suspendida. Sus desembolsos están en pausa."
- **AND** la beca no queda a la vez *Suspendida* y con ese desembolso pagado

### Requirement: Reanudación justificada de una beca suspendida (HU-21.2)

El sistema SHALL permitir que el coordinador del programa reanude una beca *Suspendida* escribiendo una justificación. La beca vuelve a *Activa*, la decisión queda registrada con autor, fecha y justificación sin sobrescribir la suspensión previa, y sus desembolsos dejan de estar en pausa, incluidos los que vencieron durante la suspensión (HU-21.2).

#### Scenario: Reanudación con justificación
- **GIVEN** que la beca de Pedro está *Suspendida* por "Constancia de matrícula pendiente"
- **WHEN** el coordinador la reanuda con la justificación "Constancia entregada el 10/11/2026"
- **THEN** la beca queda *Activa*, la decisión queda registrada con autor, fecha y justificación, y su siguiente desembolso programado puede registrarse

#### Scenario: Sin justificación
- **GIVEN** que la beca de Pedro está *Suspendida*
- **WHEN** el coordinador confirma "Reanudar" sin justificación
- **THEN** la beca sigue *Suspendida* y el sistema muestra "Debes justificar la reanudación."

#### Scenario: Desembolso vencido durante la suspensión
- **GIVEN** que la beca de Pedro estuvo *Suspendida* desde el 01/10/2026 y tenía un desembolso de 300 programado para el 30/10/2026, que no se pudo registrar
- **WHEN** el coordinador la reanuda el 10/11/2026 con una justificación
- **THEN** ese desembolso del 30/10/2026 deja de estar en pausa y el administrador financiero puede registrarlo y confirmarlo

### Requirement: Becas que no pueden reanudarse (HU-21.2)

El sistema SHALL no ofrecer "Reanudar" cuando la beca está *Suspendida* con el motivo "Pausa", y en ese caso SHALL remitir a la reactivación tras pausa. Tampoco lo ofrece cuando la beca está *Revocada* o *Concluida*, que son estados finales y no se reactivan (HU-21.2).

#### Scenario: Beca en pausa
- **GIVEN** que la beca de Lucía está *Suspendida* con el motivo "Pausa"
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Reanudar" no está disponible y el sistema indica que debe usarse la reactivación tras pausa

#### Scenario: Beca revocada
- **GIVEN** que la beca de Juan está *Revocada*
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Reanudar" no está disponible

#### Scenario: Beca concluida
- **GIVEN** que la beca de Ana está *Concluida*
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Reanudar" no está disponible y el sistema indica que una beca concluida no se reactiva

### Requirement: Una sola reanudación ante confirmaciones simultáneas (HU-21.2)

Cuando dos coordinadores reanudan la misma beca casi al mismo tiempo, el sistema SHALL aplicar y registrar una sola reanudación e informar al segundo coordinador que la beca ya no está *Suspendida* (HU-21.2).

#### Scenario: Reanudación simultánea por dos coordinadores
- **GIVEN** que la beca de Pedro está *Suspendida* y dos coordinadores del mismo programa abren la opción "Reanudar" casi al mismo tiempo
- **WHEN** ambos confirman la reanudación con una justificación
- **THEN** la beca queda *Activa* con una sola reanudación registrada y el segundo coordinador ve que la beca ya no está *Suspendida*

### Requirement: Aviso al coordinador al llegar la fecha de revisión (HU-21.3)

Al comenzar el día de la fecha de revisión de una suspensión en UTC-4, si la beca sigue *Suspendida*, el sistema SHALL avisar una sola vez al coordinador responsable del programa de esa beca. El aviso incluye el becario, el motivo, la fecha de revisión y la indicación de revisar el caso, y no cambia el estado de la beca (HU-21.3).

#### Scenario: Aviso al llegar la fecha de revisión
- **GIVEN** que la beca de Pedro está *Suspendida* con el motivo "Constancia de matrícula pendiente" y fecha de revisión 15/11/2026
- **WHEN** llega el 15/11/2026 y la beca sigue *Suspendida*
- **THEN** el coordinador responsable del programa recibe un aviso con el becario, el motivo y la fecha de revisión, y la indicación de revisar el caso

#### Scenario: El aviso no cambia el estado de la beca
- **GIVEN** que el coordinador recibió el aviso de la fecha de revisión de la beca de Pedro
- **WHEN** no registra ninguna decisión
- **THEN** la beca sigue *Suspendida*, con sus desembolsos en pausa, y no se registra ningún cambio de estado

#### Scenario: El día de la fecha de revisión se cuenta en UTC-4
- **GIVEN** que la beca de Pedro está *Suspendida* con fecha de revisión 15/11/2026
- **WHEN** son las 23:00 del 14/11/2026 en UTC-4
- **THEN** el coordinador todavía no ha recibido el aviso, y lo recibe dentro del día 15/11/2026 en UTC-4

#### Scenario: El aviso llega solo al coordinador del programa
- **GIVEN** que la beca *Suspendida* de Pedro pertenece a "Becas Arte" y llegó su fecha de revisión
- **WHEN** se envía el aviso
- **THEN** lo recibe el coordinador responsable de "Becas Arte" y no los coordinadores de otros programas

### Requirement: Sin aviso de revisión para suspensiones indefinidas o ya resueltas (HU-21.3)

El sistema SHALL no enviar el aviso de fecha de revisión cuando la suspensión es indefinida o cuando la beca ya salió de *Suspendida* antes de esa fecha (HU-21.3).

#### Scenario: Suspensión indefinida sin aviso
- **GIVEN** que la suspensión de la beca de Lucía se marcó como indefinida, sin fecha de revisión
- **WHEN** pasan los meses sin que se resuelva
- **THEN** el sistema no envía ningún aviso de fecha de revisión por esa beca

#### Scenario: Beca reanudada antes de la fecha de revisión
- **GIVEN** que la beca de Pedro tenía fecha de revisión 15/11/2026 y el coordinador la reanudó el 10/11/2026
- **WHEN** llega el 15/11/2026
- **THEN** el sistema no envía el aviso, porque la beca ya no está *Suspendida*

### Requirement: Revocación de una beca con motivo y código de un solo uso (HU-22.1)

El sistema SHALL permitir que el coordinador del programa revoque de forma definitiva una beca *Suspendida* o *Inactiva*, o una beca *Activa* por incumplimiento grave, documentando el motivo y confirmando con un código de un solo uso válido. La decisión queda registrada con autor, fecha y motivo (HU-22.1).

#### Scenario: Revocación de una beca suspendida
- **GIVEN** que la beca de Juan está *Suspendida*
- **WHEN** el coordinador la revoca con el motivo "Retiro de la universidad" e ingresa el código de un solo uso recibido
- **THEN** la beca queda *Revocada* y la decisión queda registrada con autor, fecha y motivo

#### Scenario: Revocación directa por incumplimiento grave
- **GIVEN** que la beca de Juan está *Activa*
- **WHEN** el coordinador la revoca con el motivo "Incumplimiento grave de las condiciones de la beca", indica que se debe a un incumplimiento grave e ingresa un código de un solo uso válido
- **THEN** la beca pasa de *Activa* a *Revocada* sin pasar por *Suspendida*

#### Scenario: Revocación directa por incumplir las condiciones de permanencia
- **GIVEN** que la beca *Activa* de Juan no cumple las condiciones de permanencia de su programa, según la evaluación del seguimiento académico
- **WHEN** el coordinador la revoca indicando ese incumplimiento de permanencia como incumplimiento grave e ingresa un código de un solo uso válido
- **THEN** la beca pasa de *Activa* a *Revocada* sin pasar por *Suspendida*, con el motivo documentado

#### Scenario: Revocación de una beca inactiva
- **GIVEN** que la beca de Rosa en "Becas Arte" quedó *Inactiva* porque no se renovó para 2027-1
- **WHEN** el coordinador la revoca con el motivo "La becaria no continuará en el programa" e ingresa un código de un solo uso válido
- **THEN** la beca pasa de *Inactiva* a *Revocada* y la decisión queda registrada con autor, fecha y motivo

### Requirement: Validaciones previas al envío del código de revocación (HU-22.1)

El sistema SHALL validar el motivo y el estado de la beca antes de que se envíe el código de un solo uso. Sin motivo muestra "Debes documentar el motivo de la revocación.". Si la beca está *Activa* sin incumplimiento grave muestra "Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero.". En ambos casos no se envía el código y la beca no cambia (HU-22.1).

#### Scenario: Falta el motivo de la revocación
- **GIVEN** que el coordinador está revocando la beca *Suspendida* de Juan
- **WHEN** intenta confirmar sin documentar el motivo
- **THEN** el sistema no envía el código y muestra "Debes documentar el motivo de la revocación."

#### Scenario: Beca activa sin incumplimiento grave
- **GIVEN** que la beca de Juan está *Activa*
- **WHEN** el coordinador intenta revocarla con el motivo "Retiro de la universidad" sin indicar que se debe a un incumplimiento grave
- **THEN** el sistema no envía el código, la beca sigue *Activa* y muestra "Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero."

### Requirement: Código de un solo uso inválido o bloqueado (HU-22.1)

Si el código de un solo uso es incorrecto, ya se usó o expiró, el sistema SHALL dejar la beca sin cambios y mostrar "El código no es válido. Solicita uno nuevo.". Tras el tercer intento fallido, el sistema SHALL bloquear la revocación y no aceptar nuevos códigos hasta que pase 1 hora (HU-22.1).

#### Scenario: Código inválido
- **GIVEN** que el coordinador está revocando la beca *Suspendida* de Juan
- **WHEN** ingresa un código de un solo uso que no coincide con el enviado
- **THEN** la beca sigue *Suspendida* y el sistema muestra "El código no es válido. Solicita uno nuevo."

#### Scenario: Tercer intento fallido
- **GIVEN** que el coordinador ya ingresó dos códigos de un solo uso incorrectos al revocar la beca *Suspendida* de Juan
- **WHEN** ingresa un tercer código de un solo uso incorrecto
- **THEN** el sistema bloquea la revocación y no acepta nuevos códigos hasta que pase 1 hora, y la beca sigue *Suspendida*

### Requirement: Estados que no admiten la revocación (HU-22.1)

El sistema SHALL no ofrecer "Revocar" cuando la beca está *Otorgada*, *Renovada*, *Revocada* o *Concluida*. Una beca ya revocada conserva el motivo, el autor y la fecha de la revocación original (HU-22.1).

#### Scenario: Beca ya revocada
- **GIVEN** que la beca de Juan ya está *Revocada*
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Revocar" no está disponible y el motivo, el autor y la fecha de la revocación original se conservan

#### Scenario: Beca en un estado que no admite revocación
- **GIVEN** que la beca de Ana está *Otorgada* y aún no está *Activa*
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Revocar" no está disponible

#### Scenario: Beca concluida no se revoca
- **GIVEN** que la beca de Ana está *Concluida*
- **WHEN** el coordinador consulta sus acciones
- **THEN** la opción "Revocar" no está disponible y no se registra ninguna decisión de revocación para esa beca

### Requirement: Solo el coordinador del programa revoca (HU-22.1)

El sistema SHALL permitir revocar una beca únicamente al coordinador responsable del programa de esa beca; a cualquier otro usuario no le ofrece "Revocar" (HU-22.1 FA-6).

#### Scenario: Usuario sin función de coordinación del programa
- **GIVEN** que la beca *Suspendida* de Juan pertenece a "Becas Ingeniería"
- **WHEN** un usuario que no coordina "Becas Ingeniería" intenta revocarla
- **THEN** el sistema no lo permite y la beca sigue *Suspendida*

### Requirement: Revocación y desembolso confirmado casi al mismo tiempo (HU-22.1)

Cuando un desembolso se confirma inmediatamente antes de la revocación, el sistema SHALL registrar la revocación y mantener el desembolso confirmado como pagado, sin reclamarlo. Ambos eventos quedan en el historial con el orden real en que ocurrieron, y ninguna de las dos operaciones se aplica sobre un estado de la beca que ya cambió (HU-22.1).

#### Scenario: Desembolso confirmado inmediatamente antes de la revocación
- **GIVEN** que el administrador financiero confirmó con un código de un solo uso válido un desembolso de la beca *Activa* de Luis
- **WHEN** el coordinador revoca esa misma beca justo después de que la confirmación quedó registrada
- **THEN** la revocación se registra, el desembolso confirmado permanece como pagado y no se reclama automáticamente, y ambos eventos quedan en el historial con el orden real en que ocurrieron

### Requirement: Monto no desembolsado que libera la revocación (HU-22.2)

Al revocar, el sistema SHALL informar al presupuesto del programa la parte aún no desembolsada de lo aprobado en la beca, sin reclamar lo ya desembolsado, para que el programa recupere ese monto y un cupo. Una beca sin desembolsos libera todo lo aprobado (HU-22.2).

#### Scenario: Liberación de lo no desembolsado
- **GIVEN** que la beca de Juan tiene 3.000 aprobados en su oferta para el periodo en curso, de los cuales se desembolsaron 1.000, y el programa tiene 5.000 disponibles y 0 cupos libres
- **WHEN** se revoca la beca
- **THEN** el programa muestra 7.000 disponibles y 1 cupo libre

#### Scenario: Lo desembolsado no se reclama
- **GIVEN** que la beca revocada de Juan tuvo 1.000 desembolsados
- **WHEN** el administrador financiero consulta los movimientos de la beca
- **THEN** los 1.000 siguen registrados como desembolsados y no se genera ningún cobro al becario

#### Scenario: Revocaciones simultáneas en el mismo programa
- **GIVEN** que "Becas Ingeniería" tiene 10.000 disponibles y dos becas *Activas* con 2.000 aprobados cada una, sin desembolsos
- **WHEN** se revocan ambas becas casi al mismo tiempo
- **THEN** el programa termina con exactamente 14.000 disponibles y 2 cupos liberados, sin perder ni duplicar ninguna de las dos liberaciones

### Requirement: Una beca revocada no recibe más desembolsos (HU-22.2)

Después de la revocación, el sistema SHALL impedir registrar o confirmar desembolsos de esa beca, y sus desembolsos programados dejan de figurar como pendientes (HU-22.2).

#### Scenario: Sin más desembolsos
- **GIVEN** que la beca de Juan fue revocada y tenía un desembolso programado para el 30/11/2026
- **WHEN** el administrador financiero consulta el calendario del programa
- **THEN** ese desembolso ya no aparece como pendiente

### Requirement: Firma electrónica del compromiso del becario y activación de la beca (HU-17.2)

El sistema SHALL permitir al becario titular firmar electrónicamente en la plataforma el compromiso exigido por su programa únicamente cuando su beca se encuentre en estado *Otorgada*, pasando la beca a estado *Activa* sin exigir código de un solo uso ni duplicar una firma ya registrada (`S7`, `S10`) (HU-17.2).

#### Scenario: Firma del compromiso activa la beca
- **GIVEN** que María es becaria de "Becas Ingeniería", programa que exige compromiso, y su beca está en estado *Otorgada*
- **WHEN** lee las condiciones del compromiso y elige "Acepto y firmo"
- **THEN** el compromiso queda registrado con la identidad de María y la fecha, deja de figurar como pendiente y su beca pasa de *Otorgada* a *Activa* (HU-17.2)

#### Scenario: Programa sin compromiso no requiere paso de firma
- **GIVEN** que Luis es becario de "Becas Salud", programa que no exige compromiso
- **WHEN** se evalúa si la beca tiene un compromiso pendiente para habilitar sus desembolsos
- **THEN** el sistema indica que el programa no exige compromiso y no impone ningún paso de firma pendiente (HU-17.2)

#### Scenario: Doble firma no duplica el registro ni repite la activación
- **GIVEN** que María ya firmó el compromiso de "Becas Ingeniería" y su beca quedó en estado *Activa*
- **WHEN** intenta firmar nuevamente el mismo compromiso
- **THEN** el sistema MUST NOT registrar una segunda firma ni repetir la transición de estado e informa que el compromiso ya está firmado (HU-17.2)

#### Scenario: No se puede firmar si la beca ya no está Otorgada
- **GIVEN** que la beca de María en "Becas Ingeniería" salió de estado *Otorgada* antes de firmar el compromiso (por ejemplo, quedó *Revocada*)
- **WHEN** intenta firmar el compromiso pendiente
- **THEN** el sistema no permite la firma e informa el estado actual de la beca (HU-17.2)

### Requirement: Consulta del estado y condiciones del compromiso pendiente o firmado (HU-17.2)

El sistema SHALL permitir al becario titular y al coordinador responsable del programa consultar si la beca exige compromiso, su estado (*Pendiente*, *Firmado* o no exigido) y sus condiciones, manteniendo la beca en *Otorgada* sin habilitar desembolsos mientras falte la firma (HU-17.2).

#### Scenario: Compromiso pendiente mientras no se firma
- **GIVEN** que María es becaria de "Becas Ingeniería", que exige compromiso, y aún no lo ha firmado
- **WHEN** consulta el estado de su beca y su compromiso
- **THEN** ve el compromiso como pendiente de firma junto con sus condiciones, su beca permanece en estado *Otorgada* y los desembolsos no quedan habilitados (HU-17.2)

#### Scenario: Consulta del compromiso firmado por titular y coordinador del programa
- **GIVEN** que María firmó el compromiso de "Becas Ingeniería" el `20/10/2026`
- **WHEN** María o el coordinador responsable de "Becas Ingeniería" consultan el compromiso de la beca
- **THEN** ven la firma registrada con el identificador de María, la fecha `20/10/2026`, el estado firmado y las condiciones aceptadas, mientras que un usuario ajeno recibe denegación de acceso (HU-17.2)

### Requirement: Titularidad exclusiva del becario para firmar su compromiso (HU-17.2)

Únicamente el propio becario titular de la beca SHALL poder firmar su compromiso pendiente; ni otro becario ni el coordinador responsable del programa pueden ejecutar la firma en su nombre (`RF-37`) (HU-17.2).

#### Scenario: Otro becario no puede firmar un compromiso ajeno
- **GIVEN** que el compromiso pendiente pertenece a María en "Becas Ingeniería"
- **WHEN** Luis intenta firmarlo desde su propia cuenta
- **THEN** el sistema le niega el acceso y la beca de María conserva el compromiso pendiente en estado *Otorgada* (HU-17.2)

#### Scenario: El coordinador no puede firmar en nombre del becario
- **GIVEN** que el compromiso pendiente de "Becas Ingeniería" pertenece a María
- **WHEN** el coordinador del programa intenta firmarlo en nombre de María
- **THEN** el sistema le niega el acceso porque solo la persona titular puede firmar su propio compromiso (HU-17.2)

### Requirement: Trazabilidad inmutable de la firma del compromiso (HU-17.2)

Toda firma de compromiso de becario SHALL asentarse en la misma transacción de manera permanente e inmutable con el actor titular, la fecha y hora de firma y las condiciones firmadas, sin edición ni eliminación posterior (`RF-35`) (HU-17.2).

#### Scenario: La firma queda registrada de forma permanente sin edición retroactiva
- **GIVEN** que María firmó el compromiso de "Becas Ingeniería" el `20/10/2026`
- **WHEN** se consulta el registro de decisiones de la beca
- **THEN** figura la firma registrada con la identidad de María, la fecha `20/10/2026` y las condiciones del compromiso, sin posibilidad de editarse ni eliminarse después (HU-17.2)

### Requirement: Aplicación de la consecuencia por incumplimiento de permanencia (HU-25.2)

Ante una evaluación de permanencia con resultado "No cumple", el coordinador del programa SHALL poder aplicar una de las consecuencias que contempla la política vigente del programa (llamado de atención, suspensión o revocación) junto con el siguiente paso para el becario. La consecuencia MUST quedar registrada en la beca con autor, fecha y motivo (HU-25.2, RF-35).

#### Scenario: Llamado de atención
- **GIVEN** que la política de "Becas Ingeniería" contempla "Llamado de atención" y Pedro no cumplió "Entrega del reporte académico"
- **WHEN** el coordinador aplica el llamado de atención con el siguiente paso "Entregar el reporte a tiempo el próximo periodo"
- **THEN** el llamado de atención queda registrado en la beca, que sigue *Activa*

#### Scenario: Suspensión
- **GIVEN** que la política de "Becas Ingeniería" contempla "Suspensión" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador aplica la suspensión con el siguiente paso "Presentar plan de recuperación académica" y fecha de revisión 15/03/2027
- **THEN** la beca queda *Suspendida* con ese motivo y la decisión queda registrada

### Requirement: El siguiente paso es obligatorio (HU-25.2)

El sistema MUST NOT aplicar una consecuencia sin el siguiente paso para el becario y SHALL mostrar "Indica el siguiente paso para el becario." (HU-25.2).

#### Scenario: Falta el siguiente paso
- **GIVEN** que el coordinador está aplicando la consecuencia a Lucía
- **WHEN** confirma sin escribir el siguiente paso
- **THEN** el sistema no aplica la consecuencia y muestra "Indica el siguiente paso para el becario."

### Requirement: Solo se ofrecen las consecuencias de la política vigente (HU-25.2)

El sistema SHALL ofrecer y aceptar únicamente las consecuencias que contempla la política vigente del programa al momento de aplicarlas, incluso si la política contemplaba otras cuando se registró la evaluación (HU-25.2).

#### Scenario: Consecuencia retirada de la política antes de aplicarla
- **GIVEN** que la evaluación "No cumple" de Lucía quedó pendiente de aplicar consecuencia y la política de "Becas Ingeniería" contemplaba "Revocación"
- **WHEN** el coordinador quita "Revocación" de la política antes de resolver el caso de Lucía
- **THEN** el sistema ya no ofrece "Revocación" como consecuencia disponible para el caso de Lucía

### Requirement: Revocación directa por incumplimiento de permanencia (HU-25.2)

El incumplimiento de una condición de permanencia SHALL contar como incumplimiento grave: si la política del programa contempla la revocación, el coordinador MUST poder revocar directamente una beca *Activa* sin suspenderla antes, con motivo documentado y un código de verificación de un solo uso válido (HU-25.2, HU-22.1, R19).

#### Scenario: Revocación directa de una beca *Activa* por incumplimiento de permanencia
- **GIVEN** que la política de "Becas Ingeniería" contempla "Revocación" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador aplica la revocación con el motivo documentado y un código de un solo uso válido, sin suspender antes la beca
- **THEN** la beca queda *Revocada* y la decisión queda registrada, porque el incumplimiento de una condición de permanencia es incumplimiento grave

### Requirement: La revocación por incumplimiento exige un código de un solo uso válido (HU-25.2)

Hasta que el código de verificación de un solo uso se valide, la beca MUST NOT cambiar de estado. El código vence a los 15 minutos de enviado y sigue las reglas y mensajes de HU-22.1 (HU-25.2).

#### Scenario: Revocación con código de un solo uso incorrecto
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Suspendida* de Lucía
- **WHEN** ingresa un código de verificación de un solo uso incorrecto
- **THEN** la beca sigue *Suspendida* y el sistema muestra "El código no es válido. Solicita uno nuevo." (mensaje definido en HU-22.1)

#### Scenario: Revocación con código de un solo uso vencido
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Activa* de Lucía y el código de un solo uso se le envió hace 20 minutos
- **WHEN** ingresa ese código
- **THEN** la beca sigue *Activa* y la revocación no se aplica, porque el código vence a los 15 minutos de enviado

### Requirement: La consecuencia respeta las transiciones vigentes de la beca (HU-25.2)

Si el estado de la beca cambió y la transición que requiere la consecuencia ya no es válida según HU-21.1 y HU-22.1, el sistema MUST NOT aplicarla y SHALL conservar el estado vigente (HU-25.2).

#### Scenario: Transición ya no válida al aplicar la consecuencia
- **GIVEN** que la evaluación "No cumple" de Lucía está pendiente de aplicar la consecuencia de suspensión y, mientras el coordinador decide, la beca de Lucía queda *Revocada* por otro motivo
- **WHEN** el coordinador intenta aplicar la suspensión
- **THEN** el sistema no la aplica y la beca conserva el estado *Revocada*, porque la transición a *Suspendida* solo parte de *Activa*

### Requirement: Línea de tiempo completa de una beca en orden cronológico (HU-28.1)
El sistema SHALL mostrar, para una beca, todos sus eventos registrados en orden cronológico: el otorgamiento, los desembolsos, los reportes académicos, las renovaciones, las suspensiones y cualquier otro cambio de estatus o registro relevante sobre ella. La línea de tiempo SHALL consultarse por beca y no por persona, porque una persona puede tener más de una beca a la vez (C2).

#### Scenario: Línea de tiempo con varios eventos
- **GIVEN** la beca de Pedro tiene otorgamiento, tres desembolsos, un reporte académico, una suspensión y una renovación
- **WHEN** el coordinador abre su línea de tiempo
- **THEN** ve los siete eventos en orden cronológico, cada uno con fecha, tipo y detalle

#### Scenario: Beca recién otorgada
- **GIVEN** la beca de Ana se otorgó hoy y no tiene más eventos
- **WHEN** el coordinador abre su línea de tiempo
- **THEN** ve solo el evento de otorgamiento

### Requirement: Fecha, tipo y detalle de cada evento de la línea de tiempo (HU-28.1)
Cada evento de la línea de tiempo SHALL indicar su fecha, su tipo y su detalle; por ejemplo, el monto del desembolso, el periodo del reporte, el motivo de la suspensión o el motivo del paso a *Inactiva*. Quien puede ver la línea de tiempo SHALL poder abrir cualquiera de sus eventos para ver su detalle.

#### Scenario: Detalle de un evento de desembolso
- **GIVEN** la línea de tiempo de la beca de Pedro muestra un desembolso
- **WHEN** el coordinador abre ese evento
- **THEN** ve su fecha, su tipo y su detalle completo, incluido el monto del desembolso

#### Scenario: Detalle de un evento de reporte académico
- **GIVEN** la línea de tiempo de la beca de Pedro muestra un reporte académico
- **WHEN** el coordinador abre ese evento
- **THEN** ve su fecha, su tipo y el periodo del reporte

### Requirement: Paso a Inactiva visible con su fecha y su motivo (HU-28.1)
La línea de tiempo SHALL mostrar el paso de la beca a *Inactiva* con su fecha y su motivo (beca no renovada o pausa vencida sin reactivar), además de los eventos anteriores de la beca, porque es un cambio de estatus que debe quedar justificado y registrado (HU-26.2, HU-27.2).

#### Scenario: Beca que quedó Inactiva
- **GIVEN** la beca de Ana quedó *Inactiva* al no renovarse para 2027-1 (HU-26.2)
- **WHEN** el coordinador abre su línea de tiempo
- **THEN** ve el evento del paso a *Inactiva* con su fecha y su motivo, además de los eventos anteriores de la beca

### Requirement: Eventos de la línea de tiempo de solo lectura (HU-28.1)
Los eventos de la línea de tiempo SHALL ser de solo lectura: no existe ninguna opción para editarlos ni eliminarlos, para ningún usuario (HU-35.1).

#### Scenario: Eventos no editables
- **GIVEN** el coordinador ve la suspensión en la línea de tiempo de Pedro
- **WHEN** busca modificarla o eliminarla desde la línea de tiempo
- **THEN** no existe ninguna opción para editar o eliminar el evento

#### Scenario: Intento de modificar un evento por otra vía
- **GIVEN** la línea de tiempo de la beca de Pedro tiene un evento de suspensión
- **WHEN** cualquier usuario intenta modificarlo o eliminarlo
- **THEN** el sistema rechaza la operación
- **AND** el evento queda igual en la línea de tiempo

### Requirement: El becario ve la línea de tiempo de su propia beca (HU-28.1)
El becario SHALL poder ver la línea de tiempo de cada una de sus becas, con los mismos eventos que ve el coordinador del programa, en orden cronológico y con su fecha, su tipo y su detalle.

#### Scenario: Línea de tiempo propia
- **GIVEN** la beca de Pedro tiene otorgamiento, dos desembolsos y una suspensión
- **WHEN** Pedro abre su línea de tiempo
- **THEN** ve los cuatro eventos en orden cronológico, con fecha, tipo y detalle

#### Scenario: Mismos eventos que el coordinador
- **GIVEN** el coordinador ve cinco eventos en la línea de tiempo de la beca de Pedro
- **WHEN** Pedro abre la línea de tiempo de esa beca
- **THEN** ve los mismos cinco eventos, cada uno con su fecha y su tipo

### Requirement: El becario no ve la línea de tiempo de becas ajenas (HU-28.1)
El sistema MUST NOT mostrar al becario la línea de tiempo de una beca que no es suya, aunque ambos becarios pertenezcan al mismo programa. La restricción SHALL aplicarse sobre los datos consultados, no solo en la pantalla.

#### Scenario: Beca de otra persona
- **GIVEN** Pedro y Lucía son becarios del mismo programa
- **WHEN** Pedro intenta abrir la línea de tiempo de la beca de Lucía
- **THEN** el sistema no se la muestra

### Requirement: Elección de la beca cuando el becario tiene varias (HU-28.1)
Si el becario tiene más de una beca, el sistema SHALL pedirle que elija primero cuál quiere consultar, mostrándole solo sus propias becas (HU-18.1).

#### Scenario: Becario con más de una beca
- **GIVEN** Pedro tiene una beca en "Becas Ingeniería" y otra en "Becas Salud"
- **WHEN** Pedro elige "Línea de tiempo"
- **THEN** el sistema le pide elegir primero cuál de sus dos becas quiere consultar

### Requirement: El coordinador solo consulta becas de sus programas (HU-28.1)
El coordinador SHALL ver solo la línea de tiempo de las becas de los programas de los que es responsable. Las becas de otros programas MUST NOT aparecer entre las que puede consultar, y su línea de tiempo MUST NOT mostrarse. La restricción SHALL aplicarse sobre los datos consultados, no solo en la pantalla.

#### Scenario: Coordinador de un programa ajeno
- **GIVEN** Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la línea de tiempo de la beca de Pedro en "Becas Ingeniería"
- **THEN** el sistema no le muestra la línea de tiempo y esa beca no aparece entre las que puede consultar

### Requirement: Solicitud de pausa con motivo y duración (HU-27.1)

El sistema SHALL permitir que el becario solicite una pausa de su beca *Activa* indicando el motivo (licencia médica o retiro temporal autorizado por su universidad), la duración en meses y una explicación. La solicitud queda pendiente, se envía al coordinador del programa y la beca sigue *Activa* hasta que se apruebe (HU-27.1).

#### Scenario: Solicitud válida
- **GIVEN** que la beca de Pedro está *Activa* y la duración máxima de pausa de su programa es 4 meses
- **WHEN** solicita una pausa de 3 meses por licencia médica
- **THEN** la solicitud queda pendiente y la beca sigue *Activa* hasta que se apruebe

#### Scenario: Motivo no seleccionado
- **GIVEN** que Pedro está llenando la solicitud de pausa
- **WHEN** la envía sin seleccionar un motivo
- **THEN** el sistema no la registra y muestra "Selecciona el motivo de la pausa."

### Requirement: La duración solicitada no supera la máxima del programa (HU-27.1)

El sistema SHALL rechazar una solicitud de pausa cuya duración supere la duración máxima de pausa configurada en el programa de la beca, y SHALL aceptarla cuando es igual a esa máxima. El mensaje indica la máxima del programa en meses (HU-27.1, HU-11.2).

#### Scenario: Supera la duración máxima
- **GIVEN** que la duración máxima de pausa del programa es 4 meses
- **WHEN** Pedro solicita una pausa de 6 meses
- **THEN** el sistema no registra la solicitud y muestra "La pausa no puede superar la duración máxima del programa (4 meses)."

#### Scenario: Duración exactamente igual a la máxima
- **GIVEN** que la duración máxima de pausa del programa es 4 meses y la beca de Pedro está *Activa*
- **WHEN** Pedro solicita una pausa de exactamente 4 meses
- **THEN** la solicitud queda pendiente, porque la duración no supera la máxima del programa

### Requirement: Solo una beca activa admite una solicitud de pausa (HU-27.1)

El sistema SHALL rechazar la solicitud de pausa de una beca que no está *Activa*, incluida una beca que ya está *Suspendida* con el motivo "Pausa", y mostrar "Solo puedes pedir una pausa con una beca activa." (HU-27.1, S5).

#### Scenario: Beca no activa
- **GIVEN** que la beca de Lucía está *Suspendida*
- **WHEN** Lucía intenta solicitar una pausa
- **THEN** el sistema no registra la solicitud y muestra "Solo puedes pedir una pausa con una beca activa."

#### Scenario: Pausa sobre una beca ya en pausa
- **GIVEN** que la beca de Pedro está *Suspendida* con el motivo "Pausa"
- **WHEN** Pedro intenta solicitar una nueva pausa
- **THEN** el sistema no registra la solicitud y muestra "Solo puedes pedir una pausa con una beca activa."

### Requirement: Aprobación de la pausa (HU-27.1)

El sistema SHALL permitir que el coordinador del programa apruebe una solicitud de pausa pendiente con una justificación. La beca pasa de *Activa* a *Suspendida* con el motivo "Pausa" y la duración aprobada, sus desembolsos programados se detienen y la decisión queda registrada con autor, fecha y justificación (HU-27.1, S5).

#### Scenario: Pausa aprobada
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente de 3 meses por licencia médica
- **WHEN** el coordinador la aprueba con la justificación "Constancia médica recibida"
- **THEN** la beca queda *Suspendida* con el motivo "Pausa" y la decisión queda registrada

### Requirement: Rechazo de la pausa (HU-27.1)

El sistema SHALL permitir que el coordinador del programa rechace una solicitud de pausa pendiente con una justificación. La beca sigue *Activa*, sus desembolsos continúan y el rechazo queda registrado con autor, fecha y justificación (HU-27.1 FA-3).

#### Scenario: Pausa rechazada
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente
- **WHEN** el coordinador la rechaza con la justificación "No presenta autorización de la universidad"
- **THEN** la beca sigue *Activa* y el rechazo queda registrado

### Requirement: La decisión sobre la pausa exige justificación (HU-27.1)

El sistema SHALL no registrar la aprobación ni el rechazo de una solicitud de pausa sin justificación, mantener la beca en su estado y mostrar "Justifica la decisión sobre la pausa." (HU-27.1 FA-4).

#### Scenario: Decisión sin justificación
- **GIVEN** que el coordinador está resolviendo la solicitud de pausa pendiente de Pedro
- **WHEN** confirma la aprobación sin escribir una justificación
- **THEN** el sistema no registra la decisión, la beca sigue *Activa* y muestra "Justifica la decisión sobre la pausa."

### Requirement: La pausa solo se aplica sobre una beca que sigue activa (HU-27.1)

Si la beca dejó de estar *Activa* mientras la solicitud de pausa estaba pendiente, el sistema SHALL no aplicar la pausa al aprobarla y la beca SHALL conservar su estado vigente, porque la transición a *Suspendida* solo parte de *Activa* (HU-27.1 FA-6).

#### Scenario: La beca deja de estar activa mientras la solicitud está pendiente
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente y, antes de que el coordinador decida, su beca queda *Suspendida* por otro motivo
- **WHEN** el coordinador intenta aprobar la pausa de Pedro
- **THEN** el sistema no aplica la pausa y la beca conserva su estado vigente

### Requirement: Desembolsos detenidos durante la pausa sin concluir la beca (HU-27.1)

Mientras la beca esté *Suspendida* con el motivo "Pausa", el sistema SHALL impedir registrar sus desembolsos programados, y la beca SHALL no figurar como *Concluida* (HU-27.1).

#### Scenario: Desembolsos detenidos, beca no concluida
- **GIVEN** que la beca de Pedro está *Suspendida* con el motivo "Pausa"
- **WHEN** el administrador financiero intenta registrar un desembolso programado de Pedro
- **THEN** el sistema no lo permite y la beca no figura como *Concluida*

### Requirement: Solo el becario titular solicita y solo el coordinador del programa resuelve (HU-27.1, HU-27.2)

El sistema SHALL permitir solicitar la pausa únicamente al becario titular de la beca, y resolver la solicitud o reactivar la beca únicamente al coordinador responsable del programa de esa beca (HU-27.1, HU-27.2).

#### Scenario: Otro becario intenta solicitar la pausa
- **GIVEN** que la beca *Activa* de Pedro pertenece a "Becas Ingeniería"
- **WHEN** Lucía, becaria del mismo programa, intenta solicitar una pausa sobre la beca de Pedro
- **THEN** el sistema no registra la solicitud y Lucía no ve datos de la beca de Pedro

#### Scenario: Coordinador de otro programa
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente en "Becas Ingeniería"
- **WHEN** un coordinador que no coordina "Becas Ingeniería" intenta aprobarla
- **THEN** el sistema no registra la decisión y la beca sigue *Activa*

### Requirement: Aviso al becario de la decisión sobre la pausa (HU-27.1)

Al aprobar o rechazar una solicitud de pausa, el sistema SHALL dejar la decisión disponible para avisar al becario por el módulo de notificaciones. Cuando la pausa se aprueba y la beca queda *Suspendida*, el aviso incluye el motivo de la suspensión (HU-27.1, HU-29.1, R26).

#### Scenario: Aviso de la pausa aprobada con el motivo
- **GIVEN** que Pedro tiene una solicitud de pausa pendiente de 3 meses por licencia médica
- **WHEN** el coordinador la aprueba con una justificación
- **THEN** queda emitido el aviso de que la beca de Pedro quedó *Suspendida* con el motivo "Pausa", dirigido solo a Pedro

### Requirement: Reactivación tras verificar el estatus académico (HU-27.2)

El sistema SHALL permitir que el coordinador del programa reactive una beca *Suspendida* con el motivo "Pausa" registrando el resultado de la verificación del estatus académico y su justificación. Con una verificación favorable, la beca pasa a *Activa* y la decisión queda registrada (HU-27.2, S5).

#### Scenario: Reactivación tras verificar
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa" y hay un reporte académico reciente de Pedro
- **WHEN** el coordinador registra la verificación como favorable con la justificación "Reinscrito en 2027-1"
- **THEN** la beca queda *Activa* y la decisión queda registrada

### Requirement: La reactivación exige registrar la verificación académica (HU-27.2)

El sistema SHALL no reactivar una beca en pausa si el coordinador no registra el resultado de la verificación del estatus académico, y mostrar "Debes verificar el estatus académico antes de reactivar." (HU-27.2 FA-1).

#### Scenario: Sin verificación
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa"
- **WHEN** el coordinador intenta reactivarla sin registrar la verificación del estatus académico
- **THEN** la beca sigue *Suspendida* y el sistema muestra "Debes verificar el estatus académico antes de reactivar."

### Requirement: La reactivación exige justificación (HU-27.2)

El sistema SHALL no registrar el resultado de la verificación ni reactivar la beca si el coordinador no escribe una justificación; la beca sigue *Suspendida* (HU-27.2, regla transversal RF-35).

#### Scenario: Verificación sin justificación
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa"
- **WHEN** el coordinador registra la verificación como favorable sin escribir una justificación
- **THEN** la beca sigue *Suspendida* y no se registra ninguna decisión

### Requirement: Verificación académica no favorable (HU-27.2)

Cuando el coordinador registra la verificación del estatus académico como no favorable con una justificación, el sistema SHALL mantener la beca *Suspendida* con el motivo "Pausa" y dejar registrado el resultado con autor, fecha y justificación (HU-27.2 FA-2).

#### Scenario: Verificación no favorable
- **GIVEN** que la beca de Lucía está *Suspendida* por "Pausa"
- **WHEN** el coordinador registra la verificación como no favorable con la justificación "Sin matrícula vigente"
- **THEN** la beca sigue *Suspendida* y el resultado queda registrado

### Requirement: El flujo de reactivación solo ofrece becas en pausa (HU-27.2)

El flujo de reactivación tras pausa SHALL ofrecer al coordinador únicamente las becas *Suspendida* con el motivo "Pausa" de los programas que coordina. No ofrece las becas *Suspendida* por otro motivo ni las que no están *Suspendida* (HU-27.2 FA-3, FA-4).

#### Scenario: Suspensión por un motivo distinto a "Pausa"
- **GIVEN** que la beca de Lucía está *Suspendida* con un motivo distinto a "Pausa" (HU-25.2)
- **WHEN** el coordinador abre este flujo de reactivación por pausa
- **THEN** la beca de Lucía no aparece en él

#### Scenario: Beca que no está suspendida
- **GIVEN** que la beca de Pedro está *Activa*
- **WHEN** el coordinador abre este flujo de reactivación por pausa
- **THEN** la beca de Pedro no aparece en él, porque la única transición válida aquí es *Suspendida* → *Activa*

### Requirement: Desembolsos posteriores a la reactivación (HU-27.2)

Tras reactivar la beca, el sistema SHALL permitir registrar los desembolsos programados con fecha posterior a la reactivación (HU-27.2, HU-19.1).

#### Scenario: Desembolso posterior a la reactivación
- **GIVEN** que la beca de Pedro fue reactivada el 01/03/2027 tras una pausa
- **WHEN** el administrador financiero registra un desembolso programado de Pedro con fecha 05/03/2027
- **THEN** ese desembolso puede registrarse, porque la beca está *Activa* desde la reactivación

### Requirement: Aviso al coordinador al llegar el vencimiento de la pausa (HU-27.2)

Al comenzar en UTC-4 el día en que vence la duración aprobada de la pausa, si la beca sigue *Suspendida* con el motivo "Pausa", el sistema SHALL avisar una sola vez al coordinador del programa de que debe resolver la pausa, sin cambiar el estado de la beca (HU-27.2, R20).

#### Scenario: Aviso al coordinador al llegar la fecha de revisión de la pausa
- **GIVEN** que la pausa de la beca de Pedro tiene su duración aprobada vencida el 01/03/2027
- **WHEN** llega esa fecha
- **THEN** el coordinador del programa recibe el aviso de que debe resolver la pausa de Pedro

#### Scenario: El día del vencimiento se cuenta en UTC-4
- **GIVEN** que la pausa de la beca de Pedro vence el 01/03/2027
- **WHEN** son las 23:00 del 28/02/2027 en UTC-4
- **THEN** el coordinador todavía no ha recibido el aviso y la beca sigue *Suspendida* con el motivo "Pausa"

### Requirement: Pausa vencida sin reactivar (HU-27.2)

Cuando termina en UTC-4 el día de vencimiento de la duración aprobada de la pausa sin que la beca se haya reactivado, el sistema SHALL dejar la beca *Inactiva* y sin ingresos para el periodo siguiente, registrar el cambio de estado y sacarla del flujo de reactivación por pausa. La beca *Inactiva* conserva su cupo y su presupuesto (HU-27.2, C3, R18b, R20, R27).

#### Scenario: Pausa vencida sin reactivar
- **GIVEN** que la beca de Pedro está *Suspendida* por "Pausa" con una duración aprobada de 3 meses que vence el 01/03/2027 y nadie la reactiva
- **WHEN** pasa esa fecha de vencimiento
- **THEN** la beca queda *Inactiva*, no recibe ingresos en el periodo siguiente, el cambio de estado queda registrado y la beca deja de aparecer en el flujo de reactivación por pausa

#### Scenario: El día del vencimiento todavía admite la reactivación
- **GIVEN** que la pausa de la beca de Pedro vence el 01/03/2027
- **WHEN** el coordinador registra una verificación favorable a las 23:00 del 01/03/2027 en UTC-4
- **THEN** la beca queda *Activa* y no pasa a *Inactiva* al terminar ese día

### Requirement: La beca inactiva por pausa vencida no cuenta para el doble beneficio (HU-27.2)

Cuando la beca pasa a *Inactiva* por pausa vencida, el sistema SHALL dejar de contarla como beca activa en la regla de no doble beneficio de la persona (C3, S6, HU-16.1).

#### Scenario: Beca inactiva excluida del doble beneficio
- **GIVEN** que la única beca de Pedro, de un programa "completo", quedó *Inactiva* porque su pausa venció sin reactivarse
- **WHEN** Pedro acepta la oferta de otro programa "completo"
- **THEN** la beca *Inactiva* no bloquea la aceptación por la regla de no doble beneficio

### Requirement: La línea de tiempo distingue las fases de una pausa (HU-28.1, HU-27.1)

La línea de tiempo de una beca SHALL mostrar con un tipo distinto la pausa solicitada, la pausa aprobada y la pausa rechazada, tanto al coordinador como al becario. Una pausa solicitada o rechazada MUST NOT mostrarse como una pausa vigente. Si el registro no indica la fase, o la fase no se reconoce, el evento SHALL mostrarse como «Pausa».

#### Scenario: Pausa solicitada y aprobada
- **GIVEN** que Pedro solicitó una pausa y el coordinador la aprobó
- **WHEN** Pedro abre la línea de tiempo de su beca
- **THEN** ve dos eventos, «Pausa solicitada» y «Pausa aprobada», cada uno con su fecha

#### Scenario: Pausa rechazada
- **GIVEN** que Pedro solicitó una pausa y el coordinador la rechazó
- **WHEN** Pedro abre la línea de tiempo de su beca
- **THEN** ve «Pausa solicitada» y «Pausa rechazada»
- **AND** ningún evento indica que la beca esté en pausa

#### Scenario: Registro de pausa sin fase
- **GIVEN** que la beca tiene un registro de pausa que no indica su fase
- **WHEN** el coordinador abre la línea de tiempo
- **THEN** ve el evento como «Pausa»

### Requirement: La línea de tiempo distingue la reactivación de una verificación no favorable (HU-28.1, HU-27.2)

La línea de tiempo de una beca SHALL mostrar como «Reactivación» solo la verificación académica favorable que reactivó la beca. La verificación no favorable, que deja la beca *Suspendida*, SHALL mostrarse como «Verificación académica no favorable». Si el registro no indica el resultado, o el resultado no se reconoce, el evento SHALL mostrarse como «Reactivación».

#### Scenario: Verificación no favorable
- **GIVEN** que la beca de Lucía está *Suspendida* por «Pausa» y el coordinador registró la verificación académica como no favorable
- **WHEN** Lucía abre la línea de tiempo de su beca
- **THEN** ve el evento «Verificación académica no favorable»
- **AND** no ve ningún evento «Reactivación»

#### Scenario: Verificación favorable
- **GIVEN** que la beca de Lucía estaba en pausa y el coordinador la reactivó con una verificación favorable
- **WHEN** Lucía abre la línea de tiempo de su beca
- **THEN** ve el evento «Reactivación»

### Requirement: La línea de tiempo muestra la excepción de renovación (HU-28.1, HU-26.2)

Cuando el coordinador registra la excepción del programa a una beca sin solicitud de renovación (HU-26.2), la línea de tiempo de esa beca SHALL mostrar el evento como «Excepción de renovación», dentro de los eventos de renovación, con su fecha y el periodo al que aplica. La línea de tiempo MUST NOT mostrar el nombre interno del tipo de decisión, tampoco en una excepción registrada antes de este cambio.

#### Scenario: El coordinador ve la excepción con su periodo
- **GIVEN** la beca *Activa* de Ana no tiene solicitud de renovación para 2027-1 y el coordinador registró la excepción del programa con su justificación
- **WHEN** el coordinador abre la línea de tiempo de la beca de Ana
- **THEN** ve el evento «Excepción de renovación» con su fecha
- **AND** al abrirlo ve el periodo 2027-1

#### Scenario: Excepción registrada antes de la corrección
- **GIVEN** la línea de tiempo de la beca de Ana ya tenía guardada una excepción de renovación que se mostraba con el nombre interno del tipo
- **WHEN** el coordinador abre la línea de tiempo después de la corrección
- **THEN** ve ese evento como «Excepción de renovación», dentro de los eventos de renovación

### Requirement: Justificación de la excepción de renovación solo para el personal interno (HU-28.1, HU-26.2)

La justificación de la excepción de renovación y quién la registró SHALL verse en el detalle del coordinador y MUST NOT verse en el detalle del becario, igual que en los demás eventos que no son una suspensión.

#### Scenario: El coordinador ve la excepción con su justificación
- **GIVEN** el coordinador registró la excepción del programa para la beca de Ana en 2027-1 con su justificación
- **WHEN** el coordinador abre ese evento en la línea de tiempo
- **THEN** ve la justificación y quién la registró

#### Scenario: La becaria ve la excepción sin la justificación
- **GIVEN** el coordinador registró la excepción del programa para la beca de Ana en 2027-1
- **WHEN** Ana abre ese evento en la línea de tiempo de su beca
- **THEN** ve el evento «Excepción de renovación» con su fecha y el periodo 2027-1
- **AND** no ve la justificación ni quién la registró

### Requirement: El becario ve y firma su compromiso desde su beca (HU-17.2)

La plataforma SHALL mostrar en la beca si el programa exige compromiso, su estado (pendiente de firma, firmado con su fecha, o no exigido) y sus condiciones. Solo al titular de una beca *Otorgada* con compromiso pendiente SHALL ofrecerle "Acepto y firmo", sin código de un solo uso. Tras la firma, la plataforma SHALL mostrar la beca *Activa* y el compromiso firmado.

#### Scenario: Firma del compromiso (HU-17.2 Escenario 1)
- **GIVEN** que María es becaria de "Becas Ingeniería", que exige compromiso, y su beca está *Otorgada*
- **WHEN** lee las condiciones y elige "Acepto y firmo"
- **THEN** ve el compromiso firmado con la fecha de hoy, deja de verlo como pendiente y su beca aparece *Activa*

#### Scenario: Compromiso pendiente mientras no se firma (HU-17.2 Escenario 2)
- **GIVEN** que María es becaria de "Becas Ingeniería", que exige compromiso, y aún no lo ha firmado
- **WHEN** abre su beca
- **THEN** ve el compromiso pendiente de firma con sus condiciones y su beca *Otorgada*

#### Scenario: Programa sin compromiso (HU-17.2 Escenario 3, HU-17.1 Escenario 4)
- **GIVEN** que Luis es becario de "Becas Salud", que no exige compromiso
- **WHEN** abre su beca
- **THEN** la plataforma indica que su programa no exige compromiso y no le ofrece "Acepto y firmo"

#### Scenario: Doble firma (HU-17.2 Escenario 5)
- **GIVEN** que María firmó el compromiso desde otra pestaña y su beca ya está *Activa*
- **WHEN** elige "Acepto y firmo" en la pestaña que dejó abierta
- **THEN** la plataforma muestra "El compromiso de esta beca ya fue firmado." y no registra una segunda firma

#### Scenario: La beca ya no está Otorgada (HU-17.2 Escenario 6)
- **GIVEN** que la beca de María fue revocada antes de que firmara el compromiso
- **WHEN** abre su beca o intenta firmar
- **THEN** la plataforma no le permite firmar y le muestra el estado actual de su beca

### Requirement: El coordinador ve el compromiso sin poder firmarlo (HU-17.2)

La plataforma SHALL mostrar al coordinador del programa el estado y las condiciones del compromiso de cada beca y MUST NOT ofrecerle firmarlo. Un becario MUST NOT ver ni firmar el compromiso de otra persona.

#### Scenario: El coordinador no firma en nombre del becario (HU-17.2 Escenario 7)
- **GIVEN** que el compromiso pendiente de "Becas Ingeniería" es de María
- **WHEN** el coordinador del programa abre la beca de María
- **THEN** ve el compromiso pendiente y sus condiciones, sin la opción "Acepto y firmo"

#### Scenario: Otro becario no ve el compromiso ajeno (HU-17.2 Escenario 4)
- **GIVEN** que el compromiso pendiente es de María
- **WHEN** Luis intenta abrirlo desde su propia cuenta
- **THEN** la plataforma le niega el acceso y no muestra las condiciones ni la opción de firmar

### Requirement: Búsqueda del historial de becas desde la plataforma (HU-18.1)

La plataforma SHALL ofrecer al coordinador y a Dirección buscar el historial de becas por cédula, por programa o por periodo, uno a la vez, y SHALL permitir quitar el filtro para volver a la búsqueda por cédula. Los programas y periodos SHALL elegirse de los registrados, incluidos los periodos anteriores al actual. La búsqueda MUST NOT ofrecerse al becario, al postulante ni a otros roles; el becario ve su propio historial en su lista de becas.

#### Scenario: Becas de una persona con señal de beca activa (HU-18.1 Escenario 1)
- **GIVEN** que María tuvo una beca *Concluida* en "Becas Arte" 2025-2 y tiene una beca *Suspendida* en "Becas Ingeniería" 2026-2
- **WHEN** el coordinador busca su cédula
- **THEN** ve ambas becas con programa, periodo, monto del periodo, marca "completo" o "parcial" y estado, y solo la *Suspendida* aparece señalada como activa

#### Scenario: Becas revocadas e inactivas sin señal de activa (HU-18.1 Escenarios 10 y 13)
- **GIVEN** que Pedro tuvo una beca *Revocada* en "Becas Arte" 2025-2 y Luis una beca *Inactiva* en "Becas Salud" 2025-2
- **WHEN** el coordinador busca la cédula de cada uno
- **THEN** ve esas becas con su estado y ninguna aparece señalada como activa

#### Scenario: Búsqueda por programa (HU-18.1 Escenario 4)
- **GIVEN** que "Becas Ingeniería" tiene becas de María y de Pedro
- **WHEN** el coordinador elige buscar por el programa "Becas Ingeniería"
- **THEN** ve las becas de María y de Pedro con su periodo y estado

#### Scenario: Búsqueda por un periodo anterior (HU-18.1 Escenario 5)
- **GIVEN** que el periodo actual es 2026-2 y en 2026-1 hubo becas en "Becas Ingeniería" y "Becas Arte"
- **WHEN** el coordinador elige el periodo 2026-1
- **THEN** ve las becas de ambos programas en ese periodo y ninguna de otro periodo

#### Scenario: Mensajes sin resultados (HU-18.1 Escenarios 2, 3, 6 y 11)
- **GIVEN** que María Gómez nunca tuvo una beca, que no existe la identificación V-12345678, que no hubo becas en 2025-1 y que "Becas Música" no tiene becas
- **WHEN** el coordinador hace cada una de esas búsquedas
- **THEN** la plataforma muestra, respectivamente, "María Gómez no tiene becas registradas.", "No se encontró a una persona con la identificación V-12345678.", "No hay becas para el periodo 2025-1." y "No hay becas en el programa Becas Música."

#### Scenario: El historial no muestra datos socioeconómicos (HU-18.1 Escenario 7)
- **GIVEN** que el coordinador busca el historial de María
- **WHEN** la plataforma muestra sus becas
- **THEN** no aparece su ingreso familiar declarado ni su composición familiar

#### Scenario: Un becario no usa la búsqueda (HU-18.1 Escenarios 8, 9 y 12)
- **GIVEN** que Luis es becario y María es postulante
- **WHEN** navegan por la plataforma o abren directamente la dirección de la búsqueda del historial
- **THEN** la búsqueda no aparece en su navegación y, si la abren por dirección directa, el sistema les niega el acceso sin mostrar becas

#### Scenario: Abrir la beca desde el historial (HU-18.1 flujo paso 4)
- **GIVEN** que el coordinador de "Becas Ingeniería" ve en el historial de María su beca de "Becas Ingeniería" 2026-2
- **WHEN** elige esa beca
- **THEN** la plataforma abre esa beca, con su línea de tiempo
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
### Requirement: Bandeja de consecuencias por aplicar en la plataforma (HU-25.2)

La plataforma SHALL ofrecer al coordinador una bandeja con las evaluaciones «No cumple» de sus programas que aún no tienen consecuencia, con el becario, el programa, el periodo, la condición incumplida y el estado de la beca. Cada caso SHALL poder abrirse para aplicar la consecuencia. La bandeja MUST NOT mostrar casos de programas de los que el coordinador no es responsable.

#### Scenario: Caso "No cumple" listo para aplicar la consecuencia (HU-25.2 flujo pasos 1 y 2)
- **GIVEN** que la evaluación de 2026-2 de Lucía quedó "No cumple" por "Promedio mínimo 14"
- **WHEN** el coordinador de "Becas Ingeniería" abre la bandeja de consecuencias por aplicar
- **THEN** ve el caso de Lucía con el periodo 2026-2 y la condición "Promedio mínimo 14", y puede abrirlo

### Requirement: Consecuencias ofrecidas al abrir un caso en la plataforma (HU-25.2)

Al abrir un caso, la plataforma SHALL mostrar la condición incumplida y el periodo, y SHALL ofrecer solo las consecuencias que contempla la política vigente del programa y que el estado actual de la beca admite, ordenadas por gravedad (llamado de atención, suspensión, revocación), sin exigir que se apliquen en secuencia.

#### Scenario: Consecuencia retirada de la política antes de aplicarla (HU-25.2 Escenario 8)
- **GIVEN** que la evaluación "No cumple" de Lucía quedó pendiente y la política de "Becas Ingeniería" contemplaba "Revocación"
- **WHEN** el coordinador quita "Revocación" de la política y después abre el caso de Lucía
- **THEN** la plataforma ya no ofrece "Revocación" entre las consecuencias disponibles

### Requirement: Aplicación de la consecuencia desde la plataforma (HU-25.2)

Para aplicar la consecuencia elegida, la plataforma SHALL pedir el siguiente paso para el becario y el motivo, y, en la suspensión, la fecha de revisión o la marca de indefinida. Los mensajes del sistema MUST mostrarse tal cual.

#### Scenario: Llamado de atención (HU-25.2 Escenario 1)
- **GIVEN** que la política de "Becas Ingeniería" contempla "Llamado de atención" y Pedro no cumplió "Entrega del reporte académico"
- **WHEN** el coordinador elige el llamado de atención, escribe el siguiente paso "Entregar el reporte a tiempo el próximo periodo" y aplica
- **THEN** la plataforma muestra el llamado de atención registrado y la beca sigue *Activa*

#### Scenario: Suspensión (HU-25.2 Escenario 2)
- **GIVEN** que la política de "Becas Ingeniería" contempla "Suspensión" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador elige la suspensión con el siguiente paso "Presentar plan de recuperación académica" y fecha de revisión 15/03/2027, y aplica
- **THEN** la plataforma muestra la beca *Suspendida* y la decisión registrada

#### Scenario: Falta el siguiente paso (HU-25.2 Escenario 3)
- **GIVEN** que el coordinador está aplicando la consecuencia a Lucía
- **WHEN** confirma sin escribir el siguiente paso
- **THEN** la plataforma no aplica la consecuencia y muestra "Indica el siguiente paso para el becario."

#### Scenario: Transición ya no válida al aplicar la consecuencia (HU-25.2 Escenario 10)
- **GIVEN** que el caso de Lucía está abierto con "Suspensión" elegida y, mientras el coordinador decide, la beca queda *Revocada* por otro motivo
- **WHEN** el coordinador aplica la suspensión
- **THEN** la plataforma muestra el mensaje del sistema, no aplica la suspensión y presenta la beca con el estado *Revocada*

### Requirement: Revocación por incumplimiento confirmada con código de un solo uso en la plataforma (HU-25.2)

Cuando la consecuencia elegida es la revocación, la plataforma SHALL comprobar primero que procede sin enviar el código y, solo entonces, SHALL pedir el código de un solo uso en el panel de confirmación, con la opción de reenviarlo. La plataforma SHALL permitir revocar directamente una beca *Activa*. Mientras el código no se valide, la plataforma MUST mostrar la beca en su estado anterior.

#### Scenario: Revocación directa de una beca Activa (HU-25.2 Escenario 11)
- **GIVEN** que la política de "Becas Ingeniería" contempla "Revocación" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador elige la revocación con el motivo documentado y confirma con un código de un solo uso válido, sin suspender antes la beca
- **THEN** la plataforma muestra la beca *Revocada* y la decisión registrada

#### Scenario: Código de un solo uso incorrecto (HU-25.2 Escenario 7)
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Suspendida* de Lucía
- **WHEN** ingresa un código de verificación de un solo uso incorrecto
- **THEN** la beca sigue *Suspendida* y la plataforma muestra "El código no es válido. Solicita uno nuevo."

#### Scenario: Código de un solo uso vencido (HU-25.2 Escenario 12)
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Activa* de Lucía y el código se le envió hace 20 minutos
- **WHEN** ingresa ese código
- **THEN** la plataforma muestra que el código no es válido y la beca sigue *Activa*

#### Scenario: Revocación sin motivo no envía el código (HU-25.2 y HU-22.1 FA-2)
- **GIVEN** que el coordinador eligió la revocación para el caso de Lucía
- **WHEN** intenta continuar sin documentar el motivo
- **THEN** la plataforma no pide ni envía el código y muestra "Debes documentar el motivo de la revocación."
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
### Requirement: La beca muestra sus eventos más recientes y lleva a la línea de tiempo completa (HU-28.1)

Al abrir una beca en la plataforma, el becario titular y el coordinador del programa SHALL ver sus eventos más recientes de la línea de tiempo en orden cronológico, cada uno con su fecha y su tipo, y SHALL poder abrir desde allí la línea de tiempo completa y el detalle de cada evento (HU-28.1, flujo pasos 1, 4, 5 y 7).

#### Scenario: Becario que abre su beca (HU-28.1 Escenario 4)
- **GIVEN** que la beca de Pedro tiene otorgamiento, dos desembolsos y una suspensión
- **WHEN** Pedro abre su beca en la plataforma
- **THEN** ve esos cuatro eventos en orden cronológico, cada uno con su fecha y su tipo
- **AND** puede abrir la línea de tiempo completa

#### Scenario: Beca recién otorgada (HU-28.1 Escenario 2)
- **GIVEN** que la beca de Ana se otorgó hoy y no tiene más eventos
- **WHEN** el coordinador abre la beca de Ana en la plataforma
- **THEN** ve solo el evento de otorgamiento

### Requirement: Línea de tiempo completa en la plataforma, por páginas y en orden cronológico (HU-28.1)

La plataforma SHALL mostrar la línea de tiempo completa de una beca en orden cronológico, por páginas, sin cambiar el orden entre una página y la siguiente. Cada evento SHALL mostrar su fecha y su tipo con el nombre que fija el sistema, y el becario SHALL ver los mismos eventos que el coordinador del programa.

#### Scenario: Línea de tiempo con varios eventos (HU-28.1 Escenario 1)
- **GIVEN** que la beca de Pedro tiene otorgamiento, tres desembolsos, un reporte académico, una suspensión y una renovación
- **WHEN** el coordinador abre la línea de tiempo completa en la plataforma
- **THEN** ve los siete eventos en orden cronológico, cada uno con su fecha y su tipo

#### Scenario: Mismos eventos que el coordinador (HU-28.1 Escenario 5)
- **GIVEN** que el coordinador ve cinco eventos en la línea de tiempo de la beca de Pedro
- **WHEN** Pedro abre la línea de tiempo completa de esa beca en la plataforma
- **THEN** ve los mismos cinco eventos, cada uno con su fecha y su tipo

#### Scenario: Pausa rechazada (HU-28.1, HU-27.1)
- **GIVEN** que Pedro solicitó una pausa y el coordinador la rechazó
- **WHEN** Pedro abre la línea de tiempo de su beca en la plataforma
- **THEN** ve los eventos «Pausa solicitada» y «Pausa rechazada»
- **AND** ningún evento se muestra como una pausa vigente

### Requirement: Detalle de un evento desde la plataforma (HU-28.1)

Quien puede ver la línea de tiempo SHALL poder abrir cualquier evento para ver su fecha, su tipo y su detalle con nombres comprensibles, por ejemplo el monto del desembolso, el periodo del reporte, el motivo de la suspensión o el motivo del paso a *Inactiva*.

#### Scenario: Detalle de un desembolso (HU-28.1 flujo paso 4)
- **GIVEN** que la línea de tiempo de la beca de Pedro muestra un desembolso confirmado de $ 500
- **WHEN** el coordinador abre ese evento en la plataforma
- **THEN** ve su fecha, su tipo y el monto de $ 500

#### Scenario: Paso a Inactiva con su motivo (HU-28.1 Escenario 9)
- **GIVEN** que la beca de Ana quedó *Inactiva* al no renovarse para 2027-1 (HU-26.2)
- **WHEN** el coordinador abre ese evento en la plataforma
- **THEN** ve la fecha del paso a *Inactiva* y su motivo, que la beca no se renovó

#### Scenario: Motivo de la suspensión para el becario (HU-28.1 flujo paso 7, HU-21.1)
- **GIVEN** que la beca de Pedro fue suspendida con un motivo
- **WHEN** Pedro abre el evento de la suspensión en la plataforma
- **THEN** ve su fecha, su tipo y el motivo de la suspensión

### Requirement: La línea de tiempo en la plataforma no ofrece edición (HU-28.1)

La plataforma MUST NOT ofrecer ninguna opción para editar ni eliminar un evento de la línea de tiempo, ni en la beca, ni en la línea de tiempo completa, ni en el detalle del evento, para ningún usuario (HU-35.1).

#### Scenario: Eventos no editables (HU-28.1 Escenario 3)
- **GIVEN** que el coordinador ve la suspensión en la línea de tiempo de Pedro
- **WHEN** busca modificarla o eliminarla desde la línea de tiempo o desde el detalle del evento
- **THEN** no existe ninguna opción para editar o eliminar el evento

### Requirement: La plataforma no muestra la línea de tiempo de becas ajenas (HU-28.1)

Si una persona abre la línea de tiempo o un evento de una beca que no puede consultar, la plataforma MUST NOT mostrar ningún evento de esa beca y SHALL mostrar el mensaje del sistema sin revelar si la beca existe.

#### Scenario: Beca de otra persona (HU-28.1 Escenario 6)
- **GIVEN** que Pedro y Lucía son becarios del mismo programa
- **WHEN** Pedro abre en la plataforma la dirección de la línea de tiempo de la beca de Lucía
- **THEN** no ve ningún evento de esa beca y ve el mensaje del sistema

#### Scenario: Coordinador de un programa ajeno (HU-28.1 Escenario 8)
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** busca la beca de Pedro en "Becas Ingeniería" o abre la dirección de su línea de tiempo
- **THEN** esa beca no aparece entre las que puede consultar y la plataforma no le muestra ningún evento

### Requirement: Elección de la beca antes de ver su línea de tiempo (HU-28.1)

La línea de tiempo SHALL consultarse por beca: si la persona tiene más de una beca, la plataforma SHALL pedirle que elija primero cuál consultar entre sus propias becas (HU-18.1), y solo entonces mostrarle su línea de tiempo.

#### Scenario: Becario con más de una beca (HU-28.1 Escenario 7)
- **GIVEN** que Pedro tiene una beca en "Becas Ingeniería" y otra en "Becas Salud"
- **WHEN** Pedro busca la línea de tiempo en la plataforma
- **THEN** la plataforma le muestra sus dos becas para que elija primero cuál consultar
- **AND** al elegir "Becas Salud" ve solo los eventos de esa beca
### Requirement: Resumen de una beca según el rol (HU-17.2, HU-18.1, HU-21.1)

El sistema SHALL permitir consultar el resumen de una beca (programa, universidad, periodo, estado, monto aprobado y monto recibido) a su titular, al coordinador de su programa, a Dirección y a Finanzas. Para cualquier otra persona, la beca MUST tratarse como inexistente, sin revelar que existe.

#### Scenario: Titular de la beca
- **GIVEN** que María tiene una beca activa de "Becas Ingeniería" en 2026-2
- **WHEN** abre su beca
- **THEN** ve el programa, el periodo, el estado "Activa" y cuánto recibió del monto aprobado

#### Scenario: Becaria ajena
- **GIVEN** que Pedro es becario de otro programa
- **WHEN** intenta abrir la beca de María
- **THEN** el sistema responde que la beca no existe

### Requirement: Lista de becas de la persona según su rol (HU-18.1)

La plataforma SHALL mostrar al becario sus propias becas, al coordinador las de sus programas asignados y a Dirección las del programa o periodo que elija. Cada beca de la lista SHALL indicar su programa, su periodo y su estado, y SHALL abrir su detalle.

#### Scenario: Becario con dos becas
- **GIVEN** que Lucía tiene dos becas
- **WHEN** abre la sección de becas
- **THEN** ve sus dos becas y elige cuál abrir

#### Scenario: Coordinador
- **GIVEN** que Laura coordina "Becas Ingeniería"
- **WHEN** abre la sección de becas
- **THEN** ve las becas de "Becas Ingeniería" y no las de otros programas
