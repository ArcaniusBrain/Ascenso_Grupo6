# Tasks

## 1. Domain (S4)

- [ ] 1.1 `Beca.IniciarNuevoPeriodo(CodigoPeriodo, DateTimeOffset)` (design, decisión 1). Verificación: pruebas unitarias en `tests/Unit`:
  - «Beca renovada al iniciar el periodo»: *Renovada* con tramo de renovación 2027-1 pasa a *Activa*, sube `Version` y registra `BecaActivada`.
  - «Beca en pausa no cambia»: *Suspendida* devuelve `null` y no cambia.
  - *Renovada* para otro periodo devuelve `null`.
  - Una segunda llamada devuelve `null`, sin evento nuevo.

## 2. Application (S4)

- [ ] 2.1 Puerto de consulta de candidatas (`ListarIdsCandidatasInicioPeriodoAsync(periodo, despuesDe, tamaño)`) y puerto del repositorio de `InicioPeriodo`. Verificación: compila y las pruebas de arquitectura siguen en verde.
- [ ] 2.2 `ProcesarInicioPeriodoJob` (design, decisión 4): toma la fila pendiente más reciente, marca como reemplazadas las anteriores, pagina de 100 en 100 y procesa una transacción por beca. Cada transacción guarda `RegistroDecision.CrearAutomatica` `ACTIVACION` y `BecaActivada.v1` en el Outbox (decisión 2). La fila se completa cuando no quedan candidatas. Verificación: pruebas unitarias del trabajo con dobles:
  - «Varias becas renovadas»: dos registros, uno por beca.
  - «Cambio de periodo sin becas que califiquen»: ningún registro y la fila completada.
  - «Reanudar un cambio de periodo interrumpido»: con Pedro ya *Activa*, solo Marta cambia, con un único registro.
  - «Dos cambios de periodo actual casi simultáneos»: solo se procesa 2027-1 y la fila de 2026-2 queda reemplazada.

## 3. Infrastructure (S4)

- [ ] 3.1 Entidad `InicioPeriodo`, su configuración de EF Core y la migración `AgregarIniciosPeriodo`. Verificación: `dotnet ef migrations add` genera la tabla `inicios_periodo` en el schema de S4 y las pruebas de integración aplican la migración.
- [ ] 3.2 `ProcesadorInicioPeriodo` para `PeriodoMarcadoActual.v1`: Inbox, una fila por periodo pendiente, y su routing key y su rama en `ConsumidorEventosBecaRabbitMqWorker`. Verificación: pruebas de integración:
  - el mismo mensaje dos veces deja una sola fila;
  - «Marcar otra vez el mismo periodo actual»: no cambia ninguna beca ni crea registros.
- [ ] 3.3 Consulta EF Core de candidatas (*Renovada* con tramo `Renovacion` del periodo, ordenadas por id) y registro del trabajo en `RegistroTareasRecurrentesS4`, con un cron configurable de valor por defecto `*/5 * * * *`. Verificación: prueba de integración «Beca renovada al iniciar el periodo» contra PostgreSQL. La prueba guarda una beca *Renovada*, procesa el evento y ejecuta el trabajo, y luego comprueba que la beca quedó *Activa*, con un `RegistroDecision` `ACTIVACION` y un `OutboxMessage` `BecaActivada.v1`.
- [ ] 3.4 Prueba de integración «Renovación en curso no se interrumpe»: una beca *Activa* con solicitud pendiente no cambia, y la solicitud sigue pendiente.

## 4. Documentación y acuerdos

- [ ] 4.1 En `contracts/EVENTOS_E_INTERFACES.md`, agregar a la descripción de `BecaActivada.v1` que también se publica cuando una beca *Renovada* vuelve a *Activa* al marcarse el periodo actual (HU-38.2). Verificación: revisión del diff, sin cambios en `Ascenso.Contracts`.
- [ ] 4.2 Agregar «Acuerdos pendientes con el equipo (antes de fusionar el PR)» en `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md` y `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`:
  - con Jesús: S4 implementa su parte de HU-38.2;
  - con Leonel: cambio en `Beca`, compartida.

  Estado **Pendiente**. Verificación: las dos tablas están en el PR.

## 5. Verificación

- [ ] 5.1 Ejecutar `dotnet test services/Ascenso.S4.Becas` y `openspec validate --all --strict`. Verificación: todo en verde.
- [ ] 5.2 Recorrido en el stack local: aprobar la renovación de una beca para el periodo siguiente, marcar ese periodo como actual en S2 como Dirección y esperar al trabajo. Verificación:
  - «Mi beca» muestra la beca *Activa*;
  - la línea de tiempo muestra «Activación»;
  - ya se puede pedir una pausa;
  - capturas a 360 y 1440 px.
