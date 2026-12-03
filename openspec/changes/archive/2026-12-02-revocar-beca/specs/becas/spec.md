## ADDED Requirements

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
