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

### Requirement: Consulta del estado financiero por programa (HU-23.1)

El sistema SHALL permitir al administrador financiero o a Dirección consultar el presupuesto total, comprometido, desembolsado y disponible de un programa, con el desglose agregado de becas por estado, ofertas pendientes y renovaciones pendientes. Sin becas ni movimientos, comprometido y desembolsado MUST mostrarse en 0 y disponible igual al total.

#### Scenario: Consulta del estado financiero (HU-23.1 Escenario 1)
- **GIVEN** que "Becas Ingeniería" tiene 100.000 de presupuesto y becas con desembolsos confirmados
- **WHEN** el administrador financiero consulta su estado financiero
- **THEN** ve el presupuesto total, el comprometido, el desembolsado y el disponible del programa, además del desglose agregado por estado de becas, ofertas pendientes y renovaciones pendientes

#### Scenario: Programa sin becas ni movimientos (HU-23.1 FA-1)
- **GIVEN** que "Becas Salud" no tiene becas otorgadas ni movimientos de pago y tiene presupuesto total registrado
- **WHEN** el administrador financiero consulta su estado financiero
- **THEN** el comprometido y el desembolsado aparecen en 0 y el disponible es igual al presupuesto total

### Requirement: Comprometido en ofertas pendientes y liberación por rechazo definitivo o expiración (HU-23.1)

El presupuesto comprometido de una oferta pendiente de respuesta SHALL contarse como no disponible por el monto fijo total comprometido al emitirse. Cuando la oferta termina con rechazo definitivo o expiración, ese monto MUST dejar de figurar como comprometido y MUST volver a figurar como disponible.

#### Scenario: Oferta pendiente de respuesta comprometida (HU-23.1 Escenario 10)
- **GIVEN** que "Becas Ingeniería" emitió una oferta de 2.000 para el periodo en curso y el postulante todavía no la ha aceptado ni rechazado
- **WHEN** el administrador financiero consulta el estado financiero
- **THEN** esos 2.000 figuran como comprometidos y no como disponibles

#### Scenario: Oferta rechazada definitivamente libera el comprometido (HU-23.1 Escenario 11 / FA-5)
- **GIVEN** que esa oferta de 2.000 de "Becas Ingeniería" figuraba como comprometida
- **WHEN** el proceso termina con un rechazo definitivo
- **THEN** esos 2.000 dejan de figurar como comprometidos y vuelven a figurar como disponibles

### Requirement: Comprometido en renovaciones pendientes del ciclo actual (HU-23.1)

El presupuesto comprometido en renovaciones pendientes del ciclo actual SHALL figurar como comprometido y no como disponible, usando el monto fijo asignado a ese estudiante al enviar la solicitud (C1, R31). Cuando la renovación corresponde a un periodo ya cubierto por la duración original reservada en la oferta (R32), el sistema MUST NOT contabilizar ese monto dos veces.

#### Scenario: Renovación pendiente comprometida (HU-23.1 Escenario 7)
- **GIVEN** que "Becas Ingeniería" tiene una renovación pendiente del ciclo actual por 3.000 adicionales fuera de la duración original ya reservada
- **WHEN** el administrador financiero consulta el estado financiero
- **THEN** esos 3.000 figuran como comprometidos y no como disponibles

### Requirement: Tratamiento financiero de becas suspendidas, inactivas y revocadas (HU-23.1)

El sistema SHALL reflejar los fondos según el estado de cada beca: una beca *Suspendida* o *Inactiva* MUST mantener su monto no desembolsado como comprometido (C3, R27), sin generar nuevos desembolsos cuando está *Inactiva*; una beca *Revocada* MUST mantener lo desembolsado y devolver lo no desembolsado a disponible.

#### Scenario: Beca revocada (HU-23.1 Escenario 2)
- **GIVEN** que una beca de "Becas Ingeniería" con 3.000 aprobados y 1.000 desembolsados fue revocada
- **WHEN** el administrador financiero consulta el estado financiero
- **THEN** los 1.000 figuran como desembolsados y los 2.000 restantes ya no figuran como comprometidos sino como disponibles

