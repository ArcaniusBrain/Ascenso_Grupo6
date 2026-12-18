# Design

## Context

La motivación y el reparto de `RF-25` en tres cambios están en `proposal.md`. Este diseño parte del estado actual de `main` (`c65bc80`):

- **S5** (`RF-24`, archivado como `2026-12-05-registrar-reporte-academico`) ya tiene `ReporteAcademico` (append-only, origen `BECARIO`, `ENLACE_UNIVERSIDAD` o `API_UNIVERSIDAD`), `PlazoReporte` y estas referencias locales: `referencia_becas` con `programa_id`, alimentada por `BecaActivada.v1`, y periodos, universidades y personas. También tiene la unidad de trabajo `IUnidadTrabajoSeguimiento.ConfirmarDecisionAsync` (agregado + `RegistroDecision` + Outbox en una transacción), `PoliticaAutorizacionSeguimiento` con `ActorActual.ProgramasAsignados`, y el consumidor `ConsumidorReferenciasRabbitMqWorker`/`ProyectorReferenciasSeguimiento` con Inbox.
- **HU-24.3** (recepción por API) todavía no está implementada. El dominio ya admite el origen `API_UNIVERSIDAD`, así que la evaluación no depende de ella.
- **S2** guarda en `Programa` el value object `CondicionesPermanencia` (`HU-11.2`): `PromedioMinimo`, `ExigeHorasServicio`, `HorasServicio?`, reportes exigidos, `DuracionMaxPausaMeses` y `DescripcionRenovacion`. `ConfigurarCondicionesProgramaHandler` guarda sin publicar ningún evento. `ConfigurarCompromisoProgramaHandler` ya publica `CompromisoRequerido.v1` con `IEscritorOutboxCatalogo`, y ese es el patrón que se replica.
- **`Ascenso.Contracts`** ya define `IncumplimientoDetectadoV1(EvaluacionCumplimientoId, ReporteId, BecaId, CodigoPeriodo, CondicionesIncumplidas)`, que nadie publica todavía. El **Shared Kernel** ya tiene `TipoDecision.CUMPLIMIENTO_EVALUADO`.
- **Restricciones:** S5 no puede llamar a S2 ni a S4, porque no está en la lista cerrada del `ADR-02`. Una transacción modifica un solo agregado (`ADR-12`, D-6). La raíz lleva versión explícita (`ADR-16`, `ADR-25`, DDD-07). El tiempo se toma de `IRelojNegocio`.

## Goals / Non-Goals

**Goals:**
- Modelar `EvaluacionCumplimiento` como agregado de S5 con las reglas en el dominio: todas las condiciones marcadas, resultado derivado y una sola evaluación por reporte.
- Que S5 conozca las condiciones de permanencia vigentes de cada programa sin llamadas síncronas.
- Dejar el incumplimiento listo para que S4 aplique la consecuencia en el cambio siguiente, con `IncumplimientoDetectado.v1` ya publicado.

**Non-Goals:**
- La política de consecuencias del programa (`HU-25.1` E1, E2, E7 y E9) es el cambio `definir-politica-consecuencias` (S2).
- Aplicar la consecuencia, el siguiente paso y la vista del becario (`HU-25.2`) son el cambio `aplicar-consecuencia-incumplimiento` (S4). Este cambio **no** agrega `consecuencia` ni `siguientePaso` a `EvaluacionCumplimiento`.
- Evaluación automática del promedio: la HU indica que el coordinador marca cada condición. El sistema muestra el promedio del reporte, pero no decide.
- Recepción por API (`HU-24.3`), consumo de `IncumplimientoDetectado.v1` en S4 y S6, y las vistas en `frontend/`.

## Decisions

### 1. Agregado `EvaluacionCumplimiento` (DDD §12, `HU-25.1`)

`Domain/Agregados/EvaluacionCumplimiento.cs`, que hereda de `RaizDeAgregado<Guid>` (trae `Version`).

| Miembro | Tipo | Nota |
|---|---|---|
| `ReporteId`, `BecaId`, `ProgramaId` | `Guid` | Solo IDs. `ProgramaId` se copia de la referencia de la beca para filtrar por coordinador sin otro *join* |
| `Periodo` | `CodigoPeriodo` | Periodo del reporte |
| `Resultados` | `IReadOnlyList<ResultadoCondicion>` | VO `(Condicion: string, Cumple: bool)`, una por condición, en el orden del programa |
| `Resultado` | `ResultadoGlobal` (`CUMPLE`, `NO_CUMPLE`) | Derivado: `NO_CUMPLE` si alguna condición tiene `Cumple = false` |
| `EvaluadorId`, `EvaluadoUtc` | `Guid`, `DateTimeOffset` | Autor y fecha (`RF-35`) |

