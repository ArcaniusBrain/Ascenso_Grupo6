# Spec Delta — reportes

## ADDED Requirements

### Requirement: Dirección abre el reporte consolidado desde la plataforma (HU-34.1)

La plataforma SHALL ofrecer a Dirección, con su sesión verificada en dos pasos, una sección para abrir el reporte consolidado institucional. La sección MUST NOT ofrecerse a otros roles, y quien no tenga la función de Dirección MUST ver el acceso denegado sin cifras (RF-37, ver HU-37.1).

#### Scenario: Dirección ve la vista general al abrir la sección (HU-34.1 flujo pasos 1 a 4)
- **GIVEN** que Dirección inició sesión con verificación en dos pasos
- **WHEN** abre la sección del reporte consolidado institucional y pide el reporte
- **THEN** ve el total de postulantes, los becarios activos, el presupuesto gestionado y el presupuesto desembolsado de todos los programas

#### Scenario: Una coordinadora no encuentra ni abre la sección (HU-34.1 Escenario 7)
- **GIVEN** que Carla es coordinadora de "Becas Salud"
- **WHEN** navega por la plataforma o abre directamente la dirección de la sección
- **THEN** la sección no aparece en su navegación y, si la abre por dirección directa, el sistema le niega el acceso sin mostrar cifras

### Requirement: Desglose elegido entre los valores del calendario y de los convenios (HU-34.1)

La plataforma SHALL permitir a Dirección elegir desglosar por periodo, por universidad o por carrera, ofreciendo como valores los periodos del calendario académico (HU-38.1), incluidos los anteriores al actual, y las universidades y carreras de los convenios (HU-14.1).

#### Scenario: Desglose por periodo elegido de la lista (HU-34.1 Escenario 4)
- **GIVEN** que hubo 80 postulantes en 2026-1 y 120 en 2026-2, y ambos periodos están en el calendario académico
- **WHEN** Dirección elige desglosar por periodo y selecciona 2026-1
- **THEN** la plataforma muestra 80 postulantes

#### Scenario: Mensajes del reporte se muestran tal cual (HU-34.1 Escenarios 6 y 8)
- **GIVEN** que ninguna postulación es de la carrera "Arquitectura" y que el periodo "2028-1" no está en el calendario académico
- **WHEN** Dirección desglosa por la carrera "Arquitectura" o por el periodo "2028-1"
- **THEN** la plataforma muestra "No hay datos para la carrera Arquitectura." o "El periodo 2028-1 no existe en el calendario académico.", respectivamente, sin cifras de otro valor

### Requirement: La espera del reporte no bloquea la plataforma (HU-34.1)

Mientras el reporte se prepara, la plataforma SHALL mostrar «El reporte se está preparando.» y MUST permitir a Dirección navegar a otras pantallas sin esperar; al terminar, el reporte MUST mostrarse sin recargar la página.

#### Scenario: Reporte en preparación sin bloquear la navegación (HU-34.1 Escenario 10)
- **GIVEN** que Dirección pidió el reporte consolidado y el sistema todavía no terminó de reunir la información
- **WHEN** Dirección abre la pantalla de programas
- **THEN** esa pantalla se muestra sin esperar a que termine el reporte, y la sección del reporte sigue indicando "El reporte se está preparando."
