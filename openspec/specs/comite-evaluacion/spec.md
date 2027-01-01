# comite-evaluacion Specification

## Purpose

Definir el comportamiento observable de la conformación del comité evaluador por programa, la asignación y reasignación de evaluadores por postulación con control de excepciones, y la declaración permanente de conflictos de interés (RF-06 y RF-39: HU-06.1, HU-06.2 y HU-39.1).

## Requirements

### Requirement: Conformar el comité de un programa (HU-06.1)

El sistema SHALL permitir al coordinador conformar el comité de su programa con evaluadores habilitados distintos, al menos uno y exactamente una jefatura, registrando autor y fecha.

#### Scenario: HU-06.1 E1 — Comité conformado

- **GIVEN** Ana es evaluadora interna y Luis es evaluador externo, ambos con acceso a la plataforma
- **WHEN** Carlos los agrega al comité de "Becas Ingeniería", designa a Luis como jefatura del comité y guarda
- **THEN** el comité de "Becas Ingeniería" queda con Ana y Luis, y Luis como jefatura del comité

#### Scenario: HU-06.1 E2 — Comité sin evaluadores

- **GIVEN** Carlos abre el comité de "Becas Salud"
- **WHEN** guarda sin agregar evaluadores
- **THEN** el sistema no guarda y muestra "El comité debe tener al menos un evaluador."

#### Scenario: HU-06.1 E3 — Programa sin comité

- **GIVEN** "Becas Salud" no tiene comité
- **WHEN** Carlos abre "Comité evaluador" en ese programa
- **THEN** el sistema muestra "Este programa aún no tiene comité evaluador."

#### Scenario: HU-06.1 E4 — Comité sin jefatura designada

- **GIVEN** Carlos agregó a Ana y a Luis al comité de "Becas Ingeniería"
- **WHEN** guarda sin designar la jefatura del comité
- **THEN** el sistema no guarda y muestra "Designa a un miembro del comité como jefatura."

#### Scenario: HU-06.1 E5 — Evaluador duplicado

- **GIVEN** Carlos ya agregó a Ana al comité de "Becas Ingeniería"
- **WHEN** intenta agregarla nuevamente antes de guardar
- **THEN** el sistema no agrega un segundo registro de Ana y muestra "Ana ya forma parte de este comité."

#### Scenario: HU-06.1 E6 — Comité de un programa que no coordina

- **GIVEN** Carlos coordina "Becas Ingeniería" y no coordina "Becas Salud"
- **WHEN** intenta abrir "Comité evaluador" de "Becas Salud"
- **THEN** el sistema no le muestra la pantalla y muestra "No tienes permiso para gestionar este programa."

#### Scenario: HU-06.1 E7 — Usuario sin rol de evaluador

- **GIVEN** Pablo es administrador financiero y no tiene rol de evaluador
- **WHEN** Carlos intenta agregarlo al comité de "Becas Ingeniería"
- **THEN** el sistema no lo agrega y muestra "Solo se pueden agregar usuarios con rol de evaluador."

#### Scenario: HU-06.1 E8 — Más de una jefatura designada

- **GIVEN** Carlos agregó a Ana y a Luis al comité de "Becas Ingeniería"
- **WHEN** guarda el comité con Ana y Luis designados como jefatura
- **THEN** el sistema no guarda y muestra "El comité solo puede tener una jefatura."

#### Scenario: HU-06.1 E9 — Autor y fecha de la última modificación del comité

- **GIVEN** Carlos guardó el comité de "Becas Ingeniería" el 10-oct-2026
- **WHEN** consulta el comité de "Becas Ingeniería"
- **THEN** el registro del comité muestra a Carlos y el 10-oct-2026 como autor y fecha de su última modificación

### Requirement: Asignar los evaluadores de cada postulación (HU-06.2)

El sistema SHALL exigir para cada postulación en evaluación al menos dos evaluadores vigentes del comité sin conflicto, salvo excepción autorizada por el coordinador para uno, y permitir la sustitución tras un conflicto.

#### Scenario: HU-06.2 E1 — Dos evaluadores asignados sin conflicto

