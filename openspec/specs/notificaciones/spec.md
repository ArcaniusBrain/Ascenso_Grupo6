# notificaciones Specification

## Purpose

Definir el comportamiento observable del envío automático de notificaciones por hitos clave, el procesamiento masivo en segundo plano para envíos por ciclo y la configuración y despacho de recordatorios proactivos antes de vencimientos por programa (RF-29 y RF-30: HU-29.1, HU-29.2 y HU-30.1).

## Requirements

### Requirement: Notificación automática por hitos con contenido mínimo y acción esperada (HU-29.1)

El sistema SHALL generar y enviar automáticamente una notificación al postulante o becario cuando ocurra un hito clave de su postulación o beca, indicando qué ocurrió, la acción esperada (o que no se requiere acción), las fechas límite en UTC-4 hasta las 23:59, un enlace directo cuando se emita una oferta y sin incluir datos socioeconómicos ni justificaciones internas prohibidas.

#### Scenario: Hito con acción esperada (HU-29.1 Escenario 1)
- **GIVEN** que María recibió una oferta de beca con fecha límite 10/01/2027
- **WHEN** se emite la oferta
- **THEN** María recibe un correo indicando que tiene una oferta de beca, un enlace directo a la oferta y que debe aceptarla o rechazarla hasta las 23:59 (UTC-4) del 10/01/2027

#### Scenario: Hito sin acción esperada (HU-29.1 Escenario 2)
- **GIVEN** que se confirmó un desembolso de 500 a la beca de Pedro
- **WHEN** se registra el desembolso
- **THEN** Pedro recibe un correo con el desembolso realizado y la indicación de que no se requiere ninguna acción

#### Scenario: Postulación recibida (HU-29.1 Escenario 3)
- **GIVEN** que María envió su postulación al programa "Becas Ingeniería 2026-2"
- **WHEN** la postulación queda en estado Recibida
- **THEN** María recibe un correo que confirma la recepción sin incluir datos socioeconómicos

#### Scenario: Notificación de suspensión con motivo y acción requerida (HU-29.1 Escenario 11)
- **GIVEN** que la beca de Pedro queda Suspendida con el motivo "Constancia de matrícula pendiente" y la acción requerida "Entregar la constancia de matrícula"
- **WHEN** se registra la suspensión
- **THEN** Pedro recibe un correo indicando que su beca está Suspendida, el motivo "Constancia de matrícula pendiente" y lo que debe resolver: "Entregar la constancia de matrícula"

### Requirement: Configuración de canales de notificación por programa y correo como canal mínimo (HU-29.1)

El sistema MUST mantener el correo electrónico siempre activo como canal mínimo irremovible y SHALL permitir únicamente al coordinador de cada programa activar o desactivar canales adicionales de forma aislada por programa, aplicando a cada hito los canales del programa al que pertenece la postulación o beca.

#### Scenario: Canal adicional activado (HU-29.1 Escenario 4)
- **GIVEN** que el programa "Becas Ingeniería" solo notifica por correo electrónico
- **WHEN** el coordinador de "Becas Ingeniería" activa un canal adicional y guarda la configuración
- **THEN** las siguientes notificaciones de "Becas Ingeniería" salen por correo electrónico y por ese canal adicional

#### Scenario: El correo electrónico no se puede desactivar (HU-29.1 Escenario 5)
- **GIVEN** que el coordinador está en la configuración de notificaciones de "Becas Ingeniería"
- **WHEN** intenta desactivar el correo electrónico
- **THEN** el sistema rechaza la operación y muestra "El correo electrónico es el canal mínimo y no se puede desactivar."

#### Scenario: Otro programa no cambia al activar un canal adicional (HU-29.1 Escenario 6)
- **GIVEN** que "Becas Ingeniería" tiene correo y un canal adicional activos y "Becas Salud" solo tiene el correo activo
- **WHEN** se notifica un hito perteneciente a "Becas Salud"
- **THEN** la notificación sale únicamente por correo electrónico y no por el canal adicional de "Becas Ingeniería"

