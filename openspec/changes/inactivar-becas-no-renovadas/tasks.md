# Tasks

> Requisitos previos: `solicitar-renovacion-beca` y `resolver-solicitud-renovacion` implementados. El disparador automático de R38 (pregunta 15) y las preguntas 16–19 están aceptados provisionalmente por el usuario (17-dic-2026).

## 1. Domain

- [x] 1.1 Implementar `Beca.InactivarPorNoRenovacion(periodo, ahoraUtc)` según `design.md` §1 (motivos `SIN_SOLICITUD` y `RENOVACION_RECHAZADA`, devuelve `null` si no corresponde, evento de dominio `BecaInactivada`) y el literal "No solicitó la renovación dentro de la ventana" en `MensajesBeca`. Verificación: `tests/Unit/InactivacionPorNoRenovacionTests.cs` nombra HU-26.2 E4 (sin solicitud → *Inactiva* con el literal), "Rechazo resuelto antes del cierre", "Solicitud pendiente al cerrar la ventana" (sigue *Activa*), E5 (con excepción → sigue *Activa*) y la idempotencia (segunda llamada → `null` y la `Version` no cambia).
- [x] 1.2 Crear la entidad `ExcepcionRenovacion` y `Beca.RegistrarExcepcionRenovacion` con el literal "Justifica la excepción." validado antes de `Justificacion`, y el parámetro opcional final `excepcionesRenovacion` en el constructor de `Beca`. Verificación: pruebas unitarias que nombran HU-26.2 E5, E12 (justificación vacía y en blanco), la beca ya *Inactiva* y la excepción duplicada.
- [x] 1.3 Agregar a `VentanaRenovacion` `CierreCompletadoUtc` y `MarcarCierreCompletado(ahoraUtc)` (solo si `EstaCerrada`). Verificación: prueba unitaria con las fronteras 15/12/2026 23:59 (no cerrada) y 16/12/2026 00:00 UTC-4 (cerrada).
- [x] 1.4 Agregar el puerto de consulta `IConsultaCierreRenovacion` (`ListarVentanasPorCompletarAsync`, `ListarIdsCandidatasInactivacionAsync(programaId, periodo, despuesDe, tamaño)`, `ExisteSolicitudPendienteAsync(programaId, periodo)` y `ListarBecasSinSolicitudAsync`); al implementar se movió de los repositorios a un puerto de Application para no tocar los dobles de `IBecaRepository`. Verificación: `tests/Architecture` en verde.

## 2. Shared Kernel (revisión de todo el equipo)

- [x] 2.1 Agregar `EXCEPCION_RENOVACION = 39` al final de `TipoDecision` (fuera de `AmbitoFinanciero`) y actualizar el catálogo de tipos de decisión de `docs/dominio/DDD_v3.3.md` §14 (38 → 39). Verificación: `dotnet test building-blocks/tests/Ascenso.BuildingBlocks.Tests` en verde, con una prueba de que los valores existentes no cambian.

## 3. Application

- [x] 3.1 Implementar `ProcesarCierreVentanasRenovacionJob` según `design.md` §3 (paginado, una transacción por beca con `RegistroDecision` `INACTIVACION` automático y `BecaInactivada.v1`, conflictos omitidos, cierre completado solo sin pendientes). Verificación: pruebas unitarias con reloj falso: 15/12/2026 23:59 UTC-4 no inactiva nada; 16/12/2026 00:00 inactiva a Ana; una segunda corrida no publica nada; con una solicitud pendiente la ventana no se completa y, tras rechazarla, la siguiente corrida inactiva esa beca.
- [x] 3.2 Implementar `RegistrarExcepcionRenovacionHandler` (coordinador del programa, ventana existente, `RegistroDecision` `EXCEPCION_RENOVACION`, idempotente por `operationId`) y `ListarBecasSinSolicitudQuery` con el literal de E6. Verificación: pruebas unitarias que nombran HU-26.2 E5, E6, E12 y E14.

## 4. Infrastructure

