# Tasks

## 1. Contrato `PoliticaConsecuenciasConfiguradaV1` (design §5)

- [x] 1.1 Agregar el record `PoliticaConsecuenciasConfiguradaV1(ProgramaId, Contempladas, Descripcion, ActualizadoEnUtc)` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs`, con un comentario que cite `HU-25.1` y `HU-25.2`. Verificación: una prueba en `building-blocks/tests/Ascenso.BuildingBlocks.Tests/ContractsTests.cs` serializa y deserializa el record con una y con tres consecuencias, y `ContratosDeIntegracion_NoExponenEntidadesDeDominioNiDatosProhibidos` sigue en verde.

## 2. Domain S2 (design §1, §2)

- [x] 2.1 Implementar la enumeración `Consecuencia` y el value object `PoliticaConsecuencias` (fábrica `Crear`, sin duplicados, en el orden de la enumeración, descripción opcional de hasta 4000 caracteres, `Contempla`). Verificación: pruebas en `tests/Ascenso.S2.CatalogoFondos.UnitTests/PoliticaConsecuenciasDominioTests.cs` que nombran `HU-25.1` E1 (dos consecuencias) y E2 (lista vacía → "Marca al menos una consecuencia de la política del programa."), además de duplicados, orden y descripción excedida.
- [x] 2.2 Implementar `Programa.ConfigurarPoliticaConsecuencias`: exige `Condiciones` ("Este programa no tiene condiciones de permanencia definidas."), reemplaza la política completa, incrementa `Version` y registra `PoliticaConsecuenciasConfiguradaEvento`. Verificación: pruebas en `ProgramaDominioTests.cs` que nombran `HU-25.1` E9 (sin condiciones → rechazo con el literal y sin cambio de `Version`), E1 (política registrada y evento de dominio) y el escenario "La política guardada reemplaza a la anterior". Las pruebas existentes de `HU-11.1`, `HU-11.2` y `HU-17.1` siguen en verde.

## 3. Application S2 (design §3, §4)

- [x] 3.1 Agregar `PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias` (Dirección global; coordinador solo de sus `ProgramasAsignados`; otro rol → `ACCESO_DENEGADO_PROGRAMAS`). Verificación: pruebas unitarias para Dirección, coordinador asignado, coordinador de otro programa (`HU-25.1` E7) y rol `FINANZAS`.
- [x] 3.2 Implementar `ConsultarPoliticaConsecuenciasQuery` (DTO con `TieneCondicionesPermanencia`, `MensajeSinCondiciones`, `RutaConfiguracionPrograma`, `Contempladas` y `Descripcion`) y `ConfigurarPoliticaConsecuenciasCommand` (traduce los códigos, rechaza los desconocidos con `CONSECUENCIA_DESCONOCIDA`, escribe `PoliticaConsecuenciasConfigurada.v1` en el Outbox y guarda en una transacción). Verificación: cubierta por las pruebas de integración de 5.1, que ejercitan los dos handlers con el Outbox real.

## 4. Infrastructure S2 (design §6)

- [x] 4.1 Mapear `PoliticaConsecuencias` como `OwnsOne` en `programas` (`politica_consecuencias_contempladas` con `||`, `politica_consecuencias_descripcion`) y generar la migración `AgregarPoliticaConsecuencias` con `DesignTimeMigrations=true dotnet ef migrations add`. Verificación: `bash deploy/migrar-bd.sh` sobre PostgreSQL local aplica la migración sin errores, `psql` muestra las dos columnas nuevas en `s2_catalogo_fondos.programas`, y una prueba de integración guarda y relee un programa con política.

## 5. Api S2 y contratos HTTP (design §7)

- [x] 5.1 Agregar `GET` y `PUT /api/v1/programas/{programaId:guid}/politica-consecuencias` en `Api/Program.cs`, con `ConfigurarPoliticaConsecuenciasRequest(string[]? Contempladas, string? Descripcion)` y el mapeo de errores. Verificación: pruebas en `tests/Ascenso.S2.CatalogoFondos.IntegrationTests/PoliticaConsecuenciasApiTests.cs` que nombran `HU-25.1` E1 (200 y un solo mensaje `PoliticaConsecuenciasConfigurada.v1` con las dos consecuencias en el Outbox), E2 (422 con el literal, sin Outbox), E7 (Carla → 403 en `GET` y en `PUT`), E9 (`GET` con `mensajeSinCondiciones` y la ruta de configuración; `PUT` → 422 con el literal) y el escenario "La política guardada reemplaza a la anterior".
- [x] 5.2 Documentar las dos rutas y los esquemas `PoliticaConsecuenciasResponse` y `ConfigurarPoliticaConsecuenciasCommand` en `contracts/openapi.yaml` (tag S2, enumeración `Consecuencia`, tipos nulos con la sintaxis de OpenAPI 3.1). Verificación: `npx @redocly/cli lint contracts/openapi.yaml` no agrega errores a los 6 que ya existen.

## 6. Documentación compartida y acuerdos (design §5, §8)

- [x] 6.1 Agregar la fila `PoliticaConsecuenciasConfigurada.v1` (S2 → S4) en `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`. Verificación: revisión del diff.
- [x] 6.2 Ampliar la fila **Becas ↔ Fondos** del Context Map de `docs/dominio/DDD_v3.3.md` con la publicación de la política vigente y agregar la entrada **DDD-17** al registro de cambios de la v3.3. Verificación: revisión del diff (sin cambios en agregados ni invariantes).
- [x] 6.3 Agregar a la tabla "Acuerdos pendientes con el equipo" de `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md` los acuerdos de este cambio (contrato `PoliticaConsecuenciasConfiguradaV1`, cambio de dominio y migración en `Programa` con Jesús, DDD-17), documentar la sección `RF-25` · política de consecuencias, y referenciarla desde `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md`. Verificación: revisión del diff.

## 7. Verificación integral

- [x] 7.1 Ejecutar `dotnet build Ascenso.sln --configuration Release` y `dotnet test` de S2 (Unit, Integration y Architecture) y de `building-blocks/tests`. Verificación: 0 advertencias y todo en verde.
- [x] 7.2 Ejecutar `openspec validate --all --strict`. Verificación: sin errores.

## Workflow follow-up

- Archivar con `openspec archive definir-politica-consecuencias` en la misma rama y hacer commit. El PR #25 sigue en borrador.
- Siguiente parte de `RF-25`: `aplicar-consecuencia-incumplimiento` (S4, `HU-25.2`). Antes de planificarla hay que decidir la tensión entre `R41` y `R19`.
