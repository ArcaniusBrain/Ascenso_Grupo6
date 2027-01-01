# evaluacion-puntuacion Specification

## Purpose

Definir el comportamiento observable de la configuración y bloqueo de rúbricas de evaluación por programa y ciclo, el registro y envío independiente de puntuaciones y comentarios por los evaluadores, y el ocultamiento de puntuaciones ajenas hasta el cierre del periodo de revisión (RF-07 y RF-08: HU-07.1, HU-07.2, HU-08.1 y HU-08.2).

## Requirements

### Requirement: Definir la rúbrica del programa con pesos que sumen 100 % (HU-07.1)

La configuración del programa SHALL exigir criterios con nombre, rangos válidos y pesos que sumen 100 %, bajo control del coordinador responsable.

#### Scenario: HU-07.1 E1 — Rúbrica definida con pesos que suman 100 %

- **GIVEN** Carlos abre la rúbrica de "Becas Ingeniería"
- **WHEN** agrega "Mérito académico" con peso 40 %, "Necesidad socioeconómica" con peso 40 % y "Ensayo" con peso 20 %, todos con rango de 0 a 10, y guarda
- **THEN** el sistema acepta la rúbrica y la guarda con esos tres criterios

#### Scenario: HU-07.1 E2 — Rango inválido

- **GIVEN** Carlos agrega el criterio "Ensayo"
- **WHEN** indica un rango de 10 a 0
- **THEN** el sistema no lo acepta y muestra "El valor mínimo del rango debe ser menor que el máximo."

#### Scenario: HU-07.1 E3 — Suma menor

- **GIVEN** los pesos de la rúbrica son 40 %, 30 % y 20 %
- **WHEN** Carlos guarda
- **THEN** el sistema no acepta la rúbrica y muestra "Los pesos suman 90 %. Deben sumar 100 %."

#### Scenario: HU-07.1 E4 — Suma mayor

- **GIVEN** los pesos de la rúbrica son 50 %, 40 % y 20 %
- **WHEN** Carlos guarda
- **THEN** el sistema no acepta la rúbrica y muestra "Los pesos suman 110 %. Deben sumar 100 %."

#### Scenario: HU-07.1 E5 — Finanzas no modifica rúbricas

- **GIVEN** Pablo es administrador financiero
- **WHEN** intenta modificar la rúbrica de "Becas Ingeniería"
- **THEN** el sistema no lo permite, muestra "Tu rol no permite modificar rúbricas de evaluación." y la rúbrica queda igual

#### Scenario: HU-07.1 E6 — Rango con mínimo igual al máximo

- **GIVEN** Carlos agrega el criterio "Entrevista"
- **WHEN** indica un rango de 5 a 5
- **THEN** el sistema no lo acepta y muestra "El valor mínimo del rango debe ser menor que el máximo."

#### Scenario: HU-07.1 E7 — Rúbrica de un programa que no coordina

- **GIVEN** Carlos coordina "Becas Ingeniería" y no coordina "Becas Salud"
- **WHEN** intenta modificar la rúbrica de "Becas Salud"
- **THEN** el sistema no le muestra la pantalla y muestra "No tienes permiso para gestionar este programa."

#### Scenario: HU-07.1 E8 — Criterio sin nombre

- **GIVEN** Carlos agrega un criterio sin indicar un nombre
- **WHEN** intenta guardarlo con peso 20 % y rango de 0 a 10
- **THEN** el sistema no lo acepta y muestra "El criterio necesita un nombre."

### Requirement: Bloquear la rúbrica al comenzar la evaluación del ciclo (HU-07.2)

El sistema SHALL fijar la rúbrica del ciclo y bloquear sus cambios al abrir Dirección el periodo de evaluación, aun sin puntuaciones.

#### Scenario: HU-07.2 E1 — Antes de la evaluación

- **GIVEN** ninguna postulación del ciclo 2026-2 de "Becas Ingeniería" está *En evaluación*
- **WHEN** Carlos cambia el peso de "Ensayo"
- **THEN** el sistema acepta el cambio (sujeto a HU-07.1)

#### Scenario: HU-07.2 E2 — Evaluación iniciada

- **GIVEN** Ana ya registró puntuaciones en una postulación del ciclo 2026-2 de "Becas Ingeniería"
- **WHEN** Carlos intenta cambiar el peso de "Ensayo"
- **THEN** el sistema no lo permite y muestra "La evaluación de este ciclo ya comenzó. La rúbrica no se puede modificar."

#### Scenario: HU-07.2 E3 — Agregar un criterio tras el inicio

- **GIVEN** la evaluación del ciclo 2026-2 de "Becas Ingeniería" ya comenzó
- **WHEN** Carlos intenta agregar el criterio "Entrevista"
- **THEN** el sistema no lo permite y la rúbrica sigue igual

#### Scenario: HU-07.2 E4 — Eliminar un criterio tras el inicio

- **GIVEN** Ana ya registró puntuaciones en una postulación del ciclo 2026-2 de "Becas Ingeniería"
- **WHEN** Carlos intenta eliminar el criterio "Ensayo"
- **THEN** el sistema no lo permite y muestra "La evaluación de este ciclo ya comenzó. La rúbrica no se puede modificar."

#### Scenario: HU-07.2 E5 — Rúbrica bloqueada al abrir el periodo, sin puntuaciones registradas

- **GIVEN** Dirección abrió el periodo de evaluación del ciclo 2026-2 de "Becas Ingeniería" y ningún evaluador registró puntuaciones todavía
- **WHEN** Carlos intenta cambiar el peso de "Ensayo"
- **THEN** el sistema no lo permite y muestra "La evaluación de este ciclo ya comenzó. La rúbrica no se puede modificar."

