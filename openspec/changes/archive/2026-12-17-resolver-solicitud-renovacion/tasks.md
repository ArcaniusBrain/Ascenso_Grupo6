# Tasks

> Requisitos previos: `solicitar-renovacion-beca` implementado y `feat/evaluar-cumplimiento-permanencia` (RF-25) fusionado en `main`. E15 queda fuera: el monto es el del último tramo (decisión del usuario, 17-dic-2026) y E15 sigue abierta para el cliente. Las preguntas 10–14 están aceptadas provisionalmente.

## 1. Domain

- [x] 1.1 Agregar a `SolicitudRenovacion` la resolución (`ResueltaPor`, `ResueltaUtc`, `JustificacionResolucion`) y los métodos internos `Aprobar` y `Rechazar`, que solo parten de *Pendiente*. Verificación: pruebas unitarias de la máquina de estados de §15.11 (no se resuelve dos veces).
- [x] 1.2 Crear el value object `ResultadoCumplimiento` (`Cumple`, `NoCumple`) e implementar `Beca.AprobarRenovacion` con el orden de `design.md` §2, el tramo `OrigenTramo.Renovacion` con `MontoComprometido`, la transición *Activa* → *Renovada* y los eventos de dominio `RenovacionAprobada` y `BecaRenovada`. Verificación: `tests/Unit/ResolucionRenovacionTests.cs` nombra HU-26.2 E1, E2 ("No cumple" → "El becario no tiene una evaluación de cumplimiento favorable."), "Sin evaluación de cumplimiento" (`null` → mismo literal), E7 (el tramo nuevo tiene el monto comprometido) y E8 (beca *Revocada* con evaluación "Cumple" → rechazo por estado).
- [x] 1.3 Implementar `Beca.RechazarRenovacion` (justificación obligatoria; el estado de la beca no cambia, también si está *Suspendida* o *Revocada*) con el evento de dominio `RenovacionRechazada`. Verificación: pruebas unitarias que nombran HU-26.2 E13 (la beca sigue *Activa*) y el rechazo sobre una beca *Revocada*.

## 2. Application

- [x] 2.1 Crear el puerto `IConsultaCumplimientoBeca.ObtenerUltimaAsync(becaId)` y su DTO. Verificación: compila y tiene doble en `tests/Unit`.
- [x] 2.2 Implementar `AprobarRenovacionHandler` (autoriza, carga `Beca` y la última evaluación, invoca el dominio y confirma `RegistroDecision` `RENOVACION_APROBADA` + `RenovacionAprobada.v1` con `UnidadAtomicaDecisiones`; idempotente por `operationId`, sin llamada a S2). Verificación: pruebas unitarias con dobles que comprueban el tipo de decisión, `estadoAnterior = Activa`, `estadoNuevo = Renovada`, que el evento lleva monto y `ReservaId` (nulo dentro de la duración original, presente si la excede), y que no se llama a `IClienteReservasS2`.
- [x] 2.3 Implementar `RechazarRenovacionHandler` (transacción con `RENOVACION_RECHAZADA` + `RenovacionRechazada.v1`; después `LiberarReservaAsync(..., "RECHAZO")` con `operationId` determinista **solo si la solicitud tiene `ReservaId`**; un fallo de S2 no revierte el rechazo). Verificación: pruebas unitarias para la liberación correcta, para la solicitud sin reserva (ninguna llamada a S2), para S2 caído (rechazo firme y evento en Outbox) y para el reintento con el mismo `operationId`.
- [x] 2.4 Implementar `ListarSolicitudesRenovacionQuery` y `ConsultarSolicitudRenovacionQuery` con la autorización de `design.md` §7. Verificación: pruebas unitarias que nombran HU-26.2 E9 (`403` al aprobar o rechazar de otro programa) y la revisión con "Cumple" de 2026-2.

## 3. S5 y contratos de eventos (revisión de todo el equipo)

