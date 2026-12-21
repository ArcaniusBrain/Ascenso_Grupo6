# Spec Delta — registro-decisiones

## ADDED Requirements

### Requirement: Dirección exporta para auditoría desde la plataforma (HU-36.1)

La plataforma SHALL ofrecer a Dirección, con su sesión verificada en dos pasos, una sección de exportación para auditoría donde elige qué exportar (el uso de los fondos o el registro de decisiones) y el alcance (un programa o todos los programas), y luego descarga el archivo generado. La plataforma MUST NOT pedir un código de un solo uso para exportar.

#### Scenario: Exportar el uso de fondos de un programa desde la plataforma (HU-36.1 Escenario 1)
- **GIVEN** que "Becas Ingeniería" tiene 20.000 USD comprometidos, 8.000 USD desembolsados y 12.000 USD disponibles
- **WHEN** Dirección elige "Uso de los fondos" y "Becas Ingeniería", exporta y descarga el archivo
- **THEN** el archivo muestra esas tres cifras y cada desembolso con fecha, monto, método y destinatario

#### Scenario: Exportar decisiones desde la plataforma (HU-36.1 Escenario 4)
- **GIVEN** que "Becas Ingeniería" tiene 3 decisiones registradas
- **WHEN** Dirección elige "Registro de decisiones" y "Becas Ingeniería", exporta y descarga el archivo
- **THEN** el archivo muestra las 3 decisiones con tipo, caso, quién, cuándo y por qué

### Requirement: Exportación para auditoría solo para Dirección en la plataforma (HU-36.1)

La sección de exportación para auditoría MUST NOT ofrecerse a otros roles, y quien no tenga la función de Dirección MUST ver la exportación negada sin que se genere ni se descargue ningún archivo (RF-37, ver HU-37.1).

#### Scenario: Rol sin esa función no puede exportar (HU-36.1 Escenario 8)
- **GIVEN** que Laura es coordinadora de "Becas Ingeniería" y no tiene la función de Dirección
- **WHEN** navega por la plataforma o abre directamente la dirección de la exportación para auditoría e intenta exportar el uso de fondos de "Becas Ingeniería"
- **THEN** la sección no aparece en su navegación y el sistema le niega la exportación
- **AND** no se genera ni se descarga ningún archivo

### Requirement: Los mensajes de la exportación para auditoría se muestran tal cual (HU-36.1)

La plataforma SHALL mostrar tal cual los mensajes del sistema cuando no hay decisiones para exportar, cuando el programa no existe y cuando la generación falla, y en esos casos MUST NOT ofrecer ningún archivo para descargar.

#### Scenario: Sin decisiones (HU-36.1 Escenario 5)
- **GIVEN** que "Becas Salud" no tiene decisiones registradas
- **WHEN** Dirección intenta exportar su registro de decisiones desde la plataforma
- **THEN** la plataforma muestra "No hay decisiones registradas para exportar."
- **AND** no ofrece ningún archivo para descargar

#### Scenario: Programa inexistente (HU-36.1 Escenario 7)
- **GIVEN** que Dirección elige exportar el uso de fondos de un programa con un identificador que no existe
- **WHEN** confirma la exportación
- **THEN** la plataforma muestra "El programa indicado no existe."
- **AND** no ofrece ningún archivo para descargar

#### Scenario: Falla al exportar (HU-36.1 Escenario 3)
- **GIVEN** que Dirección pidió la exportación del uso de fondos de todos los programas
- **WHEN** el sistema no logra generarla
- **THEN** no se descarga ningún archivo y la plataforma muestra "No se pudo generar la exportación. Intenta de nuevo."

### Requirement: La exportación para auditoría no bloquea la plataforma (HU-36.1)

Mientras la exportación se prepara, la plataforma SHALL indicar «La exportación se está generando.» y MUST permitir a Dirección abrir otras pantallas sin esperar. Al volver a la sección durante la misma sesión, la plataforma SHALL retomar el seguimiento de la exportación y, cuando esté lista, ofrecer su descarga sin recargar la página.

#### Scenario: Exportación en preparación (HU-36.1 Escenario 9)
- **GIVEN** que Dirección solicitó la exportación del registro de decisiones de "Becas Ingeniería" y el sistema todavía no terminó de generar el archivo
- **WHEN** Dirección abre la pantalla de programas
- **THEN** esa pantalla se muestra sin esperar a que termine la exportación
- **AND** al volver a la exportación para auditoría, la exportación sigue indicando "La exportación se está generando." hasta que el archivo esté listo
