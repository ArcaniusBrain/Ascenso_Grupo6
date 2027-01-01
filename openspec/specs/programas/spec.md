# programas Specification

## Purpose
Establecer la creación y configuración de los programas de becas en ASCENSO (`RF-11`: `HU-11.1` y `HU-11.2`), fijando su periodo ligado, cupo total de becarios, duración, monto fijo por periodo, modalidad de pago, etiqueta completo/parcial, donantes asociados, restricciones de universidad y carrera, y condiciones de permanencia, pausa y renovación.

## Requirements

### Requirement: Creación de programa de becas con monto fijo, modalidad y alcance (HU-11.1)

El personal interno autorizado SHALL poder crear un programa de becas ligado a un periodo académico registrado, con nombre, cupo de becarios y duración mayores que cero, monto fijo por periodo mayor que cero, modalidad de pago y etiqueta "completo" o "parcial". Quien no tenga permiso MUST recibir acceso denegado.

#### Scenario: Crear programa con monto fijo por periodo, modalidad y etiqueta (HU-11.1 Escenarios 1, 9 y 11)
- **GIVEN** que el periodo "2026-2" está registrado y abierto
- **WHEN** el coordinador crea "Becas Ingeniería" con cupo de 20 becarios, duración de 8 periodos, ligado a "2026-2", monto de 2000 por periodo, modalidad "pago directo a la universidad" y etiqueta "completo"
- **THEN** "Becas Ingeniería" queda registrada con esos datos, etiqueta "completo" disponible para no doble beneficio y monto intacto de 2000 por periodo

#### Scenario: Sin periodos académicos registrados no permite crear programas (HU-11.1 Escenario 3)
- **GIVEN** que no existen periodos académicos registrados en el calendario
- **WHEN** el coordinador intenta crear un programa de becas
- **THEN** el sistema bloquea la operación y muestra "No hay periodos académicos registrados. Pide a Dirección que los registre."

#### Scenario: Validaciones de campos faltantes o cantidades no positivas (HU-11.1 Escenarios 2, 4, 5, 6, 8 y 10)
- **GIVEN** que el periodo "2026-2" está registrado
- **WHEN** el coordinador intenta guardar un programa sin cupo, con cupo 0, con duración 0, sin monto, con monto 0 o sin etiqueta completo/parcial
- **THEN** el sistema rechaza la operación con el mensaje literal correspondiente ("Indica el cupo de becarios.", "El cupo de becarios debe ser mayor que cero.", "La duración del programa debe ser mayor que cero.", "Indica el monto de la beca por periodo.", "El monto de la beca por periodo debe ser mayor que cero." o "Elige si el programa es completo o parcial.")

#### Scenario: Roles sin permiso no pueden crear ni configurar programas (HU-11.1 Escenario 7)
- **GIVEN** que Marta tiene el rol evaluador
- **WHEN** intenta crear un programa de becas
- **THEN** el sistema le niega el acceso sin registrar ningún programa

### Requirement: Asociación de donantes y visualización de presupuesto del programa (HU-11.2)

Un programa SHALL poder asociar múltiples donantes registrados sin duplicados, mostrando el aporte de cada donante por separado y el presupuesto total como suma de esos aportes. Si no existen donantes registrados o un donante no tiene aportes, el sistema MUST informarlo explícitamente.

#### Scenario: Asociar donante y rechazar duplicado o ausencia de donantes (HU-11.2 Escenarios 3 y 10)
- **GIVEN** que el programa "Becas Ingeniería" está registrado
- **WHEN** se intenta asociar un donante sin haber donantes registrados en la plataforma
- **THEN** el sistema muestra "No hay donantes registrados. Registra uno primero."
- **AND** cuando "Empresa Alfa" ya está asociada e intentan asociarla nuevamente, muestra "Este donante ya está asociado al programa."

#### Scenario: Consultar presupuesto total y aportes por donante (HU-11.2 Escenarios 1, 2 y 13)
- **GIVEN** que "Becas Ingeniería" tiene asociados a "Empresa Alfa" (aportes por 30000) y "Juan Pérez" (sin aportes o con 20000)
- **WHEN** el coordinador consulta el programa
- **THEN** el sistema muestra cada donante en su línea separada con su aporte (o "Sin aportes registrados" si no tiene aportes) y el presupuesto total igual a la suma de los aportes

