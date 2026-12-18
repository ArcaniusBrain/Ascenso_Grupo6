# Proposal

## Why

Cuando la evaluación de permanencia de un reporte resulta "No cumple" (`HU-25.1`), el coordinador debe aplicar la consecuencia que contempla la política del programa: llamado de atención, suspensión o revocación. Además, el becario tiene que ver con claridad qué condición no cumplió y cuál es el siguiente paso (`RF-25`, `HU-25.2`, *Debe tener*). Hoy existen la evaluación en S5 (cambio 1) y la política en S2 (cambio 2), pero nadie aplica la consecuencia sobre la beca.

Este cambio es la **parte 3 de 3 de `RF-25`**, en la misma rama `feat/evaluar-cumplimiento-permanencia` y el mismo PR #25 (en borrador). Con él, RF-25 queda completo.

Decisiones que lo enmarcan:
- **`R41` = orden de gravedad** (decisión del usuario, 17-dic-2026). "Sí, en ese orden" solo confirma las tres consecuencias de menor a mayor gravedad; no obliga a aplicarlas en secuencia. Se corrige en el DDD la nota "consecuencias progresivas".
- **`R19`:** incumplir una condición de permanencia es incumplimiento grave y permite revocar directamente una beca *Activa* (`HU-25.2` E11).
- **Reutilización:** la suspensión sigue `HU-21.1` y la revocación sigue `HU-22.1`, con el código de un solo uso de S1 (15 minutos, 3 intentos y 1 hora de espera: `R4`, `ADR-10`). Esta HU no redefine sus reglas.

## What Changes

- **Entidad interna `ConsecuenciaPermanencia` en `Beca` (S4)**: evaluación de origen, periodo, condiciones incumplidas, tipo de consecuencia, siguiente paso, justificación y fecha. `Beca.AplicarConsecuenciaPermanencia` aplica las reglas en una transacción sobre un solo agregado:
  - **Siguiente paso obligatorio**: "Indica el siguiente paso para el becario." (FA-1, E3).
  - **Solo consecuencias que contemple la política vigente**, aunque la contemplara cuando se evaluó (FA-3, E8).
  - **Una consecuencia por evaluación** (provisional, Anexo B `HU-25.2` #1).
  - **Llamado de atención**: la beca sigue *Activa* (E1).
  - **Suspensión**: reutiliza `Beca.Suspender`, solo desde *Activa* (E2, E10).
  - **Revocación**: reutiliza `Beca.Revocar` como incumplimiento grave (E11).
- **Proyecciones locales en S4** (ACL, no son agregados), alimentadas por eventos con Inbox:
  - Política vigente por programa, con `PoliticaConsecuenciasConfigurada.v1` de S2 (cambio 2).
  - Casos "No cumple", con `IncumplimientoDetectado.v1` de S5 (cambio 1).
- **API de S4 para el coordinador del programa:**
  - Casos pendientes de consecuencia.
  - Opciones para un caso (condición incumplida y consecuencias que contempla la política vigente).
  - Validación previa sin código.
  - Aplicación de la consecuencia, en la ruta que ya existe en `openapi.yaml`, `POST /api/v1/becas/{becaId}/consecuencias`; la revocación exige el código `APLICAR_CONSECUENCIA_REVOCATORIA`.
- **Trazabilidad y eventos**:
  - `RegistroDecision` `CONSECUENCIA_APLICADA` (ya existe en el Shared Kernel), en la misma transacción.
  - `BecaSuspendida.v1` o `BecaRevocada.v1` cuando cambia el estado, con los consumidores actuales.
  - **Evento nuevo `ConsecuenciaPermanenciaAplicada.v1`** (S4 → S5 y S6).
- **S5 (seguimiento):**
  - Registra la consecuencia en `EvaluacionCumplimiento.RegistrarConsecuencia` (método del DDD §12) al consumir el evento.
  - Expone al **becario** el resultado de sus evaluaciones: cumple, o la condición incumplida con su periodo, la consecuencia y el siguiente paso. Si fue revocada, indica que no puede reactivarse y que debe postular de nuevo (E4, E5, E6, E9).
- **DDD**:
  - Se agrega la entidad `ConsecuenciaPermanencia` a `Beca`.
  - Se corrigen las notas "consecuencias progresivas" según `R41` = orden de gravedad.
  - Ambos cambios llevan su entrada en el registro de cambios.

## Capabilities

### New Capabilities

<!-- Ninguna. -->

### Modified Capabilities

- `becas`: se agregan los requisitos de aplicación de la consecuencia por incumplimiento de permanencia (`HU-25.2` E1, E2, E3, E7, E8, E10, E11 y E12).
- `seguimiento-academico`: se agrega lo que el becario ve del resultado de su evaluación y de la consecuencia aplicada (`HU-25.2` E4, E5, E6 y E9).

## Impact

- **S4 (`services/Ascenso.S4.Becas/`, `Beca` compartido con Leonel)**:
  - Código nuevo: entidad y método en `Beca`, dos proyecciones con su consumidor, handlers y endpoints.
  - Migración `AgregarConsecuenciasPermanencia` y pruebas.
  - Acuerdo con Leonel, anotado en la tabla de acuerdos de `INTEGRACION_EQUIPO.md` de S4.
- **S5 (`services/Ascenso.S5.SeguimientoAcademico/`)**:
  - Método `RegistrarConsecuencia` en `EvaluacionCumplimiento`.
  - Consumidor del evento nuevo y consulta del becario.
  - Migración `AgregarConsecuenciaEvaluacion`.
- **`Ascenso.Contracts`**: **se agrega** `ConsecuenciaPermanenciaAplicadaV1`. Exige acuerdo del equipo.
- **`Ascenso.SharedKernel`**: no se modifica. Ya existen `TipoDecision.CONSECUENCIA_APLICADA` y `TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA`.
- **S1**: sin cambios de código. `POST /api/v1/otp/challenges` acepta cualquier valor de `TipoOperacionSensible`, incluido `APLICAR_CONSECUENCIA_REVOCATORIA`. En S4 se prueba que el código se valida con ese tipo de operación.
- **S6**: sin cambios de código. La notificación al becario (`HU-29.1`), incluido el motivo de la suspensión, queda como acuerdo pendiente con Daniel. Se basa en `ConsecuenciaPermanenciaAplicada.v1` y en el `BecaSuspendida.v1` existente.
- **DDD, contratos y catálogos:** `docs/dominio/DDD_v3.3.md`, `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`.
- **Frontend:** fuera de alcance.