- **GIVEN** la postulación de María está *En evaluación*, y Ana y Luis son del comité de "Becas Ingeniería" y no tienen conflictos declarados con María
- **WHEN** Carlos asigna a Ana y a Luis y guarda
- **THEN** la postulación queda asignada a ambos

#### Scenario: HU-06.2 E2 — Un solo evaluador sin excepción

- **GIVEN** la postulación de María está *En evaluación*
- **WHEN** Carlos asigna solo a Ana y guarda sin autorizar una excepción
- **THEN** el sistema no guarda y muestra "Cada postulación necesita al menos dos evaluadores. Asigna otro o autoriza una excepción."

#### Scenario: HU-06.2 E3 — Excepción autorizada

- **GIVEN** Carlos asignó solo a Ana a la postulación de María
- **WHEN** autoriza la excepción y confirma
- **THEN** la asignación queda guardada con Ana como única evaluadora y la excepción registrada a nombre de Carlos

#### Scenario: HU-06.2 E4 — Solo el coordinador autoriza

- **GIVEN** Ana es miembro del comité de "Becas Ingeniería"
- **WHEN** intenta autorizar la excepción en la postulación de María
- **THEN** el sistema no lo permite y muestra "Solo el coordinador del programa puede autorizar esta excepción."

#### Scenario: HU-06.2 E5 — Asignación bloqueada por conflicto

- **GIVEN** Luis declaró un conflicto de interés con María
- **WHEN** Carlos intenta asignarlo a la postulación de María
- **THEN** el sistema no lo asigna y muestra "Luis declaró un conflicto de interés con esta postulante y no puede evaluarla."

#### Scenario: HU-06.2 E6 — Conflicto declarado después de la asignación

- **GIVEN** Luis estaba asignado a la postulación de María y luego declaró un conflicto con ella
- **WHEN** Luis intenta abrir esa postulación
- **THEN** el sistema no se la muestra y muestra "Declaraste un conflicto de interés con este postulante. No puedes participar en su evaluación."

#### Scenario: HU-06.2 E7 — Postulación no elegible y lista vacía

- **GIVEN** ninguna postulación del ciclo está *En evaluación* y la postulación de Luis está *No elegible*
- **WHEN** Carlos abre la asignación
- **THEN** la postulación de Luis no aparece y el sistema muestra "No hay postulaciones en evaluación para asignar."

#### Scenario: HU-06.2 E8 — Evaluador fuera del comité del programa

- **GIVEN** Marta es evaluadora del comité de "Becas Salud" pero no de "Becas Ingeniería"
- **WHEN** Carlos intenta asignarla a una postulación de "Becas Ingeniería"
- **THEN** el sistema no la asigna y muestra "Marta no es miembro del comité de este programa."

#### Scenario: HU-06.2 E9 — Postulación que ya no está en evaluación

- **GIVEN** la postulación de Pedro está *Otorgada*
- **WHEN** Carlos intenta asignarle evaluadores
- **THEN** el sistema no lo permite y muestra "Esta postulación ya no está en evaluación."

#### Scenario: HU-06.2 E10 — Postulación pendiente de reasignación tras un conflicto posterior

- **GIVEN** Ana y Luis estaban asignados a la postulación de María sin excepción autorizada y Luis declaró un conflicto de interés con ella (HU-39.1)
- **WHEN** Carlos abre la asignación de evaluadores del ciclo
- **THEN** la postulación de María aparece con una sola evaluadora, Ana, y marcada "Pendiente de reasignación: asigna a otro evaluador del comité en lugar de Luis o autoriza una excepción."

#### Scenario: HU-06.2 E11 — El lugar del evaluador con conflicto pasa a otro evaluador del comité

- **GIVEN** la postulación de María quedó pendiente de reasignación con Ana como única evaluadora, y Elena es miembro del comité de "Becas Ingeniería" sin conflicto declarado con María
- **WHEN** Carlos asigna a Elena en el lugar de Luis y guarda
- **THEN** la postulación de María queda asignada a Ana y a Elena y deja de estar marcada como pendiente de reasignación

