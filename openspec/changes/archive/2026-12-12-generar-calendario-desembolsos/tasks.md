# Tasks

## 1. Domain (`Ascenso.S4.Becas.Domain`)

- [x] 1.1 Agregar `DestinatarioDesembolso` (`Becario`, `Universidad`) y `EstadoDesembolso` (`Programado`, `Aplazado`, `Pagado`, `ConIncidencia`, `Cancelado`) en `EnumsBeca.cs`, y crear la entidad interna `Desembolso.cs` en `Ascenso.S4.Becas.Domain/Agregados/` validando `Id`, `Periodo`, `Monto > 0` y transiciones internas (`Aplazar`, `ReprogramarTrasReanudacion`, `Cancelar`); verificar compilación del proyecto `Domain` con `dotnet build`.
- [x] 1.2 Agregar el evento de dominio `CalendarioDesembolsosProgramado` en `EventosDominioBeca.cs`, incorporar los mensajes literales de `HU-19.1` en `MensajesBeca.cs` e implementar en `Beca.cs` la colección `Desembolsos` (parámetro opcional final en el constructor), `ProgramarDesembolsos(...)` (validación de configuración de programa, estado *Activa*, límite contra `TramoBeca.MontoAprobado` conservando desembolsos no editables, destinatario por modalidad e incremento de `Version`) y las transiciones de `Desembolso` en `Suspender`, `Reanudar` y `Revocar`; verificar compilación sin advertencias.
- [x] 1.3 Crear `tests/Unit/CalendarioDesembolsosDominioTests.cs` con pruebas unitarias 1:1 de todas las reglas de negocio (programación mensual y pago directo a universidad, monto `<= 0`, conservación de desembolsos pagados/con incidencia/cancelados, límite del tramo, rechazo en *Otorgada*/*Suspendida*/*Revocada*/*Concluida*/*Inactiva*, programa sin monto ni modalidad, incremento de `Version` y transiciones en `Suspender`, `Reanudar` y `Revocar`); verificar ejecutando `dotnet test services/Ascenso.S4.Becas/tests/Unit/Ascenso.S4.Becas.UnitTests.csproj`.

## 2. Application (`Ascenso.S4.Becas.Application`)

- [x] 2.1 Crear `PuertosDesembolsos.cs` (`IConsultaReferenciasCalendario`, `ReferenciasCalendarioDto`) y `PoliticaAutorizacionCalendarioDesembolsos.cs` (`FINANZAS` global o acotado si se informan `ProgramasAsignados`, `BECARIO` titular y `COORDINADOR` asignado en consulta) en `Ascenso.S4.Becas.Application/Puertos/`, cumpliendo `ArquitecturaS4Tests`; verificar compilación de `Application`.
- [x] 2.2 Crear `ContratosDesembolsos.cs`, `ConsultarCalendarioDesembolsos.cs` y `DefinirCalendarioDesembolsos.cs` en `Ascenso.S4.Becas.Application/CasosDeUso/Desembolsos/`, validando `VersionEsperada` (`CONCURRENCIA_CALENDARIO`), configuración del programa y persistencia atómica vía `IUnidadTrabajoBecas.ConfirmarAsync`; verificar compilación.
- [x] 2.3 Crear `tests/Unit/CalendarioDesembolsosHandlersTests.cs` nombrando explícitamente los 13 escenarios de `HU-19.1` (Escenarios 1 al 13), más monto `<= 0`, conservación de desembolsos ejecutados, alcance de `FINANZAS` con/sin `ProgramasAsignados` y bloqueo de roles sin permiso; verificar ejecutando `dotnet test services/Ascenso.S4.Becas/tests/Unit/Ascenso.S4.Becas.UnitTests.csproj`.

## 3. Infrastructure (`Ascenso.S4.Becas.Infrastructure`)