#### Scenario: Beca suspendida (HU-23.1 Escenario 3)
- **GIVEN** que una beca de "Becas Ingeniería" con 3.000 aprobados está *Suspendida*
- **WHEN** el administrador financiero consulta el estado financiero
- **THEN** la parte no desembolsada de esos 3.000 sigue figurando como comprometida

#### Scenario: Beca Inactiva mantiene su monto comprometido (HU-23.1 Escenario 12)
- **GIVEN** que una beca de "Becas Ingeniería" con 3.000 aprobados y 1.000 desembolsados quedó *Inactiva* porque no se renovó para el periodo siguiente
- **WHEN** el administrador financiero consulta el estado financiero
- **THEN** los 1.000 figuran como desembolsados y los 2.000 restantes siguen figurando como comprometidos y no como disponibles

### Requirement: Desembolsos fallidos o devueltos excluidos del desembolsado (HU-23.1)

El presupuesto desembolsado SHALL sumar únicamente los desembolsos confirmados sin incidencia. Un desembolso marcado como fallido o devuelto que no se ha resuelto MUST NOT sumarse al desembolsado.

#### Scenario: Desembolso fallido o devuelto no cuenta (HU-23.1 Escenario 4)
- **GIVEN** que un desembolso de 500 está marcado como fallido o devuelto y no se ha resuelto
- **WHEN** el administrador financiero consulta el estado financiero
- **THEN** esos 500 no se suman al desembolsado

### Requirement: Exportación del estado financiero con cifras idénticas a la consulta (HU-23.1)

El sistema SHALL permitir exportar el estado financiero de un programa para compartirlo con el donante. El archivo exportado MUST generarse a partir de la misma instantánea de cifras consultada en pantalla, sin recalcular contra movimientos posteriores, y MUST contener el presupuesto total, comprometido, desembolsado y disponible del programa. Si el programa no tiene movimientos, el archivo MUST generarse igualmente con comprometido y desembolsado en 0 y disponible igual al presupuesto total.

#### Scenario: Exportación con las mismas cifras de la consulta (HU-23.1 Escenario 5)
- **GIVEN** que la consulta del estado financiero de "Becas Ingeniería" muestra 40.000 desembolsados
- **WHEN** el administrador financiero elige exportar usando esa consulta
- **THEN** el archivo generado muestra el presupuesto total, comprometido, desembolsado y disponible con exactamente 40.000 desembolsados, incluso si ocurren nuevos movimientos después de la consulta

#### Scenario: Programa sin movimientos en exportación (HU-23.1 Escenario 6 / FA-2)
- **GIVEN** que "Becas Salud" no tiene becas otorgadas
- **WHEN** el administrador financiero exporta su estado financiero
- **THEN** el archivo muestra comprometido y desembolsado en 0 y el disponible igual al presupuesto total

### Requirement: Exportación asíncrona en segundo plano sin bloquear la plataforma (HU-23.1)

La generación del archivo de exportación del estado financiero SHALL ejecutarse en segundo plano fuera del camino transaccional. Mientras se genera, la solicitud MUST quedar marcada como en curso sin bloquear al usuario ni a otras operaciones de la plataforma, y cuando termine MUST quedar disponible para descarga con un aviso de disponibilidad.

#### Scenario: Exportación en segundo plano (HU-23.1 Escenario 8 / FA-3)
- **GIVEN** que el administrador financiero solicita exportar el estado financiero de un programa con gran volumen de movimientos
- **WHEN** la generación del archivo se procesa en segundo plano
- **THEN** la exportación queda marcada inicialmente como en curso sin bloquear la solicitud, el administrador puede consultar el estado y recibe el aviso cuando el archivo está disponible para descarga

### Requirement: Confidencialidad agregada sin datos socioeconómicos individuales (HU-23.1)

Tanto la consulta como el archivo exportado del estado financiero SHALL contener únicamente cifras agregadas de ejecución presupuestaria y conteos por estado de beca. Ninguna respuesta ni exportación MUST incluir ingreso familiar, cédula ni ningún otro dato socioeconómico o identificatorio individual de los becarios.