**Fábrica** `EvaluacionCumplimiento.Evaluar(id, reporte, programaId, condiciones, marcas, evaluadorId, ahoraUtc)`:
- `condiciones` es el VO `CondicionesPermanenciaPrograma` (decisión 2) y `marcas` es un diccionario `condición → cumple?`.
- Si alguna condición del programa no tiene marca, o tiene marca nula, lanza `ExcepcionDeDominio` con el literal **"Indica si se cumple cada condición de permanencia."** (`CONDICION_SIN_MARCAR`, `HU-25.1` FA-3).
- Si hay una marca para una condición que el programa no tiene, la rechaza con un mensaje técnico, "Las condiciones de permanencia del programa cambiaron. Vuelve a abrir el reporte." (`CONDICIONES_DESACTUALIZADAS`). Esto cubre el caso en que S2 cambió las condiciones entre la lectura y el guardado.
- Si el programa no tiene condiciones, la rechaza (decisión 6).
- Con resultado `NO_CUMPLE` registra el evento de dominio `IncumplimientoDetectado(EvaluacionId, ReporteId, BecaId, Periodo, CondicionesIncumplidas, Fecha)`.

La evaluación guarda **una copia de las etiquetas evaluadas**, no una referencia a las condiciones del programa. Así un cambio posterior en `HU-11.2` no reescribe lo que se evaluó (RNF de trazabilidad).

El agregado no expone métodos de modificación en este cambio. `HU-25.2` agregará el registro de la consecuencia según su propio diseño.

*Alternativa descartada:* poner la evaluación como entidad dentro de `ReporteAcademico`. El DDD la separa en su propio agregado ("una por reporte"), y `ReporteAcademico` es append-only con un *trigger* de inmutabilidad.

### 2. Value object `CondicionesPermanenciaPrograma` y etiquetas de condición

En `Domain/Agregados`, construido a partir de la referencia local (decisión 3). `Enumerar()` devuelve la lista ordenada de etiquetas que el coordinador debe marcar:

1. `"Promedio mínimo {PromedioMinimo}"`, siempre. El número usa coma decimal y no muestra ceros sobrantes: `14` → "Promedio mínimo 14", `14.5` → "Promedio mínimo 14,5". Es el formato del ejemplo de la HU.
2. `"Horas de servicio {HorasServicio}"`, solo si `ExigeHorasServicio`.
3. Cada texto de `ReportesExigidos`, tal como lo escribió el coordinador en `HU-11.2` (por ejemplo, "Entrega del reporte académico", `HU-25.2` E1).

Las HU solo fijan dos de estas etiquetas ("Promedio mínimo 14" y "Entrega del reporte académico"). El formato de la etiqueta de horas es una decisión técnica. La etiqueta funciona también como clave de la marca, porque es única dentro del programa: S2 ya elimina los reportes duplicados.

*Alternativa descartada:* claves técnicas (`PROMEDIO_MINIMO`, `HORAS_SERVICIO`, `REPORTE:n`). Agregan una traducción sin beneficio, porque la etiqueta ya es estable mientras S2 no cambie las condiciones, y ese caso lo cubre `CONDICIONES_DESACTUALIZADAS`.

### 3. Condiciones en S5: evento `CondicionesPermanenciaConfiguradas.v1` (decisión del usuario)

**Contrato nuevo** en `Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs`:

```csharp
public sealed record CondicionesPermanenciaConfiguradasV1(
    Guid ProgramaId,
    decimal PromedioMinimo,
    bool ExigeHorasServicio,
    int? HorasServicio,
    IReadOnlyList<string> ReportesExigidos,
    int DuracionMaxPausaMeses,
    string DescripcionRenovacion,
    DateTimeOffset ActualizadoEnUtc);
```

Es una **foto completa** del VO, que "se reemplaza completo" (DDD §6.3). Incluye la pausa y la renovación aunque S5 no las use, para que S4 pueda consumirlas en `RF-27` y `RF-26` sin una v2.

