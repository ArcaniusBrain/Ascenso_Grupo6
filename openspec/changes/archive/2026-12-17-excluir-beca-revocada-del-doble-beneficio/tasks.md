# Tasks

## 1. Domain

- [x] 1.1 Agregar `BeneficiosPersona.ReflejarEstadoBeca(Guid becaId, EstadoBeca nuevoEstado)` en `Domain/Agregados/BeneficiosPersona.cs`. Decide con `PoliticaEstadoBeca.CuentaComoActiva(nuevoEstado)` y delega en `ActualizarEstado`: si la beca no figura o el valor no cambia, no hace nada y no sube la `Version`. Verificación: pruebas en `tests/Unit/BeneficiosPersonaDobleBeneficioTests.cs`:
  - *Revocada* deja el beneficio con `CuentaComoActiva = false` y sube la `Version` una sola vez.
  - Repetir la llamada no cambia la `Version` (idempotencia).
  - *Suspendida* sigue contando.
  - Una beca ajena a la persona no altera nada.
- [x] 1.2 Probar en Domain los dos escenarios nuevos de `specs/ofertas/spec.md`. Tras `ReflejarEstadoBeca(becaId, Revocada)`, `RegistrarAceptacion` cumple dos cosas:
  - acepta un nuevo beneficio de otro programa «completo» («Una beca Revocada no bloquea la aceptación de otro programa completo»);
  - no suma el monto de la beca revocada contra el tope del periodo («El monto de una beca Revocada no suma para el tope de matrícula del periodo»).

  Verificación: dos pruebas en `tests/Unit/BeneficiosPersonaDobleBeneficioTests.cs` cuyos nombres citan esos escenarios. `dotnet test services/Ascenso.S4.Becas/tests/Unit` en verde.

## 2. Application

- [x] 2.1 Crear `Application/CasosDeUso/DobleBeneficio/ExcluirBecaDelDobleBeneficio.cs` con `ExcluirBecaDelDobleBeneficioCommand(BecaId, PostulanteId, NuevoEstado)` y su handler delgado: carga con `IBeneficiosPersonaRepository.ObtenerPorPostulanteAsync`, termina sin error si no existe, invoca `ReflejarEstadoBeca` y confirma con `IUnidadTrabajoBecas.ConfirmarAsync([])`. No crea `RegistroDecision` ni publica eventos. Verificación: pruebas en `tests/Unit/ExcluirBecaDelDobleBeneficioHandlerTests.cs`, con dobles en `DoblesGestionBeca.cs` si hacen falta:
  - el beneficio queda apagado y se confirma una vez;
  - si la persona no tiene `BeneficiosPersona`, no se confirma ni falla;
  - `ExcepcionConflictoConcurrencia` del puerto se propaga para que el consumidor reintente.
