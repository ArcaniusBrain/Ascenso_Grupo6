# Spec Delta — programas

## ADDED Requirements

### Requirement: Política de consecuencias visible y editable en la configuración del programa (HU-25.1)

La plataforma SHALL mostrar, dentro de la configuración de un programa, una sección «Política de consecuencias» con las consecuencias que contempla la política vigente (llamado de atención, suspensión, revocación, en ese orden de gravedad) y su descripción. La sección SHALL permitir marcar las consecuencias, escribir la descripción y guardar, mostrando tal cual el mensaje del sistema cuando no se guarda.

#### Scenario: Política registrada desde la plataforma (HU-25.1 Escenario 1)
- **GIVEN** que "Becas Ingeniería" tiene condiciones de permanencia definidas
- **WHEN** el coordinador abre la configuración del programa, marca "Llamado de atención" y "Suspensión", escribe la descripción de la política y guarda
- **THEN** la sección muestra la política con esas dos consecuencias y la descripción escrita

#### Scenario: Ninguna consecuencia marcada (HU-25.1 Escenario 2)
- **GIVEN** que el coordinador está definiendo la política de "Becas Ingeniería"
- **WHEN** guarda sin marcar ninguna consecuencia
- **THEN** la plataforma no guarda y muestra "Marca al menos una consecuencia de la política del programa."

### Requirement: La sección remite a las condiciones cuando el programa no las tiene (HU-25.1)

Si el programa no tiene condiciones de permanencia definidas, la sección «Política de consecuencias» SHALL mostrar el mensaje literal de la HU, SHALL llevar a la configuración de las condiciones del programa (HU-11.2) y MUST NOT ofrecer guardar la política.

#### Scenario: Programa sin condiciones de permanencia (HU-25.1 Escenario 9)
- **GIVEN** que "Becas Ingeniería" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador abre "Política de consecuencias" de ese programa
- **THEN** la plataforma muestra "Este programa no tiene condiciones de permanencia definidas." y lo lleva a las condiciones de permanencia del programa

### Requirement: Solo el coordinador del programa y Dirección ven la sección de la política (HU-25.1)

La sección «Política de consecuencias» SHALL mostrarse únicamente al coordinador responsable del programa y a Dirección. A cualquier otra persona que abra la configuración del programa, la plataforma MUST NOT mostrarle la sección ni su contenido.

#### Scenario: Coordinadora de otro programa (HU-25.1 Escenario 7)
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** abre la configuración de "Becas Ingeniería"
- **THEN** no ve la sección "Política de consecuencias" ni puede modificarla