- [x] 3.1 Crear `CumplimientoEvaluadoV1` en `EventosSeguimientoV1.cs` y `RenovacionAprobadaV1` y `RenovacionRechazadaV1` en `EventosBecasV1.cs` (con `Guid? ReservaId` y `bool ExcedeDuracionOriginal`). Verificación: `dotnet test building-blocks/tests/Ascenso.BuildingBlocks.Tests` con pruebas de serialización de los tres.
- [x] 3.2 En S5, agregar `CumplimientoEvaluado.v1` a los eventos de `RegistrarEvaluacionCumplimientoHandler` para `CUMPLE` y `NO_CUMPLE`, sin tocar `IncumplimientoDetectado.v1`. Verificación: en `services/Ascenso.S5.SeguimientoAcademico/tests`, una prueba unitaria y una de integración encuentran el evento en `outbox_messages` en los dos resultados, y `IncumplimientoDetectado.v1` solo con `NO_CUMPLE`.
- [x] 3.3 Documentar los tres eventos en `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`, y en `docs/dominio/DDD_v3.3.md` la relación Seguimiento → Gestión de Becas (§3), el evento en §16.2 y la entrada **DDD-21** en el registro de cambios, después de la fila "Reparto §2.2". Verificación: revisión del diff.

## 4. Infrastructure

- [x] 4.1 Mapear las columnas nuevas de `solicitudes_renovacion` y la tabla `referencia_cumplimiento_becas`, implementar `ConsultaCumplimientoBecaEfCore` y generar la migración `ResolverSolicitudesRenovacion`. Verificación: `dotnet ef migrations list` la muestra y una prueba de integración guarda y recarga una solicitud resuelta.
- [x] 4.2 Implementar `ProyectorCumplimientoBecas` (upsert por `beca_id`, descarta eventos más antiguos, Inbox en la misma transacción) y enlazar `CumplimientoEvaluado.v1` en `ConsumidorEventosBecaRabbitMqWorker`. Verificación: `tests/Integration/ProyeccionCumplimientoTests.cs` invoca el procesador con "No cumple" de 2026-1 y "Cumple" de 2026-2 en orden inverso y la proyección queda en "Cumple" de 2026-2; reprocesar el mismo `eventId` no cambia nada.

## 5. Api

- [x] 5.1 Agregar a `RenovacionesController` las cuatro rutas de `design.md` §10. Verificación: S4 arranca y las rutas responden.
- [x] 5.2 Documentarlas en `contracts/openapi.yaml` (`ResolverRenovacionCommand`, `SolicitudRenovacionDetalleDto`, `ListaSolicitudesRenovacionDto`). Verificación: revisión de rutas y códigos.
- [x] 5.3 Crear `tests/Integration/ResolucionRenovacionApiTests.cs` con una prueba por escenario de `specs/renovaciones/spec.md`: revisión con evaluación, HU-26.2 E1, E2, "Sin evaluación de cumplimiento", E7 (la beca queda *Renovada*, un tramo nuevo y ninguna llamada de reserva a S2), "Aprobación dentro de la duración original", E8, E9, E13 (el doble de S2 recibe la liberación `RECHAZO` con el `reservaId`) y "Rechazo dentro de la duración original" (el doble de S2 no recibe ninguna llamada). Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Integration` en verde.

## 6. Integración del equipo y cierre

- [x] 6.1 Agregar a `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` la sección `RF-26 · resolver-solicitud-renovacion` con la tabla **"Acuerdos pendientes con el equipo (antes de fusionar el PR)"** (`#` · qué se acuerda · con quién · por qué · estado **Pendiente**): (1) contratos `CumplimientoEvaluadoV1`, `RenovacionAprobadaV1` y `RenovacionRechazadaV1`, con todo el equipo; (2) consumidores en S2 de `RenovacionAprobada.v1` (`ConfirmarReservaCommand`) y `RenovacionRechazada.v1` (liberación de respaldo), que solo actúan si el evento trae `ReservaId` (renovación que excede la duración original, según el contrato de reserva "solo exceso sobre la duración original"), con Jesús; (3) aviso al becario de la decisión (RF-29), con Daniel; (4) relación Seguimiento → Gestión de Becas en el DDD (DDD-21), con todo el equipo; (5) tramo de renovación disponible para el calendario de desembolsos del periodo renovado (RF-19) y transición *Renovada* → *Activa* que lo habilita, con Leonel y Jesús (HU-38.2).
- [x] 6.2 Agregar a `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md` la misma tabla con el acuerdo (1) y con S6 (Diego/Daniel) como consumidor opcional de `CumplimientoEvaluado.v1` para el panel (HU-40.1). Verificación: revisión del documento.
- [x] 6.3 Ejecutar `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --configuration Release --no-build` y `openspec validate --all --strict`. Verificación: build y pruebas en verde y validación sin errores.