- [x] 2.2 Agregar a `tests/Architecture/ArquitecturaS4Tests.cs` una prueba que fije que los tipos de `Application.CasosDeUso.DobleBeneficio` no dependen de `Infrastructure`, de `RabbitMQ` ni de `Microsoft.EntityFrameworkCore`. Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Architecture` en verde.

## 3. Infrastructure

- [x] 3.1 Crear `Infrastructure/Mensajeria/ProcesadorEventosBeneficios.cs` (consumidor `s4.beneficios-persona`), siguiendo la decisión 5 del diseño:
  - Inbox por `(consumidor, eventId)`; `DUPLICADO_OMITIDO` y `EVENTO_NO_RELEVANTE`;
  - deserializa `BecaRevocadaV1`, solo o dentro de `IntegrationEventEnvelope`;
  - agrega `InboxMessage` al contexto y envía `ExcluirBecaDelDobleBeneficioCommand` con `EstadoBeca.Revocada`;
  - si el handler no hizo cambios, guarda solo la marca de Inbox.

  Verificación: pruebas en `tests/Integration/ExclusionDobleBeneficioTests.cs` (SQLite, mismo arreglo que `PersistenciaRevocacionTests.cs`):
  - procesar `BecaRevocada.v1` deja `cuenta_como_activa = false` y una fila en `inbox_messages`;
  - repetir el mismo `eventId` devuelve `DUPLICADO_OMITIDO` sin cambiar la `version`;
  - un evento de otro tipo devuelve `EVENTO_NO_RELEVANTE`;
  - un postulante sin `BeneficiosPersona` deja solo la marca de Inbox.
- [x] 3.2 Crear `Infrastructure/Mensajeria/ConsumidorEventosBecaRabbitMqWorker.cs` (`BackgroundService`, cola `s4.beneficios-persona` enlazada a `BecaRevocada.v1` en `ascenso.eventos`). Copia el patrón de `ConsumidorReferenciasRabbitMqWorker` de S5: alcance de DI por mensaje, *ack* al procesar, *nack* con reencolado ante un error, y queda inactivo si `RabbitMq:Host` está vacío. Registrar el procesador y el worker en `Infrastructure/DependencyInjection.cs`. Verificación: S4 arranca sin broker (prueba de integración `/health` existente en verde) y `dotnet build Ascenso.sln --configuration Release` termina sin advertencias nuevas.
- [x] 3.3 Generar la migración EF Core `ExcluirBecasRevocadasDelDobleBeneficio` en `Infrastructure/Persistencia/Migrations/`. Debe tener solo `migrationBuilder.Sql` con el SQL de la decisión 6 del diseño, calificado con `s4_becas`, y un `Down` vacío y comentado. Verificación:
  - el snapshot no cambia y la migración no contiene operaciones de esquema;
  - `deploy/migrar-bd.ps1` aplica la migración contra el Postgres de `docker compose` sin errores;
  - una beca *Revocada* sembrada antes queda con `cuenta_como_activa = false` (consulta SQL manual anotada en el PR).

## 4. Api

- [x] 4.1 Probar de punta a punta el escenario «Una beca Revocada no bloquea la aceptación de otro programa completo» en `tests/Integration/ExclusionDobleBeneficioTests.cs`, con `WebApplicationFactory`, reloj fijo y doble de `IValidadorOtp`:
  1. revocar por `POST /api/v1/becas/{becaId}/revocar`;
  2. procesar el `BecaRevocada.v1` del Outbox con `ProcesadorEventosBeneficios`;
  3. aceptar la oferta de otro programa «completo» por la ruta existente de aceptación.

  No hay rutas nuevas ni cambios en `openapi.yaml`. Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Integration` en verde.

## 5. Contratos, documentación del equipo y cierre

- [x] 5.1 Agregar S4 como consumidor de `BecaRevocada.v1` en `contracts/EVENTOS_E_INTERFACES.md` («S4: excluir la beca del doble beneficio») y en `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv` («S2, S3, S4, S6»). Verificación: la prueba de contratos de `building-blocks/tests` sigue en verde y el CSV abre con las mismas 5 columnas en cada fila.
- [x] 5.2 Actualizar `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`:
  - marcar como resuelto el pendiente «En `RevocarBecaHandler` … `beneficios.ActualizarEstado`» de la sección RF-16;
  - agregar la sección de este cambio, con la cola, el consumidor y la condición de broker;
  - dejar anotado para Leonel que `BeneficiosPersona` ahora también lo escribe el consumidor (conflicto por `Version` con reintento);
  - registrar como pendiente para Daniel (HU-01.2) la ruta interna `GET /internal/v1/beneficios-persona/{personaId}/vigentes`, que S4 aún no expone.

  Verificación: revisión del documento en el PR.
- [x] 5.3 Ejecutar la verificación completa: `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --configuration Release --no-build` y `openspec validate --all --strict`. Verificación: build y pruebas en verde, y validación sin errores.

## Workflow follow-up

- Archivar el cambio con `openspec archive excluir-beca-revocada-del-doble-beneficio` dentro del mismo PR, antes de fusionarlo.
- Avisar a Leonel (agregado `BeneficiosPersona` compartido) y al equipo (nuevo consumidor de `BecaRevocada.v1`).
