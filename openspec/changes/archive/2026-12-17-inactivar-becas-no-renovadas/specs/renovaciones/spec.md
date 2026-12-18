# Spec Delta

## Purpose

Gestiona la renovación de las becas: las ventanas de renovación que cada programa define por periodo académico, las solicitudes de renovación de los becarios con su compromiso de presupuesto, su evaluación por el coordinador y la resolución de las becas no renovadas (RF-26).

## ADDED Requirements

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
