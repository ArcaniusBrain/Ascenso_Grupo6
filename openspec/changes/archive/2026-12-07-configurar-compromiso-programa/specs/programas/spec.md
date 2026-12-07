## ADDED Requirements

### Requirement: Configuración del compromiso del becario por programa (RF-17, HU-17.1)

El coordinador responsable de un programa (o Dirección) SHALL poder configurar de forma separada a las condiciones de permanencia si el programa exige un compromiso firmado del becario y cuáles son sus condiciones. Cada programa MUST conservar sus propias condiciones independientes y publicar `CompromisoRequerido.v1` vía Outbox para su proyección en `S4`.

#### Scenario: Configurar programa que exige compromiso con condiciones propias (HU-17.1 Escenarios 1 y 3)
- **GIVEN** que "Becas Ingeniería" y "Becas Arte" no exigen compromiso inicialmente
- **WHEN** el coordinador configura "Becas Ingeniería" con `exigeCompromiso = true` y condiciones "Cumplir 40 horas de servicio por periodo", y configura "Becas Arte" con `exigeCompromiso = true` y condiciones distintas
- **THEN** cada programa muestra que exige compromiso con sus propias condiciones, sin alterar sus condiciones de permanencia académica
- **AND** `S2` incrementa `Version` y registra `CompromisoRequerido.v1` en el Outbox en la misma transacción

#### Scenario: Rechazar compromiso activo sin condiciones (HU-17.1 Escenario 2, FA-2)
- **GIVEN** que el coordinador marca que el programa exige compromiso
- **WHEN** intenta guardar sin escribir condiciones (nulo o espacios en blanco)
- **THEN** el sistema no guarda cambios y responde `422 Unprocessable Entity` con el mensaje literal "Escribe las condiciones del compromiso."

#### Scenario: Programa sin compromiso (HU-17.1 Escenario 4, FA-1)
- **GIVEN** que "Becas Salud" se configura con `exigeCompromiso = false`
- **WHEN** se consulta el programa o se desactiva el compromiso previamente activo
- **THEN** el programa queda con `exigeCompromiso = false` y `condicionesCompromiso = null` para que `S4` no exija firma de compromiso

#### Scenario: Restringir acceso por rol y programa asignado (HU-17.1 Escenarios 5 y 6, FA-3 y FA-4)
- **GIVEN** que existe "Becas Ingeniería"
- **WHEN** un usuario con rol `FINANZAS` (u otro rol sin permiso como `EVALUADOR` o `BECARIO`) intenta configurar el compromiso
- **THEN** el sistema responde `403 Forbidden` sin modificar el programa
- **AND** cuando un coordinador que no tiene asignado "Becas Ingeniería" intenta configurar su compromiso, el sistema responde `403 Forbidden` con el mensaje literal "No tienes permiso para gestionar este programa."
