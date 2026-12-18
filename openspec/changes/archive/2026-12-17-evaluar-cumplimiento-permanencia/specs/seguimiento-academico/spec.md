# Spec Delta

## ADDED Requirements

### Requirement: Lista de reportes académicos pendientes de evaluación del coordinador (HU-25.1)

Cada reporte académico recibido SHALL quedar en la lista de pendientes de evaluación del coordinador del programa de la beca hasta que se registre su evaluación. Si el coordinador no tiene reportes sin evaluar, el sistema MUST mostrar "No hay reportes académicos pendientes de evaluar." (HU-25.1).

#### Scenario: Sin reportes pendientes
- **GIVEN** que no hay reportes académicos sin evaluar en "Becas Ingeniería"
- **WHEN** el coordinador abre la lista de pendientes de evaluación
- **THEN** el sistema muestra "No hay reportes académicos pendientes de evaluar."

#### Scenario: El reporte evaluado sale de la lista de pendientes
- **GIVEN** que el reporte de 2026-2 de Pedro está en la lista de pendientes de evaluación de "Becas Ingeniería"
- **WHEN** el coordinador registra su evaluación
- **THEN** el reporte de Pedro deja de aparecer en la lista de pendientes de evaluación

### Requirement: La evaluación es igual para las tres vías de entrada del reporte (HU-25.1)

El reporte académico SHALL quedar pendiente de evaluación y MUST poder evaluarse de la misma forma sin importar si lo entregó el becario (HU-24.1), lo registró el enlace de la universidad (HU-24.2) o llegó por API desde la universidad (HU-24.3) (HU-25.1).

#### Scenario: Evaluación de un reporte recibido por API
- **GIVEN** que el reporte de 2026-2 de Lucía llegó por API desde la Universidad del Norte (HU-24.3) y "Becas Ingeniería" tiene la condición "Promedio mínimo 14"
- **WHEN** el coordinador abre la lista de pendientes de evaluación de su programa
- **THEN** el reporte de Lucía aparece en la lista y puede evaluarse igual que uno entregado por el becario

### Requirement: El reporte se evalúa frente a las condiciones de permanencia del programa (HU-25.1)

Al abrir un reporte pendiente, el sistema SHALL mostrarlo junto a las condiciones de permanencia definidas para el programa de la beca, y el coordinador MUST indicar para cada una si se cumple o no (HU-25.1).

#### Scenario: Reporte junto a las condiciones del programa
- **GIVEN** que "Becas Ingeniería" tiene la condición "Promedio mínimo 14" y Pedro entregó su reporte de 2026-2 con promedio 16,5
- **WHEN** el coordinador abre el reporte de Pedro desde la lista de pendientes
- **THEN** el sistema muestra el reporte de Pedro junto a la condición "Promedio mínimo 14" para marcarla como cumplida o no cumplida

### Requirement: Becario que cumple las condiciones de permanencia (HU-25.1)

Si el coordinador marca todas las condiciones de permanencia como cumplidas, la evaluación SHALL quedar registrada como "Cumple" con su autor y su fecha, y MUST NOT abrir ninguna consecuencia (HU-25.1).

#### Scenario: Becario que cumple
- **GIVEN** que Pedro entregó su reporte de 2026-2 con promedio 16,5 y la condición es "Promedio mínimo 14"
- **WHEN** el coordinador marca la condición como cumplida
- **THEN** la evaluación queda registrada como "Cumple" y no se abre ninguna consecuencia

### Requirement: Becario que no cumple queda pendiente de consecuencia (HU-25.1)

Si el coordinador marca al menos una condición de permanencia como no cumplida, la evaluación SHALL quedar registrada como "No cumple" con su autor y su fecha, y MUST quedar pendiente de aplicar la consecuencia según la política del programa (HU-25.1, HU-25.2). Detectar el incumplimiento MUST NOT cambiar por sí solo el estado de la beca.

#### Scenario: Becario que no cumple
- **GIVEN** que Lucía entregó su reporte de 2026-2 con promedio 12
- **WHEN** el coordinador marca "Promedio mínimo 14" como no cumplida
- **THEN** la evaluación queda registrada como "No cumple" y queda pendiente aplicar la consecuencia

#### Scenario: El incumplimiento no cambia el estado de la beca
- **GIVEN** que la beca de Lucía está *Activa* y su reporte de 2026-2 está pendiente de evaluación
- **WHEN** el coordinador registra la evaluación como "No cumple"
- **THEN** la beca de Lucía sigue *Activa* hasta que se aplique una consecuencia

### Requirement: Cada condición de permanencia debe marcarse (HU-25.1)

El sistema MUST NOT registrar una evaluación en la que alguna condición de permanencia del programa quede sin marcar como cumplida o no cumplida, y SHALL mostrar "Indica si se cumple cada condición de permanencia." (HU-25.1).

#### Scenario: Evaluación incompleta
- **GIVEN** que el programa tiene dos condiciones de permanencia
- **WHEN** el coordinador marca solo una y guarda
- **THEN** el sistema no registra la evaluación y muestra "Indica si se cumple cada condición de permanencia."

### Requirement: Una sola evaluación válida por reporte académico (HU-25.1)

Cada reporte académico SHALL tener como máximo una evaluación registrada. Si dos sesiones intentan evaluar el mismo reporte casi al mismo tiempo, el sistema MUST conservar una sola evaluación válida y rechazar el segundo intento (HU-25.1).

#### Scenario: Evaluación concurrente del mismo reporte
- **GIVEN** que el reporte académico de 2026-2 de Pedro está pendiente de evaluación
- **WHEN** dos sesiones intentan registrar evaluaciones distintas de ese mismo reporte casi al mismo tiempo
- **THEN** el sistema registra una sola evaluación válida para ese reporte y rechaza el segundo intento

### Requirement: La evaluación queda registrada de forma permanente (HU-25.1)

Cada evaluación de cumplimiento SHALL quedar registrada de forma permanente con su autor, su fecha, el resultado de cada condición y el resultado global, y MUST NOT poder editarse ni eliminarse después (HU-25.1, RF-35).

#### Scenario: Evaluación registrada con autor y fecha
- **GIVEN** que el coordinador de "Becas Ingeniería" evaluó el reporte de 2026-2 de Lucía como "No cumple"
- **WHEN** se consulta el registro de decisiones de la beca de Lucía
- **THEN** la evaluación aparece con el coordinador que la registró, la fecha, la condición "Promedio mínimo 14" no cumplida y el resultado "No cumple"

### Requirement: El coordinador evalúa solo los reportes de sus propios programas (HU-25.1)

El coordinador SHALL ver la lista de pendientes, los reportes y las condiciones de permanencia, y registrar evaluaciones, únicamente de los programas de los que es responsable. El alcance MUST aplicarse a los datos consultados, no solo a la interfaz (HU-25.1, RF-37).

#### Scenario: Evaluaciones pendientes de un programa ajeno
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la lista de evaluaciones pendientes de "Becas Ingeniería"
- **THEN** el sistema no se la muestra y Carla no ve los reportes académicos ni las condiciones de permanencia de ese programa

#### Scenario: Evaluar un reporte de un programa ajeno
- **GIVEN** que Carla es coordinadora de "Becas Salud" y el reporte de 2026-2 de Lucía pertenece a "Becas Ingeniería"
- **WHEN** Carla intenta registrar la evaluación de ese reporte
- **THEN** el sistema no registra la evaluación y no le revela el reporte de Lucía
