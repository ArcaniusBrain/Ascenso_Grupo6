# Spec Delta

## ADDED Requirements

### Requirement: La interfaz escala con el tamaño de letra de la persona

Las medidas de texto, espaciado, controles y anchos de la plataforma SHALL expresarse en unidades relativas (`rem` o `em`), de modo que la interfaz completa escale cuando la persona aumenta el tamaño de letra del navegador. Con el tamaño de letra por defecto, la interfaz SHALL verse igual que el diseño de Figma.

#### Scenario: Letra agrandada
- **GIVEN** que una persona configuró su navegador con letra de 24 px en lugar de 16 px
- **WHEN** abre cualquier pantalla de la plataforma
- **THEN** los textos, los botones y los márgenes crecen en la misma proporción, sin que el texto se corte ni se encime

### Requirement: La interfaz se adapta a pantallas angostas

Cada pantalla de la plataforma SHALL poder usarse completa desde 20 rem (320 px) de ancho, sin desplazamiento horizontal de la página. La navegación SHALL plegarse en un menú, y las tablas SHALL mostrarse como tarjetas con sus mismos datos y acciones.

#### Scenario: Teléfono
- **GIVEN** que un becario abre la plataforma en un teléfono de 360 px de ancho
- **WHEN** consulta su beca y sus desembolsos
- **THEN** ve toda la información y las acciones sin desplazar la página de lado

### Requirement: Confirmación con código de un solo uso en la plataforma (HU-20.1, HU-22.1, HU-25.2)

Las operaciones sensibles SHALL pedirse con un resumen de la operación y el código de un solo uso que el sistema envía a la persona, con la opción de reenviarlo, y SHALL mostrar tal cual el mensaje del sistema si el código no es válido o venció.

#### Scenario: Código incorrecto
- **GIVEN** que Finanzas confirma un desembolso
- **WHEN** ingresa un código incorrecto
- **THEN** la operación no se confirma y ve el mensaje del sistema
