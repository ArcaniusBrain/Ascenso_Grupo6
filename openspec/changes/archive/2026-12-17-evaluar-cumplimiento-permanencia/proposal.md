# Proposal

## Why

La Fundación tiene que decidir, con cada reporte académico recibido, si el becario sigue cumpliendo las condiciones de permanencia de su programa (`RF-25`, *Debe tener*; `HU-25.1`). Este cambio cubre la **evaluación del cumplimiento** en S5: la lista de reportes pendientes de evaluar del coordinador, la evaluación de cada condición como cumplida o no cumplida, y el resultado "Cumple" o "No cumple", que queda registrado con autor y fecha (`RF-35`, `ADR-12`). Cuando el resultado es "No cumple", el caso queda pendiente de consecuencia y se publica `IncumplimientoDetectado.v1`, que **no revoca automáticamente** (`EVENTOS_E_INTERFACES.md`). La evaluación es la misma para las tres vías de llegada del reporte (`HU-24.1`, `HU-24.2`, `HU-24.3`).

`RF-24` ya está en `main` (#19), así que S5 tiene los reportes pero no conoce las condiciones de permanencia que define el programa en S2 (`HU-11.2`). S5 no puede llamar a S2, porque esa llamada no está en la lista cerrada del `ADR-02`. Por eso **S2 publica un evento con las condiciones** cada vez que se configuran, y S5 lo proyecta en una referencia local. Es el mismo patrón que `CompromisoRequerido.v1` (`RF-17`). El equipo decidió esta vía (decisión del usuario del 17-dic-2026).

`RF-25` se divide en tres cambios, cada uno de un solo servicio salvo la publicación mínima en S2 (regla de `config.yaml`):

1. **Este cambio**, `evaluar-cumplimiento-permanencia` (S5): `HU-25.1`, Escenarios 3, 4, 5, 6, 8, 10 y 11.
2. `definir-politica-consecuencias` (S2, a acordar con Jesús según DDD §2.2): `HU-25.1`, Escenarios 1, 2, 7 y 9.
3. `aplicar-consecuencia-incumplimiento` (S4): `HU-25.2` completa. Allí se resuelven `R41` (consecuencias en orden) y `R19` (revocación directa por incumplimiento grave).

## What Changes

- **Agregado `EvaluacionCumplimiento` en S5** (DDD §12): una evaluación por reporte académico. Guarda los resultados por condición (`ResultadoCondicion`) y el resultado global `CUMPLE` o `NO_CUMPLE`, junto con el evaluador y la fecha. Exige que se marque cada condición de permanencia del programa (`HU-25.1` FA-3, con mensaje literal). Si alguna no se cumple, registra `IncumplimientoDetectado` y la evaluación queda pendiente de aplicar consecuencia. Lleva versión explícita (`ADR-16`, `ADR-25`).
- **Condiciones de permanencia en S5**: referencia local `referencia_condiciones_programa`, alimentada por el consumidor Inbox de `CondicionesPermanenciaConfiguradas.v1`. La lista de condiciones a evaluar se deriva del promedio mínimo, de las horas de servicio (si se exigen) y de los reportes exigidos del programa.
- **Lista de pendientes de evaluación del coordinador** (`HU-25.1` paso 4, Escenarios 6 y 11): reportes de sus programas asignados que todavía no tienen evaluación, de cualquier origen. Si no hay, se muestra el mensaje literal "No hay reportes académicos pendientes de evaluar.".
- **Detalle para evaluar** (`HU-25.1` paso 5): el reporte junto a las condiciones de permanencia vigentes del programa. Solo lo ve el coordinador del programa (`HU-25.1` E10, RNF de confidencialidad).
- **Concurrencia** (`HU-25.1` FA-5, E8, Anexo A): un índice único por reporte y la versión del agregado garantizan una sola evaluación válida. El segundo intento se rechaza.
- **Trazabilidad y eventos**: cada evaluación deja un `RegistroDecision` `CUMPLIMIENTO_EVALUADO` (ya existe en el Shared Kernel) y publica `DecisionRegistrada.v1`. Con "No cumple" publica además `IncumplimientoDetectado.v1` (ya existe en `Ascenso.Contracts`; es su primera publicación). Todo va en la misma transacción mediante Outbox (`ADR-12`, `ADR-13`, D-6).
- **Publicación en S2**: `ConfigurarCondicionesProgramaHandler` (`HU-11.2`) escribe `CondicionesPermanenciaConfiguradas.v1` en el Outbox, en la misma transacción que el `Programa`. No cambia ninguna regla de S2.
- **API pública** de S5 bajo `/api/v1/seguimiento/...` y `/api/v1/reportes-academicos/...`, prefijos que YARP ya enruta a `cluster-s5`. Se documenta en `contracts/openapi.yaml`.

## Capabilities

### New Capabilities

<!-- Ninguna. -->

### Modified Capabilities

- `seguimiento-academico`: se agregan los requisitos de evaluación del cumplimiento de las condiciones de permanencia (`RF-25`, `HU-25.1`): pendientes de evaluación por coordinador, evaluación completa por condición, resultado "Cumple" o "No cumple" con consecuencia pendiente, una sola evaluación por reporte, igualdad entre las tres vías de entrada y alcance por programa. La política de consecuencias (`programas`) y la aplicación de la consecuencia (`becas`) llegan en los cambios siguientes.

## Impact

- **S5 (`services/Ascenso.S5.SeguimientoAcademico/`)**: agregado `EvaluacionCumplimiento` con su repositorio, value object de condiciones, referencia local de condiciones, proyección del evento nuevo, handlers, controlador, migración EF Core `AgregarEvaluacionCumplimiento` y pruebas unitarias, de integración y de arquitectura.
- **S2 (`services/Ascenso.S2.CatalogoFondos/`)**: solo la publicación de `CondicionesPermanenciaConfiguradas.v1` en el Outbox de `ConfigurarCondicionesProgramaHandler`, con su prueba de integración. No hay migración ni cambio de dominio. **S2 es de Jesús**: hay que avisarle y anotarlo en `INTEGRACION_EQUIPO.md`.
- **`Ascenso.Contracts`**: **se agrega** el record `CondicionesPermanenciaConfiguradasV1`. Es aditivo, pero **exige acuerdo del equipo** según las reglas del proyecto. `IncumplimientoDetectadoV1` no cambia.
- **DDD (`docs/dominio/DDD_v3.3.md`)**: se agrega la relación Fondos → Seguimiento al Context Map y la entrada DDD-16. Es aditivo y no cambia agregados ni invariantes.
- **`Ascenso.SharedKernel`**: **no se modifica**. Ya existen `RaizDeAgregado<TId>` con `Version`, `RegistroDecision`, `TipoDecision.CUMPLIMIENTO_EVALUADO`, `CodigoPeriodo`, `Promedio` e `IRelojNegocio`.
- **S4 y S6**: sin cambios de código. `IncumplimientoDetectado.v1` empieza a publicarse. S4 lo consumirá en `aplicar-consecuencia-incumplimiento` y S6 (alerta y panel `HU-40.1`) queda como pendiente de integración.
- **Contratos y catálogos**: `contracts/openapi.yaml` (rutas nuevas de S5), `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv` (evento nuevo, y S5 como productor real de `IncumplimientoDetectado.v1`).
- **Gateway**: sin cambios de rutas. No hay rutas internas nuevas ni llamadas síncronas (lista cerrada del `ADR-02`).
- **Frontend**: fuera de alcance, igual que en `RF-24`. Las vistas de evaluación del coordinador quedan para un cambio de `frontend/`.