**Productor S2:** `ConfigurarCondicionesProgramaHandler` recibe `IEscritorOutboxCatalogo` e `IRelojNegocio`, igual que el handler de compromiso, y registra el evento antes de `GuardarCambiosAsync`. Así sale en la misma transacción que el `Programa`. No hay cambio de dominio ni migración en S2.

**Consumidor S5:** se agrega `CondicionesPermanenciaConfiguradas.v1` a `RoutingKeys` del worker y un `case` en `ProyectorReferenciasSeguimiento`. Hace upsert por `programa_id` en la tabla nueva `referencia_condiciones_programa` (`programa_id` PK, `promedio_minimo`, `exige_horas_servicio`, `horas_servicio?`, `reportes_exigidos` como `text[]` o separado por `||`, `actualizado_en_utc`). **Descarta un evento cuyo `ActualizadoEnUtc` sea anterior al ya guardado**, porque los eventos pueden llegar desordenados (garantía 4 de `EVENTOS_E_INTERFACES.md`). El Inbox y el upsert van en la misma transacción.

El puerto nuevo en `Application` es `IConsultaCondicionesPrograma.ObtenerAsync(programaId)`, que devuelve el DTO o `null`.

**DDD.** El DDD v3.3 ya pedía las condiciones en `EvaluacionCumplimiento.Evaluar(condiciones, reporte)`, pero el Context Map no indicaba cómo llegan a Seguimiento. Este cambio agrega en `docs/dominio/DDD_v3.3.md` la relación **Fondos → Seguimiento** (*Customer / Supplier*) y la entrada **DDD-16** en el registro de cambios de la v3.3. No cambia agregados, invariantes ni eventos de dominio.

*Alternativas descartadas* (consultadas con el usuario): (a) que `BecaActivada.v1` lleve la copia de la oferta. Se descarta porque solo trae las condiciones que se informaron en la oferta, no las vigentes del programa, y toca S4. (b) Usar una referencia sembrada. Se descarta porque no funciona de punta a punta.

### 4. Lista de pendientes y detalle (`HU-25.1` pasos 4–5, E6, E10, E11)

- **Pendientes:** `IConsultaEvaluacionesSeguimiento.ListarPendientesAsync(programaIds, codigoPeriodo?)` en `Infrastructure`. Une `reportes_academicos` con `referencia_becas` (`programa_id IN programasAsignados`) y hace un *anti join* con `evaluaciones_cumplimiento` por `reporte_id`. **No filtra por origen** (E11). Devuelve reporte, beca, nombre del becario (`referencia_personas`), periodo, origen, tardío y fecha de entrega. Si el resultado está vacío, la respuesta trae `mensaje = "No hay reportes académicos pendientes de evaluar."` (literal de E6).
- **Detalle para evaluar:** devuelve los datos del reporte (promedio, materias, matrícula con el texto original y la clasificación), las condiciones vigentes del programa (`Enumerar()`) y, si existe, la evaluación ya registrada.
- El filtro por programa se aplica **en SQL** (Anexo A `HU-25.1`, técnica de autorización).

### 5. Autorización (`HU-25.1` E10, FA-4, `RF-37`)

Se reutiliza `PoliticaAutorizacionSeguimiento.ExigirCoordinadorDePrograma`:

| Operación | Regla | Respuesta si no aplica |
|---|---|---|
| Pendientes con `programaId` | El programa debe estar en `ProgramasAsignados` | `403` `PROGRAMA_NO_ASIGNADO` |
| Pendientes sin `programaId` | Solo devuelve los programas asignados | Lista vacía con mensaje si no tiene ninguno |
| Detalle o registro de evaluación | El programa de la beca del reporte debe estar asignado | `404`: el reporte se trata como inexistente, igual que una beca ajena en `RF-24` |

Becario y enlace no acceden a las evaluaciones en este cambio. Lo que ve el becario es `HU-25.2`.

### 6. Programa sin condiciones conocidas (decisión provisional)

Si `referencia_condiciones_programa` no tiene el programa, el detalle muestra las condiciones vacías y el registro responde `422` con **"Este programa no tiene condiciones de permanencia definidas."**. Se reutiliza el literal de `HU-25.1` FA-2, que la HU fija para la pantalla de política. Usarlo en la evaluación es una extensión provisional (pregunta abierta 4). El reporte sigue en pendientes.

### 7. Concurrencia (`HU-25.1` FA-5, E8, Anexo A)

