# Spec Delta — becas

## ADDED Requirements

### Requirement: Bandeja de consecuencias por aplicar en la plataforma (HU-25.2)

La plataforma SHALL ofrecer al coordinador una bandeja con las evaluaciones «No cumple» de sus programas que aún no tienen consecuencia, con el becario, el programa, el periodo, la condición incumplida y el estado de la beca. Cada caso SHALL poder abrirse para aplicar la consecuencia. La bandeja MUST NOT mostrar casos de programas de los que el coordinador no es responsable.

#### Scenario: Caso "No cumple" listo para aplicar la consecuencia (HU-25.2 flujo pasos 1 y 2)
- **GIVEN** que la evaluación de 2026-2 de Lucía quedó "No cumple" por "Promedio mínimo 14"
- **WHEN** el coordinador de "Becas Ingeniería" abre la bandeja de consecuencias por aplicar
- **THEN** ve el caso de Lucía con el periodo 2026-2 y la condición "Promedio mínimo 14", y puede abrirlo

### Requirement: Consecuencias ofrecidas al abrir un caso en la plataforma (HU-25.2)

Al abrir un caso, la plataforma SHALL mostrar la condición incumplida y el periodo, y SHALL ofrecer solo las consecuencias que contempla la política vigente del programa y que el estado actual de la beca admite, ordenadas por gravedad (llamado de atención, suspensión, revocación), sin exigir que se apliquen en secuencia.

#### Scenario: Consecuencia retirada de la política antes de aplicarla (HU-25.2 Escenario 8)
- **GIVEN** que la evaluación "No cumple" de Lucía quedó pendiente y la política de "Becas Ingeniería" contemplaba "Revocación"
- **WHEN** el coordinador quita "Revocación" de la política y después abre el caso de Lucía
- **THEN** la plataforma ya no ofrece "Revocación" entre las consecuencias disponibles

### Requirement: Aplicación de la consecuencia desde la plataforma (HU-25.2)

Para aplicar la consecuencia elegida, la plataforma SHALL pedir el siguiente paso para el becario y el motivo, y, en la suspensión, la fecha de revisión o la marca de indefinida. Los mensajes del sistema MUST mostrarse tal cual.

#### Scenario: Llamado de atención (HU-25.2 Escenario 1)
- **GIVEN** que la política de "Becas Ingeniería" contempla "Llamado de atención" y Pedro no cumplió "Entrega del reporte académico"
- **WHEN** el coordinador elige el llamado de atención, escribe el siguiente paso "Entregar el reporte a tiempo el próximo periodo" y aplica
- **THEN** la plataforma muestra el llamado de atención registrado y la beca sigue *Activa*

#### Scenario: Suspensión (HU-25.2 Escenario 2)
- **GIVEN** que la política de "Becas Ingeniería" contempla "Suspensión" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador elige la suspensión con el siguiente paso "Presentar plan de recuperación académica" y fecha de revisión 15/03/2027, y aplica
- **THEN** la plataforma muestra la beca *Suspendida* y la decisión registrada

#### Scenario: Falta el siguiente paso (HU-25.2 Escenario 3)
- **GIVEN** que el coordinador está aplicando la consecuencia a Lucía
- **WHEN** confirma sin escribir el siguiente paso
- **THEN** la plataforma no aplica la consecuencia y muestra "Indica el siguiente paso para el becario."

#### Scenario: Transición ya no válida al aplicar la consecuencia (HU-25.2 Escenario 10)
- **GIVEN** que el caso de Lucía está abierto con "Suspensión" elegida y, mientras el coordinador decide, la beca queda *Revocada* por otro motivo
- **WHEN** el coordinador aplica la suspensión
- **THEN** la plataforma muestra el mensaje del sistema, no aplica la suspensión y presenta la beca con el estado *Revocada*

### Requirement: Revocación por incumplimiento confirmada con código de un solo uso en la plataforma (HU-25.2)

Cuando la consecuencia elegida es la revocación, la plataforma SHALL comprobar primero que procede sin enviar el código y, solo entonces, SHALL pedir el código de un solo uso en el panel de confirmación, con la opción de reenviarlo. La plataforma SHALL permitir revocar directamente una beca *Activa*. Mientras el código no se valide, la plataforma MUST mostrar la beca en su estado anterior.

#### Scenario: Revocación directa de una beca Activa (HU-25.2 Escenario 11)
- **GIVEN** que la política de "Becas Ingeniería" contempla "Revocación" y la beca *Activa* de Lucía no cumplió "Promedio mínimo 14"
- **WHEN** el coordinador elige la revocación con el motivo documentado y confirma con un código de un solo uso válido, sin suspender antes la beca
- **THEN** la plataforma muestra la beca *Revocada* y la decisión registrada

#### Scenario: Código de un solo uso incorrecto (HU-25.2 Escenario 7)
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Suspendida* de Lucía
- **WHEN** ingresa un código de verificación de un solo uso incorrecto
- **THEN** la beca sigue *Suspendida* y la plataforma muestra "El código no es válido. Solicita uno nuevo."

#### Scenario: Código de un solo uso vencido (HU-25.2 Escenario 12)
- **GIVEN** que el coordinador está aplicando una revocación a la beca *Activa* de Lucía y el código se le envió hace 20 minutos
- **WHEN** ingresa ese código
- **THEN** la plataforma muestra que el código no es válido y la beca sigue *Activa*

#### Scenario: Revocación sin motivo no envía el código (HU-25.2 y HU-22.1 FA-2)
- **GIVEN** que el coordinador eligió la revocación para el caso de Lucía
- **WHEN** intenta continuar sin documentar el motivo
- **THEN** la plataforma no pide ni envía el código y muestra "Debes documentar el motivo de la revocación."