#### Scenario: Coordinador de otro programa no configura canales (HU-29.1 Escenario 7)
- **GIVEN** que Carla coordina "Becas Salud" y no coordina "Becas Ingeniería"
- **WHEN** Carla intenta acceder o modificar la configuración de notificaciones de "Becas Ingeniería"
- **THEN** el sistema bloquea el acceso y responde "No tienes permiso para gestionar este programa."

#### Scenario: Desactivar un canal adicional (HU-29.1 Escenario 10)
- **GIVEN** que "Becas Ingeniería" tiene activado el correo electrónico y un canal adicional
- **WHEN** el coordinador desactiva ese canal adicional y guarda la configuración
- **THEN** las siguientes notificaciones del programa salen únicamente por correo electrónico

#### Scenario: Persona con dos becas recibe cada hito por los canales de su programa (HU-29.1 Escenario 12)
- **GIVEN** que Lucía tiene una beca en "Becas Ingeniería" (correo y canal adicional) y otra en "Becas Salud" (solo correo)
- **WHEN** se confirma un hito de su beca de "Becas Salud"
- **THEN** Lucía recibe esa notificación solo por correo electrónico y no por el canal adicional de "Becas Ingeniería"

### Requirement: Trazabilidad de envíos, idempotencia y avisos a usuarios internos (HU-29.1)

El sistema SHALL registrar el resultado de cada intento de envío por destinatario (entregado o fallido), MUST impedir el envío duplicado cuando un mismo hito se reprocesa y SHALL reutilizar el mismo mecanismo idempotente para entregar avisos automáticos a usuarios internos cuando una historia origen lo requiera.

#### Scenario: Falla el envío del correo (HU-29.1 Escenario 8)
- **GIVEN** que la postulación de María queda en estado Recibida
- **WHEN** el proveedor de correo rechaza el mensaje
- **THEN** el envío queda registrado como fallido y disponible para seguimiento
- **AND** la notificación no se reporta como entregada

#### Scenario: Un hito no se notifica dos veces (HU-29.1 Escenario 9)
- **GIVEN** que la postulación de María ya generó su notificación de Recibida
- **WHEN** el mismo hito se reprocesa
- **THEN** María no recibe una segunda notificación para ese hito

#### Scenario: Aviso dirigido a un usuario interno (HU-29.1 Escenario 13)
- **GIVEN** que llega la fecha de revisión de la suspensión de la beca de Pedro, perteneciente a "Becas Ingeniería"
- **WHEN** el sistema genera ese aviso automático
- **THEN** el aviso se envía al coordinador de "Becas Ingeniería" con su resultado registrado
- **AND** no se envía una segunda vez si el proceso se repite

### Requirement: Envío masivo por ciclo en segundo plano sin bloquear la plataforma (HU-29.2)

El sistema SHALL despachar en segundo plano las notificaciones de hitos que afecten a todo un ciclo para que ni el coordinador ni otros usuarios queden bloqueados esperando el envío, y MUST no generar envíos cuando el ciclo no tenga destinatarios.

#### Scenario: Envío a todo el ciclo (HU-29.2 Escenario 1)
- **GIVEN** que hay 3.000 postulantes en el ciclo "Becas Ingeniería 2026-2"
- **WHEN** se dispara la notificación del resultado de evaluación del ciclo
- **THEN** cada uno de los 3.000 postulantes recibe su notificación con su resultado

#### Scenario: El coordinador no espera al envío masivo (HU-29.2 Escenario 2)
- **GIVEN** que se dispara un envío masivo de notificaciones para todo un ciclo
- **WHEN** el coordinador realiza otra operación en la plataforma
- **THEN** el coordinador continúa trabajando sin esperar a que termine el envío masivo

#### Scenario: Otros usuarios no se ven afectados durante el envío masivo (HU-29.2 Escenario 3)
- **GIVEN** que hay un envío masivo de notificaciones en curso para un ciclo
- **WHEN** un postulante de otro programa envía su postulación y un evaluador registra una evaluación
- **THEN** ambas operaciones se completan sin esperar a que finalice el envío masivo

