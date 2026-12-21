# Spec Delta — ofertas

## ADDED Requirements

### Requirement: El coordinador elige a quién ofertar entre las postulaciones seleccionadas de su programa (HU-15.1, HU-15.2)

La plataforma SHALL mostrar al coordinador, para cada programa que coordina, las postulaciones seleccionadas con la situación de su oferta (sin oferta, pendiente con su fecha límite, aceptada, rechazada o expirada) y SHALL ofrecer generar la oferta solo sobre una postulación sin oferta pendiente. Un coordinador MUST NOT ver las postulaciones seleccionadas de un programa que no coordina, y ningún otro rol MUST ver este listado.

#### Scenario: Coordinador ve las postulaciones seleccionadas de su programa (HU-15.1 flujo paso 1)
- **GIVEN** que Carlos coordina "Becas Ingeniería" y María fue seleccionada en ese programa sin oferta todavía
- **WHEN** Carlos abre las ofertas de "Becas Ingeniería"
- **THEN** ve a María sin oferta y con la opción "Generar oferta"

#### Scenario: Una postulación con oferta pendiente no ofrece generar otra (HU-15.1 Escenario 8)
- **GIVEN** que María ya tiene una oferta pendiente de "Becas Ingeniería" con fecha límite 15/10/2026
- **WHEN** Carlos abre las ofertas de "Becas Ingeniería"
- **THEN** ve la oferta de María pendiente hasta el 15/10/2026 y no tiene la opción de generar otra para esa postulación

#### Scenario: La oferta expirada aparece como expirada (HU-15.2 Escenario 1)
- **GIVEN** que la oferta de María venció el 15/10/2026 sin respuesta
- **WHEN** Carlos abre las ofertas de "Becas Ingeniería" el 16/10/2026
- **THEN** ve la oferta de María como expirada

#### Scenario: Coordinador de otro programa (HU-15.1 Escenario 7)
- **GIVEN** que Carlos coordina "Becas Salud" y no coordina "Becas Ingeniería"
- **WHEN** intenta abrir las ofertas de "Becas Ingeniería"
- **THEN** el sistema bloquea el acceso, responde "No tienes permiso para gestionar este programa." y no muestra ninguna postulación

### Requirement: Generación de la oferta desde la plataforma con revisión previa (HU-15.1)

Antes de confirmar la generación, la plataforma SHALL mostrar al coordinador el monto fijo por periodo que define el programa, la duración, las condiciones de permanencia y la fecha límite de aceptación que indica. La generación MUST NOT pedir código de un solo uso, y la plataforma SHALL mostrar tal cual el motivo cuando el sistema no genera la oferta.

#### Scenario: Oferta generada desde la plataforma (HU-15.1 Escenarios 1 y 12)
- **GIVEN** que María fue seleccionada en "Becas Ingeniería", el programa tiene presupuesto, cupo y condiciones de permanencia, y define un monto fijo de 1.200 por periodo
- **WHEN** el coordinador revisa el monto, la duración de 8 periodos y las condiciones, indica la fecha límite y confirma
- **THEN** la oferta de María queda pendiente con esa fecha límite, la postulación sigue *En evaluación* y no se le pidió ningún código de un solo uso

#### Scenario: Programa sin condiciones de permanencia (HU-15.1 Escenario 2)
- **GIVEN** que "Becas Arte" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador intenta generar una oferta
- **THEN** la plataforma muestra "El programa no tiene condiciones de permanencia definidas." y la postulación sigue sin oferta

#### Scenario: Presupuesto insuficiente (HU-15.1 Escenarios 3 y 13)
- **GIVEN** que "Becas Ingeniería" tiene 800 disponibles y la oferta de María requiere 1.200
- **WHEN** el coordinador confirma la generación
- **THEN** la plataforma muestra el motivo de indisponibilidad que devuelve el sistema y la postulación sigue sin oferta

#### Scenario: Falla al guardar la carta (HU-15.1 Escenario 4)
- **GIVEN** que el almacenamiento de la carta no responde
- **WHEN** el coordinador genera la oferta de María
- **THEN** la plataforma muestra "No se pudo guardar la carta de otorgamiento. Intenta de nuevo." y la postulación sigue sin oferta

#### Scenario: Postulación en un estado que no admite oferta (HU-15.1 Escenario 11)
- **GIVEN** que la postulación de Pedro en "Becas Ingeniería" está *Retirada*
- **WHEN** el coordinador intenta generar una oferta sobre ella
- **THEN** la plataforma muestra el estado actual de la postulación, *Retirada*, y no se genera la oferta

### Requirement: El postulante encuentra sus ofertas en la plataforma (HU-15.1)

La plataforma SHALL mostrar al postulante todas sus ofertas, con el programa, el periodo, la situación y la fecha límite, y SHALL abrir el detalle de cada una. Un postulante MUST NOT ver ofertas de otra persona.

#### Scenario: Postulante con una oferta pendiente (HU-15.1 flujo paso 8)
- **GIVEN** que el coordinador generó la oferta de María de "Becas Ingeniería" con fecha límite 15/10/2026
- **WHEN** María entra a sus ofertas
- **THEN** ve la oferta de "Becas Ingeniería" pendiente hasta el 15/10/2026 y puede abrirla

