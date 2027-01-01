# seleccion-ranking Specification

## Purpose

Definir el comportamiento observable de la consolidación automática de puntuaciones y detección de diferencias grandes, la generación del ranking acotado por cupo del ciclo y presupuesto disponible, la resolución justificada de empates y casos límite, y la gestión de la lista de espera (RF-09 y RF-10: HU-09.1, HU-09.2, HU-10.1 y HU-10.2).

## Requirements

### Requirement: Calcular la puntuación consolidada y marcar las diferencias grandes (HU-09.1)

El sistema SHALL consolidar una sola vez al recibir todas las evaluaciones requeridas según las asignaciones vigentes y el método configurado, y marcar discrepancias grandes.

#### Scenario: HU-09.1 E1 — Consolidación por promedio

- **GIVEN** "Becas Ingeniería" usa promedio de evaluadores y Ana dio un total de 80 y Luis de 90 a la postulación de María
- **WHEN** Luis envía su evaluación, la última pendiente
- **THEN** la postulación de María muestra una puntuación consolidada de 85

#### Scenario: HU-09.1 E2 — Faltan evaluaciones

- **GIVEN** Ana envió su evaluación y Luis no
- **WHEN** Carlos consulta la postulación de María
- **THEN** no hay puntuación consolidada y el sistema muestra "Pendiente: 1 de 2 evaluaciones enviadas."

#### Scenario: HU-09.1 E3 — Método no definido

- **GIVEN** "Becas Salud" no tiene método de consolidación definido
- **WHEN** todos los evaluadores de una postulación envían su evaluación
- **THEN** el sistema no calcula y muestra "Define el método de consolidación del programa."

#### Scenario: HU-09.1 E4 — Un solo evaluador por excepción

- **GIVEN** la postulación de Pedro tiene solo a Ana asignada por excepción (HU-06.2)
- **WHEN** Ana envía su evaluación con un total de 75
- **THEN** la postulación de Pedro muestra una puntuación consolidada de 75

#### Scenario: HU-09.1 E5 — Diferencia grande

- **GIVEN** el umbral de "Becas Ingeniería" es 20 y Ana dio 60 y Luis 90 a la postulación de María
- **WHEN** el sistema calcula la puntuación consolidada
- **THEN** la postulación queda marcada con "Diferencia grande entre evaluadores: revisar para desempate"

#### Scenario: HU-09.1 E6 — Diferencia pequeña

- **GIVEN** el umbral es 20 y Ana dio 80 y Luis 85 a la postulación de Pedro
- **WHEN** el sistema calcula la puntuación consolidada
- **THEN** la postulación no queda marcada

#### Scenario: HU-09.1 E7 — Doble disparo del cálculo

- **GIVEN** "Becas Ingeniería" usa promedio de evaluadores y Ana y Luis, los dos evaluadores asignados a la postulación de María, registraron totales de 80 y 90
- **WHEN** ambos envían su evaluación casi al mismo tiempo
- **THEN** la postulación de María queda con una única puntuación consolidada de 85, registrada una sola vez

#### Scenario: HU-09.1 E8 — Autor del cálculo automático

- **GIVEN** el sistema calculó la puntuación consolidada de la postulación de María el 10-oct-2026
- **WHEN** Carlos consulta el historial de esa postulación
- **THEN** el historial muestra el cálculo de la puntuación consolidada con el sistema como autor y el 10-oct-2026 como fecha

#### Scenario: HU-09.1 E9 — Consolidación con el evaluador reemplazado

- **GIVEN** Luis declaró un conflicto con María y Carlos asignó a Elena en su lugar (HU-06.2), y Ana ya envió su evaluación con un total de 80
- **WHEN** Elena envía su evaluación con un total de 90 y "Becas Ingeniería" usa promedio de evaluadores
- **THEN** la postulación de María muestra una puntuación consolidada de 85, calculada con las evaluaciones de Ana y Elena

### Requirement: Generar el ranking respetando cupo y presupuesto (HU-09.2)

