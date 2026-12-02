# Proposal

## Why

Tras fusionarse **S3 (`PR #14`, `542fec2`)** en `main` y verificar que **RF-18 (`HU-18.1`)** no depende del alcance actual de S3 (`RF-02`) ni cruza schemas (**ADR-02**, **ADR-05**), es crítico alinear la migración inicial y el runtime de **S4 (`Ascenso.S4.Becas`)** con el patrón oficial de `S1`, `S2`, `S3` y `S6` antes de que otro integrante trabaje sobre `BecaDbContext`. Además de regenerar la migración oficial de EF Core con snapshot y endurecimiento append-only (**RF-35**, **ADR-12**), se incorporan el soporte `--migrar` en los scripts compartidos, fallback de cabeceras `X-Actor-*` detrás de YARP, ordenamiento determinista y configuración estándar de `/health` y puerto `5104` (**ADR-23**).

## What Changes

- Agregar `BecaDbContextFactory : IDesignTimeDbContextFactory<BecaDbContext>` en `Infrastructure/Persistencia/` y el bloque condicional `DesignTimeMigrations == 'true'` (`Microsoft.EntityFrameworkCore.Design` + `<NuGetAudit>false</NuGetAudit>`) en `Ascenso.S4.Becas.Infrastructure.csproj`.
- Reemplazar la migración manual `20261125183000_InicialS4Becas.cs` por una migración oficial `InitialCreate` generada con `dotnet ef migrations add` en `Persistencia/Migrations/` (incluyendo `.Designer.cs`, `BecaDbContextModelSnapshot.cs` y `RegistroDecisionSqlAppendOnly.GenerarSqlPostgreSql(BecaDbContext.Schema)` al final de `Up`).
- Agregar soporte `--migrar` en `Ascenso.S4.Becas.Api/Program.cs` y registrar S4 (`s4_becas`, `ConnectionStrings__BecasDb`) en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
- Agregar fallback de cabeceras `X-Actor-Usuario-Id`, `X-Actor-Rol` y `X-Actor-Cedula` en `HistorialBecasController.cs` (manteniendo prioridad de `ClaimsPrincipal`) para operación detrás de YARP sin JWT Bearer configurado.
- Ordenar de forma estable los resultados en `ConsultaHistorialBecasEfCore.cs` (`OrderByDescending(x => x.Periodo).ThenBy(x => x.NombrePrograma).ThenBy(x => x.BecaId)`).
- Estandarizar `/health` a `{ status = "Healthy", service = "Ascenso.S4.Becas" }` y añadir `appsettings.json` y `appsettings.Development.json` en puerto `5104` (alineado con `gateway/Ascenso.Gateway/appsettings.json`).

## Capabilities

### New Capabilities
<!-- Ninguna: este cambio es técnico de infraestructura, migraciones y runtime; no cambia requisitos de openspec/specs/becas/spec.md (`skip_specs: true`). -->

### Modified Capabilities
<!-- Ninguna. -->

## Impact

- **Servicios afectados:** únicamente **S4** (`services/Ascenso.S4.Becas/`). No se modifican `S1`, `S2`, `S3`, `S5`, `S6`, `gateway` ni `frontend`.
- **Bloques compartidos:** **no** se modifican `Ascenso.SharedKernel`, `Ascenso.Contracts` ni `Ascenso.Messaging.Outbox`.
- **Scripts de despliegue:** adición de S4 en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