#### Scenario: Ciclo sin destinatarios no genera envíos (HU-29.2 Escenario 6)
- **GIVEN** que el ciclo "Becas Salud 2026-2" no tiene postulantes registrados
- **WHEN** se dispara un envío masivo para ese ciclo
- **THEN** el sistema no genera ningún envío

### Requirement: Resiliencia, reintento selectivo y reanudación idempotente en envíos masivos (HU-29.2)

El sistema MUST identificar por destinatario los envíos entregados, pendientes y fallidos de un envío masivo para reintentar únicamente los fallidos, evitar duplicados ante disparos repetidos y reanudar desde los pendientes tras una interrupción.

#### Scenario: Falla parcial en envío masivo (HU-29.2 Escenario 4)
- **GIVEN** que en un envío masivo de 3.000 destinatarios fallan 50 envíos y 2.950 quedan entregados
- **WHEN** el sistema reintenta los envíos fallidos
- **THEN** solo se reintentan los 50 envíos fallidos y no se reenvía a los 2.950 ya entregados

#### Scenario: Disparo duplicado del mismo hito masivo (HU-29.2 Escenario 5)
- **GIVEN** que el hito de resultado de evaluación de un ciclo ya disparó notificaciones
- **WHEN** el mismo hito vuelve a dispararse por reproceso
- **THEN** cada postulante recibe su notificación una sola vez

#### Scenario: Interrupción y reanudación del envío masivo (HU-29.2 Escenario 7)
- **GIVEN** que un envío masivo de 3.000 destinatarios se interrumpe después de completar 1.000 envíos
- **WHEN** el proceso de envío se reanuda
- **THEN** se notifica únicamente a los 2.000 destinatarios pendientes sin reenviar a los 1.000 ya notificados

### Requirement: Configuración de días de anticipación para recordatorios por programa (HU-30.1)

El sistema SHALL permitir únicamente al coordinador de cada programa configurar uno o más momentos de anticipación expresados en días enteros mayores que cero antes del vencimiento, aplicando la configuración exclusivamente a su programa.

#### Scenario: Configurar dos momentos de anticipación (HU-30.1 Escenario 1)
- **GIVEN** que el programa "Becas Ingeniería" no tiene recordatorios configurados
- **WHEN** el coordinador de "Becas Ingeniería" configura 7 y 2 días antes del vencimiento y guarda
- **THEN** la configuración queda registrada con ambos momentos de anticipación

#### Scenario: Rechazar valor cero de anticipación (HU-30.1 Escenario 2)
- **GIVEN** que el coordinador configura los recordatorios de su programa
- **WHEN** indica 0 días de anticipación
- **THEN** el sistema no guarda la configuración y muestra "Indica cuántos días antes del vencimiento se envía el recordatorio."

#### Scenario: Rechazar valor negativo de anticipación (HU-30.1 Escenario 7)
- **GIVEN** que el coordinador configura los recordatorios de su programa
- **WHEN** indica -3 días de anticipación
- **THEN** el sistema no guarda la configuración y muestra "Indica cuántos días antes del vencimiento se envía el recordatorio."

#### Scenario: Cambiar momentos de anticipación configurados (HU-30.1 Escenario 3)
- **GIVEN** que "Becas Ingeniería" tiene configurados recordatorios a 7 y 2 días antes del vencimiento
- **WHEN** el coordinador cambia la configuración a 10 días antes y guarda
- **THEN** los siguientes recordatorios del programa salen a 10 días antes del vencimiento

#### Scenario: Coordinador de otro programa no configura recordatorios (HU-30.1 Escenario 10)
- **GIVEN** que Carla coordina "Becas Salud" y no coordina "Becas Ingeniería"
- **WHEN** intenta abrir o modificar la configuración de recordatorios de "Becas Ingeniería"
- **THEN** el sistema bloquea el acceso y responde "No tienes permiso para gestionar este programa."

### Requirement: Envío proactivo de recordatorios antes de vencimientos pendientes (HU-30.1)

