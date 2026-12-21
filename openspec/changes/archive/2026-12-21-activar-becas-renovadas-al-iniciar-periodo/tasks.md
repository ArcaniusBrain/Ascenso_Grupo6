# Tasks

## 1. Domain (S4)

- [x] 1.1 `Beca.IniciarNuevoPeriodo(CodigoPeriodo, DateTimeOffset)` (design, decisión 1). Verificación: pruebas unitarias en `tests/Unit`:
  - «Beca renovada al iniciar el periodo»: *Renovada* con tramo de renovación 2027-1 pasa a *Activa*, sube `Version` y registra `BecaActivada`.
  - «Beca en pausa no cambia»: *Suspendida* devuelve `false` y no cambia.
  - *Renovada* para otro periodo devuelve `false`.
  - Una segunda llamada devuelve `false`, sin evento nuevo.

## 2. Application (S4)

- [x] 2.1 Puerto de consulta de candidatas (`ListarIdsCandidatasInicioPeriodoAsync(periodo, despuesDe, tamaño)`) y puerto del repositorio de `InicioPeriodo`. Verificación: compila y las pruebas de arquitectura siguen en verde.
- [x] 2.2 `ProcesarInicioPeriodoJob` (design, decisión 4): toma la fila pendiente más reciente, marca como reemplazadas las anteriores, pagina de 100 en 100 y procesa una transacción por beca. Cada transacción guarda `RegistroDecision.CrearAutomatica` `ACTIVACION` y `BecaActivada.v1` en el Outbox (decisión 2). La fila se completa cuando no quedan candidatas. Verificación: pruebas unitarias del trabajo con dobles:
  - «Varias becas renovadas»: dos registros, uno por beca.
  - «Cambio de periodo sin becas que califiquen»: ningún registro y la fila completada.
  - «Reanudar un cambio de periodo interrumpido»: con Pedro ya *Activa*, solo Marta cambia, con un único registro.
  - «Dos cambios de periodo actual casi simultáneos»: solo se procesa 2027-1 y la fila de 2026-2 queda reemplazada.

## 3. Infrastructure (S4)

- [x] 3.1 Entidad `InicioPeriodo`, su configuración de EF Core y la migración `AgregarIniciosPeriodo`. Verificación: `dotnet ef migrations add` genera la tabla `inicios_periodo` en el schema de S4 y las pruebas de integración aplican la migración. (hecho el 21-dic-2026. `dotnet ef migrations add` con `DesignTimeMigrations=true` generó `20261221043902_AgregarIniciosPeriodo`, con solo `CreateTable inicios_periodo` y su índice. Se aplicó en el PostgreSQL local con `--migrar` y el rol `s4_becas_migrator`; la tabla quedó con sus seis columnas. Las pruebas de integración de S4 usan SQLite con `EnsureCreated` y no aplican migraciones.)
- [x] 3.2 `ProcesadorInicioPeriodo` para `PeriodoMarcadoActual.v1`: Inbox, una fila por periodo pendiente, y su routing key y su rama en `ConsumidorEventosBecaRabbitMqWorker`. Verificación: pruebas de integración: (hecho: `ProcesadorInicioPeriodo`. Pruebas en `tests/Integration/InicioPeriodoTests.cs`: «El_Mismo_Mensaje_Dos_Veces_Deja_Un_Solo_Inicio» y «Marcar_Otra_Vez_El_Mismo_Periodo_Actual».)
  - el mismo mensaje dos veces deja una sola fila;
  - «Marcar otra vez el mismo periodo actual»: no cambia ninguna beca ni crea registros.
- [x] 3.3 Consulta EF Core de candidatas (*Renovada* con tramo `Renovacion` del periodo, ordenadas por id) y registro del trabajo en `RegistroTareasRecurrentesS4`, con un cron configurable de valor por defecto `*/5 * * * *`. Verificación: prueba de integración «Beca renovada al iniciar el periodo» contra PostgreSQL. La prueba guarda una beca *Renovada*, procesa el evento y ejecuta el trabajo, y luego comprueba que la beca quedó *Activa*, con un `RegistroDecision` `ACTIVACION` y un `OutboxMessage` `BecaActivada.v1`. (hecho: `InicioPeriodoEfCore` y la tarea `s4-inicio-periodo` con `Hangfire:CronInicioPeriodo`. Prueba «Beca_Renovada_Al_Iniciar_El_Periodo» en `InicioPeriodoTests`. Como las demás pruebas de integración de S4, corre sobre SQLite y no sobre PostgreSQL; PostgreSQL se comprueba en el recorrido 5.2. El orden de los inicios se calcula en memoria, porque SQLite no ordena por `DateTimeOffset` y la tabla tiene pocas filas. También cubre «Dos cambios de periodo actual casi simultáneos».)
- [x] 3.4 Prueba de integración «Renovación en curso no se interrumpe»: una beca *Activa* con solicitud pendiente no cambia, y la solicitud sigue pendiente. (hecho: «Renovacion_En_Curso_No_Se_Interrumpe» en `InicioPeriodoTests`.)

## 4. Documentación y acuerdos

- [x] 4.1 En `contracts/EVENTOS_E_INTERFACES.md`, agregar a la descripción de `BecaActivada.v1` que también se publica cuando una beca *Renovada* vuelve a *Activa* al marcarse el periodo actual (HU-38.2). Verificación: revisión del diff, sin cambios en `Ascenso.Contracts`.
- [x] 4.2 Agregar «Acuerdos pendientes con el equipo (antes de fusionar el PR)» en `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md` y `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`:
  - con Jesús: S4 implementa su parte de HU-38.2;
  - con Leonel: cambio en `Beca`, compartida.

  Estado **Pendiente**. Verificación: las dos tablas están en el PR.

## 5. Verificación

- [x] 5.1 Ejecutar `dotnet test services/Ascenso.S4.Becas` y `openspec validate --all --strict`. Verificación: todo en verde. (21-dic-2026: S4 con 467 pruebas unitarias, 221 de integración y 15 de arquitectura en verde; `openspec validate --all --strict` en verde.)
- [x] 5.2 Recorrido en el stack local: aprobar la renovación de una beca para el periodo siguiente, marcar ese periodo como actual en S2 como Dirección y esperar al trabajo. Verificación: (verificado el 21-dic-2026 en `Evidencias/activar-becas-renovadas-al-iniciar-periodo/`. La beca de José estaba *Renovada* para 2027-1 y mostraba «Solo puedes pedir una pausa con una beca activa.» (`Becario Jose 01`). Dirección marcó 2027-1 como actual en el calendario (`Direccion 01` y `02`). S4 recibió `PeriodoMarcadoActual.v1` y la tarea de las 00:55 pasó la beca a *Activa*, con un registro `ACTIVACION` y `BecaActivada.v1`. «Mi beca» muestra *Activa* sin el aviso de pausa y la línea de tiempo muestra «Activación, 21 dic 2026» (`Becario Jose 02` y `03`). La coordinadora ve la beca *Activa* en 2027-1 y ya puede resolver su pausa pendiente (`Coordinadora 01`). Capturas a 1440 y 360 px. Nota: el primer clic en «Marcar actual» no registró el cambio y hubo que repetirlo; queda como observación para el frontend del calendario, que no es de este cambio.)
  - «Mi beca» muestra la beca *Activa*;
  - la línea de tiempo muestra «Activación»;
  - ya se puede pedir una pausa;
  - capturas a 360 y 1440 px.
