## ADDED Requirements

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
