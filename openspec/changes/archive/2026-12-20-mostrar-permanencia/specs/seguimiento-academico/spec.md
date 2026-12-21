# Spec Delta — seguimiento-academico

## ADDED Requirements

### Requirement: Bandeja de reportes por evaluar en la plataforma (HU-25.1)

La plataforma SHALL ofrecer al coordinador una bandeja con los reportes académicos pendientes de evaluación de sus programas, sin importar por cuál de las tres vías llegaron, con el becario, el programa, el periodo, la vía de entrega, la fecha de entrega y la marca de entrega tardía. Cada reporte SHALL poder abrirse para evaluarlo. La bandeja MUST NOT mostrar reportes de programas de los que el coordinador no es responsable.

#### Scenario: Sin reportes pendientes (HU-25.1 Escenario 6)
- **GIVEN** que no hay reportes académicos sin evaluar en "Becas Ingeniería"
- **WHEN** el coordinador abre la lista de pendientes de evaluación
- **THEN** la plataforma muestra "No hay reportes académicos pendientes de evaluar."

#### Scenario: Reporte recibido por API en la bandeja (HU-25.1 Escenario 11)
- **GIVEN** que el reporte de 2026-2 de Lucía llegó por API desde la Universidad del Norte y "Becas Ingeniería" tiene la condición "Promedio mínimo 14"
- **WHEN** el coordinador abre la lista de pendientes de evaluación de su programa
- **THEN** el reporte de Lucía aparece en la lista y puede abrirse para evaluarlo igual que uno entregado por el becario

#### Scenario: Pendientes de un programa ajeno (HU-25.1 Escenario 10)
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la lista de evaluaciones pendientes de "Becas Ingeniería" o un reporte de ese programa
- **THEN** la plataforma no se los muestra y Carla no ve los reportes académicos ni las condiciones de permanencia de ese programa

### Requirement: Evaluación de cada condición de permanencia en la plataforma (HU-25.1)

Al abrir un reporte pendiente, la plataforma SHALL mostrarlo junto a las condiciones de permanencia vigentes del programa y SHALL pedir que cada condición se marque como cumplida o no cumplida, sin marca previa. Al registrar, la plataforma SHALL mostrar el resultado («Cumple» o «No cumple») y, si alguna condición no se cumple, SHALL indicar que queda pendiente aplicar la consecuencia. Los mensajes del sistema MUST mostrarse tal cual.

#### Scenario: Becario que cumple (HU-25.1 Escenario 3)
- **GIVEN** que Pedro entregó su reporte de 2026-2 con promedio 16,5 y la condición es "Promedio mínimo 14"
- **WHEN** el coordinador marca la condición como cumplida y registra la evaluación
- **THEN** la plataforma muestra la evaluación registrada como "Cumple" y no indica ninguna consecuencia pendiente

#### Scenario: Becario que no cumple (HU-25.1 Escenario 4)
- **GIVEN** que Lucía entregó su reporte de 2026-2 con promedio 12
- **WHEN** el coordinador marca "Promedio mínimo 14" como no cumplida y registra la evaluación
- **THEN** la plataforma muestra la evaluación registrada como "No cumple" e indica que queda pendiente aplicar la consecuencia

#### Scenario: Evaluación incompleta (HU-25.1 Escenario 5)
- **GIVEN** que el programa tiene dos condiciones de permanencia
- **WHEN** el coordinador marca solo una y registra
- **THEN** la plataforma no registra la evaluación y muestra "Indica si se cumple cada condición de permanencia."

#### Scenario: Evaluación concurrente del mismo reporte (HU-25.1 Escenario 8)
- **GIVEN** que el reporte académico de 2026-2 de Pedro está pendiente de evaluación y dos sesiones lo tienen abierto
- **WHEN** ambas registran evaluaciones distintas casi al mismo tiempo
- **THEN** la plataforma muestra en la segunda sesión que el reporte ya fue evaluado y presenta la única evaluación válida

### Requirement: Condiciones de permanencia en el detalle de la beca del becario (HU-25.2)

En el detalle de su propia beca, la plataforma SHALL mostrar al becario el resultado de su última evaluación de permanencia con una fila por condición evaluada y su resultado, el periodo, y, si no cumplió, la condición incumplida, la consecuencia aplicada y el siguiente paso. SHALL mostrar también las evaluaciones de periodos anteriores. La plataforma MUST NOT mostrar la justificación interna del coordinador ni información de becas ajenas.

#### Scenario: Condición incumplida visible (HU-25.2 Escenario 4)
- **GIVEN** que a Lucía se le aplicó una suspensión por no cumplir "Promedio mínimo 14" en 2026-2
- **WHEN** Lucía abre el detalle de su beca
- **THEN** ve "Promedio mínimo 14", el periodo 2026-2, la consecuencia "Suspensión" y el siguiente paso "Presentar plan de recuperación académica"

#### Scenario: Becario que cumple (HU-25.2 Escenario 5)
- **GIVEN** que la evaluación de Pedro en 2026-2 fue "Cumple"
- **WHEN** Pedro abre el detalle de su beca
- **THEN** ve que cumple las condiciones de permanencia de 2026-2, cada condición marcada como cumplida y ningún incumplimiento

#### Scenario: Solo su propia información (HU-25.2 Escenario 6)
- **GIVEN** que a Lucía se le aplicó una consecuencia
- **WHEN** Pedro, becario del mismo programa, consulta su beca
- **THEN** no ve información del incumplimiento de Lucía

#### Scenario: Detalle de una beca revocada (HU-25.2 Escenario 9)
- **GIVEN** que la beca de Lucía fue revocada como consecuencia de un incumplimiento
- **WHEN** Lucía abre el detalle de su beca
- **THEN** la plataforma indica que la beca no puede reactivarse y que, para continuar, debe postular de nuevo