- [ ] 4.1 Mapear `excepciones_renovacion` y `cierre_completado_utc`, implementar las consultas paginadas en SQL y generar la migración `AgregarExcepcionesYCierreRenovacion`. Verificación: `dotnet ef migrations list` la muestra y una prueba de integración pagina 250 becas en tres páginas sin repetir ninguna.
- [ ] 4.2 Registrar en `TareasProgramadasS4` la tarea recurrente `s4-cierre-ventanas-renovacion` con `Hangfire:CronCierreVentanasRenovacion` (por defecto `*/5 * * * *`). Verificación: `tests/Integration/TareasProgramadasS4Tests.cs` comprueba el registro y que S4 arranca con `Hangfire:Habilitado=false`.
- [ ] 4.3 Agregar `BecaInactivada.v1` a las routing keys de `ConsumidorEventosBecaRabbitMqWorker` y su caso en `ProcesadorEventosBeneficios` (`ReflejarEstadoBeca(becaId, Inactiva)`, Inbox en la misma transacción). Verificación: `tests/Integration/ExclusionDobleBeneficioTests.cs` nombra el escenario "Beca inactivada fuera del doble beneficio" y comprueba que reprocesar el mismo `eventId` no cambia la `version` de `BeneficiosPersona`.

## 5. Api

- [ ] 5.1 Agregar a `RenovacionesController` las dos rutas de `design.md` §6 y documentarlas en `contracts/openapi.yaml` (`RegistrarExcepcionRenovacionCommand`, `BecasSinSolicitudDto`). Verificación: revisión de rutas y códigos.
- [ ] 5.2 Crear `tests/Integration/CierreRenovacionApiTests.cs` con una prueba por escenario de `specs/renovaciones/spec.md`: HU-26.2 E4 (invocando el job), "Antes de terminar el día de cierre no se inactiva", "Inactivación sin liberar presupuesto ni cupo" (el doble de S2 no recibe ninguna liberación), "Rechazo resuelto antes del cierre", "Solicitud pendiente al cerrar la ventana", E5, E6, E11 (`POST /api/v1/becas/{becaId}/renovaciones` sobre una beca *Inactiva* → "Solo puedes solicitar la renovación con una beca activa."), E12 y E14. Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Integration` en verde.

## 6. Contratos, DDD, integración del equipo y cierre

- [ ] 6.1 Actualizar `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv` (S4 consumidor de `BecaInactivada.v1`) y `docs/dominio/DDD_v3.3.md` (§11b `ExcepcionRenovacion` y `RegistrarExcepcionRenovacion`; §15.2 la beca rechazada también se inactiva al cierre; entrada **DDD-22** en el registro de cambios, después de la fila "Reparto §2.2"). Verificación: revisión del diff.
- [ ] 6.2 Agregar a `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` la sección `RF-26 · inactivar-becas-no-renovadas` con la tabla **"Acuerdos pendientes con el equipo (antes de fusionar el PR)"** (`#` · qué se acuerda · con quién · por qué · estado **Pendiente**): (1) valor `EXCEPCION_RENOVACION` en el Shared Kernel y catálogo §14 del DDD, con todo el equipo; (2) inactivación automática al cierre (R38/DDD-08) en lugar de la confirmación manual de HU-26.2 e inactivación de la beca rechazada al cierre (aceptado provisionalmente por el usuario el 17-dic-2026), con todo el equipo; (3) desembolsos del periodo siguiente de una beca *Inactiva* (pregunta 19), con Leonel; (4) aviso al becario de la inactivación (RF-29), con Daniel; (5) proyección de `BecaInactivada.v1` en S3 sin cambios, con Daniel y Diego. Verificación: revisión del documento.
- [ ] 6.3 Ejecutar `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --configuration Release --no-build` y `openspec validate --all --strict`. Verificación: build y pruebas en verde y validación sin errores.
- [ ] 6.4 Archivar los tres cambios en orden dentro del mismo PR: `openspec archive solicitar-renovacion-beca`, `openspec archive resolver-solicitud-renovacion` y `openspec archive inactivar-becas-no-renovadas`. Verificación: `openspec/specs/renovaciones/spec.md` existe con los requisitos de los tres y `openspec validate --all --strict` pasa.