El sistema SHALL ordenar las postulaciones consolidadas y mostrar el límite según cupos nuevos del ciclo y presupuesto disponible para becas de monto fijo, sin cambiar estados.

#### Scenario: HU-09.2 E1 — Ranking dentro del cupo

- **GIVEN** "Becas Ingeniería 2026-2" tiene cupo de 3, presupuesto suficiente para 3 becas y 5 postulaciones consolidadas
- **WHEN** Carlos genera el ranking
- **THEN** las 5 aparecen ordenadas de mayor a menor puntuación y las 3 primeras quedan "dentro del cupo"

#### Scenario: HU-09.2 E2 — El presupuesto limita el cupo

- **GIVEN** el ciclo tiene cupo de 3 pero el presupuesto disponible alcanza para 2 becas
- **WHEN** Carlos genera el ranking
- **THEN** solo las 2 primeras quedan "dentro del cupo" y el sistema señala "Presupuesto insuficiente para el cupo: requiere resolución (HU-10.1)"

#### Scenario: HU-09.2 E3 — Postulación sin consolidar

- **GIVEN** a la postulación de Pedro le falta una evaluación
- **WHEN** Carlos genera el ranking
- **THEN** la postulación de Pedro no aparece en el ranking y se lista como "Pendiente de consolidar"

#### Scenario: HU-09.2 E4 — Sin postulaciones consolidadas

- **GIVEN** ninguna postulación del ciclo tiene puntuación consolidada
- **WHEN** Carlos genera el ranking
- **THEN** el sistema muestra "No hay postulaciones con puntuación consolidada en este ciclo."

#### Scenario: HU-09.2 E5 — Marca visible en el ranking

- **GIVEN** la postulación de María está marcada por diferencia grande (HU-09.1)
- **WHEN** Carlos genera el ranking del ciclo
- **THEN** la postulación de María aparece con la marca

#### Scenario: HU-09.2 E6 — El presupuesto alcanza exactamente para el cupo

- **GIVEN** el ciclo tiene cupo de 3 y el presupuesto disponible alcanza exactamente para 3 becas
- **WHEN** Carlos genera el ranking
- **THEN** las 3 primeras quedan "dentro del cupo" y el sistema no señala el caso como presupuesto insuficiente

#### Scenario: HU-09.2 E7 — Generar el ranking no cambia estados

- **GIVEN** las 5 postulaciones consolidadas del ciclo están *En evaluación*
- **WHEN** Carlos genera el ranking
- **THEN** las 5 siguen *En evaluación*, incluidas las que quedaron "dentro del cupo"

#### Scenario: HU-09.2 E8 — Un postulante no accede al ranking

- **GIVEN** María es postulante del ciclo 2026-2 de "Becas Ingeniería"
- **WHEN** intenta acceder al ranking del ciclo
- **THEN** el sistema no le permite el acceso y María solo ve el estado de su propia postulación

#### Scenario: HU-09.2 E9 — El monto fijo del programa determina cuántas becas caben

- **GIVEN** "Becas Ingeniería" paga un monto fijo de 2.000 $ por periodo, la convocatoria 2026-2 tiene cupo de 4, su presupuesto disponible es de 6.000 $ y hay 5 postulaciones consolidadas
- **WHEN** Carlos genera el ranking
- **THEN** las 3 primeras quedan "dentro del cupo", porque 6.000 $ alcanzan para 3 becas de 2.000 $, y el sistema señala "Presupuesto insuficiente para el cupo: requiere resolución (HU-10.1)"

#### Scenario: HU-09.2 E10 — Una oferta pendiente sigue restando presupuesto

- **GIVEN** "Becas Ingeniería" paga un monto fijo de 2.000 $ por periodo, la convocatoria 2026-2 tiene cupo de 3 y, de los 6.000 $ no desembolsados del programa, 2.000 $ corresponden a una oferta ya emitida que el postulante todavía no respondió
- **WHEN** Carlos genera el ranking
- **THEN** el presupuesto disponible considerado es de 4.000 $ y solo las 2 primeras postulaciones quedan "dentro del cupo"

