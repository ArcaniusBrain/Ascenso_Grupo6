## ADDED Requirements

### Requirement: Ver los indicadores clave actualizados sin recargar la página (HU-40.1)

El sistema SHALL actualizar sin recargar el panel de Dirección con postulantes activos por ciclo, aprobación, ejecución frente a disponibilidad y riesgo de incumplimiento, sin exponer datos socioeconómicos individuales.

#### Scenario: HU-40.1 E1 — Panel con los cuatro indicadores

- **GIVEN** hay ciclos, postulaciones, desembolsos y becarios registrados
- **WHEN** Dirección abre el panel
- **THEN** ve postulantes activos por ciclo, tasa de aprobación, presupuesto ejecutado frente a disponible y becarios en riesgo de incumplimiento

#### Scenario: HU-40.1 E2 — Presupuesto ejecutado frente a disponible

- **GIVEN** los programas tienen 12.000 USD desembolsados y 38.000 USD disponibles (HU-23.1)
- **WHEN** Dirección abre el panel
- **THEN** el indicador muestra 12.000 USD ejecutados frente a 38.000 USD disponibles

#### Scenario: HU-40.1 E3 — La operación diaria no se detiene

- **GIVEN** Dirección tiene el panel abierto
- **WHEN** finanzas confirma un desembolso y un evaluador envía su evaluación
- **THEN** ambas operaciones se completan sin esperar al panel

#### Scenario: HU-40.1 E4 — Cambio de estatus de una beca

- **GIVEN** Dirección tiene el panel abierto y muestra 38.000 USD disponibles
- **WHEN** el coordinador revoca una beca con 2.000 USD aprobados aún no desembolsados (HU-22.1, HU-22.2)
- **THEN** el panel muestra 40.000 USD disponibles sin recargar la página

#### Scenario: HU-40.1 E5 — Desembolso confirmado

- **GIVEN** el panel muestra 12.000 USD ejecutados
- **WHEN** finanzas confirma un desembolso de 500 USD (HU-20.1)
- **THEN** el panel muestra 12.500 USD ejecutados sin recargar la página

#### Scenario: HU-40.1 E6 — Eventos simultáneos

- **GIVEN** el panel muestra 12.000 USD ejecutados
- **WHEN** dos administradores financieros confirman al mismo tiempo un desembolso de 500 USD cada uno
- **THEN** el panel muestra 13.000 USD ejecutados sin recargar la página

#### Scenario: HU-40.1 E7 — Solo Dirección accede al panel

- **GIVEN** Laura tiene el rol coordinador
- **WHEN** intenta abrir el panel de indicadores
- **THEN** el sistema le niega el acceso

#### Scenario: HU-40.1 E8 — Presupuesto comprometido en renovaciones pendientes se refleja como no disponible

- **GIVEN** "Becas Ingeniería" tiene 50.000 USD de presupuesto, 12.000 USD desembolsados y 10.000 USD comprometidos en renovaciones pendientes de decisión del ciclo actual (HU-12.2)
- **WHEN** Dirección abre el panel
- **THEN** el indicador muestra 12.000 USD ejecutados y 28.000 USD disponibles, sin contar como disponibles los 10.000 USD comprometidos

#### Scenario: HU-40.1 E9 — Reconexión tras perder la actualización en tiempo real

- **GIVEN** el panel de Dirección perdió la conexión en tiempo real mientras ocurrían desembolsos y cambios de estatus
- **WHEN** la conexión se restablece
- **THEN** el panel muestra los valores reales al momento de la reconexión, no los que tenía antes de perder la conexión

#### Scenario: HU-40.1 E10 — Panel sin ciclos abiertos

- **GIVEN** no hay ciclos de postulación abiertos
- **WHEN** Dirección abre el panel
- **THEN** el indicador de postulantes activos por ciclo indica que no hay ciclos

#### Scenario: HU-40.1 E11 — El panel no muestra datos socioeconómicos individuales

- **GIVEN** "Becas Ingeniería" tiene becarios con ingreso familiar declarado en su perfil
- **WHEN** Dirección abre el panel
- **THEN** los indicadores muestran solo valores agregados y no muestran el ingreso familiar ni la composición familiar de ningún becario

#### Scenario: HU-40.1 E12 — Las ofertas pendientes de aceptación no cuentan como disponibles

- **GIVEN** "Becas Ingeniería" tiene 50.000 USD de presupuesto, 12.000 USD desembolsados, 10.000 USD comprometidos en renovaciones pendientes y una oferta de 2.000 USD pendiente de aceptación (HU-15.1)
- **WHEN** Dirección abre el panel
- **THEN** el indicador muestra 12.000 USD ejecutados y 26.000 USD disponibles, sin contar como disponibles los 10.000 USD comprometidos ni los 2.000 USD de la oferta pendiente

#### Scenario: HU-40.1 E13 — La oferta rechazada definitivamente vuelve a estar disponible

- **GIVEN** el panel muestra 26.000 USD disponibles de "Becas Ingeniería", con una oferta de 2.000 USD pendiente de aceptación
- **WHEN** esa oferta se rechaza definitivamente (HU-16.1)
- **THEN** el panel muestra 28.000 USD disponibles sin recargar la página

#### Scenario: HU-40.1 E14 — Una beca *Inactiva* no libera presupuesto ni cupo

- **GIVEN** el panel muestra 28.000 USD disponibles de "Becas Ingeniería" y la beca de Marta, de 2.000 USD, está *Activa* dentro de ese presupuesto
- **WHEN** la beca de Marta pasa a *Inactiva* por renovación rechazada (HU-38.2)
- **THEN** el panel sigue mostrando 28.000 USD disponibles, sin sumar los 2.000 USD de Marta como liberados, a diferencia de cuando se revoca una beca (Escenario 4)