### Requirement: Declarar un conflicto de interés y restringir mi participación en ese caso (HU-39.1)

El sistema SHALL registrar de forma permanente y sin duplicados el conflicto del evaluador o coordinador con un postulante e impedir su participación en ese caso y en postulaciones posteriores de la misma persona.

#### Scenario: HU-39.1 E1 — Evaluador declara un conflicto

- **GIVEN** Luis es miembro del comité de "Becas Ingeniería 2026-2" y María Pérez es su sobrina
- **WHEN** Luis declara un conflicto de interés con María Pérez
- **THEN** el sistema registra la declaración con Luis, María Pérez y la fecha

#### Scenario: HU-39.1 E2 — Coordinador declara un conflicto

- **GIVEN** Laura coordina "Becas Ingeniería" y conoce a Jorge Díaz
- **WHEN** declara un conflicto de interés con Jorge Díaz
- **THEN** el sistema registra la declaración con Laura, Jorge Díaz y la fecha

#### Scenario: HU-39.1 E3 — Declaración repetida

- **GIVEN** Luis ya declaró un conflicto con María Pérez
- **WHEN** intenta declararlo otra vez
- **THEN** el sistema no crea otra declaración y muestra "Ya declaraste un conflicto de interés con este postulante."

#### Scenario: HU-39.1 E4 — Evaluador restringido

- **GIVEN** Luis declaró un conflicto con María Pérez
- **WHEN** intenta puntuar la postulación de María
- **THEN** el sistema lo impide y muestra "Declaraste un conflicto de interés con este postulante. No puedes participar en su evaluación."

#### Scenario: HU-39.1 E5 — Coordinador restringido

- **GIVEN** Laura declaró un conflicto con Jorge Díaz
- **WHEN** intenta anular el resultado No elegible de Jorge (HU-04.2)
- **THEN** el sistema lo impide y muestra "Declaraste un conflicto de interés con este postulante. No puedes decidir sobre su postulación."

#### Scenario: HU-39.1 E6 — El lugar del evaluador con conflicto pasa a otro evaluador del comité

- **GIVEN** la postulación de María tenía asignados a Luis y Ana, y el comité de "Becas Ingeniería 2026-2" tiene además a Rosa, sin conflicto con María
- **WHEN** Luis declara un conflicto con María
- **THEN** el lugar de Luis pasa a Rosa, la postulación vuelve a tener dos evaluadores asignados y el coordinador queda informado del reemplazo (HU-06.2)

#### Scenario: HU-39.1 E7 — Finanzas no tiene la opción de declarar conflicto de interés

- **GIVEN** Pablo es administrador financiero
- **WHEN** busca la opción de declarar un conflicto de interés sobre un postulante
- **THEN** el sistema no le ofrece esa acción, porque no tiene poder de decisión ni de evaluación sobre la postulación (RF-39)

#### Scenario: HU-39.1 E8 — El conflicto persiste si el postulante vuelve a postular

- **GIVEN** Luis declaró un conflicto de interés con María Pérez en el ciclo "Becas Ingeniería 2026-2"
- **WHEN** María vuelve a postular en el ciclo "Becas Ingeniería 2027-1" y Luis es asignado como evaluador
- **THEN** el sistema le impide puntuar la nueva postulación de María y muestra "Declaraste un conflicto de interés con este postulante. No puedes participar en su evaluación."

#### Scenario: HU-39.1 E9 — La opción de declarar está disponible antes de puntuar

- **GIVEN** a Luis se le asignó la postulación de María Pérez y aún no ha registrado ninguna puntuación en ella
- **WHEN** abre esa postulación
- **THEN** ve disponible la opción "Declarar conflicto de interés"

#### Scenario: HU-39.1 E10 — No queda otro evaluador del comité sin conflicto

- **GIVEN** el comité de "Becas Ingeniería 2027-1" solo tiene a Luis y Ana, y Ana ya declaró un conflicto con María Pérez
- **WHEN** Luis declara también un conflicto con María Pérez
- **THEN** la postulación de María queda sin evaluadores habilitados y el sistema lo indica al coordinador para asignar otro evaluador o autorizar la excepción (HU-06.2)
