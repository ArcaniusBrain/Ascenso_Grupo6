## ADDED Requirements

### Requirement: Línea de tiempo completa de una beca en orden cronológico (HU-28.1)
El sistema SHALL mostrar, para una beca, todos sus eventos registrados en orden cronológico: el otorgamiento, los desembolsos, los reportes académicos, las renovaciones, las suspensiones y cualquier otro cambio de estatus o registro relevante sobre ella. La línea de tiempo SHALL consultarse por beca y no por persona, porque una persona puede tener más de una beca a la vez (C2).

#### Scenario: Línea de tiempo con varios eventos
- **GIVEN** la beca de Pedro tiene otorgamiento, tres desembolsos, un reporte académico, una suspensión y una renovación
- **WHEN** el coordinador abre su línea de tiempo
- **THEN** ve los siete eventos en orden cronológico, cada uno con fecha, tipo y detalle

#### Scenario: Beca recién otorgada
- **GIVEN** la beca de Ana se otorgó hoy y no tiene más eventos
- **WHEN** el coordinador abre su línea de tiempo
- **THEN** ve solo el evento de otorgamiento

### Requirement: Fecha, tipo y detalle de cada evento de la línea de tiempo (HU-28.1)
Cada evento de la línea de tiempo SHALL indicar su fecha, su tipo y su detalle; por ejemplo, el monto del desembolso, el periodo del reporte, el motivo de la suspensión o el motivo del paso a *Inactiva*. Quien puede ver la línea de tiempo SHALL poder abrir cualquiera de sus eventos para ver su detalle.

#### Scenario: Detalle de un evento de desembolso
- **GIVEN** la línea de tiempo de la beca de Pedro muestra un desembolso
- **WHEN** el coordinador abre ese evento
- **THEN** ve su fecha, su tipo y su detalle completo, incluido el monto del desembolso

#### Scenario: Detalle de un evento de reporte académico
- **GIVEN** la línea de tiempo de la beca de Pedro muestra un reporte académico
- **WHEN** el coordinador abre ese evento
- **THEN** ve su fecha, su tipo y el periodo del reporte

### Requirement: Paso a Inactiva visible con su fecha y su motivo (HU-28.1)
La línea de tiempo SHALL mostrar el paso de la beca a *Inactiva* con su fecha y su motivo (beca no renovada o pausa vencida sin reactivar), además de los eventos anteriores de la beca, porque es un cambio de estatus que debe quedar justificado y registrado (HU-26.2, HU-27.2).

#### Scenario: Beca que quedó Inactiva
- **GIVEN** la beca de Ana quedó *Inactiva* al no renovarse para 2027-1 (HU-26.2)
- **WHEN** el coordinador abre su línea de tiempo
- **THEN** ve el evento del paso a *Inactiva* con su fecha y su motivo, además de los eventos anteriores de la beca

### Requirement: Eventos de la línea de tiempo de solo lectura (HU-28.1)
Los eventos de la línea de tiempo SHALL ser de solo lectura: no existe ninguna opción para editarlos ni eliminarlos, para ningún usuario (HU-35.1).

#### Scenario: Eventos no editables
- **GIVEN** el coordinador ve la suspensión en la línea de tiempo de Pedro
- **WHEN** busca modificarla o eliminarla desde la línea de tiempo
- **THEN** no existe ninguna opción para editar o eliminar el evento

#### Scenario: Intento de modificar un evento por otra vía
- **GIVEN** la línea de tiempo de la beca de Pedro tiene un evento de suspensión
- **WHEN** cualquier usuario intenta modificarlo o eliminarlo
- **THEN** el sistema rechaza la operación
- **AND** el evento queda igual en la línea de tiempo

### Requirement: El becario ve la línea de tiempo de su propia beca (HU-28.1)
El becario SHALL poder ver la línea de tiempo de cada una de sus becas, con los mismos eventos que ve el coordinador del programa, en orden cronológico y con su fecha, su tipo y su detalle.

#### Scenario: Línea de tiempo propia
- **GIVEN** la beca de Pedro tiene otorgamiento, dos desembolsos y una suspensión
- **WHEN** Pedro abre su línea de tiempo
- **THEN** ve los cuatro eventos en orden cronológico, con fecha, tipo y detalle

#### Scenario: Mismos eventos que el coordinador
- **GIVEN** el coordinador ve cinco eventos en la línea de tiempo de la beca de Pedro
- **WHEN** Pedro abre la línea de tiempo de esa beca
- **THEN** ve los mismos cinco eventos, cada uno con su fecha y su tipo

### Requirement: El becario no ve la línea de tiempo de becas ajenas (HU-28.1)
El sistema MUST NOT mostrar al becario la línea de tiempo de una beca que no es suya, aunque ambos becarios pertenezcan al mismo programa. La restricción SHALL aplicarse sobre los datos consultados, no solo en la pantalla.

#### Scenario: Beca de otra persona
- **GIVEN** Pedro y Lucía son becarios del mismo programa
- **WHEN** Pedro intenta abrir la línea de tiempo de la beca de Lucía
- **THEN** el sistema no se la muestra

### Requirement: Elección de la beca cuando el becario tiene varias (HU-28.1)
Si el becario tiene más de una beca, el sistema SHALL pedirle que elija primero cuál quiere consultar, mostrándole solo sus propias becas (HU-18.1).

#### Scenario: Becario con más de una beca
- **GIVEN** Pedro tiene una beca en "Becas Ingeniería" y otra en "Becas Salud"
- **WHEN** Pedro elige "Línea de tiempo"
- **THEN** el sistema le pide elegir primero cuál de sus dos becas quiere consultar

### Requirement: El coordinador solo consulta becas de sus programas (HU-28.1)
El coordinador SHALL ver solo la línea de tiempo de las becas de los programas de los que es responsable. Las becas de otros programas MUST NOT aparecer entre las que puede consultar, y su línea de tiempo MUST NOT mostrarse. La restricción SHALL aplicarse sobre los datos consultados, no solo en la pantalla.

#### Scenario: Coordinador de un programa ajeno
- **GIVEN** Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la línea de tiempo de la beca de Pedro en "Becas Ingeniería"
- **THEN** el sistema no le muestra la línea de tiempo y esa beca no aparece entre las que puede consultar