#### Scenario: Postulante sin ofertas
- **GIVEN** que Pedro no tiene ninguna oferta
- **WHEN** entra a sus ofertas
- **THEN** la plataforma le indica que no tiene ofertas y no muestra ofertas de otras personas

### Requirement: Detalle de la oferta y respuesta del titular desde la plataforma (HU-15.1, HU-16.1, HU-16.2)

La plataforma SHALL mostrar en el detalle de la oferta el programa, el periodo, el monto fijo por periodo, la duración, las condiciones de permanencia, si el programa exige compromiso, la fecha límite y la carta. Solo al titular de una oferta pendiente y vigente SHALL ofrecerle "Aceptar" y "Rechazar"; el coordinador del programa SHALL verla sin opciones de respuesta. El rechazo SHALL pedir confirmación con una justificación, y la plataforma SHALL mostrar tal cual los mensajes del sistema.

#### Scenario: El postulante recibe la oferta (HU-15.1 Escenario 5)
- **GIVEN** que el coordinador generó la oferta de María con fecha límite 15/10/2026
- **WHEN** María abre la oferta
- **THEN** ve el monto, la duración, las condiciones de permanencia, la fecha límite 15/10/2026 y las opciones "Aceptar" y "Rechazar"

#### Scenario: Oferta expirada al abrirla (HU-15.1 Escenario 6, HU-16.2 Escenario 4)
- **GIVEN** que la fecha límite de la oferta de María fue el 15/10/2026
- **WHEN** María la abre el 16/10/2026
- **THEN** ve "Esta oferta expiró el 15/10/2026." y no tiene las opciones "Aceptar" ni "Rechazar"

#### Scenario: El coordinador ve la oferta sin poder responderla (HU-16.1 Escenario 6)
- **GIVEN** que María tiene una oferta vigente de "Becas Ingeniería"
- **WHEN** el coordinador del programa abre esa oferta
- **THEN** ve su detalle y su situación, pero no tiene las opciones "Aceptar" ni "Rechazar"

#### Scenario: Otra persona no abre la oferta (HU-16.1 Escenario 5)
- **GIVEN** que la oferta pendiente de "Becas Ingeniería" es de María
- **WHEN** Pedro intenta abrirla desde su propia cuenta
- **THEN** la plataforma le niega el acceso y no muestra ningún dato de la oferta

#### Scenario: No confirma el rechazo (HU-16.2 Escenario 3)
- **GIVEN** que María eligió "Rechazar"
- **WHEN** cancela en la confirmación
- **THEN** la oferta sigue pendiente con sus opciones "Aceptar" y "Rechazar"

#### Scenario: Rechazo confirmado (HU-16.2 Escenario 1)
- **GIVEN** que María tiene una oferta vigente de "Becas Ingeniería"
- **WHEN** elige "Rechazar", escribe su justificación y confirma
- **THEN** la oferta aparece rechazada y ya no tiene opciones para responderla

#### Scenario: Oferta ya aceptada (HU-16.2 Escenario 6, HU-16.1 Escenario 7)
- **GIVEN** que María ya aceptó su oferta de "Becas Ingeniería"
- **WHEN** intenta responderla otra vez desde una pantalla abierta antes de aceptar
- **THEN** la plataforma muestra "Esta oferta ya fue aceptada." y no se crea una segunda beca

#### Scenario: Aceptación bloqueada por no doble beneficio (HU-16.1 Escenarios 3 y 12)
- **GIVEN** que María tiene una beca *Activa* de un programa marcado como "completo" y la oferta es de otro programa también "completo"
- **WHEN** elige "Aceptar"
- **THEN** la plataforma muestra tal cual el motivo que devuelve el sistema y la oferta sigue pendiente

#### Scenario: La postulación ya no está En evaluación (HU-16.1 Escenario 9)
- **GIVEN** que la postulación de María pasó a *Retirada* por otra vía antes de responder
- **WHEN** María elige "Aceptar"
- **THEN** la plataforma muestra "Esta oferta ya no está disponible."

### Requirement: Siguiente paso visible tras aceptar la oferta (HU-16.1)

Al aceptar, la plataforma SHALL indicar al titular el estado de su beca y su siguiente paso: firmar el compromiso, si el programa lo exige, o abrir su beca ya *Activa*, si no lo exige (`S10`). Un nuevo intento de la misma aceptación MUST NOT crear una segunda beca.

#### Scenario: Aceptación con compromiso exigido (HU-16.1 Escenario 1)
- **GIVEN** que María tiene una oferta vigente de "Becas Ingeniería" 2026-2, que exige compromiso, y no tiene otras becas
- **WHEN** elige "Aceptar"
- **THEN** ve su beca *Otorgada* y, como siguiente paso, firmar el compromiso

#### Scenario: Aceptación sin compromiso (HU-16.1 Escenario 2)
- **GIVEN** que Luis tiene una oferta vigente de "Becas Salud" 2026-2, que no exige compromiso
- **WHEN** elige "Aceptar"
- **THEN** ve su beca *Activa* y puede abrirla, sin ningún paso de firma

#### Scenario: Reintento de la misma aceptación (HU-16.1 Escenario 7)
- **GIVEN** que la respuesta a la aceptación de María no llegó a su pantalla por un corte de conexión
- **WHEN** María vuelve a elegir "Aceptar" sobre la misma oferta
- **THEN** ve la misma beca y el mismo siguiente paso, sin un segundo otorgamiento