#### Scenario: HU-09.2 E11 — El cupo del ciclo es el de la convocatoria, no el del programa

- **GIVEN** "Becas Ingeniería" tiene un cupo de programa de 20 becarios totales, de los que 10 están ocupados por becarios vigentes, y la convocatoria 2026-2 tiene cupo de 3 becarios nuevos, con presupuesto suficiente para esas 3 becas y 5 postulaciones consolidadas
- **WHEN** Carlos genera el ranking
- **THEN** solo las 3 primeras quedan "dentro del cupo", según el cupo de la convocatoria, aunque el cupo total del programa admita más becarios

### Requirement: Resolver un empate o un caso límite con justificación (HU-10.1)

El sistema SHALL exigir al coordinador o jefatura una justificación trazable para resolver empates y casos límite, revalidando cupo y presupuesto sin otorgar becas.

#### Scenario: HU-10.1 E1 — Empate resuelto

- **GIVEN** queda un lugar en el cupo y María y Pedro tienen 85 de puntuación consolidada
- **WHEN** Carlos selecciona a María con la justificación "Mayor puntuación en necesidad socioeconómica" y confirma
- **THEN** María queda "dentro del cupo", Pedro queda fuera y la decisión queda registrada con Carlos, la fecha y la justificación

#### Scenario: HU-10.1 E2 — Sin justificación

- **GIVEN** Carlos seleccionó a María en un empate
- **WHEN** confirma sin escribir la justificación
- **THEN** el sistema no registra la decisión y muestra "Escribe la justificación de esta decisión."

#### Scenario: HU-10.1 E3 — Decide la jefatura del comité

- **GIVEN** Carlos designó a Luis como jefatura del comité de "Becas Ingeniería" al conformarlo (HU-06.1)
- **WHEN** resuelve el empate con una justificación
- **THEN** el sistema registra la decisión a nombre de Luis

#### Scenario: HU-10.1 E4 — Miembro sin jefatura

- **GIVEN** Ana es miembro del comité sin la jefatura
- **WHEN** intenta resolver el empate
- **THEN** el sistema no lo permite y muestra "Solo el coordinador o la jefatura del comité pueden resolver este caso."

#### Scenario: HU-10.1 E5 — Selección que excede el cupo

- **GIVEN** el cupo disponible es 1 y Carlos selecciona a María y a Pedro para ese único lugar
- **WHEN** escribe la justificación y confirma
- **THEN** el sistema no acepta la selección y muestra "La selección supera el cupo disponible del programa."

#### Scenario: HU-10.1 E6 — Selección que excede el presupuesto disponible

- **GIVEN** el presupuesto disponible alcanza para una beca más y Carlos selecciona a dos postulantes
- **WHEN** escribe la justificación y confirma
- **THEN** el sistema no acepta la selección y muestra "La selección supera el presupuesto disponible del programa."

#### Scenario: HU-10.1 E7 — Resolver el caso no cambia el estado de la postulación

- **GIVEN** la postulación de María está *En evaluación* y Carlos la selecciona para resolver un empate con la justificación "Mayor puntuación en necesidad socioeconómica"
- **WHEN** confirma la decisión
- **THEN** la postulación de María sigue *En evaluación* hasta que se registre su otorgamiento (HU-12.1, HU-15.1)

#### Scenario: HU-10.1 E8 — Una oferta pendiente mantiene reservado el presupuesto

- **GIVEN** "Becas Ingeniería" paga un monto fijo de 2.000 $ por periodo, el programa tiene 4.000 $ no desembolsados y 2.000 $ de ellos corresponden a una oferta ya emitida que el postulante todavía no respondió, y Carlos selecciona a María y a Pedro
- **WHEN** escribe la justificación y confirma
- **THEN** el sistema no acepta la selección y muestra "La selección supera el presupuesto disponible del programa.", porque la oferta pendiente sigue restando presupuesto