#### Scenario: El reporte financiero no muestra datos socioeconómicos individuales (HU-23.1 Escenario 9)
- **GIVEN** que "Becas Ingeniería" tiene becarios con ingreso familiar declarado en su perfil
- **WHEN** el administrador financiero consulta o exporta el estado financiero del programa
- **THEN** el reporte muestra solo cifras agregadas de presupuesto y no incluye ingreso familiar ni otro dato socioeconómico individual de ningún becario

### Requirement: Acceso al estado financiero limitado a Finanzas y Dirección (HU-23.1)

Solo el personal con función financiera o de dirección, con sesión verificada en dos pasos, SHALL consultar o exportar el estado financiero de un programa. Cualquier otro rol MUST recibir acceso denegado sin ver cifras ni poder descargar exportaciones (RF-37).

#### Scenario: Usuario sin función financiera ni de dirección (HU-23.1 FA-4)
- **GIVEN** que un usuario no tiene función financiera ni de dirección (por ejemplo, coordinador, evaluador, becario o enlace de universidad)
- **WHEN** intenta consultar el estado financiero de un programa, solicitar una exportación o descargar un archivo exportado
- **THEN** el sistema le niega el acceso sin mostrar cifras ni entregar el archivo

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

### Requirement: Compatibilidad del archivo CSV del estado financiero con Excel regional en español (HU-23.1)

El archivo CSV exportado del estado financiero SHALL emitirse en UTF-8 con marca de codificación, separador de columnas punto y coma (`;`) y separador decimal coma (`,`), sin líneas auxiliares de encabezado, de modo que al abrirse directamente en Excel con configuración regional en español separe las columnas y reconozca los montos como valores numéricos conservando tildes y eñes.

#### Scenario: CSV del estado financiero abre en columnas y con montos numéricos en Excel regional
- **GIVEN** que un programa tiene cifras calculadas de presupuesto, comprometido, desembolsado y disponible
- **WHEN** se exporta el estado financiero en formato `CSV`
- **THEN** el archivo comienza con la marca UTF-8, usa `;` como separador de columnas, formatea los montos con coma decimal (por ejemplo `40000,00`) y no incluye ninguna línea auxiliar antes de los encabezados

### Requirement: Ver los indicadores clave actualizados sin recargar la página (HU-40.1)

El sistema SHALL actualizar sin recargar el panel de Dirección con postulantes activos por ciclo, aprobación, ejecución frente a disponibilidad y riesgo de incumplimiento, sin exponer datos socioeconómicos individuales.

#### Scenario: HU-40.1 E1 — Panel con los cuatro indicadores

- **GIVEN** hay ciclos, postulaciones, desembolsos y becarios registrados
- **WHEN** Dirección abre el panel
- **THEN** ve postulantes activos por ciclo, tasa de aprobación, presupuesto ejecutado frente a disponible y becarios en riesgo de incumplimiento

#### Scenario: HU-40.1 E2 — Presupuesto ejecutado frente a disponible

- **GIVEN** los programas tienen 12.000 USD desembolsados y 38.000 USD disponibles (HU-23.1)
- **WHEN** Dirección abre el panel
- **THEN** el indicador muestra 12.000 USD ejecutados frente a 38.000 USD disponibles

#### Scenario: HU-40.1 E3 — La operación diaria no se detiene

- **GIVEN** Dirección tiene el panel abierto
- **WHEN** finanzas confirma un desembolso y un evaluador envía su evaluación
- **THEN** ambas operaciones se completan sin esperar al panel

#### Scenario: HU-40.1 E4 — Cambio de estatus de una beca

- **GIVEN** Dirección tiene el panel abierto y muestra 38.000 USD disponibles
- **WHEN** el coordinador revoca una beca con 2.000 USD aprobados aún no desembolsados (HU-22.1, HU-22.2)
- **THEN** el panel muestra 40.000 USD disponibles sin recargar la página

