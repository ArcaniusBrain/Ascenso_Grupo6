# Spec Delta

## ADDED Requirements

### Requirement: La sesión lleva el alcance de la persona (HU-37.1, HU-24.2, HU-17.2)

Al abrir la sesión, el sistema SHALL incluir la cédula de la persona, la universidad aliada del enlace de universidad y los programas asignados al coordinador, y SHALL aplicar ese alcance en cada operación del servidor. Una persona sin universidad o sin programas asignados MUST NOT obtener acceso a datos de ninguna universidad ni de ningún programa por ese motivo.

#### Scenario: Becario que consulta su propia beca
- **GIVEN** que Pedro es becario y abrió su sesión con verificación en dos pasos
- **WHEN** consulta su beca desde la plataforma
- **THEN** el sistema lo reconoce como titular de la beca y le muestra sus datos

#### Scenario: Enlace de universidad
- **GIVEN** que el enlace de la Universidad del Norte abrió su sesión
- **WHEN** abre la lista de becarios de su universidad
- **THEN** ve solo los becarios de la Universidad del Norte

#### Scenario: Coordinador sin programas asignados
- **GIVEN** que una coordinadora no tiene programas asignados
- **WHEN** abre la lista de becas
- **THEN** no ve becas de ningún programa

### Requirement: Dirección asigna los programas de cada coordinador (HU-37.1)

El sistema SHALL permitir que Dirección asigne o retire los programas de un usuario con el rol de coordinador al darlo de alta o al editarlo. Un cambio de asignación SHALL aplicarse a partir de la siguiente sesión del coordinador.

#### Scenario: Asignación de un programa
- **GIVEN** que Laura es coordinadora sin programas asignados
- **WHEN** Dirección le asigna "Becas Ingeniería" y Laura vuelve a iniciar sesión
- **THEN** Laura ve y gestiona las becas de "Becas Ingeniería"

#### Scenario: Otro rol no asigna programas
- **GIVEN** que un coordinador intenta asignarse un programa
- **WHEN** guarda el cambio
- **THEN** el sistema no lo permite
