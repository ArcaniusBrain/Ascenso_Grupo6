# Spec Delta — reportes

## ADDED Requirements

### Requirement: Finanzas y Dirección abren el estado financiero de un programa desde la plataforma (HU-23.1)

La plataforma SHALL ofrecer al administrador financiero y a Dirección, con su sesión verificada en dos pasos, una sección «Estado financiero» donde eligen un programa y ven su presupuesto total, comprometido, desembolsado y disponible, lo comprometido en becas, ofertas pendientes y renovaciones pendientes, y las becas por estado. La plataforma MUST NOT calcular ni corregir esas cifras.

#### Scenario: Consulta del estado financiero desde la plataforma (HU-23.1 Escenario 1)
- **GIVEN** que "Becas Ingeniería" tiene 100.000 de presupuesto y becas con desembolsos confirmados
- **WHEN** el administrador financiero entra a "Estado financiero" y elige "Becas Ingeniería"
- **THEN** ve el presupuesto total, el comprometido, el desembolsado y el disponible del programa
- **AND** ve el desglose por estado de las becas, lo comprometido en ofertas pendientes y lo comprometido en renovaciones pendientes

#### Scenario: Programa sin becas (HU-23.1 FA-1)
- **GIVEN** que "Becas Salud" no tiene becas otorgadas
- **WHEN** el administrador financiero elige "Becas Salud" en "Estado financiero"
- **THEN** ve el comprometido y el desembolsado en cero y el disponible igual al presupuesto total

### Requirement: Estado financiero solo para Finanzas y Dirección en la plataforma (HU-23.1)

La sección «Estado financiero» MUST NOT ofrecerse a otros roles, y quien no tenga función financiera ni de dirección MUST ver el acceso denegado sin cifras ni opción de exportar (RF-37, ver HU-37.1).

#### Scenario: Usuario sin función financiera ni de dirección (HU-23.1 FA-4)
- **GIVEN** que Laura es coordinadora de "Becas Ingeniería"
- **WHEN** navega por la plataforma o abre directamente la dirección de "Estado financiero"
- **THEN** la sección no aparece en su navegación y, si la abre por dirección directa, el sistema le niega el acceso sin mostrar cifras

### Requirement: La exportación usa las mismas cifras que se ven en pantalla (HU-23.1)

Al elegir «Exportar», la plataforma SHALL pedir el archivo a partir de la misma consulta que está mostrando, de modo que el archivo descargado contenga exactamente las cifras de la pantalla aunque haya movimientos posteriores. La plataforma MUST NOT ofrecer «Exportar» mientras no haya cifras consultadas en pantalla.

#### Scenario: Exportación con las mismas cifras de la consulta (HU-23.1 Escenario 5)
- **GIVEN** que la pantalla del estado financiero de "Becas Ingeniería" muestra 40.000 desembolsados
- **AND** que después de la consulta se confirma un nuevo desembolso del programa
- **WHEN** el administrador financiero elige "Exportar" y descarga el archivo
- **THEN** el archivo muestra el presupuesto total, comprometido, desembolsado y disponible del programa, con 40.000 desembolsados

#### Scenario: Programa sin movimientos (HU-23.1 Escenario 6 / FA-2)
- **GIVEN** que "Becas Salud" no tiene becas otorgadas
- **WHEN** el administrador financiero exporta su estado financiero desde la plataforma
- **THEN** el archivo descargado muestra comprometido y desembolsado en cero y el disponible igual al presupuesto total

### Requirement: La exportación del estado financiero no bloquea la plataforma y avisa al terminar (HU-23.1)

Mientras el archivo se genera, la plataforma SHALL mostrar la exportación como en curso y MUST permitir usar el resto de la plataforma sin esperar. Cuando el archivo esté disponible, SHALL avisarlo en la sección, o al volver a ella en la misma sesión, y ofrecer su descarga. Si la generación falla, MUST mostrar el mensaje del sistema tal cual sin ofrecer ningún archivo.

#### Scenario: Exportación en segundo plano (HU-23.1 Escenario 8 / FA-3)
- **GIVEN** que el administrador financiero exporta el estado financiero de un programa con miles de movimientos
- **WHEN** la generación del archivo tarda varios segundos
- **THEN** la exportación queda marcada como en curso y el administrador puede abrir otras pantallas sin esperar
- **AND** recibe el aviso en "Estado financiero" cuando el archivo está disponible, y puede descargarlo

### Requirement: El archivo descargado llega sin alteraciones (HU-23.1)

El archivo que descarga la persona SHALL ser idéntico, byte a byte, al que generó el sistema, con su nombre de archivo y su tipo, de modo que se abra con tildes y eñes correctas en una hoja de cálculo. El archivo MUST mostrar solo cifras agregadas, sin datos socioeconómicos individuales de los becarios.

#### Scenario: Archivo agregado y sin datos socioeconómicos individuales (HU-23.1 Escenario 9)
- **GIVEN** que "Becas Ingeniería" tiene becarios con ingreso familiar declarado en su perfil
- **WHEN** el administrador financiero consulta el estado financiero y descarga su exportación
- **THEN** la pantalla y el archivo muestran solo cifras agregadas de presupuesto y no incluyen el ingreso ni otro dato socioeconómico individual de ningún becario