El sistema SHALL enviar recordatorios por los canales del programa cuando llegue un momento de anticipación configurado para plazos pendientes de resubida de documento rechazado, ventana de renovación o reporte académico, indicando el plazo, la fecha límite en UTC-4 hasta las 23:59 y la acción esperada, sin enviarlo a quien ya cumplió ni duplicarlo.

#### Scenario: Recordatorio de reporte académico solo a quien no lo entregó (HU-30.1 Escenario 4)
- **GIVEN** que el programa tiene recordatorios a 7 y 2 días, la fecha límite de "Reporte académico 2026-2" es el 20/02/2027, Pedro no lo entregó y Lucía lo entregó el 10/02/2027
- **WHEN** llega el 13/02/2027 (UTC-4)
- **THEN** Pedro recibe un recordatorio con el plazo "Reporte académico 2026-2", la fecha 20/02/2027 hasta las 23:59 (UTC-4) y la acción "Entregar tu reporte académico"
- **AND** Lucía no recibe el recordatorio

#### Scenario: Recordatorio de ventana de renovación (HU-30.1 Escenario 5)
- **GIVEN** que la ventana de renovación cierra el 15/12/2026, el programa tiene recordatorio a 2 días y la beca Activa de Lucía no tiene solicitud de renovación
- **WHEN** llega el 13/12/2026 (UTC-4)
- **THEN** Lucía recibe un recordatorio para solicitar su renovación hasta las 23:59 (UTC-4) del 15/12/2026

#### Scenario: Recordatorio de documento rechazado pendiente de volver a subir (HU-30.1 Escenario 6)
- **GIVEN** que María tiene una constancia de ingresos rechazada con fecha límite 15/11/2026 y su programa tiene recordatorios a 7 y 2 días
- **WHEN** llega el 08/11/2026 (UTC-4)
- **THEN** María recibe un recordatorio para volver a subir el documento hasta las 23:59 (UTC-4) del 15/11/2026

#### Scenario: Reporte recibido por API no genera recordatorio (HU-30.1 Escenario 13)
- **GIVEN** que el reporte académico de Lucía con límite 20/02/2027 fue recibido por la integración de universidad el 05/02/2027
- **WHEN** llega el 13/02/2027 (UTC-4)
- **THEN** Lucía no recibe recordatorio de reporte académico

#### Scenario: Recordatorio no se envía dos veces para la misma anticipación (HU-30.1 Escenario 11)
- **GIVEN** que Pedro ya recibió el recordatorio de 7 días para "Reporte académico 2026-2"
- **WHEN** el proceso de recordatorios vuelve a ejecutarse
- **THEN** Pedro no recibe un segundo recordatorio para ese mismo momento de anticipación

#### Scenario: Falla el envío del recordatorio (HU-30.1 Escenario 12)
- **GIVEN** que corresponde enviar a María el recordatorio de un documento con fecha límite 15/11/2026
- **WHEN** el proveedor de correo rechaza el mensaje
- **THEN** el envío queda registrado como fallido y la fecha límite 15/11/2026 sigue visible en la plataforma

#### Scenario: El plazo sigue pendiente durante todo el día de vencimiento (HU-30.1 Escenario 14)
- **GIVEN** que el reporte académico vence el 20/02/2027, Pedro ya recibió los recordatorios de 7 y 2 días y aún no lo entregó
- **WHEN** son las 20:00 (UTC-4) del 20/02/2027
- **THEN** el plazo sigue vigente hasta las 23:59 (UTC-4) y no se envía un recordatorio adicional

### Requirement: Exclusión de estados finales e inclusión de becas Inactivas en recordatorios (HU-30.1)

El sistema MUST excluir de los recordatorios a las postulaciones en estado Retirada, No elegible o Rechazada y a las becas en estado Concluida o Revocada, y SHALL seguir enviando recordatorios de reporte académico y de ventana de renovación a las becas en estado Inactiva.

#### Scenario: Postulación retirada no recibe recordatorio (HU-30.1 Escenario 8)
- **GIVEN** que María retiró su postulación antes del momento de anticipación configurado
- **WHEN** llega el momento de recordar la resubida del documento
- **THEN** María no recibe recordatorio