#### Scenario: HU-40.1 E5 — Desembolso confirmado

- **GIVEN** el panel muestra 12.000 USD ejecutados
- **WHEN** finanzas confirma un desembolso de 500 USD (HU-20.1)
- **THEN** el panel muestra 12.500 USD ejecutados sin recargar la página

#### Scenario: HU-40.1 E6 — Eventos simultáneos

- **GIVEN** el panel muestra 12.000 USD ejecutados
- **WHEN** dos administradores financieros confirman al mismo tiempo un desembolso de 500 USD cada uno
- **THEN** el panel muestra 13.000 USD ejecutados sin recargar la página

#### Scenario: HU-40.1 E7 — Solo Dirección accede al panel

- **GIVEN** Laura tiene el rol coordinador
- **WHEN** intenta abrir el panel de indicadores
- **THEN** el sistema le niega el acceso

#### Scenario: HU-40.1 E8 — Presupuesto comprometido en renovaciones pendientes se refleja como no disponible

- **GIVEN** "Becas Ingeniería" tiene 50.000 USD de presupuesto, 12.000 USD desembolsados y 10.000 USD comprometidos en renovaciones pendientes de decisión del ciclo actual (HU-12.2)
- **WHEN** Dirección abre el panel
- **THEN** el indicador muestra 12.000 USD ejecutados y 28.000 USD disponibles, sin contar como disponibles los 10.000 USD comprometidos

#### Scenario: HU-40.1 E9 — Reconexión tras perder la actualización en tiempo real

- **GIVEN** el panel de Dirección perdió la conexión en tiempo real mientras ocurrían desembolsos y cambios de estatus
- **WHEN** la conexión se restablece
- **THEN** el panel muestra los valores reales al momento de la reconexión, no los que tenía antes de perder la conexión

#### Scenario: HU-40.1 E10 — Panel sin ciclos abiertos

- **GIVEN** no hay ciclos de postulación abiertos
- **WHEN** Dirección abre el panel
- **THEN** el indicador de postulantes activos por ciclo indica que no hay ciclos

#### Scenario: HU-40.1 E11 — El panel no muestra datos socioeconómicos individuales

- **GIVEN** "Becas Ingeniería" tiene becarios con ingreso familiar declarado en su perfil
- **WHEN** Dirección abre el panel
- **THEN** los indicadores muestran solo valores agregados y no muestran el ingreso familiar ni la composición familiar de ningún becario

#### Scenario: HU-40.1 E12 — Las ofertas pendientes de aceptación no cuentan como disponibles

- **GIVEN** "Becas Ingeniería" tiene 50.000 USD de presupuesto, 12.000 USD desembolsados, 10.000 USD comprometidos en renovaciones pendientes y una oferta de 2.000 USD pendiente de aceptación (HU-15.1)
- **WHEN** Dirección abre el panel
- **THEN** el indicador muestra 12.000 USD ejecutados y 26.000 USD disponibles, sin contar como disponibles los 10.000 USD comprometidos ni los 2.000 USD de la oferta pendiente

#### Scenario: HU-40.1 E13 — La oferta rechazada definitivamente vuelve a estar disponible

- **GIVEN** el panel muestra 26.000 USD disponibles de "Becas Ingeniería", con una oferta de 2.000 USD pendiente de aceptación
- **WHEN** esa oferta se rechaza definitivamente (HU-16.1)
- **THEN** el panel muestra 28.000 USD disponibles sin recargar la página

#### Scenario: HU-40.1 E14 — Una beca *Inactiva* no libera presupuesto ni cupo

- **GIVEN** el panel muestra 28.000 USD disponibles de "Becas Ingeniería" y la beca de Marta, de 2.000 USD, está *Activa* dentro de ese presupuesto
- **WHEN** la beca de Marta pasa a *Inactiva* por renovación rechazada (HU-38.2)
- **THEN** el panel sigue mostrando 28.000 USD disponibles, sin sumar los 2.000 USD de Marta como liberados, a diferencia de cuando se revoca una beca (Escenario 4)