- [x] 3.1 Ampliar `ReferenciaPrograma` en `ReferenciasLocales.cs` con `MontoPorPeriodo` (`decimal?`) y `Modalidad` (`ModalidadPago?`) manteniendo compatibilidad de constructores, agregar `ReferenciaUniversidad` y configurar `desembolsos_beca`, `referencia_universidades` y `referencia_programas` en `BecaDbContext.cs`.
- [x] 3.2 Actualizar `BecaRepositoryEfCore.ObtenerPorIdAsync` para incluir `.Include(b => b.Desembolsos)` en `AsSplitQuery()`, implementar `ConsultaReferenciasCalendarioEfCore` y registrarlo en `DependencyInjection.cs`; verificar compilación sin advertencias.
- [x] 3.3 Generar la migración EF Core `AgregarCalendarioDesembolsos` con `$env:DesignTimeMigrations = 'true'` (`--project` y `--startup-project` en `Ascenso.S4.Becas.Infrastructure`) y verificar su aplicación limpia sobre PostgreSQL (o verificar modelo/migración en pruebas de integración).
- [x] 3.4 Crear `tests/Integration/PersistenciaCalendarioDesembolsosTests.cs` verificando persistencia completa de `Desembolso`, conservación de desembolsos no programados, transiciones persistidas tras `Suspender`/`Reanudar`/`Revocar` y contención concurrente entre dos `BecaDbContext` (`DbUpdateConcurrencyException` -> `ExcepcionConflictoConcurrencia`); verificar ejecutando `dotnet test services/Ascenso.S4.Becas/tests/Integration/Ascenso.S4.Becas.IntegrationTests.csproj`.

## 4. Api (`Ascenso.S4.Becas.Api`)

- [x] 4.1 Crear `CalendarioDesembolsosController.cs` en `Ascenso.S4.Becas.Api/Controllers/` exponiendo `GET /api/v1/becas/{becaId}/calendario-desembolsos` (con `ETag`) y `PUT /api/v1/becas/{becaId}/calendario-desembolsos` (con `versionEsperada` o `If-Match`, sin OTP, `ClaimsPrincipal` + fallback `X-Actor-*`), y mapear los nuevos códigos de dominio en `Program.cs` (`403`, `409`, `422`).
- [x] 4.2 Crear `tests/Integration/CalendarioDesembolsosApiTests.cs` con pruebas HTTP end-to-end cubriendo `401`, `403` (becario ajeno, coordinador al editar, finanzas fuera de programa asignado), `404`, `200` (mensual al becario y pago directo a universidad con `ETag`), `409` (concurrencia `If-Match`/versión, beca *Otorgada*, *Suspendida*, *Revocada*, *Concluida*, *Inactiva*) y `422` (programa sin monto/modalidad, exceso sobre aprobado preservando el calendario anterior, monto `<= 0`); verificar ejecutando `dotnet test services/Ascenso.S4.Becas/tests/Integration/Ascenso.S4.Becas.IntegrationTests.csproj`.

## 5. Integración y Documentación

- [x] 5.1 Documentar `GET /api/v1/becas/{becaId}/calendario-desembolsos`, `PUT /api/v1/becas/{becaId}/calendario-desembolsos` y sus esquemas en `contracts/openapi.yaml`; verificar que el YAML es válido.
- [x] 5.2 Actualizar `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` documentando `RF-19` (`HU-19.1`) para todo el equipo y futuros agentes: conexiones en `Beca` (`Suspender`/`Reanudar`/`Revocar` de Sebas), proyecciones esperadas desde `S2` (Jesús: `MontoPorPeriodo`, `Modalidad` nullable, `ReferenciaUniversidad` y futuro rango de periodos por universidad Anexo B #1), y contrato interno para `RF-20` (Leonel: estados `Desembolso`, conservación de `Pagado`/`ConIncidencia`/`Cancelado` y verificación de `ExigirDesembolsosPermitidos()`).
- [x] 5.3 Ejecutar `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --no-build --configuration Release` (incluidas pruebas de arquitectura) y `openspec validate --all --strict`, verificando 0 errores y todas las pruebas en verde.

## Workflow follow-up

- Revisar el PR y ejecutar `openspec archive generar-calendario-desembolsos` antes de fusionar en `main` una vez completadas y verificadas todas las tareas.
