# reportes Specification

## Purpose

Reportería de la Fundación construida sobre modelos de lectura separados de la operación diaria: reporte consolidado institucional para Dirección y, más adelante, los demás reportes y el panel del área de comunicaciones y reportería.

## Requirements

### Requirement: Vista general consolidada de todos los programas (HU-34.1)

El sistema SHALL mostrar a Dirección, para todos los programas, el total de postulantes, los becarios activos, el presupuesto gestionado y el presupuesto desembolsado. Si la Fundación no tiene ningún programa registrado, el reporte MUST mostrar las cuatro cifras en 0.

#### Scenario: Vista general (HU-34.1 Escenario 1)
- **GIVEN** que hay 2 programas con 120 postulantes, cada uno con una sola postulación, 30 becas de 30 personas distintas, todas Activa, 50.000 USD de presupuesto y 12.000 USD desembolsados y confirmados
- **WHEN** Dirección abre el reporte consolidado
- **THEN** ve 120 postulantes, 30 becarios activos, 50.000 USD gestionados y 12.000 USD desembolsados

#### Scenario: Sin programas registrados (HU-34.1 Escenario 9)
- **GIVEN** que la Fundación no tiene ningún programa registrado
- **WHEN** Dirección abre el reporte consolidado
- **THEN** ve 0 postulantes, 0 becarios activos, 0 USD gestionados y 0 USD desembolsados

### Requirement: El presupuesto desembolsado solo incluye desembolsos confirmados (HU-34.1)

El presupuesto desembolsado del reporte SHALL sumar únicamente los desembolsos confirmados. Un desembolso marcado como fallido o devuelto que no está resuelto MUST NOT sumar al presupuesto desembolsado (ver HU-20.1 y HU-20.2).

#### Scenario: Desembolso fallido no cuenta (HU-34.1 Escenario 2)
- **GIVEN** que un desembolso de 500 USD está marcado como fallido y no está resuelto (HU-20.2)
- **WHEN** Dirección abre el reporte consolidado
- **THEN** esos 500 USD no suman al presupuesto desembolsado

### Requirement: Becario activo derivado del estado de la beca (HU-34.1)

La cifra de becarios activos SHALL calcularse desde el estado de cada beca en el periodo consultado, no desde una marca independiente. Una beca *Activa* MUST contar; una beca *Inactiva* MUST NOT contar. Como *Inactiva* no es un estado final (C3), una beca que vuelve a *Activa* MUST contar de nuevo en el periodo en que esté *Activa*.

#### Scenario: Una beca Inactiva no cuenta como becario activo (HU-34.1 Escenario 11)
- **GIVEN** que en 2026-2 hay 30 becas Activa de 30 personas distintas y 5 becas que quedaron *Inactiva* porque no se renovaron para ese periodo
- **WHEN** Dirección abre el reporte consolidado de 2026-2
- **THEN** ve 30 becarios activos y las 5 becas *Inactiva* no suman a esa cifra

#### Scenario: Una beca que vuelve de Inactiva a Activa cuenta de nuevo como becario activo (HU-34.1 Escenario 12)
- **GIVEN** que en 2026-2 hay 25 becas Activa de 25 personas distintas y una beca que estuvo *Inactiva* en 2026-1 volvió a *Activa* para 2026-2
- **WHEN** Dirección abre el reporte consolidado de 2026-2
- **THEN** ve 26 becarios activos, incluida la beca que volvió de *Inactiva* a *Activa*

### Requirement: Desglose por periodo del calendario académico (HU-34.1)

Dirección SHALL poder desglosar el reporte por un periodo del calendario académico (RF-38, ver HU-38.1), incluidos los periodos anteriores al actual. Si el periodo no existe en el calendario académico, el sistema MUST indicarlo con el mensaje «El periodo <código> no existe en el calendario académico.» y MUST NOT mostrar cifras de otro periodo.

#### Scenario: Desglose por periodo (HU-34.1 Escenario 4)
- **GIVEN** que hubo 80 postulantes en 2026-1 y 120 en 2026-2
- **WHEN** Dirección desglosa el reporte por el periodo 2026-1
- **THEN** ve 80 postulantes

#### Scenario: Desglose por un periodo que no existe en el calendario académico (HU-34.1 Escenario 8)
- **GIVEN** que el periodo "2028-1" no está registrado en el calendario académico (HU-38.1)
- **WHEN** Dirección desglosa el reporte consolidado por "2028-1"
- **THEN** el sistema muestra "El periodo 2028-1 no existe en el calendario académico." y no muestra cifras

### Requirement: Desglose por universidad y carrera desde la copia de la postulación (HU-34.1)

Dirección SHALL poder desglosar los postulantes y los becarios activos por universidad y por carrera de los convenios (RF-14, ver HU-14.1). El desglose MUST usar la universidad y la carrera de la copia que guardó cada postulación al enviarse, no el perfil actual del postulante.

#### Scenario: Desglose por universidad (HU-34.1 Escenario 5)
- **GIVEN** que hay 20 becas Activa de 20 estudiantes distintos de UCAB y 10 de otra universidad aliada, y ninguna beca en otro estado
- **WHEN** Dirección desglosa por la universidad UCAB
- **THEN** ve 20 becarios activos

### Requirement: Aviso de desglose sin datos (HU-34.1)

Cuando el valor elegido para el desglose no tiene datos, el sistema SHALL indicar que no hay datos para ese periodo, universidad o carrera. Para una carrera, el mensaje MUST ser «No hay datos para la carrera <nombre>.».

#### Scenario: Desglose por carrera sin datos (HU-34.1 Escenario 6)
- **GIVEN** que ninguna postulación es de la carrera "Arquitectura"
- **WHEN** Dirección desglosa por esa carrera
- **THEN** el sistema muestra "No hay datos para la carrera Arquitectura."

### Requirement: Preparación en segundo plano sin afectar la operación diaria (HU-34.1)

El sistema SHALL preparar el reporte en segundo plano, a partir de una ruta de lectura separada de la transaccional. Mientras el reporte se prepara, MUST indicar «El reporte se está preparando.», y las postulaciones, evaluaciones, desembolsos y demás pantallas MUST completarse sin esperar al reporte.

#### Scenario: La operación diaria no se detiene (HU-34.1 Escenario 3)
- **GIVEN** que Dirección está generando el reporte consolidado
- **WHEN** en ese momento un postulante envía su postulación y finanzas confirma un desembolso
- **THEN** ambas operaciones se completan sin esperar a que termine el reporte

#### Scenario: Reporte en preparación (HU-34.1 Escenario 10)
- **GIVEN** que Dirección abrió el reporte consolidado institucional y el sistema todavía no terminó de reunir la información
- **WHEN** Dirección abre la pantalla de programas
- **THEN** esa pantalla se muestra sin esperar a que termine el reporte, y el reporte sigue indicando "El reporte se está preparando."

### Requirement: Acceso al reporte consolidado limitado a Dirección (HU-34.1)

Solo Dirección SHALL abrir el reporte consolidado institucional; cualquier otro rol MUST recibir acceso denegado sin ver cifras (RF-34, RF-37, ver HU-37.1). Consultar el reporte MUST NOT exigir un código de verificación de un solo uso; basta la sesión verificada en dos pasos.

#### Scenario: Rol sin esa función no abre el reporte consolidado (HU-34.1 Escenario 7)
- **GIVEN** que Carla es coordinadora de "Becas Salud"
- **WHEN** intenta abrir el reporte consolidado institucional
- **THEN** el sistema le niega el acceso, consistente con RF-37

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
