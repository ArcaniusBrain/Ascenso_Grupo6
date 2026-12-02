# Design

## Context

Véase `proposal.md` para la motivación. El commit `5c6bf80` (`main`) consolidó los servicios `S1`, `S2`, `S6`, `gateway` (YARP), `frontend` (Next.js) y `building-blocks/`. En nuestra rama actual `fix/merge-consultar-historial-v2`, el código completo de `services/Ascenso.S4.Becas/` y las especificaciones de `becas` (`openspec/specs/becas/spec.md` + ambos archivos en `openspec/changes/archive/`) ya fueron restaurados, quedando únicamente dos archivos compartidos con marcadores de conflicto heredados de `6603f64`: `Ascenso.sln` y `contracts/openapi.yaml`.

## Goals / Non-Goals

**Goals:**
- Partir del `Ascenso.sln` oficial de `main` (`5c6bf80`) y extenderlo únicamente registrando los 7 proyectos de `services/Ascenso.S4.Becas/`.
- Partir del `contracts/openapi.yaml` oficial de `main` (`5c6bf80`) y extenderlo únicamente con los esquemas `BecaHistorialItem`, `HistorialBecasResponse` (`type: ['string', 'null']`, OpenAPI 3.1) y la ruta `GET /api/v1/becas/historial` (que además quedó omitida en `6603f64`).
- Validar que no queden marcadores de conflicto (`<<<<<<<`, `=======`, `>>>>>>>`) ni archivos prohibidos, y correr exactamente el mismo flujo de compilación y pruebas `Release` de CI (`.github/workflows/dotnet.yml`).

**Non-Goals:**
- Modificar código, configuraciones, migraciones o rutas de `S1`, `S2`, `S6`, `gateway`, `frontend` o `building-blocks/`.
- Cambiar requisitos funcionales o escenarios de `openspec/specs/becas/spec.md`.
- Ejecutar `git push` o abrir PRs desde aquí.

## Decisions

### 1. Extensión aditiva sobre `origin/main` (`5c6bf80`) en `Ascenso.sln`
- **Decisión:** Ejecutar `git checkout 5c6bf80 -- Ascenso.sln` para obtener el archivo limpio de `main` (con `building-blocks`, `S1`, `S2`, `S6` y `gateway`) y luego ejecutar `dotnet sln Ascenso.sln add` sobre los 7 proyectos de `services/Ascenso.S4.Becas/` con `--solution-folder services/Ascenso.S4.Becas`.
- **Alternativa considerada:** Editar manualmente los 4 bloques de conflicto dentro de `Ascenso.sln`. **Descartada** porque el CLI `dotnet sln add` garantiza GUIDs, plataformas y secciones `NestedProjects` consistentes con Visual Studio y MSBuild.

### 2. Extensión aditiva sobre `origin/main` (`5c6bf80`) en `contracts/openapi.yaml`
- **Decisión:** Restaurar `contracts/openapi.yaml` limpio desde `5c6bf80` (`git checkout 5c6bf80 -- contracts/openapi.yaml`) y agregar únicamente:
  - En `components.schemas`: `BecaHistorialItem` y `HistorialBecasResponse` (usando sintaxis OpenAPI 3.1 `type: ['string', 'null']` en `mensaje`).
  - En `paths`: `/api/v1/becas/historial` (`GET`, tag `S4`, `BearerAuth`, parámetros opcionales `cedula`, `programaId`, `periodo` y respuestas `200`, `400`, `401`, `403`, `404` con `ProblemDetails`).
- **Alternativa considerada:** Limpiar manualmente el archivo actual con marcadores. **Descartada** porque en el merge previo `paths:/api/v1/becas/historial` se perdió y partir de `5c6bf80` garantiza conservar íntegras todas las rutas de `S1`, `S2` y `S6` de `main`.

### 3. Validación espejo de CI (`.github/workflows/dotnet.yml` y `openspec.yml`)
- **Decisión:** Verificar el estado final ejecutando `dotnet restore Ascenso.sln`, `dotnet build Ascenso.sln --no-restore --configuration Release` y `dotnet test Ascenso.sln --no-build --configuration Release`, junto con `openspec validate resolver-conflictos-merge-s4 --type change --strict` y `openspec validate becas --type spec --strict`.

## Risks / Trade-offs

- **[Cambios posteriores en `main` antes del merge final]** → Al mantener únicamente extensiones aditivas sobre `Ascenso.sln` y `contracts/openapi.yaml`, si aparece otro PR en `main` antes de fusionar, o bien se fusiona limpio o se re-aplica la extensión en segundos.
- **[Branch `fix/merge-consultar-historial-v2` con historial previo de merges]** → Si el equipo prefiere una rama lineal desde `origin/main`, este cambio deja el árbol 100 % limpio y listo tanto para commitear aquí como para copiar directo sobre una rama nueva desde `origin/main` sin conflictos.
