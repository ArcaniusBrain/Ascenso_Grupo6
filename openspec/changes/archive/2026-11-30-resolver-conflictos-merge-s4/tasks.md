# Tasks

## 1. Integración de solución y contratos (extensión limpia sobre main)

- [x] 1.1 Restaurar `Ascenso.sln` desde `5c6bf80` (`origin/main`) y registrar únicamente los 7 proyectos de `services/Ascenso.S4.Becas/` con `dotnet sln Ascenso.sln add --solution-folder services/Ascenso.S4.Becas`. Verificación: `Select-String -Path Ascenso.sln -Pattern "<<<<<<<|=======|>>>>>>>"` sin coincidencias y presencia de `building-blocks`, `S1`, `S2`, `S4`, `S6` y `gateway`.
- [x] 1.2 Restaurar `contracts/openapi.yaml` desde `5c6bf80` (`origin/main`) y agregar aditivamente únicamente `BecaHistorialItem`, `HistorialBecasResponse` (`type: ['string', 'null']` en `mensaje`, OpenAPI 3.1) y la ruta `GET /api/v1/becas/historial`. Verificación: cero marcadores de conflicto en `contracts/openapi.yaml`, presencia de la ruta `/api/v1/becas/historial` y conservación íntegra de rutas de `main`.

## 2. Verificación espejo de CI y OpenSpec

- [x] 2.1 Confirmar integridad completa de `services/Ascenso.S4.Becas/`, `openspec/specs/becas/spec.md` y ambos cambios archivados (`2026-11-25-consultar-historial-becas` y `2026-11-25-corregir-integracion-historial-becas`), verificando ausencia total de marcadores de conflicto y archivos prohibidos en el repositorio. Verificación: inspección limpia con `git status` y búsqueda negativa de marcadores `<<<<<<<` en archivos rastreados.
- [x] 2.2 Ejecutar `dotnet restore Ascenso.sln`, `dotnet build Ascenso.sln --no-restore --configuration Release` y `dotnet test Ascenso.sln --no-build --configuration Release` (espejo de `.github/workflows/dotnet.yml`), junto con `openspec validate resolver-conflictos-merge-s4 --type change --strict` y `openspec validate becas --type spec --strict`. Verificación: compilación `Release` con 0 advertencias/errores, todas las pruebas de `Ascenso.sln` superadas y validación OpenSpec sin errores.
