# Tasks

## 1. Bloque 1 · S4 (`CostoMatriculaVigente.v1`)

- [x] 1.1 **Infrastructure (persistencia y migración):** agregar `VersionRegistro` (`int`, default `0`) y el método `Actualizar(decimal monto, string moneda, int versionRegistro, DateTimeOffset vigenteDesdeUtc)` en `ReferenciaCostoMatricula` (`services/Ascenso.S4.Becas/Ascenso.S4.Becas.Infrastructure/Persistencia/ReferenciasLocales.cs`), mapear la columna `version_registro` en `BecaDbContext.cs` y generar la migración EF Core `AgregarVersionRegistroCostoMatricula` en `s4_becas`. Verificación: migración creada en `Persistencia/Migrations` con `defaultValue: 0` y `Down()` reversible, y compilación sin errores.
- [x] 1.2 **Infrastructure (mensajería e inyección):** crear `ProcesadorCostoMatricula` (`services/Ascenso.S4.Becas/Ascenso.S4.Becas.Infrastructure/Mensajeria/ProcesadorCostoMatricula.cs`) con Inbox `s4.costos-matricula` reutilizando `ProcesadorEventosBeneficios.Deserializar<CostoMatriculaVigenteV1>`, registrarlo en `DependencyInjection.cs` y enlazar/despachar `CostoMatriculaVigente.v1` en `ConsumidorEventosBecaRabbitMqWorker.cs`. Verificación: compilación de `Ascenso.S4.Becas` sin errores ni advertencias.
- [x] 1.3 **Pruebas de integración S4:** crear `services/Ascenso.S4.Becas/tests/Integration/CostoMatriculaConsumidorTests.cs` cubriendo evento directo de S2, evento con sobre `IntegrationEventEnvelope`, idempotencia Inbox por `eventId`, actualización con versión mayor, descarte de versión menor/desordenada y mismo timestamp con versión mayor, y el escenario completo `CostoMatriculaVigente.v1 -> AceptarOferta` (nombrando los escenarios de `specs/ofertas/spec.md`). Verificación: `dotnet test` de `Ascenso.S4.Becas` en verde.
- [x] 1.4 **Documentación y verificación Bloque 1:** actualizar `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` indicando que S4 ya consume `CostoMatriculaVigente.v1` y la nota operativa sobre costos publicados antes del enlace de la cola. Verificación: `dotnet build` y `dotnet test` de `Ascenso.S4.Becas` en verde (listo para el primer commit del PR).

## 2. Bloque 2 · S6 (CSV compatible con Excel regional)

- [x] 2.1 **Domain (`RF-23` y `RF-36`):** actualizar `FormateadorExportacionFinanciera.cs` (`Domain/EstadoFinanciero/`) y `FormateadorExportacionAuditoria.cs` (`Domain/Auditoria/`) para usar delimitador de columnas `;`, montos con decimal `,` sin separador de miles (ej. `40000,00`), escape RFC 4180 para `;`, `"`, `\r` y `\n`, y mantener BOM UTF-8 sin líneas `sep=`. Dejar `JSON` intacto. Verificación: compilación de `Ascenso.S6.ComunicacionesReporteria` sin errores ni advertencias.
- [x] 2.2 **Pruebas unitarias y de integración S6:** actualizar `EstadoFinancieroDominioTests.cs`, `EstadoFinancieroHandlersTests.cs`, `AuditoriaExportacionDominioTests.cs`, `EstadoFinancieroApiTests.cs` y `AuditoriaApiTests.cs` verificando BOM UTF-8, separador `;`, decimal `,`, escape de `;` y comillas, ausencia de `sep=`, y preservación de `JSON` (nombrando los escenarios de `specs/reportes/spec.md` y `specs/registro-decisiones/spec.md`). Verificación: `dotnet test` de `Ascenso.S6.ComunicacionesReporteria` (Unit, Architecture e Integration sin Mongo) en verde.
- [x] 2.3 **Documentación y verificación Bloque 2:** actualizar `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` documentando el cambio de delimitador `;` y decimal `,` en los CSV de `RF-23` y `RF-36`. Verificación: `dotnet build` y `dotnet test` de `Ascenso.S6.ComunicacionesReporteria` en verde (listo para el segundo commit del PR).

## 3. Validación final

- [x] 3.1 Ejecutar `openspec validate corregir-costo-matricula-s4-y-csv-s6 --strict` y verificar que ambos bloques queden probados y listos para archivar. Verificación: 0 errores de validación en OpenSpec y todas las pruebas de S4 y S6 en verde.

## Workflow follow-up

- Archivar el cambio (`corregir-costo-matricula-s4-y-csv-s6`) dentro del mismo pull request una vez completados y verificados ambos bloques.
