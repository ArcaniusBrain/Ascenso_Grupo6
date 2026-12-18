# Spec Delta

## ADDED Requirements

### Requirement: Política de consecuencias del programa (RF-25, HU-25.1)

El coordinador del programa SHALL poder registrar qué consecuencias contempla la política de su programa, entre llamado de atención, suspensión y revocación, junto con la descripción de la política. La política registrada MUST quedar disponible para aplicar las consecuencias por incumplimiento (HU-25.1, HU-25.2).

#### Scenario: Política registrada
- **GIVEN** que "Becas Ingeniería" tiene condiciones de permanencia definidas
- **WHEN** el coordinador marca "Llamado de atención" y "Suspensión", escribe la descripción de la política y guarda
- **THEN** la política queda registrada para el programa con esas dos consecuencias

#### Scenario: La política guardada reemplaza a la anterior
- **GIVEN** que la política de "Becas Ingeniería" contempla "Llamado de atención" y "Revocación"
- **WHEN** el coordinador desmarca "Revocación" y guarda
- **THEN** la política vigente del programa contempla solo "Llamado de atención"

### Requirement: La política contempla al menos una consecuencia (RF-25, HU-25.1)

El sistema MUST NOT guardar una política de consecuencias sin ninguna consecuencia marcada, y SHALL mostrar "Marca al menos una consecuencia de la política del programa." (HU-25.1).

#### Scenario: Ninguna consecuencia marcada
- **GIVEN** que el coordinador está definiendo la política de "Becas Ingeniería"
- **WHEN** guarda sin marcar ninguna consecuencia
- **THEN** el sistema no guarda y muestra "Marca al menos una consecuencia de la política del programa."

### Requirement: La política exige condiciones de permanencia definidas (RF-25, HU-25.1)

Si el programa no tiene condiciones de permanencia definidas, el sistema SHALL mostrar "Este programa no tiene condiciones de permanencia definidas.", remitir a la configuración del programa (HU-11.2) y MUST NOT registrar la política (HU-25.1).

#### Scenario: Programa sin condiciones de permanencia
- **GIVEN** que "Becas Ingeniería" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador abre "Política de consecuencias" de ese programa
- **THEN** el sistema muestra "Este programa no tiene condiciones de permanencia definidas." y remite a la configuración del programa (HU-11.2)

#### Scenario: Guardar la política de un programa sin condiciones de permanencia
- **GIVEN** que "Becas Ingeniería" no tiene condiciones de permanencia definidas
- **WHEN** el coordinador intenta guardar una política que contempla "Suspensión"
- **THEN** el sistema no la guarda y muestra "Este programa no tiene condiciones de permanencia definidas."

### Requirement: El coordinador ve y define solo la política de sus propios programas (RF-25, HU-25.1)

La política de consecuencias de un programa SHALL poder verse y modificarse únicamente por el coordinador responsable de ese programa (HU-25.1, RF-37).

#### Scenario: Coordinador de otro programa
- **GIVEN** que Carla es coordinadora de "Becas Salud" y no de "Becas Ingeniería"
- **WHEN** intenta abrir la política de consecuencias de "Becas Ingeniería"
- **THEN** el sistema no le permite verla ni modificarla
