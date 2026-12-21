# Spec Delta — becas

## ADDED Requirements

### Requirement: El becario ve y firma su compromiso desde su beca (HU-17.2)

La plataforma SHALL mostrar en la beca si el programa exige compromiso, su estado (pendiente de firma, firmado con su fecha, o no exigido) y sus condiciones. Solo al titular de una beca *Otorgada* con compromiso pendiente SHALL ofrecerle "Acepto y firmo", sin código de un solo uso. Tras la firma, la plataforma SHALL mostrar la beca *Activa* y el compromiso firmado.

#### Scenario: Firma del compromiso (HU-17.2 Escenario 1)
- **GIVEN** que María es becaria de "Becas Ingeniería", que exige compromiso, y su beca está *Otorgada*
- **WHEN** lee las condiciones y elige "Acepto y firmo"
- **THEN** ve el compromiso firmado con la fecha de hoy, deja de verlo como pendiente y su beca aparece *Activa*

#### Scenario: Compromiso pendiente mientras no se firma (HU-17.2 Escenario 2)
- **GIVEN** que María es becaria de "Becas Ingeniería", que exige compromiso, y aún no lo ha firmado
- **WHEN** abre su beca
- **THEN** ve el compromiso pendiente de firma con sus condiciones y su beca *Otorgada*

#### Scenario: Programa sin compromiso (HU-17.2 Escenario 3, HU-17.1 Escenario 4)
- **GIVEN** que Luis es becario de "Becas Salud", que no exige compromiso
- **WHEN** abre su beca
- **THEN** la plataforma indica que su programa no exige compromiso y no le ofrece "Acepto y firmo"

#### Scenario: Doble firma (HU-17.2 Escenario 5)
- **GIVEN** que María firmó el compromiso desde otra pestaña y su beca ya está *Activa*
- **WHEN** elige "Acepto y firmo" en la pestaña que dejó abierta
- **THEN** la plataforma muestra "El compromiso de esta beca ya fue firmado." y no registra una segunda firma

#### Scenario: La beca ya no está Otorgada (HU-17.2 Escenario 6)
- **GIVEN** que la beca de María fue revocada antes de que firmara el compromiso
- **WHEN** abre su beca o intenta firmar
- **THEN** la plataforma no le permite firmar y le muestra el estado actual de su beca

### Requirement: El coordinador ve el compromiso sin poder firmarlo (HU-17.2)

La plataforma SHALL mostrar al coordinador del programa el estado y las condiciones del compromiso de cada beca y MUST NOT ofrecerle firmarlo. Un becario MUST NOT ver ni firmar el compromiso de otra persona.

#### Scenario: El coordinador no firma en nombre del becario (HU-17.2 Escenario 7)
- **GIVEN** que el compromiso pendiente de "Becas Ingeniería" es de María
- **WHEN** el coordinador del programa abre la beca de María
- **THEN** ve el compromiso pendiente y sus condiciones, sin la opción "Acepto y firmo"

#### Scenario: Otro becario no ve el compromiso ajeno (HU-17.2 Escenario 4)
- **GIVEN** que el compromiso pendiente es de María
- **WHEN** Luis intenta abrirlo desde su propia cuenta
- **THEN** la plataforma le niega el acceso y no muestra las condiciones ni la opción de firmar

### Requirement: Búsqueda del historial de becas desde la plataforma (HU-18.1)

La plataforma SHALL ofrecer al coordinador y a Dirección buscar el historial de becas por cédula, por programa o por periodo, uno a la vez, y SHALL permitir quitar el filtro para volver a la búsqueda por cédula. Los programas y periodos SHALL elegirse de los registrados, incluidos los periodos anteriores al actual. La búsqueda MUST NOT ofrecerse al becario, al postulante ni a otros roles; el becario ve su propio historial en su lista de becas.

#### Scenario: Becas de una persona con señal de beca activa (HU-18.1 Escenario 1)
- **GIVEN** que María tuvo una beca *Concluida* en "Becas Arte" 2025-2 y tiene una beca *Suspendida* en "Becas Ingeniería" 2026-2
- **WHEN** el coordinador busca su cédula
- **THEN** ve ambas becas con programa, periodo, monto del periodo, marca "completo" o "parcial" y estado, y solo la *Suspendida* aparece señalada como activa

#### Scenario: Becas revocadas e inactivas sin señal de activa (HU-18.1 Escenarios 10 y 13)
- **GIVEN** que Pedro tuvo una beca *Revocada* en "Becas Arte" 2025-2 y Luis una beca *Inactiva* en "Becas Salud" 2025-2
- **WHEN** el coordinador busca la cédula de cada uno
- **THEN** ve esas becas con su estado y ninguna aparece señalada como activa

#### Scenario: Búsqueda por programa (HU-18.1 Escenario 4)
- **GIVEN** que "Becas Ingeniería" tiene becas de María y de Pedro
- **WHEN** el coordinador elige buscar por el programa "Becas Ingeniería"
- **THEN** ve las becas de María y de Pedro con su periodo y estado

#### Scenario: Búsqueda por un periodo anterior (HU-18.1 Escenario 5)
- **GIVEN** que el periodo actual es 2026-2 y en 2026-1 hubo becas en "Becas Ingeniería" y "Becas Arte"
- **WHEN** el coordinador elige el periodo 2026-1
- **THEN** ve las becas de ambos programas en ese periodo y ninguna de otro periodo

#### Scenario: Mensajes sin resultados (HU-18.1 Escenarios 2, 3, 6 y 11)
- **GIVEN** que María Gómez nunca tuvo una beca, que no existe la identificación V-12345678, que no hubo becas en 2025-1 y que "Becas Música" no tiene becas
- **WHEN** el coordinador hace cada una de esas búsquedas
- **THEN** la plataforma muestra, respectivamente, "María Gómez no tiene becas registradas.", "No se encontró a una persona con la identificación V-12345678.", "No hay becas para el periodo 2025-1." y "No hay becas en el programa Becas Música."

#### Scenario: El historial no muestra datos socioeconómicos (HU-18.1 Escenario 7)
- **GIVEN** que el coordinador busca el historial de María
- **WHEN** la plataforma muestra sus becas
- **THEN** no aparece su ingreso familiar declarado ni su composición familiar

#### Scenario: Un becario no usa la búsqueda (HU-18.1 Escenarios 8, 9 y 12)
- **GIVEN** que Luis es becario y María es postulante
- **WHEN** navegan por la plataforma o abren directamente la dirección de la búsqueda del historial
- **THEN** la búsqueda no aparece en su navegación y, si la abren por dirección directa, el sistema les niega el acceso sin mostrar becas

#### Scenario: Abrir la beca desde el historial (HU-18.1 flujo paso 4)
- **GIVEN** que el coordinador de "Becas Ingeniería" ve en el historial de María su beca de "Becas Ingeniería" 2026-2
- **WHEN** elige esa beca
- **THEN** la plataforma abre esa beca, con su línea de tiempo
