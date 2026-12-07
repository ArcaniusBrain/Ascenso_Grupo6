# Tasks

## 1. Domain (`Ascenso.S4.Becas.Domain`)

- [x] 1.1 Crear el objeto de valor `Compromiso.cs` en `Ascenso.S4.Becas.Domain/Agregados/` (`Condiciones`, `FirmadoEnUtc`, validando condiciones obligatorias) y agregar el evento de dominio `CompromisoFirmado` en `Ascenso.S4.Becas.Domain/Eventos/EventosDominioBeca.cs`; verificar compilación del proyecto Domain.
- [x] 1.2 Agregar mensajes literales en `MensajesBeca.cs` (`ProgramaNoExigeCompromiso`, `CompromisoYaFirmado`, `CompromisoBecaNoOtorgada(estado)`, `SoloTitularFirmaCompromiso`, `CompromisoPendienteDesembolso`, `CompromisoCondicionesNoDefinidas`) e implementar en `Beca.cs` y `BecaFactory.cs` (`ExigeCompromiso`, `Compromiso`, `CompromisoPendiente`, parámetros opcionales finales tras `universidadId`, `FirmarCompromiso` llamando a `Activar` y refuerzo de `ExigirDesembolsosPermitidos()`); verificar compilación.
- [x] 1.3 Agregar pruebas unitarias de dominio en `tests/Unit/CompromisoBecaTests.cs` cubriendo cada regla de negocio (`Compromiso`, `FirmarCompromiso` activa `Otorgada -> Activa` e incrementa `Version`, programa sin compromiso no bloquea desembolsos, doble firma, beca revocada u otro estado, bloqueo de desembolso si `CompromisoPendiente`, copia de `ExigeCompromiso` en `BecaFactory.DesdeOferta`); verificar con `dotnet test services/Ascenso.S4.Becas/tests/Unit/Ascenso.S4.Becas.UnitTests.csproj`.

## 2. Application (`Ascenso.S4.Becas.Application`)

- [x] 2.1 Crear `PuertosCompromiso.cs` en `Ascenso.S4.Becas.Application/Puertos/` (`IConsultaCompromisoPrograma`, `CompromisoProgramaDto`) cumpliendo `ArquitecturaS4Tests` y crear `ContratosCompromiso.cs` en `Ascenso.S4.Becas.Application/CasosDeUso/Compromiso/` (`EstadoCompromisoBecaDto`, `CompromisoFirmadoDto`); verificar compilación de Application.
- [x] 2.2 Implementar `ConsultarCompromisoBeca.cs` y `FirmarCompromisoBeca.cs` en `Ascenso.S4.Becas.Application/CasosDeUso/Compromiso/` (consulta para titular y coordinador del programa; firma exclusiva del becario titular sin OTP/2FA, `RegistroDecision` `COMPROMISO_FIRMADO` y evento `BecaActivadaV1` incluyendo `UniversidadId`); verificar compilación.
- [x] 2.3 Agregar pruebas unitarias de aplicación en `tests/Unit/CompromisoBecaHandlersTests.cs` nombrando explícitamente los 8 escenarios de `HU-17.2` (E1 firma y activación, E2 pendiente mientras no firma, E3 programa sin compromiso, E4 otro becario bloqueado, E5 doble firma, E6 beca revocada/no otorgada, E7 coordinador bloqueado, E8 registro permanente sin edición retroactiva + bloqueo de tercero en consulta); verificar con `dotnet test services/Ascenso.S4.Becas/tests/Unit/Ascenso.S4.Becas.UnitTests.csproj`.

## 3. Infrastructure (`Ascenso.S4.Becas.Infrastructure`)

- [x] 3.1 Ampliar `ReferenciasLocales.cs` (`CondicionesCompromiso` en `ReferenciaPrograma` separado de condiciones de permanencia) y mapear en `BecaDbContext.cs` (`exige_compromiso`, owned `Compromiso` en `s4_becas.becas` y `condiciones_compromiso` en `referencia_programas`, sin `HasDefaultValue` en `OnModelCreating` para evitar advertencias de centinela).
- [x] 3.2 Implementar `ConsultaCompromisoProgramaEfCore` en `Ascenso.S4.Becas.Infrastructure/Persistencia/CompromisoProgramaEfCore.cs` y registrarlo en `DependencyInjection.cs`; verificar compilación sin advertencias.
- [x] 3.3 Generar la migración EF Core `AgregarCompromisoBeca` con `$env:DesignTimeMigrations = 'true'` (`--project` y `--startup-project` en `Ascenso.S4.Becas.Infrastructure`) y verificar aplicación limpia sobre PostgreSQL 16 Docker con `.\deploy\migrar-bd.ps1`.
- [x] 3.4 Agregar pruebas de integración de persistencia, trazabilidad append-only `RF-35` y contención concurrente entre dos `BecaDbContext` en `tests/Integration/PersistenciaCompromisoTests.cs`; verificar con `dotnet test services/Ascenso.S4.Becas/tests/Integration/Ascenso.S4.Becas.IntegrationTests.csproj`.

## 4. Api (`Ascenso.S4.Becas.Api`)

- [x] 4.1 Crear `CompromisoBecaController.cs` en `Ascenso.S4.Becas.Api/Controllers/` exponiendo `GET /api/v1/becas/{becaId}/compromiso` y `POST /api/v1/becas/{becaId}/compromiso/firmar` (ClaimsPrincipal + fallback `X-Actor-*`, sin OTP), y mapear códigos de dominio de compromiso en `Program.cs` (`403`, `409`, `422`).
- [x] 4.2 Agregar pruebas HTTP de extremo a extremo en `tests/Integration/CompromisoBecaApiTests.cs` verificando `401`, `403` (otro becario y coordinador al firmar; tercero al consultar), `200` (consulta pendiente/firmado y firma con `BecaActivadaV1` en Outbox), `409` (doble firma y beca revocada) y `422` (programa sin compromiso); verificar con `dotnet test services/Ascenso.S4.Becas/tests/Integration/Ascenso.S4.Becas.IntegrationTests.csproj`.

## 5. Integración y Documentación

- [x] 5.1 Documentar `GET /api/v1/becas/{becaId}/compromiso`, `POST /api/v1/becas/{becaId}/compromiso/firmar` y sus esquemas en `contracts/openapi.yaml`.
- [x] 5.2 Actualizar `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` con la sección de `RF-17` (`HU-17.2`): contrato exacto de `CompromisoRequerido` para que Jesús implemente `HU-17.1` en `S2` (separado de condiciones de permanencia), sincronización hacia `s4_becas.referencia_programas`, compatibilidad de `BecaActivadaV1` (`UniversidadId`) con `S5`, consumo en `S6` y protección de `ExigirDesembolsosPermitidos()` para `RF-19`/`RF-20`.
- [x] 5.3 Ejecutar `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --no-build --configuration Release` (incluyendo `ArchitectureTests`) y `openspec validate firmar-compromiso-becario --strict` hasta obtener 0 errores y 0 advertencias.
