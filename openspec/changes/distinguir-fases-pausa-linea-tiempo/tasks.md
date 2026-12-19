# Tasks

## 1. Domain (S6)

- [ ] 1.1 `CatalogoEventosLineaTiempo.Etiqueta` recibe los datos del evento y distingue `fase` en `PAUSA` y `resultado` en `REACTIVACION`. Verificación: pruebas unitarias con las tres fases, los dos resultados y, para ambos tipos, dato ausente, valor desconocido y JSON inválido.
- [ ] 1.2 `PoliticaDetalleEventoLineaTiempo.Construir` pasa los datos del evento a la etiqueta. Verificación: prueba unitaria con las dos audiencias; `fase` y `resultado` no aparecen en `detalle`.

## 2. Api (S6)

- [ ] 2.1 Pruebas de integración de la línea de tiempo con MongoDB real, una por escenario de la spec: pausa aprobada, pausa rechazada, registro sin fase, verificación no favorable y verificación favorable. Verificación: `dotnet test` del proyecto `Ascenso.S6.ComunicacionesReporteria.IntegrationTests` en verde.

## 3. Contratos y documentación

- [ ] 3.1 Documentar `fase` y `resultado` en la fila `DecisionRegistrada` de `contracts/EVENTOS_E_INTERFACES.md` y de `CATALOGO_EVENTOS_INTEGRACION.csv`, y describir `etiqueta` en `contracts/openapi.yaml`. Verificación: el lint de Redocly mantiene los 6 errores que ya hay en `main`.
- [ ] 3.2 Registrar el cambio y el aviso a Daniel en los `INTEGRACION_EQUIPO.md` de S6 y S4 (acuerdo 5 de RF-27). Verificación: las dos tablas apuntan al mismo acuerdo.

## 4. Cierre

- [ ] 4.1 Verificar toda la solución. Verificación: `dotnet build Ascenso.sln --configuration Release` sin advertencias, `dotnet test Ascenso.sln` sin fallos y `openspec validate --all --strict` sin errores.

## Workflow follow-up

- Archivar el cambio en el mismo pull request, antes de fusionarlo.
