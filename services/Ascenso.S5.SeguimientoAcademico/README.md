# S5 · Seguimiento Académico (`Ascenso.S5.SeguimientoAcademico`)

**RF:** RF-24 y RF-25 (dueño de cada RF y HU en `docs/arquitectura/v1.3/04_MATRICES/`). Capacidad de OpenSpec: `seguimiento-academico`.

Recibe cada periodo el rendimiento académico de los becarios, lo controla contra la fecha límite del programa y lo deja disponible, sin edición retroactiva, para evaluar la permanencia.

## Alcance implementado

| RF / HU | Estado | Cambio de OpenSpec |
|---|---|---|
| `RF-24` · `HU-24.1` Entrega del becario con alerta de entrega tardía | Implementado | `registrar-reporte-academico` |
| `RF-24` · `HU-24.2` Registro manual del enlace de universidad | Implementado, salvo el Escenario 2 (pregunta abierta, ver `INTEGRACION_EQUIPO.md`) | `registrar-reporte-academico` |
| `RF-24` · `HU-24.3` Recepción por API de la universidad | Pendiente | `recibir-reportes-academicos-por-api` |
| `RF-25` · Evaluación de permanencia | Pendiente | — |

## Datos técnicos

- **Schema PostgreSQL:** `s5_seguimiento`, con los roles `s5_seguimiento_migrator` (migraciones) y `s5_seguimiento_app` (ejecución), según `deploy/postgres/init-schemas.sql`.
- **Cadena de conexión:** `ConnectionStrings:SeguimientoDb`.
- **Puerto local:** `5105`. YARP enruta `/api/v1/seguimiento/**` y `/api/v1/reportes-academicos/**` a `cluster-s5`.
- **Migraciones:** `dotnet run --project Ascenso.S5.SeguimientoAcademico.Api -- --migrar`, o bien `deploy/migrar-bd.sh` / `deploy/migrar-bd.ps1`.
- **Agregados:** `PlazoReporte` (un plazo por programa y periodo) y `ReporteAcademico` (append-only, con un trigger que impide `UPDATE` y `DELETE`).
- **Llamadas síncronas:** ninguna (lista cerrada del `ADR-02`). Los datos de otros servicios llegan por eventos (Inbox) a tablas de referencia locales `referencia_*`.
- **Eventos publicados:** `ReporteAcademicoRegistrado.v1` y `DecisionRegistrada.v1` (`REPORTE_ACADEMICO`).
- **Eventos consumidos:** `BecaActivada.v1` (S4) y `PeriodoMarcadoActual.v1` (S2).

## Estructura

```
Ascenso.S5.SeguimientoAcademico.Domain/          Agregados, Eventos, Repositorios, Servicios
Ascenso.S5.SeguimientoAcademico.Application/     CasosDeUso, Puertos
Ascenso.S5.SeguimientoAcademico.Infrastructure/  Persistencia, Mensajeria
Ascenso.S5.SeguimientoAcademico.Api/             Controllers, Program.cs
tests/{Unit,Integration,Architecture}
```

Reglas de dependencias en [`../README.md`](../README.md). Integración con el resto del equipo en [`INTEGRACION_EQUIPO.md`](INTEGRACION_EQUIPO.md).