#### Scenario: Beca revocada no recibe recordatorio de renovación (HU-30.1 Escenario 9)
- **GIVEN** que la beca de Pedro pasó a estado Revocada antes del momento de anticipación configurado
- **WHEN** llega el momento de recordar la ventana de renovación
- **THEN** Pedro no recibe recordatorio

#### Scenario: Beca Inactiva sigue recibiendo recordatorio de reporte académico (HU-30.1 Escenario 15)
- **GIVEN** que la beca de Pedro está en estado Inactiva por no renovar, el límite del reporte académico es el 20/02/2027 y el programa tiene recordatorios a 7 y 2 días
- **WHEN** llega el 13/02/2027 (UTC-4)
- **THEN** Pedro recibe el recordatorio del reporte académico

#### Scenario: Beca Inactiva recibe recordatorio de ventana de renovación del periodo siguiente (HU-30.1 Escenario 16)
- **GIVEN** que la beca de Lucía está en estado Inactiva por pausa vencida, la ventana de renovación del periodo 2027-1 cierra el 15/06/2027 y el programa tiene recordatorios a 7 y 2 días
- **WHEN** llega el 13/06/2027 (UTC-4)
- **THEN** Lucía recibe el recordatorio de la ventana de renovación hasta las 23:59 (UTC-4) del 15/06/2027

### Requirement: Vista web de configuración de canales por programa con correo fijo (HU-29.1)

La interfaz web SHALL permitir al coordinador gestionar los canales adicionales de notificación de cada uno de sus programas manteniendo el correo electrónico siempre activo e irremovible, mostrando el aviso literal cuando se intenta desactivar el correo o cuando se carece de permiso sobre el programa.

#### Scenario: Activar y desactivar un canal adicional desde la vista del programa (HU-29.1 Escenarios 4 y 10)
- **GIVEN** que un coordinador accede a la vista de notificaciones de un programa que gestiona con solo correo activo
- **WHEN** activa un canal adicional y guarda la configuración, y luego lo desactiva y vuelve a guardar
- **THEN** la interfaz refleja los canales activos confirmados tras cada guardado sin alterar otros programas

#### Scenario: Intento de desactivar el correo electrónico en la vista (HU-29.1 Escenario 5)
- **GIVEN** que el coordinador visualiza los canales de notificación de su programa
- **WHEN** intenta desactivar el correo electrónico o el sistema rechaza la omisión del correo
- **THEN** el correo permanece activo y la interfaz muestra "El correo electrónico es el canal mínimo y no se puede desactivar."

#### Scenario: Bloqueo de acceso para un programa no coordinado (HU-29.1 Escenario 7)
- **GIVEN** que un coordinador intenta consultar o modificar la configuración de un programa que no coordina
- **WHEN** la plataforma rechaza la operación por falta de permiso
- **THEN** la vista impide editar la configuración y muestra "No tienes permiso para gestionar este programa."

### Requirement: Vista web de configuración de días de anticipación de recordatorios (HU-30.1)

La interfaz web SHALL permitir al coordinador definir, modificar y guardar uno o más días enteros mayores que cero de anticipación para los recordatorios de su programa, rechazando valores iguales o menores que cero con el mensaje literal definido y comunicando los vencimientos en UTC-4 hasta las 23:59.

#### Scenario: Guardar y actualizar momentos de anticipación válidos (HU-30.1 Escenarios 1 y 3)
- **GIVEN** que el coordinador abre la sección de recordatorios de un programa que gestiona
- **WHEN** configura 7 y 2 días de anticipación y guarda, y posteriormente los actualiza a 10 días
- **THEN** la interfaz muestra la lista ordenada de días configurados y confirma el guardado

#### Scenario: Rechazar anticipación cero o negativa en el formulario (HU-30.1 Escenarios 2 y 7)
- **GIVEN** que el coordinador edita los días de anticipación de recordatorios de su programa
- **WHEN** ingresa 0 o -3 días e intenta guardar
- **THEN** la interfaz no envía la actualización y muestra "Indica cuántos días antes del vencimiento se envía el recordatorio."

