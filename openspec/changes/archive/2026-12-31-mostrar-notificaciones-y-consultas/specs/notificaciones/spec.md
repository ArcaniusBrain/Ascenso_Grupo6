# notificaciones Delta Specification

## Purpose

Ampliar la especificación de notificaciones y recordatorios (RF-29 y RF-30: HU-29.1, HU-29.2 y HU-30.1) con el comportamiento observable en la interfaz web para que la coordinación configure canales por programa, días de anticipación de recordatorios, dispare envíos masivos por ciclo sin bloqueo y realice seguimiento de entregas con reintento selectivo de fallidos.

## ADDED Requirements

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