### Requirement: Dejar en lista de espera a los elegibles no otorgados (HU-10.2)

El sistema SHALL conservar el puesto confirmado de los elegibles no otorgados en lista de espera hasta el inicio de inscripciones de su universidad, sin cambiar su estado ni revelar la lista a postulantes.

#### Scenario: HU-10.2 E1 — Lista de espera creada

- **GIVEN** el ciclo tiene cupo de 3 y hay 5 postulaciones elegibles en el ranking
- **WHEN** Carlos confirma la lista de espera
- **THEN** las postulaciones en los puestos 4 y 5 quedan marcadas en lista de espera, en ese orden

#### Scenario: HU-10.2 E2 — La postulación no cambia de estado

- **GIVEN** la postulación de Pedro quedó en lista de espera
- **WHEN** Carlos la consulta
- **THEN** la postulación sigue *En evaluación* y muestra la marca "Lista de espera: puesto 1"

#### Scenario: HU-10.2 E3 — Lista de espera vacía

- **GIVEN** el ciclo tiene cupo de 5 y solo hay 4 postulaciones elegibles
- **WHEN** Carlos consulta la lista de espera
- **THEN** el sistema muestra "No hay postulantes en lista de espera en este ciclo."

#### Scenario: HU-10.2 E4 — Postulaciones no elegibles y retiradas excluidas

- **GIVEN** la postulación de Luis está *No elegible* y la de Pedro está *Retirada*, ambas del mismo ciclo
- **WHEN** Carlos confirma la lista de espera
- **THEN** ninguna de las dos queda marcada en lista de espera

#### Scenario: HU-10.2 E5 — Un postulante no ve la lista de espera del ciclo

- **GIVEN** María quedó en el puesto 1 y Pedro en el puesto 2 de la lista de espera del ciclo
- **WHEN** Pedro intenta acceder a la lista de espera del ciclo
- **THEN** el sistema no le permite el acceso y no le muestra la posición ni la identidad de María

#### Scenario: HU-10.2 E6 — El puesto fijado no se recalcula

- **GIVEN** Pedro quedó confirmado en el puesto 1 y María en el puesto 2 de la lista de espera del ciclo 2026-2 de "Becas Ingeniería"
- **WHEN** la postulación de Luis, que estaba pendiente de consolidar, obtiene después una puntuación consolidada mayor que la de Pedro
- **THEN** Pedro sigue en el puesto 1 y María en el puesto 2 de la lista de espera

#### Scenario: HU-10.2 E7 — Autor y fecha de la confirmación de la lista de espera

- **GIVEN** Carlos confirmó la lista de espera del ciclo 2026-2 de "Becas Ingeniería" el 10-oct-2026
- **WHEN** consulta el registro de esa confirmación
- **THEN** el registro muestra a Carlos como quien la confirmó y el 10-oct-2026 como fecha

#### Scenario: HU-10.2 E8 — La espera termina al iniciar las inscripciones de la universidad

- **GIVEN** Pedro estudia en la Universidad Central, cuyo periodo de inscripciones 2026-2 inicia el 20-oct-2026, y su postulación está en lista de espera del ciclo
- **WHEN** llega el 20-oct-2026 (UTC-4)
- **THEN** la postulación de Pedro deja de estar en lista de espera del ciclo y no se considera para la disponibilidad que se libere en ese periodo

#### Scenario: HU-10.2 E9 — La espera sigue vigente para otra universidad

- **GIVEN** Pedro estudia en la Universidad Central, que inicia sus inscripciones 2026-2 el 20-oct-2026, y María en la Universidad del Litoral, que las inicia el 05-nov-2026, y ambas postulaciones están en lista de espera del mismo ciclo
- **WHEN** llega el 20-oct-2026 (UTC-4)
- **THEN** la postulación de Pedro deja de estar en lista de espera y la de María sigue en lista de espera
