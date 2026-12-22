# registro-decisiones Specification

## Purpose
Establecer el registro transversal e inmutable de decisiones relevantes de ASCENSO (`RF-35`: `HU-35.1` y `HU-35.2`), garantizando que toda decisión quede asentada de forma atómica junto con el cambio de estado con quién la tomó, cuándo, qué decisión fue, sobre qué caso y por qué, sin posibilidad de edición ni eliminación posterior, y que pueda consultarse en modo de solo lectura según la función y el alcance autorizado de cada usuario.

## Requirements

### Requirement: Registro obligatorio e integral de cada decisión (HU-35.1)

Toda decisión relevante que afecte a un postulante, postulación, beca, programa o datos de pago SHALL quedar registrada con el actor que la tomó, la fecha y hora de ocurrencia, el tipo de decisión, el caso sobre el que recae y la justificación. Cada decisión posterior sobre el mismo caso MUST crear un registro nuevo y conservar intactos todos los registros anteriores.

#### Scenario: Suspensión registrada con todos sus datos (HU-35.1 Escenario 1)
- **GIVEN** que la beca de Carlos está Activa
- **WHEN** la coordinadora Laura la suspende el 05-oct-2026 con la justificación "No entregó constancia de matrícula"
- **THEN** el registro guarda a Laura como autora, la fecha 05-oct-2026, el tipo de decisión suspensión, la beca de Carlos y la justificación "No entregó constancia de matrícula"

#### Scenario: Nueva decisión crea un registro nuevo sin alterar el anterior (HU-35.1 Escenario 6)
- **GIVEN** que la beca de Carlos fue suspendida y existe el registro de esa decisión
- **WHEN** la coordinadora registra la reanudación de la beca con su justificación
- **THEN** se crea un registro nuevo para la reanudación
- **AND** el registro previo de la suspensión permanece idéntico

#### Scenario: Entrada automática a Inactiva y salida decidida por coordinador (HU-35.1)
- **GIVEN** que el cierre de la ventana de renovación inactiva automáticamente una beca sin solicitud
- **WHEN** el sistema registra la inactivación automática y posteriormente el coordinador registra la salida de Inactiva con justificación escrita
- **THEN** el registro de inactivación queda firmado por el sistema con justificación automática no vacía
- **AND** el registro de salida de Inactiva queda firmado por el coordinador con su justificación obligatoria

### Requirement: Justificación obligatoria antes de aplicar una decisión (HU-35.1)

Una decisión tomada por una persona sin justificación MUST ser rechazada y SHALL NOT aplicarse ningún cambio de estado sobre el caso.

#### Scenario: Decisión sin justificación es rechazada (HU-35.1 Escenario 2)
- **GIVEN** que Laura va a revocar la beca de Carlos
- **WHEN** confirma la decisión sin escribir la justificación
- **THEN** la beca no cambia de estado y no se crea ningún registro de decisión
- **AND** el sistema responde con el mensaje "Escribe la justificación de esta decisión."

### Requirement: Atomicidad entre el cambio de estado y el registro de la decisión (HU-35.1)

El cambio de estado del caso y la escritura de su registro de decisión MUST ejecutarse como una única unidad atómica: ocurren ambos o no ocurre ninguno. Si falla la persistencia del registro, el cambio de estado SHALL revertirse por completo.

#### Scenario: Falla al registrar revierte el cambio de estado (HU-35.1 Escenario 3)
- **GIVEN** que Laura aprueba la renovación de la beca de Ana con justificación válida
- **WHEN** ocurre un fallo al guardar el registro de la decisión
- **THEN** la beca de Ana conserva su estado anterior sin cambios
- **AND** el sistema informa "No se pudo registrar la decisión. No se aplicó ningún cambio."

### Requirement: Inmutabilidad absoluta del registro de decisiones (HU-35.1)

Una vez guardado, ningún registro de decisión SHALL poder editarse ni eliminarse por ningún rol, incluida Dirección. La restricción MUST aplicarse en la capa de datos y de negocio, no únicamente ocultando acciones en la interfaz.

#### Scenario: Registro disponible únicamente para lectura para Dirección (HU-35.1 Escenario 4)
- **GIVEN** que existe el registro de la suspensión de la beca de Carlos
- **WHEN** un miembro de Dirección lo abre para revisión
- **THEN** obtiene la información de la decisión en modo exclusivamente de lectura, sin operaciones disponibles para editarla ni eliminarla

#### Scenario: Intento de modificar o eliminar un registro es rechazado (HU-35.1 Escenario 5)
- **GIVEN** que existe el registro de la suspensión de la beca de Carlos
- **WHEN** alguien intenta modificar su justificación o eliminar el registro
- **THEN** el sistema rechaza la operación con el mensaje "El registro de decisiones no se puede modificar ni eliminar."
- **AND** el registro original permanece exactamente igual

### Requirement: Autorización por función para registrar decisiones (HU-35.1)

Solo un usuario cuya función le otorga poder de decisión sobre el caso SHALL poder registrar una decisión. Los roles sin poder de decisión sobre el caso y los actores externos MUST recibir denegación de acceso sin alterar el caso ni crear registros.

#### Scenario: Rol sin poder de decisión no puede registrar una decisión (HU-35.1 Escenario 7)
- **GIVEN** que Jorge es el enlace de la universidad aliada de Carlos y no tiene poder de decisión sobre la beca
- **WHEN** intenta registrar una decisión de suspensión sobre la beca de Carlos
- **THEN** el sistema le niega el acceso
- **AND** la beca no cambia de estado y no se registra ninguna decisión

### Requirement: Consistencia bajo decisiones simultáneas sobre el mismo caso (HU-35.1)