- Índice **único** `ux_evaluaciones_cumplimiento_reporte` sobre `reporte_id`.
- El handler consulta antes `IEvaluacionCumplimientoRepository.ExisteParaReporteAsync` (DDD §19) y responde `409` "El reporte académico ya fue evaluado." (`EVALUACION_YA_REGISTRADA`, mensaje técnico, porque la HU no lo fija).
- La carrera entre la comprobación y la escritura la resuelve el índice: la violación de `UNIQUE` se traduce en `ExcepcionEvaluacionDuplicada`, que da el mismo `409`. Es el mismo mecanismo que ya usa `ExcepcionPlazoDuplicado` en S5, y que pide el Anexo A ("el mismo mecanismo transaccional").
- `Version` queda en la raíz para las modificaciones de `HU-25.2`.

### 8. Transacción, trazabilidad y eventos (`ADR-12`, `ADR-13`, D-6)

El handler `RegistrarEvaluacionCumplimientoHandler` es delgado:
1. Carga el reporte y la referencia de la beca, y autoriza.
2. Comprueba `ExisteParaReporte`.
3. Lee las condiciones del programa.
4. Llama a `EvaluacionCumplimiento.Evaluar`.
5. Llama a `AgregarAsync` y después a `ConfirmarDecisionAsync` con:
   - `RegistroDecision` `CUMPLIMIENTO_EVALUADO`: sujeto `BECA`, actor usuario, `programaId`, `propietarioUsuarioId` y `datosJson` `{evaluacionId, reporteId, codigoPeriodo, resultado, condicionesIncumplidas}`. No lleva promedio ni datos personales.
   - `DecisionRegistrada.v1`, que agrega la propia unidad de trabajo.
   - `IncumplimientoDetectado.v1`, solo con `NO_CUMPLE`.

| Evento | Productor | Consumidores | Versión | Cambio |
|---|---|---|---|---|
| `CondicionesPermanenciaConfiguradas.v1` | S2 | **S5 (nuevo)**; S4 en `RF-26`/`RF-27` | 1 | **Nuevo** |
| `IncumplimientoDetectado.v1` | S5 | S4 (`aplicar-consecuencia-incumplimiento`), S6 | 1 | Sin cambio de esquema. Se publica por primera vez |
| `DecisionRegistrada.v1` | S5 | S6 | 1 | Sin cambio. Nuevo tipo `CUMPLIMIENTO_EVALUADO` en la línea de tiempo (`HU-28.1`) |

