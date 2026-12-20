## ADDED Requirements

### Requirement: Exportación del uso de fondos y desembolsos por programa o global (HU-36.1)

El sistema SHALL permitir a Dirección exportar para auditoría el uso de los fondos de un programa específico o de todos los programas, incluyendo el estado financiero calculado (`comprometido`, `desembolsado` y `disponible` según `HU-23.1`) y los desembolsos registrados con fecha, monto, moneda, método, destinatario y estado. El total desembolsado SHALL contabilizar únicamente los pagos confirmados sin incidencia.

#### Scenario: Exportar el uso de fondos de un programa (HU-36.1 Escenario 1)
- **GIVEN** que "Becas Ingeniería" tiene 20.000 USD comprometidos, 8.000 USD desembolsados y 12.000 USD disponibles, además de desembolsos registrados
- **WHEN** Dirección solicita exportar el uso de fondos de ese programa
- **THEN** el archivo generado muestra esas tres cifras y cada desembolso con su fecha, monto, método y destinatario

#### Scenario: Exportar el uso de fondos de todos los programas (HU-36.1)
- **GIVEN** que existen varios programas con movimientos proyectados
- **WHEN** Dirección solicita exportar el uso de fondos para todos los programas sin filtrar por un programa específico
- **THEN** el archivo generado incluye el estado financiero y los desembolsos de cada uno de los programas existentes

### Requirement: Exportación de programa sin desembolsos registrados (HU-36.1)

Cuando un programa existente aún no tiene desembolsos registrados, la exportación del uso de fondos SHALL completarse igualmente incluyendo su estado financiero e indicando explícitamente `"Sin desembolsos registrados"` (FA-3).

#### Scenario: Programa sin desembolsos (HU-36.1 Escenario 2)
- **GIVEN** que "Becas Salud" existe pero aún no tiene desembolsos registrados
- **WHEN** Dirección exporta el uso de fondos de ese programa
- **THEN** el archivo generado incluye su estado financiero e indica `"Sin desembolsos registrados"`

### Requirement: Exportación cronológica y de solo lectura del registro de decisiones (HU-36.1)

El sistema SHALL permitir a Dirección exportar el registro de decisiones de un programa o de todos los programas en orden cronológico por fecha de ocurrencia, incluyendo tipo de decisión, caso afectado, quién la tomó, cuándo y por qué. La operación MUST acceder únicamente en modo de solo lectura y SHALL NOT modificar ni eliminar ninguna decisión registrada.

#### Scenario: Exportar decisiones registradas (HU-36.1 Escenario 4)
- **GIVEN** que "Becas Ingeniería" tiene 3 decisiones registradas
- **WHEN** Dirección solicita exportar su registro de decisiones
- **THEN** el archivo generado contiene las 3 decisiones en orden cronológico con tipo, caso, quién, cuándo y por qué

#### Scenario: El registro no cambia tras exportar (HU-36.1 Escenario 6)
- **GIVEN** que Dirección exportó el registro de decisiones de "Becas Ingeniería"
- **WHEN** se consulta el registro después de finalizar la exportación
- **THEN** todas las decisiones permanecen exactamente iguales a como estaban antes de exportar

### Requirement: Rechazo cuando no existen decisiones registradas para exportar (HU-36.1)

Cuando no existan decisiones registradas para el alcance solicitado (un programa concreto o todos los programas), el sistema SHALL rechazar la exportación sin generar archivo e informar `"No hay decisiones registradas para exportar."` (FA-4).

#### Scenario: Sin decisiones para exportar (HU-36.1 Escenario 5)
- **GIVEN** que "Becas Salud" no tiene decisiones registradas
- **WHEN** Dirección solicita exportar su registro de decisiones
- **THEN** el sistema responde con el mensaje `"No hay decisiones registradas para exportar."`
- **AND** no genera ni entrega ningún archivo

### Requirement: Rechazo ante programa inexistente o identificador inválido (HU-36.1)

Cuando la solicitud indique un identificador de programa inválido o inexistente, el sistema SHALL rechazarla informando `"El programa indicado no existe."` y MUST NOT generar un archivo vacío ni parcial (FA-2).

#### Scenario: Programa inexistente (HU-36.1 Escenario 7)
- **GIVEN** que Dirección elige exportar el uso de fondos de un programa con un identificador que no existe
- **WHEN** confirma la solicitud de exportación
- **THEN** el sistema responde con el mensaje `"El programa indicado no existe."`
- **AND** no genera ningún archivo vacío ni parcial

### Requirement: Autorización exclusiva de Dirección para exportar auditoría (HU-36.1)

Únicamente los usuarios con función de Dirección SHALL poder solicitar, consultar o descargar exportaciones de auditoría de fondos o decisiones. Cualquier otro rol (como Coordinador, Administrador Financiero, Evaluador, Enlace de Universidad o Becario) SHALL recibir denegación de acceso sin generar ni entregar ningún archivo (FA-1).

#### Scenario: Rol sin esa función no puede exportar (HU-36.1 Escenario 8)
- **GIVEN** que Laura es coordinadora de "Becas Ingeniería" y no tiene la función de Dirección
- **WHEN** intenta exportar el uso de fondos de "Becas Ingeniería" para auditoría
- **THEN** el sistema le niega el acceso
- **AND** no genera ni entrega ningún archivo

### Requirement: Procesamiento asíncrono y manejo de fallos sin archivo incompleto (HU-36.1)

La generación de toda exportación de auditoría MUST ejecutarse de forma asíncrona en segundo plano sin bloquear el uso del resto de la plataforma, informando `"La exportación se está generando."` mientras se prepara (FA-5). Si la generación falla, el sistema MUST informar `"No se pudo generar la exportación. Intenta de nuevo."` y SHALL NOT entregar un archivo incompleto (FA-6).

#### Scenario: Exportación en preparación sin bloquear la plataforma (HU-36.1 Escenario 9)
- **GIVEN** que Dirección solicitó la exportación del registro de decisiones de "Becas Ingeniería" y el archivo aún no termina de generarse
- **WHEN** Dirección continúa operando en otras vistas de la plataforma o consulta el estado de la exportación
- **THEN** la plataforma responde sin esperar a que termine la exportación
- **AND** el estado de la exportación indica `"La exportación se está generando."`

#### Scenario: Falla al exportar sin entregar archivo incompleto (HU-36.1 Escenario 3)
- **GIVEN** que Dirección solicita la exportación del uso de fondos de todos los programas
- **WHEN** ocurre un fallo durante la generación del archivo
- **THEN** no se descarga ni se entrega ningún archivo incompleto
- **AND** el sistema informa `"No se pudo generar la exportación. Intenta de nuevo."`

### Requirement: Protección de datos sensibles en la exportación de auditoría (HU-36.1)

Toda exportación de auditoría MUST pasar por una capa centralizada de sanitización que aplique una lista blanca de campos permitidos y SHALL NOT exponer datos socioeconómicos individuales, cédulas ni cuentas bancarias sin máscara.

#### Scenario: Exportación excluye información sensible individual (HU-36.1)
- **GIVEN** que existen desembolsos y decisiones asociadas a becas con datos sensibles en los sistemas transaccionales
- **WHEN** Dirección genera y descarga una exportación de uso de fondos o de registro de decisiones
- **THEN** el archivo exportado contiene únicamente identificadores opacos, cifras, fechas, método, destinatario, estado y trazabilidad autorizada
- **AND** no expone cédulas, ingresos familiares, composición familiar ni números de cuenta bancaria sin máscara