### Requirement: Restricción opcional de elegibilidad por universidad aliada y carreras (HU-11.2)

Un programa SHALL poder restringirse opcionalmente a universidades aliadas registradas y a carreras registradas como elegibles en cada universidad. Si no se define restricción o una universidad no tiene carreras elegibles, el sistema MUST informarlo claramente.

#### Scenario: Restringir programa a universidad aliada y carrera elegible (HU-11.2 Escenario 4)
- **GIVEN** que "UCAB" está registrada con la carrera elegible "Ingeniería Informática" y no tiene "Medicina"
- **WHEN** el coordinador restringe "Becas Ingeniería" a "UCAB" y "Ingeniería Informática"
- **THEN** el programa guarda esa restricción y rechaza carreras no registradas como elegibles en "UCAB"

#### Scenario: Sin universidades aliadas, sin restricción o universidad sin carreras (HU-11.2 Escenarios 5, 11 y 12)
- **GIVEN** que el coordinador configura la elegibilidad de un programa
- **WHEN** guarda sin elegir universidades ni carreras
- **THEN** el programa muestra "Sin restricción de universidad ni carrera"
- **AND** si intenta restringir sin universidades aliadas registradas muestra "No hay universidades aliadas registradas."
- **AND** si restringe a "UNIMET" que no tiene carreras elegibles, informa "UNIMET no tiene carreras elegibles registradas." y permite restringir solo a nivel de universidad

### Requirement: Condiciones estructuradas de permanencia, pausa máxima y renovación (HU-11.2)

Cada programa SHALL registrar sus condiciones estructuradas de permanencia (promedio mínimo no negativo, horas de servicio no negativas u opción "no aplica", reportes exigidos), duración máxima de pausa en meses y descripción de condiciones de renovación.

#### Scenario: Registrar condiciones de permanencia, pausa y renovación válidas (HU-11.2 Escenarios 6 y 14)
- **GIVEN** que existe el programa "Becas Ingeniería"
- **WHEN** el coordinador registra promedio mínimo 15, 40 horas de servicio, reportes exigidos, duración máxima de pausa de 4 meses y condiciones de renovación
- **THEN** el programa guarda y muestra esas condiciones estructuradas
- **AND** cuando indica que un programa no exige horas de servicio, muestra "Horas de servicio: no aplica"

#### Scenario: Rechazar promedio inválido o negativo y horas de servicio negativas (HU-11.2 Escenarios 7, 8 y 9)
- **GIVEN** que el coordinador configura las condiciones de permanencia de un programa
- **WHEN** ingresa un promedio no numérico, un promedio negativo (-5) o horas de servicio negativas (-10)
- **THEN** el sistema no guarda y muestra "El promedio mínimo debe ser un número.", "El promedio mínimo no puede ser negativo." o "Las horas de servicio no pueden ser negativas." respectivamente

### Requirement: Configuración del compromiso del becario por programa (RF-17, HU-17.1)

El coordinador responsable de un programa (o Dirección) SHALL poder configurar de forma separada a las condiciones de permanencia si el programa exige un compromiso firmado del becario y cuáles son sus condiciones. Cada programa MUST conservar sus propias condiciones independientes y publicar `CompromisoRequerido.v1` vía Outbox para su proyección en `S4`.

#### Scenario: Configurar programa que exige compromiso con condiciones propias (HU-17.1 Escenarios 1 y 3)
- **GIVEN** que "Becas Ingeniería" y "Becas Arte" no exigen compromiso inicialmente
- **WHEN** el coordinador configura "Becas Ingeniería" con `exigeCompromiso = true` y condiciones "Cumplir 40 horas de servicio por periodo", y configura "Becas Arte" con `exigeCompromiso = true` y condiciones distintas
- **THEN** cada programa muestra que exige compromiso con sus propias condiciones, sin alterar sus condiciones de permanencia académica
- **AND** `S2` incrementa `Version` y registra `CompromisoRequerido.v1` en el Outbox en la misma transacción