Se actualizan `contracts/EVENTOS_E_INTERFACES.md` (fila del evento nuevo y consumidor S5) y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`.

### 9. Persistencia (migración `AgregarEvaluacionCumplimiento` en `s5_seguimiento`)

- `evaluaciones_cumplimiento`: `id`, `reporte_id` (único), `beca_id`, `programa_id`, `codigo_periodo`, `resultado`, `evaluador_id`, `evaluado_utc`, `version`. Índice `(programa_id, resultado)` para la lista de pendientes de consecuencia del cambio siguiente.
- `resultados_condicion` (*owned*, `OwnsMany`): `evaluacion_id`, `orden`, `condicion`, `cumple`.
- `referencia_condiciones_programa` (decisión 3).
- No lleva *trigger* de inmutabilidad, a diferencia de `reportes_academicos`, porque `HU-25.2` tendrá que escribir la consecuencia sobre este agregado o fuera de él. La inmutabilidad del hecho evaluado la garantiza el `RegistroDecision` append-only, y el agregado no expone métodos que cambien los resultados.

### 10. API pública (`contracts/openapi.yaml`, tag S5)

| Ruta | Actor | Respuestas |
|---|---|---|
| `GET /api/v1/seguimiento/evaluaciones-cumplimiento/pendientes?programaId&codigoPeriodo` | Coordinador | 200 `{items, mensaje?}`, 403 |
| `GET /api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento` | Coordinador del programa | 200 `{reporte, condiciones, evaluacion?}`, 404 |
| `POST /api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento` `{resultados: [{condicion, cumple}]}` | Coordinador del programa | 201 `{evaluacionId, resultado, condicionesIncumplidas}`, 404, 409 ya evaluado, 422 condición sin marcar, condiciones desactualizadas o programa sin condiciones |

YARP ya enruta los dos prefijos a `cluster-s5`. No hay `PUT`, `PATCH` ni `DELETE`.

## Risks / Trade-offs

- **[Contrato nuevo en `Ascenso.Contracts` y cambio en S2 (de Jesús)]** → El cambio es aditivo y solo afecta a la publicación. Se avisa al equipo y se anota en `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md` (si no existe, se crea) y en el de S5. Hay una prueba de integración en S2 que verifica el Outbox, como la de `CompromisoRequerido.v1`.
- **[Programas configurados antes de este cambio no publicaron el evento]** → S5 los trata como "sin condiciones" (decisión 6) hasta que el coordinador vuelva a guardar las condiciones en `HU-11.2`. En desarrollo, `SembradorReferenciasDesarrollo` siembra condiciones para los programas de ejemplo. Una republicación masiva queda fuera de alcance.
- **[Condiciones del programa frente a condiciones informadas en la oferta]** → Se evalúa contra las **vigentes del programa**, porque la HU dice "las condiciones de permanencia del programa" en el paso 5. Si el programa las cambió después de la oferta, pueden diferir de la copia en `Oferta`. Queda en la pregunta abierta 3.
- **[Etiquetas como clave]** → Si S2 cambia un texto de reporte exigido mientras un coordinador evalúa, el guardado responde `422` `CONDICIONES_DESACTUALIZADAS` y el coordinador vuelve a abrir el reporte. No se registra una evaluación con condiciones mezcladas.
- **[`IncumplimientoDetectado.v1` sin consumidor todavía]** → Queda en el Outbox, se publica y RabbitMQ lo descarta si no hay cola enlazada. S4 creará su cola en el cambio siguiente. Los casos anteriores a esa cola se recuperan con la lista de evaluaciones "No cumple" sin consecuencia que expondrá ese cambio (pregunta abierta 1).

## Migration Plan

1. Desplegar `Ascenso.Contracts` con el record nuevo. Los consumidores actuales lo ignoran.
2. Desplegar S2. El evento empieza a salir en cada `PUT /api/v1/programas/{id}/condiciones`.
3. Aplicar la migración de S5 `AgregarEvaluacionCumplimiento` (`deploy/migrar-bd.*`). Es aditiva: tres tablas nuevas.
4. Desplegar S5, que enlaza la routing key nueva a su cola existente.
5. **Rollback:** apagar el código de S5 y conservar las tablas, que son aditivas y nadie más las lee. En S2, revertir la línea del Outbox. Los mensajes ya emitidos quedan sin consumidor y no tienen efecto.

## Open Questions

Ninguna cambia las specs ni las tareas de este cambio. Se registran según la regla de no invención:

1. **Para `aplicar-consecuencia-incumplimiento` (S4).** ¿S4 lleva su propia lista de casos "No cumple" pendientes de consecuencia, a partir de `IncumplimientoDetectado.v1`, o S5 la expone y registra la consecuencia en `EvaluacionCumplimiento.RegistrarConsecuencia` (DDD §12)? `openapi.yaml` ya pone `AplicarConsecuencia` en `POST /api/v1/becas/{becaId}/consecuencias`, con `evaluacionCumplimientoId`. Se decide en ese cambio.
2. **Para `aplicar-consecuencia-incumplimiento`.** Hay tensión entre `R41` ("en ese orden", DDD: consecuencias progresivas) y `R19`/`HU-25.2` E11 (revocación directa desde *Activa* por incumplimiento grave). No afecta a la evaluación.
3. **Nueva, para el cliente.** Si el programa cambió sus condiciones de permanencia después de emitir la oferta, ¿se evalúa con las condiciones vigentes del programa o con las informadas en la oferta del becario? Provisional: las vigentes del programa.
4. **Nueva, para el cliente.** ¿Qué debe ver el coordinador si intenta evaluar un reporte de un programa sin condiciones de permanencia? Provisional: decisión 6.
5. **Anexo B `HU-25.1` #1, #2 y #3** (modificar la política con evaluaciones en curso, consecuencias retiradas y estructura de la política). Pertenecen a `definir-politica-consecuencias` y a `HU-25.2`, y no afectan a la evaluación.
6. **Anexo B `HU-24.1` #1 / decisión 9 de `RF-24`.** Si una beca tiene dos reportes del mismo periodo, cada uno recibe su propia evaluación ("una por reporte", DDD §12). Si el cliente decide que solo uno es válido, cambia la lista de pendientes, no el agregado.
7. **Equipo (Daniel, S6).** Consumir `IncumplimientoDetectado.v1` para la alerta y el panel de becarios en riesgo (`HU-40.1`).