### Requirement: Disparo no bloqueante de envíos masivos y trazabilidad con reintento selectivo (HU-29.2, HU-29.1)

La interfaz web SHALL permitir al coordinador disparar un envío masivo por ciclo sin bloquear la navegación ni otras tareas, consultar la trazabilidad por destinatario diferenciando estados pendiente, entregado y fallido, y ejecutar el reintento selectivo únicamente sobre los envíos fallidos de un lote.

#### Scenario: Disparo no bloqueante de envío masivo por ciclo (HU-29.2 Escenarios 2 y 6)
- **GIVEN** que el coordinador solicita un envío masivo para un ciclo de su programa
- **WHEN** el sistema acepta el lote en segundo plano o informa que el ciclo no tiene destinatarios
- **THEN** la interfaz muestra el resultado del encolado sin bloquear la pantalla y permite continuar trabajando de inmediato

#### Scenario: Trazabilidad por estado y reintento selectivo de fallidos (HU-29.1 Escenario 8, HU-29.2 Escenario 4)
- **GIVEN** que la vista de trazabilidad lista registros de envío en estados pendiente, entregado y fallido para un lote
- **WHEN** el coordinador filtra los registros y acciona el reintento sobre los fallidos de ese lote
- **THEN** la interfaz solicita el reintento solo de los envíos fallidos y actualiza el resumen de entregas sin reenviar a los ya entregados

### Requirement: Acceso por rol y adaptabilidad de la vista de notificaciones (RF-29, RF-30)

La navegación principal SHALL ofrecer la sección de notificaciones únicamente a la coordinación y la interfaz SHALL permanecer completamente utilizable desde 20 rem (320 px) de ancho con medidas relativas y sin desplazamiento horizontal.

#### Scenario: Visibilidad en navegación según rol
- **GIVEN** que un usuario inicia sesión en la plataforma
- **WHEN** la barra de navegación construye sus secciones disponibles
- **THEN** la sección de notificaciones aparece disponible para la coordinación y no para postulantes, becarios ni otros roles no autorizados

#### Scenario: Uso completo en pantalla angosta
- **GIVEN** que un coordinador abre la sección de notificaciones en un dispositivo de 320 px de ancho
- **WHEN** consulta la configuración y la trazabilidad de envíos
- **THEN** puede operar todos los controles y leer los registros en formato adaptable sin desplazamiento horizontal

### Requirement: Avisar al comité de nuevas asignaciones y del cierre de la evaluación (HU-31.1)

El sistema SHALL avisar al evaluador asignado y recordar el cierre a miembros con asignaciones vigentes del ciclo, respetando sustituciones y manteniendo la consulta si falla el envío.

#### Scenario: HU-31.1 E1 — Aviso al asignar

- **GIVEN** Luis es miembro del comité de "Becas Ingeniería 2026-2"
- **WHEN** el coordinador le asigna la postulación de María Pérez
- **THEN** Luis recibe un aviso que identifica el programa "Becas Ingeniería 2026-2" y la postulación de María Pérez

#### Scenario: HU-31.1 E2 — Cada evaluador asignado recibe su aviso

- **GIVEN** Luis y Ana son miembros del comité de "Becas Ingeniería 2026-2"
- **WHEN** el coordinador asigna la postulación de María Pérez a ambos
- **THEN** Luis y Ana reciben cada uno su aviso

#### Scenario: HU-31.1 E3 — Sin aviso para quien no fue asignado

- **GIVEN** Pedro es miembro del mismo comité pero no fue asignado a la postulación de María Pérez
- **WHEN** el coordinador asigna esa postulación a Luis y Ana
- **THEN** Pedro no recibe ningún aviso sobre esa postulación

#### Scenario: HU-31.1 E4 — Recordatorio antes del cierre

- **GIVEN** la evaluación de "Becas Ingeniería 2026-2" cierra el 20-oct-2026, la anticipación configurada es 2 días y Luis tiene postulaciones asignadas sin evaluar en ese ciclo
- **WHEN** llega el 18-oct-2026
- **THEN** Luis recibe un recordatorio que indica el programa "Becas Ingeniería 2026-2" y la fecha de cierre 20-oct-2026 hasta las 23:59 (UTC-4)