#### Scenario: Rechazar compromiso activo sin condiciones (HU-17.1 Escenario 2, FA-2)
- **GIVEN** que el coordinador marca que el programa exige compromiso
- **WHEN** intenta guardar sin escribir condiciones (nulo o espacios en blanco)
- **THEN** el sistema no guarda cambios y responde `422 Unprocessable Entity` con el mensaje literal "Escribe las condiciones del compromiso."

#### Scenario: Programa sin compromiso (HU-17.1 Escenario 4, FA-1)
- **GIVEN** que "Becas Salud" se configura con `exigeCompromiso = false`
- **WHEN** se consulta el programa o se desactiva el compromiso previamente activo
- **THEN** el programa queda con `exigeCompromiso = false` y `condicionesCompromiso = null` para que `S4` no exija firma de compromiso

#### Scenario: Restringir acceso por rol y programa asignado (HU-17.1 Escenarios 5 y 6, FA-3 y FA-4)
- **GIVEN** que existe "Becas Ingeniería"
- **WHEN** un usuario con rol `FINANZAS` (u otro rol sin permiso como `EVALUADOR` o `BECARIO`) intenta configurar el compromiso
- **THEN** el sistema responde `403 Forbidden` sin modificar el programa
- **AND** cuando un coordinador que no tiene asignado "Becas Ingeniería" intenta configurar su compromiso, el sistema responde `403 Forbidden` con el mensaje literal "No tienes permiso para gestionar este programa."

### Requirement: Política de consecuencias del programa (RF-25, HU-25.1)

El coordinador del programa SHALL poder registrar qué consecuencias contempla la política de su programa, entre llamado de atención, suspensión y revocación, junto con la descripción de la política. La política registrada MUST quedar disponible para aplicar las consecuencias por incumplimiento (HU-25.1, HU-25.2).

#### Scenario: Política registrada
- **GIVEN** que "Becas Ingeniería" tiene condiciones de permanencia definidas
- **WHEN** el coordinador marca "Llamado de atención" y "Suspensión", escribe la descripción de la política y guarda
- **THEN** la política queda registrada para el programa con esas dos consecuencias

#### Scenario: La política guardada reemplaza a la anterior
- **GIVEN** que la política de "Becas Ingeniería" contempla "Llamado de atención" y "Revocación"
- **WHEN** el coordinador desmarca "Revocación" y guarda
- **THEN** la política vigente del programa contempla solo "Llamado de atención"

### Requirement: La política contempla al menos una consecuencia (RF-25, HU-25.1)

El sistema MUST NOT guardar una política de consecuencias sin ninguna consecuencia marcada, y SHALL mostrar "Marca al menos una consecuencia de la política del programa." (HU-25.1).

#### Scenario: Ninguna consecuencia marcada
- **GIVEN** que el coordinador está definiendo la política de "Becas Ingeniería"
- **WHEN** guarda sin marcar ninguna consecuencia
- **THEN** el sistema no guarda y muestra "Marca al menos una consecuencia de la política del programa."

### Requirement: La política exige condiciones de permanencia definidas (RF-25, HU-25.1)

Si el programa no tiene condiciones de permanencia definidas, el sistema SHALL mostrar "Este programa no tiene condiciones de permanencia definidas.", remitir a la configuración del programa (HU-11.2) y MUST NOT registrar la política (HU-25.1).

#### Scenario: Programa sin condiciones de permanencia
- **GIVEN** que "Becas Ingeniería" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador abre "Política de consecuencias" de ese programa
- **THEN** el sistema muestra "Este programa no tiene condiciones de permanencia definidas." y remite a la configuración del programa (HU-11.2)

#### Scenario: Guardar la política de un programa sin condiciones de permanencia
- **GIVEN** que "Becas Ingeniería" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador intenta guardar una política que contempla "Suspensión"
- **THEN** el sistema no la guarda y muestra "Este programa no tiene condiciones de permanencia definidas."

### Requirement: El coordinador ve y define solo la política de sus propios programas (RF-25, HU-25.1)

La política de consecuencias de un programa SHALL poder verse y modificarse únicamente por el coordinador responsable de ese programa (HU-25.1, RF-37).

#### Scenario: Coordinador de otro programa
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la política de consecuencias de "Becas Ingeniería"
- **THEN** el sistema no le permite verla ni modificarla

