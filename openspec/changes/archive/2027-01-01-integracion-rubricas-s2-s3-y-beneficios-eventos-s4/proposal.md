## Why

Tras completar el 100 % de los requisitos funcionales en cada microservicio (`40/40 RFs`), quedaban dos brechas críticas de integración de extremo a extremo entre servicios:

1. **`S2` ↔ `S3` (`RF-07`, `HU-07.1` / `HU-07.2`):** `S3` contaba con el puerto `IFuenteRubrica`, pero no existía aún la plantilla de rúbrica por programa en `S2` ni el adaptador HTTP resiliente en `S3` para consultarla al abrir evaluaciones.
2. **`S3` ↔ `S4` y referencias externas en `S4` (`HU-01.2`, `C2`, `C3`, `R39`):** `S3` invocaba `GET /internal/v1/beneficios-persona/{personaId}/vigentes` hacia `S4` con política *fail-closed*, y `S4` aún no exponía ese endpoint interno ni consumía por RabbitMQ/Inbox los eventos `PostulacionSeleccionada.v1` (S3), `UsuarioRegistrado.v1` (S1) y `ConvenioUniversidadActualizado.v1` (S2) para alimentar sus tablas de referencia locales.

## What Changes

- **`Ascenso.S2.CatalogoFondos`:** Se incorpora el value object `RubricaPrograma` en el agregado `Programa`, la política de autorización de gestión de rúbricas (director o coordinador del programa), los casos de uso `GET`/`PUT /api/v1/programas/{programaId}/rubrica` cumpliendo todos los escenarios de `HU-07.1` y la migración incremental EF Core `20270101201000_AgregarRubricaPrograma`.
- **`Ascenso.S3.PostulacionEvaluacion`:** Se implementa el adaptador HTTP resiliente `FuenteRubricaS2Http : IFuenteRubrica` contra `GET /api/v1/programas/{programaId}/rubrica`, conservando el retorno `null` (`503 RUBRICA_NO_DISPONIBLE`) cuando `Integracion:S2:BaseUrl` no está configurado o la rúbrica no existe (`404`).
- **`Ascenso.S4.Becas`:** Se implementa el endpoint interno `GET /internal/v1/beneficios-persona/{personaId}/vigentes` protegido con scope `beneficios.consultar` (aplicando `PoliticaEstadoBeca.CuentaComoActiva` e incluyendo ofertas pendientes) y el consumidor atómico Inbox `ProcesadorReferenciasExternasS4` vinculado al worker RabbitMQ de `S4` para proyectar `PostulacionSeleccionada.v1`, `UsuarioRegistrado.v1` y `ConvenioUniversidadActualizado.v1`.
- **Pruebas de integración:** Se añaden suites de integración en `S2`, `S3` y `S4` cubriendo `HU-07.1` (E1–E8), resiliencia `S3 -> S2`, frontera interna `S3 -> S4` y proyección Inbox en `S4`.

## Capabilities

### Modified Capabilities

- `programas`: Gestión y consulta de la plantilla de rúbrica por programa (`RF-07`, `HU-07.1`, `HU-07.2`).
- `ofertas`: Frontera privada de consulta de beneficios vigentes por persona (`HU-01.2`, `C2`, `S6`) y proyección Inbox automática de referencias externas en `S4`.
