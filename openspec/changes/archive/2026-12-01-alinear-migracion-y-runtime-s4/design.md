# Design

## Context

Véase `proposal.md` para la motivación. Los servicios `S1`, `S2`, `S3` y `S6` ya siguen un patrón uniforme de migraciones EF Core en tiempo de diseño (`IDesignTimeDbContextFactory`, bloque condicional `DesignTimeMigrations`, carpeta `Persistencia/Migrations` con `.Designer.cs` + `*DbContextModelSnapshot.cs`, endurecimiento SQL append-only de `RF-35`, flag `--migrar` en `Program.cs` y registro en `deploy/migrar-bd.{ps1,sh}`), además de fallback de cabeceras `X-Actor-*` detrás del Gateway YARP (`cluster-s4` en puerto `5104`) y respuestas homogéneas de `/health`.

Al revisar S3 (`542fec2`, `RF-02` `CicloPostulacion`) frente a S4 (`RF-18`), se verificó que:
- `RF-18` (consulta de historial de becas) es de solo lectura dentro de `s4_becas` y **no depende** de `CicloPostulacion` ni de ningún artefacto actual de S3.
- Las relaciones futuras `S3 <-> S4` definidas en `ADR-02` y `contracts/EVENTOS_E_INTERFACES.md` (`GET /internal/v1/beneficios-persona/{personaId}/vigentes` para `HU-01.2` en `RF-16`, `PostulacionSeleccionada.v1` en `RF-15` y el evento `UsuarioRegistrado.v1` de `S1` para poblar `ReferenciaPersona`) ya quedan desacopladas mediante `PoliticaEstadoBeca.CuentaComoActiva` y `ReferenciaPersona`.

## Goals / Non-Goals

**Goals:**
- Reemplazar la migración manual de S4 por una migración `InitialCreate` generada por EF Core con `.Designer.cs`, `BecaDbContextModelSnapshot.cs` y el trigger/REVOKE append-only de `RF-35` (`RegistroDecisionSqlAppendOnly.GenerarSqlPostgreSql`).
- Habilitar `--migrar` en `Ascenso.S4.Becas.Api/Program.cs` y registrar S4 en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
- Agregar fallback a cabeceras `X-Actor-Usuario-Id` / `X-Actor-Rol` / `X-Actor-Cedula` en `HistorialBecasController.cs` para operar en vivo detrás de YARP.
- Garantizar ordenamiento determinista en `ConsultaHistorialBecasEfCore`.
- Estandarizar `/health` y proveer `appsettings.json` y `appsettings.Development.json` (puerto `5104`, sin secretos).

**Non-Goals:**
- Implementar consumidores Inbox reales de `UsuarioRegistrado.v1` o `Programas`, ni el endpoint interno `HU-01.2` (corresponden a otros RF).
- Modificar `S1`, `S2`, `S3`, `S6`, `gateway`, `frontend` o `building-blocks/`.

## Decisions

### 1. Migración oficial EF Core + endurecimiento RF-35 (`ADR-05`, `ADR-12`)
- **Decisión:**
  - Crear `BecaDbContextFactory : IDesignTimeDbContextFactory<BecaDbContext>` en `Infrastructure/Persistencia/` siguiendo el patrón de `PostulacionEvaluacionDbContextFactory.cs` (schema `s4_becas`, variable `ASCENSO_MIGRATION_CONNECTION_STRING` o `ConnectionStrings__BecasDb`, y placeholder sin credenciales reales).
  - Añadir `<FrameworkReference Include="Microsoft.AspNetCore.App" />` solo si fuese necesario (no requerido si no usa tipos Web; mantener dependencias mínimas) y el bloque condicional `Condition="'$(DesignTimeMigrations)' == 'true'"` con `<NuGetAudit>false</NuGetAudit>` y `Microsoft.EntityFrameworkCore.Design` (`PrivateAssets="all"`) en `Ascenso.S4.Becas.Infrastructure.csproj`.
  - Eliminar `Migrations/20261125183000_InicialS4Becas.cs`, restaurar `dotnet-ef` (`dotnet tool restore`), generar `InitialCreate` en `Persistencia/Migrations` con `-- /p:DesignTimeMigrations=true` y agregar al final de `Up(...)`:
    ```csharp
    migrationBuilder.Sql(
        Ascenso.Messaging.Outbox.RegistroDecisionSqlAppendOnly.GenerarSqlPostgreSql(
            BecaDbContext.Schema));
    ```
- **Alternativa considerada:** Escribir a mano el `.Designer.cs` y snapshot. **Descartada** porque cualquier cambio futuro de otro integrante sobre `BecaDbContext` desincronizaría el snapshot.

### 2. Arranque `--migrar`, `appsettings` (puerto `5104`) y scripts `deploy/migrar-bd.*`
- **Decisión:** En `Program.cs`, antes de `app.UseExceptionHandler()`, interceptar `args.Contains("--migrar", StringComparer.OrdinalIgnoreCase)`, ejecutar `await db.Database.MigrateAsync();` e imprimir `S4 migrado correctamente (schema 's4_becas').` igual que S3. Estandarizar `/health` a `Results.Ok(new { status = "Healthy", service = "Ascenso.S4.Becas" })`. Agregar `appsettings.json` (con `ConnectionStrings:BecasDb` vacío) y `appsettings.Development.json` (`"Urls": "http://localhost:5104"`, coincidiendo con `cluster-s4` en `gateway/Ascenso.Gateway/appsettings.json`). Registrar S4 en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
- **Alternativa considerada:** Dejar S4 fuera de `migrar-bd.*` hasta tener más RF. **Descartada** porque el entorno Docker/Postgres del equipo ya inicializa el schema `s4_becas`.

### 3. Fallback `X-Actor-*` detrás de YARP en `HistorialBecasController`
- **Decisión:** Si `User.Identity?.IsAuthenticated == true`, leer rol y cédula desde `ClaimsPrincipal` (como hasta ahora). Si no hay identidad JWT autenticada, verificar si la petición trae cabeceras `X-Actor-Usuario-Id` (GUID válido) y `X-Actor-Rol` (no vacío), tomando opcionalmente `X-Actor-Cedula` (para `Becario`), igual que `S1`, `S2`, `S3` y `S6`. Si no hay ni identidad JWT autenticada ni cabeceras válidas `X-Actor-*`, devolver `401 Unauthorized`.
- **Alternativa considerada:** Eliminar `User.Identity.IsAuthenticated`. **Descartada** para no romper autenticación JWT futura con Keycloak ni las pruebas existentes con `TestAuthHandler`.

### 4. Ordenamiento estable en `ConsultaHistorialBecasEfCore`
- **Decisión:** En `MapearItems` y `ListarPorPeriodoAsync`, ordenar consistentemente por `OrderByDescending(x => x.Periodo).ThenBy(x => x.NombrePrograma).ThenBy(x => x.BecaId)` para garantizar resultados deterministas en SQLite y PostgreSQL.
- **Alternativa considerada:** Dejar el orden arbitrario del motor de base de datos. **Descartada** porque provoca resultados no deterministas en pruebas e interfaz.

## Risks / Trade-offs

- **[Ejecutar `dotnet ef migrations add` en el entorno sandbox]** → Si `dotnet tool restore` o `dotnet-ef` requiere acceso fuera del sandbox, ejecutar la restauración/generación con el permiso necesario y verificar el compilado normal en `Release` sin `DesignTimeMigrations`.
- **[Confianza en headers `X-Actor-*` detrás del Gateway]** → Consistente con S1/S2/S3/S6 mientras entra la validación JWT completa con Keycloak; YARP y la red interna controlan los headers en despliegue.