### Requirement: Política de consecuencias visible y editable en la configuración del programa (HU-25.1)

La plataforma SHALL mostrar, dentro de la configuración de un programa, una sección «Política de consecuencias» con las consecuencias que contempla la política vigente (llamado de atención, suspensión, revocación, en ese orden de gravedad) y su descripción. La sección SHALL permitir marcar las consecuencias, escribir la descripción y guardar, mostrando tal cual el mensaje del sistema cuando no se guarda.

#### Scenario: Política registrada desde la plataforma (HU-25.1 Escenario 1)
- **GIVEN** que "Becas Ingeniería" tiene condiciones de permanencia definidas
- **WHEN** el coordinador abre la configuración del programa, marca "Llamado de atención" y "Suspensión", escribe la descripción de la política y guarda
- **THEN** la sección muestra la política con esas dos consecuencias y la descripción escrita

#### Scenario: Ninguna consecuencia marcada (HU-25.1 Escenario 2)
- **GIVEN** que el coordinador está definiendo la política de "Becas Ingeniería"
- **WHEN** guarda sin marcar ninguna consecuencia
- **THEN** la plataforma no guarda y muestra "Marca al menos una consecuencia de la política del programa."

### Requirement: La sección remite a las condiciones cuando el programa no las tiene (HU-25.1)

Si el programa no tiene condiciones de permanencia definidas, la sección «Política de consecuencias» SHALL mostrar el mensaje literal de la HU, SHALL llevar a la configuración de las condiciones del programa (HU-11.2) y MUST NOT ofrecer guardar la política.

#### Scenario: Programa sin condiciones de permanencia (HU-25.1 Escenario 9)
- **GIVEN** que "Becas Ingeniería" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador abre "Política de consecuencias" de ese programa
- **THEN** la plataforma muestra "Este programa no tiene condiciones de permanencia definidas." y lo lleva a las condiciones de permanencia del programa

### Requirement: Solo el coordinador del programa y Dirección ven la sección de la política (HU-25.1)

La sección «Política de consecuencias» SHALL mostrarse únicamente al coordinador responsable del programa y a Dirección. A cualquier otra persona que abra la configuración del programa, la plataforma MUST NOT mostrarle la sección ni su contenido.

#### Scenario: Coordinadora de otro programa (HU-25.1 Escenario 7)
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** abre la configuración de "Becas Ingeniería"
- **THEN** no ve la sección "Política de consecuencias" ni puede modificarla

### Requirement: Configuración y consulta de plantilla de rúbrica del programa (RF-07, HU-07.1, HU-07.2)

El servicio de Catálogo SHALL permitir al director o al coordinador responsable de un programa configurar su plantilla de rúbrica mediante `PUT /api/v1/programas/{programaId}/rubrica` y exponer su consulta mediante `GET /api/v1/programas/{programaId}/rubrica`, validando criterios con nombres únicos, pesos positivos que sumen `100`, escalas válidas y método de consolidación válido (`HU-07.1`).

#### Scenario: Guardado válido de plantilla de rúbrica y consulta para S3 (HU-07.1 E1, E8)
- **GIVEN** que un coordinador responsable de un programa envía criterios válidos cuyos pesos suman `100`, con método `PROMEDIO` y umbral `20`
- **WHEN** guarda la rúbrica mediante `PUT /api/v1/programas/{programaId}/rubrica` y luego se consulta por `GET`
- **THEN** el sistema persiste la rúbrica en versión `1`, la devuelve con todos sus criterios y al actualizarla incrementa la versión a `2`

#### Scenario: Rechazo de rúbrica inválida por pesos, escala, criterios duplicados o rol ajeno (HU-07.1 E2–E7)
- **GIVEN** una solicitud de configuración de rúbrica con suma distinta de `100`, criterios vacíos, nombres repetidos, escala inválida, peso menor o igual a `0`, método inválido o un actor que no es director ni coordinador del programa
- **WHEN** se envía a `PUT /api/v1/programas/{programaId}/rubrica`
- **THEN** el sistema rechaza la operación con el error y código HTTP correspondiente (`400` o `403`) sin alterar la rúbrica previa