Cuando dos operaciones con decisión compiten simultáneamente sobre el mismo caso, el sistema MUST serializar su resolución mediante control de concurrencia de modo que el caso quede en un único estado final coherente, toda operación aplicada cuente con su propio registro de decisión y nunca quede un cambio de estado sin registro ni un registro huérfano.

#### Scenario: Dos decisiones simultáneas sobre la misma beca (HU-35.1 Escenario 8)
- **GIVEN** que la beca de Carlos está Activa
- **WHEN** la coordinadora Laura intenta revocarla con la justificación "Información falsa en el ingreso familiar declarado" al mismo tiempo que finanzas intenta confirmar un desembolso de esa beca
- **THEN** el sistema resuelve las operaciones sin superposición conflictiva dejando la beca en un único estado final válido
- **AND** cada operación efectivamente aplicada queda con su propio registro de decisión
- **AND** ningún cambio de estado queda sin registro ni existe un registro cuya operación fue rechazada

### Requirement: Consulta cronológica y de solo lectura del registro de decisiones (HU-35.2)

Un usuario autorizado SHALL poder consultar las decisiones registradas dentro de su alcance en orden cronológico por fecha de ocurrencia, visualizando tipo, quién la tomó, cuándo y por qué, sin alterar el registro. Cuando el caso aún no tenga decisiones, el sistema MUST informarlo explícitamente.

#### Scenario: Ver las decisiones de una beca en orden de fecha (HU-35.2 Escenario 1)
- **GIVEN** que la beca de Carlos fue suspendida el 05-oct-2026 y reanudada el 20-oct-2026
- **WHEN** Dirección consulta el registro de decisiones de esa beca
- **THEN** recibe las dos decisiones ordenadas cronológicamente (primero la suspensión del 05-oct-2026 y luego la reanudación del 20-oct-2026)
- **AND** cada decisión incluye quién la tomó, cuándo, qué decisión fue y por qué

#### Scenario: Caso sin decisiones registradas (HU-35.2 Escenario 2)
- **GIVEN** que la postulación de Jorge está Recibida y aún no tiene decisiones registradas
- **WHEN** Dirección consulta el registro de decisiones de esa postulación
- **THEN** recibe una colección vacía acompañada del mensaje "Este caso aún no tiene decisiones registradas."

#### Scenario: Consultar el registro no lo modifica (HU-35.2 Escenario 3)
- **GIVEN** que Dirección consulta el registro de decisiones de la beca de Carlos
- **WHEN** finaliza la consulta
- **THEN** todos los registros de decisión de esa beca permanecen exactamente iguales a como estaban antes de la consulta

### Requirement: Restricción de acceso a la consulta según función y alcance (HU-35.2)

El acceso a la consulta del registro de decisiones MUST restringirse en la capa de datos según la función y el alcance autorizado del usuario (Dirección global, coordinador en sus programas, finanzas en ámbito financiero y postulante o becario en su propio caso). Cualquier intento fuera de alcance SHALL ser denegado sin devolver decisiones ni justificaciones ajenas.

#### Scenario: Un becario no puede consultar el registro de otro becario (HU-35.2 Escenario 4)
- **GIVEN** que Ana es becaria de "Becas Ingeniería" y no es titular del caso de Carlos
- **WHEN** intenta consultar el registro de decisiones de la beca de Carlos
- **THEN** el sistema le niega el acceso y no devuelve ninguna decisión

#### Scenario: Un becario consulta el registro completo de su propio caso (HU-35.2)
- **GIVEN** que Carlos tiene decisiones registradas sobre su propia beca
- **WHEN** Carlos consulta el registro de decisiones de su propia beca
- **THEN** recibe el registro completo de las decisiones de su caso en orden cronológico y en modo de solo lectura

#### Scenario: Coordinador consulta solo decisiones de los programas que coordina (HU-35.2)
- **GIVEN** que Laura coordina "Becas Ingeniería" y no coordina "Becas Salud"
- **WHEN** consulta decisiones de un caso de "Becas Ingeniería" y luego intenta consultar un caso de "Becas Salud"
- **THEN** recibe las decisiones de "Becas Ingeniería" en orden cronológico
- **AND** el acceso al caso de "Becas Salud" le es denegado

#### Scenario: Administrador financiero consulta solo decisiones de ámbito financiero (HU-35.2)
- **GIVEN** que una beca tiene una decisión de confirmación de pago y una decisión de suspensión con justificación socioeconómica
- **WHEN** el administrador financiero consulta el registro de decisiones de esa beca
- **THEN** recibe únicamente las decisiones de ámbito financiero
- **AND** no se exponen decisiones académicas, socioeconómicas ni de evaluación del comité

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

### Requirement: Compatibilidad del archivo CSV de auditoría con Excel regional en español (HU-36.1)

Los archivos CSV exportados de uso de fondos y de registro de decisiones SHALL emitirse en UTF-8 con marca de codificación, separador de columnas punto y coma (`;`) y separador decimal coma (`,`), escapando comillas, saltos de línea y punto y coma según RFC 4180, sin líneas auxiliares de encabezado.

#### Scenario: CSV de uso de fondos y de registro de decisiones con delimitador punto y coma y decimal coma
- **GIVEN** que Dirección exporta el uso de fondos o el registro de decisiones de un programa en formato `CSV` y una justificación contiene `;` o comillas
- **WHEN** se genera el archivo `CSV`
- **THEN** el archivo comienza con la marca UTF-8, usa `;` como separador de columnas, formatea los montos con coma decimal (por ejemplo `8000,00`), cita y escapa correctamente las justificaciones con `;` o comillas y no incluye líneas auxiliares antes de los encabezados