### Requirement: Puntuar, comentar y enviar mi evaluación (HU-08.1)

El sistema SHALL permitir al evaluador asignado puntuar y comentar de forma independiente según la rúbrica aplicada y enviar solo si completa todos los criterios dentro de sus rangos.

#### Scenario: HU-08.1 E1 — Puntuación registrada

- **GIVEN** Ana tiene asignada la postulación de María y "Ensayo" tiene rango de 0 a 10
- **WHEN** registra 8 en "Ensayo" con el comentario "Ensayo claro y bien argumentado", y guarda
- **THEN** el sistema guarda la puntuación y el comentario

#### Scenario: HU-08.1 E2 — Fuera de rango

- **GIVEN** "Ensayo" tiene rango de 0 a 10
- **WHEN** Ana registra 12 en "Ensayo"
- **THEN** el sistema no la acepta y muestra "La puntuación de 'Ensayo' debe estar entre 0 y 10."

#### Scenario: HU-08.1 E3 — Postulación no asignada

- **GIVEN** Ana no tiene asignada la postulación de Luis
- **WHEN** intenta abrirla
- **THEN** el sistema no se la muestra y muestra "No tienes asignada esta postulación."

#### Scenario: HU-08.1 E4 — Evaluación enviada

- **GIVEN** Ana puntuó los tres criterios de la rúbrica en la postulación de María
- **WHEN** pulsa "Enviar evaluación"
- **THEN** el sistema registra su evaluación como enviada

#### Scenario: HU-08.1 E5 — Falta un criterio

- **GIVEN** Ana no puntuó "Necesidad socioeconómica"
- **WHEN** pulsa "Enviar evaluación"
- **THEN** el sistema no la envía y muestra "Falta puntuar: Necesidad socioeconómica."

#### Scenario: HU-08.1 E6 — Dos evaluadores al mismo tiempo

- **GIVEN** Ana y Luis evalúan la postulación de María
- **WHEN** ambos envían su evaluación al mismo tiempo
- **THEN** el sistema guarda las dos evaluaciones completas, cada una con sus propias puntuaciones, sin que una altere la otra

#### Scenario: HU-08.1 E7 — Puntuaciones en los límites exactos del rango

- **GIVEN** "Ensayo" y "Mérito académico" tienen rango de 0 a 10
- **WHEN** Ana registra 0 en "Ensayo" y 10 en "Mérito académico", y guarda
- **THEN** el sistema acepta ambas puntuaciones, porque los valores mínimo y máximo del rango están incluidos

#### Scenario: HU-08.1 E8 — Sin postulaciones asignadas

- **GIVEN** Ana no tiene ninguna postulación asignada
- **WHEN** abre su lista de postulaciones asignadas
- **THEN** el sistema muestra "No tienes postulaciones asignadas."

### Requirement: Ocultar las puntuaciones de otros evaluadores hasta el cierre (HU-08.2)

El sistema SHALL ocultar las puntuaciones ajenas al evaluador hasta que termine el día de cierre en UTC-4, incluso ante consultas directas.

#### Scenario: HU-08.2 E1 — Ve sus propias puntuaciones

- **GIVEN** Ana registró sus puntuaciones en la postulación de María
- **WHEN** abre esa postulación
- **THEN** ve sus puntuaciones y comentarios

#### Scenario: HU-08.2 E2 — Puntuaciones de otro ocultas

- **GIVEN** Luis registró puntuaciones en la postulación de María y el periodo de revisión está abierto
- **WHEN** Ana abre esa postulación
- **THEN** no ve las puntuaciones de Luis

#### Scenario: HU-08.2 E3 — Oculta aunque el otro ya envió

- **GIVEN** Luis envió su evaluación de la postulación de María y el periodo de revisión está abierto
- **WHEN** Ana abre esa postulación
- **THEN** no ve las puntuaciones de Luis

#### Scenario: HU-08.2 E4 — Puntuaciones visibles tras el cierre

- **GIVEN** Luis envió su evaluación de la postulación de María y el periodo de revisión ya cerró
- **WHEN** Ana abre esa postulación
- **THEN** ve las puntuaciones de Luis (S9)

#### Scenario: HU-08.2 E5 — Acceso directo bloqueado

- **GIVEN** Ana registró puntuaciones en la postulación de María y el periodo de revisión está abierto
- **WHEN** Luis intenta acceder directamente, por enlace o identificador, a la evaluación registrada por Ana para esa postulación
- **THEN** el sistema le niega el acceso igual que si lo intentara desde la interfaz

#### Scenario: HU-08.2 E6 — El día de cierre cuenta completo

- **GIVEN** el periodo de revisión del ciclo 2026-2 de "Becas Ingeniería" cierra el 15-oct-2026 y Luis ya envió su evaluación de la postulación de María
- **WHEN** Ana abre esa postulación a las 22:00 (UTC-4) del 15-oct-2026
- **THEN** no ve las puntuaciones de Luis, porque el periodo sigue abierto hasta las 23:59 (UTC-4) de ese día

#### Scenario: HU-08.2 E7 — Visibles al pasar el día de cierre

- **GIVEN** el periodo de revisión del ciclo 2026-2 de "Becas Ingeniería" cierra el 15-oct-2026 y Luis ya envió su evaluación de la postulación de María
- **WHEN** Ana abre esa postulación a las 00:10 (UTC-4) del 16-oct-2026
- **THEN** ve las puntuaciones de Luis, porque el periodo de revisión ya cerró