#### Scenario: HU-31.1 E5 — Sin asignaciones, sin recordatorio

- **GIVEN** Pedro es miembro del comité de "Becas Ingeniería 2026-2" pero no tiene postulaciones asignadas en ese ciclo
- **WHEN** llega el momento del recordatorio
- **THEN** Pedro no recibe recordatorio de ese ciclo

#### Scenario: HU-31.1 E6 — Un recordatorio por ciclo

- **GIVEN** Luis tiene asignaciones sin evaluar en "Becas Ingeniería 2026-2" (cierre 20-oct-2026) y en "Becas Salud 2026-2" (cierre 27-oct-2026)
- **WHEN** llega el momento de cada recordatorio
- **THEN** Luis recibe dos recordatorios, cada uno con su programa y su fecha de cierre

#### Scenario: HU-31.1 E7 — Evaluador retirado del comité

- **GIVEN** Luis tenía asignada la postulación de María Pérez en "Becas Ingeniería 2026-2" y el coordinador lo retiró del comité antes del momento del recordatorio
- **WHEN** llega el momento del recordatorio de cierre
- **THEN** Luis no recibe el recordatorio de ese ciclo

#### Scenario: HU-31.1 E8 — Aislamiento entre ciclos del mismo programa

- **GIVEN** Luis tuvo asignaciones en el ciclo 2026-1 de "Becas Ingeniería" y no tiene ninguna en el ciclo 2026-2
- **WHEN** se envían los recordatorios del ciclo 2026-2
- **THEN** Luis no recibe recordatorio de ese ciclo

#### Scenario: HU-31.1 E9 — Falla el envío del aviso de asignación

- **GIVEN** el coordinador asigna la postulación de María Pérez a Luis en "Becas Ingeniería 2026-2"
- **WHEN** el envío del aviso a Luis falla
- **THEN** el envío queda registrado como fallido, la asignación se mantiene y la postulación aparece en la lista de postulaciones asignadas de Luis (HU-08.1)

#### Scenario: HU-31.1 E10 — Falla el envío del recordatorio de cierre

- **GIVEN** llega el momento del recordatorio de cierre para Luis en "Becas Ingeniería 2026-2" (cierre 20-oct-2026)
- **WHEN** el envío del recordatorio falla
- **THEN** el envío queda registrado como fallido, la fecha de cierre sigue siendo 20-oct-2026 y sigue visible para Luis en la plataforma

#### Scenario: HU-31.1 E11 — El recordatorio de cierre no se envía dos veces

- **GIVEN** Luis ya recibió el recordatorio de cierre de "Becas Ingeniería 2026-2" para el momento de anticipación configurado
- **WHEN** el proceso de recordatorios corre de nuevo para ese mismo momento
- **THEN** Luis no recibe un segundo recordatorio de ese ciclo

#### Scenario: HU-31.1 E12 — El aviso va al evaluador que toma el lugar del que declaró conflicto

- **GIVEN** Luis tenía asignada la postulación de María Pérez en "Becas Ingeniería 2026-2" y declaró un conflicto de interés con ella, por lo que la postulación quedó pendiente de reasignación (HU-06.2)
- **WHEN** el coordinador asigna a Elena, miembro del mismo comité sin conflicto declarado, en lugar de Luis
- **THEN** Elena recibe el aviso con el programa "Becas Ingeniería 2026-2" y la postulación de María Pérez, y Luis no recibe ningún aviso sobre esa postulación

#### Scenario: HU-31.1 E13 — El evaluador reemplazado no recibe el recordatorio del ciclo

- **GIVEN** la única postulación asignada a Luis en "Becas Ingeniería 2026-2" pasó a Elena tras el conflicto de interés de Luis, y Elena no ha enviado su evaluación
- **WHEN** llega el momento del recordatorio de cierre del ciclo
- **THEN** Elena recibe el recordatorio y Luis no, porque ya no tiene asignaciones vigentes en ese ciclo
