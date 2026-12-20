# S5 · Seguimiento Académico (`Ascenso.S5.SeguimientoAcademico`)

**RF:** RF-24 y RF-25 (dueño de cada RF y HU en `docs/arquitectura/v1.3/04_MATRICES/`). Capacidad de OpenSpec: `seguimiento-academico`.

Recibe cada periodo el rendimiento académico de los becarios, lo controla contra la fecha límite del programa y lo deja disponible, sin edición retroactiva, para evaluar la permanencia.

## Alcance implementado

| RF / HU | Estado | Cambio de OpenSpec |
|---|---|---|
| `RF-24` · `HU-24.1` Entrega del becario con alerta de entrega tardía | Implementado | `registrar-reporte-academico` |
| `RF-24` · `HU-24.2` Registro manual del enlace de universidad | Implementado, salvo el Escenario 2 (pregunta abierta, ver `INTEGRACION_EQUIPO.md`) | `registrar-reporte-academico` |
| `RF-24` · `HU-24.3` Recepción por API de la universidad | Implementado | `recibir-reportes-academicos-por-api` |
| `RF-25` · `HU-25.1` Evaluación del cumplimiento de las condiciones de permanencia | Implementado (E3, E4, E5, E6, E8, E10, E11) | `evaluar-cumplimiento-permanencia` |
| `RF-25` · `HU-25.1` Política de consecuencias del programa (E1, E2, E7, E9) | Pendiente (S2) | `definir-politica-consecuencias` |
| `RF-25` · `HU-25.2` Aplicar la consecuencia por incumplimiento | Pendiente (S4) | `aplicar-consecuencia-incumplimiento` |

## Datos técnicos

- **Schema PostgreSQL:** `s5_seguimiento`, con los roles `s5_seguimiento_migrator` (migraciones) y `s5_seguimiento_app` (ejecución), según `deploy/postgres/init-schemas.sql`.
- **Cadena de conexión:** `ConnectionStrings:SeguimientoDb`.
- **Credencial de las universidades (`HU-24.3`):** `Auth:Authority` (realm de Keycloak), `Auth:Audience` (`ascenso-api`) y `Auth:RequireHttpsMetadata` (`false` solo en desarrollo). Sin `Auth:Authority`, las rutas del lote responden `401`.
- **Envíos por API:** `LotesReportes:MaximoFilas` (1000 por defecto) y `ClasificacionMatricula:Universidades:{universidadId}:{texto}` = `INSCRITO`, `RETIRADO`, `CONGELADO` o `EGRESADO` para los sinónimos propios de una universidad (`ADR-29`).
- **Puerto local:** `5105`. YARP enruta `/api/v1/seguimiento/**` `/api/v1/reportes-academicos/**` y `/api/v1/universidades/{id}/reportes-academicos/**` a `cluster-s5`.
- **Migraciones:** `dotnet run --project Ascenso.S5.SeguimientoAcademico.Api -- --migrar`, o bien `deploy/migrar-bd.sh` / `deploy/migrar-bd.ps1`.
- **Agregados:** `PlazoReporte` (un plazo por programa y periodo), `ReporteAcademico` (append-only, con un trigger que impide `UPDATE` y `DELETE`) y `EvaluacionCumplimiento` (una por reporte, con índice único `ux_evaluaciones_cumplimiento_reporte`).
- **Llamadas síncronas:** ninguna (lista cerrada del `ADR-02`). Los datos de otros servicios llegan por eventos (Inbox) a tablas de referencia locales `referencia_*`.
- **Eventos publicados:** `ReporteAcademicoRegistrado.v1`, `IncumplimientoDetectado.v1` (evaluación "No cumple") y `DecisionRegistrada.v1` (`REPORTE_ACADEMICO`, `CUMPLIMIENTO_EVALUADO`). `LoteAcademicoRecibido.v1` es interno (cola `s5.lotes-academicos`).
- **Eventos consumidos:** `BecaActivada.v1` (S4), `PeriodoAbierto.v1`, `PeriodoMarcadoActual.v1`, `ConvenioUniversidadActualizado.v1` (S2) y `CondicionesPermanenciaConfiguradas.v1` (S2).

## Estructura

```
Ascenso.S5.SeguimientoAcademico.Domain/          Agregados, Eventos, Repositorios, Servicios
Ascenso.S5.SeguimientoAcademico.Application/     CasosDeUso, Puertos
Ascenso.S5.SeguimientoAcademico.Infrastructure/  Persistencia, Mensajeria
Ascenso.S5.SeguimientoAcademico.Api/             Controllers, Program.cs
tests/{Unit,Integration,Architecture}
```

Reglas de dependencias en [`../README.md`](../README.md). Integración con el resto del equipo en [`INTEGRACION_EQUIPO.md`](INTEGRACION_EQUIPO.md).
