# Spec Delta — becas

## ADDED Requirements

### Requirement: La beca muestra sus eventos más recientes y lleva a la línea de tiempo completa (HU-28.1)

Al abrir una beca en la plataforma, el becario titular y el coordinador del programa SHALL ver sus eventos más recientes de la línea de tiempo en orden cronológico, cada uno con su fecha y su tipo, y SHALL poder abrir desde allí la línea de tiempo completa y el detalle de cada evento (HU-28.1, flujo pasos 1, 4, 5 y 7).

#### Scenario: Becario que abre su beca (HU-28.1 Escenario 4)
- **GIVEN** que la beca de Pedro tiene otorgamiento, dos desembolsos y una suspensión
- **WHEN** Pedro abre su beca en la plataforma
- **THEN** ve esos cuatro eventos en orden cronológico, cada uno con su fecha y su tipo
- **AND** puede abrir la línea de tiempo completa

#### Scenario: Beca recién otorgada (HU-28.1 Escenario 2)
- **GIVEN** que la beca de Ana se otorgó hoy y no tiene más eventos
- **WHEN** el coordinador abre la beca de Ana en la plataforma
- **THEN** ve solo el evento de otorgamiento

### Requirement: Línea de tiempo completa en la plataforma, por páginas y en orden cronológico (HU-28.1)

La plataforma SHALL mostrar la línea de tiempo completa de una beca en orden cronológico, por páginas, sin cambiar el orden entre una página y la siguiente. Cada evento SHALL mostrar su fecha y su tipo con el nombre que fija el sistema, y el becario SHALL ver los mismos eventos que el coordinador del programa.

#### Scenario: Línea de tiempo con varios eventos (HU-28.1 Escenario 1)
- **GIVEN** que la beca de Pedro tiene otorgamiento, tres desembolsos, un reporte académico, una suspensión y una renovación
- **WHEN** el coordinador abre la línea de tiempo completa en la plataforma
- **THEN** ve los siete eventos en orden cronológico, cada uno con su fecha y su tipo

#### Scenario: Mismos eventos que el coordinador (HU-28.1 Escenario 5)
- **GIVEN** que el coordinador ve cinco eventos en la línea de tiempo de la beca de Pedro
- **WHEN** Pedro abre la línea de tiempo completa de esa beca en la plataforma
- **THEN** ve los mismos cinco eventos, cada uno con su fecha y su tipo

#### Scenario: Pausa rechazada (HU-28.1, HU-27.1)
- **GIVEN** que Pedro solicitó una pausa y el coordinador la rechazó
- **WHEN** Pedro abre la línea de tiempo de su beca en la plataforma
- **THEN** ve los eventos «Pausa solicitada» y «Pausa rechazada»
- **AND** ningún evento se muestra como una pausa vigente

### Requirement: Detalle de un evento desde la plataforma (HU-28.1)

Quien puede ver la línea de tiempo SHALL poder abrir cualquier evento para ver su fecha, su tipo y su detalle con nombres comprensibles, por ejemplo el monto del desembolso, el periodo del reporte, el motivo de la suspensión o el motivo del paso a *Inactiva*.

#### Scenario: Detalle de un desembolso (HU-28.1 flujo paso 4)
- **GIVEN** que la línea de tiempo de la beca de Pedro muestra un desembolso confirmado de $ 500
- **WHEN** el coordinador abre ese evento en la plataforma
- **THEN** ve su fecha, su tipo y el monto de $ 500

#### Scenario: Paso a Inactiva con su motivo (HU-28.1 Escenario 9)
- **GIVEN** que la beca de Ana quedó *Inactiva* al no renovarse para 2027-1 (HU-26.2)
- **WHEN** el coordinador abre ese evento en la plataforma
- **THEN** ve la fecha del paso a *Inactiva* y su motivo, que la beca no se renovó

#### Scenario: Motivo de la suspensión para el becario (HU-28.1 flujo paso 7, HU-21.1)
- **GIVEN** que la beca de Pedro fue suspendida con un motivo
- **WHEN** Pedro abre el evento de la suspensión en la plataforma
- **THEN** ve su fecha, su tipo y el motivo de la suspensión

### Requirement: La línea de tiempo en la plataforma no ofrece edición (HU-28.1)

La plataforma MUST NOT ofrecer ninguna opción para editar ni eliminar un evento de la línea de tiempo, ni en la beca, ni en la línea de tiempo completa, ni en el detalle del evento, para ningún usuario (HU-35.1).

#### Scenario: Eventos no editables (HU-28.1 Escenario 3)
- **GIVEN** que el coordinador ve la suspensión en la línea de tiempo de Pedro
- **WHEN** busca modificarla o eliminarla desde la línea de tiempo o desde el detalle del evento
- **THEN** no existe ninguna opción para editar o eliminar el evento

### Requirement: La plataforma no muestra la línea de tiempo de becas ajenas (HU-28.1)

Si una persona abre la línea de tiempo o un evento de una beca que no puede consultar, la plataforma MUST NOT mostrar ningún evento de esa beca y SHALL mostrar el mensaje del sistema sin revelar si la beca existe.

#### Scenario: Beca de otra persona (HU-28.1 Escenario 6)
- **GIVEN** que Pedro y Lucía son becarios del mismo programa
- **WHEN** Pedro abre en la plataforma la dirección de la línea de tiempo de la beca de Lucía
- **THEN** no ve ningún evento de esa beca y ve el mensaje del sistema

#### Scenario: Coordinador de un programa ajeno (HU-28.1 Escenario 8)
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** busca la beca de Pedro en "Becas Ingeniería" o abre la dirección de su línea de tiempo
- **THEN** esa beca no aparece entre las que puede consultar y la plataforma no le muestra ningún evento

### Requirement: Elección de la beca antes de ver su línea de tiempo (HU-28.1)

La línea de tiempo SHALL consultarse por beca: si la persona tiene más de una beca, la plataforma SHALL pedirle que elija primero cuál consultar entre sus propias becas (HU-18.1), y solo entonces mostrarle su línea de tiempo.

#### Scenario: Becario con más de una beca (HU-28.1 Escenario 7)
- **GIVEN** que Pedro tiene una beca en "Becas Ingeniería" y otra en "Becas Salud"
- **WHEN** Pedro busca la línea de tiempo en la plataforma
- **THEN** la plataforma le muestra sus dos becas para que elija primero cuál consultar
- **AND** al elegir "Becas Salud" ve solo los eventos de esa beca
