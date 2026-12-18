# Tasks

> Depende de `definir-politica-consecuencias` (cambio 2): aplicar ese cambio antes que este, porque este consume `PoliticaConsecuenciasConfigurada.v1`.

## 1. Contrato `ConsecuenciaPermanenciaAplicadaV1` (design §6)

- [x] 1.1 Agregar `ConsecuenciaPermanenciaAplicadaV1(EvaluacionCumplimientoId, BecaId, CodigoPeriodo, CondicionesIncumplidas, Consecuencia, SiguientePaso, AplicadaUtc)` en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`, sin la justificación interna. Verificación: prueba de serialización en `ContractsTests.cs`, y `ContratosDeIntegracion_NoExponenEntidadesDeDominioNiDatosProhibidos` sigue en verde.

## 2. Domain S4 (design §2, §3)

- [x] 2.1 Implementar la enumeración `Consecuencia`, la entidad interna `ConsecuenciaPermanencia` y el registro de entrada `CasoIncumplimiento` (`EvaluacionCumplimientoId`, `BecaId`, `CodigoPeriodo`, `CondicionesIncumplidas`). Verificación: `dotnet build` y las pruebas de 2.2.
- [x] 2.2 Implementar `Beca.AplicarConsecuenciaPermanencia`: validaciones en orden (caso de la beca, siguiente paso, contemplada por la política vigente, sin consecuencia previa) y aplicación por tipo (llamado de atención sin cambio de estado; suspensión con `Suspender`; revocación con `Revocar` como incumplimiento grave), con una sola subida de `Version`. Verificación: pruebas en `tests/Unit/ConsecuenciaPermanenciaBecaTests.cs` que nombran `HU-25.2` E1 (sigue *Activa*), E2 (*Suspendida* con motivo y fecha de revisión 15/03/2027), E3 ("Indica el siguiente paso para el becario."), E8 (no contemplada → rechazo), E10 (*Revocada* → la suspensión no se aplica y el estado se conserva), E11 (*Activa* → *Revocada* directa), la consecuencia duplicada para la misma evaluación y el llamado de atención sobre una beca en estado final. Las pruebas de `HU-21.x` y `HU-22.x` siguen en verde.

## 3. Application S4 (design §4, §5, §6)

- [x] 3.1 Definir los puertos `IConsultaPoliticasConsecuencias` (contempladas vigentes por programa) e `IConsultaCasosIncumplimiento` (caso por evaluación y pendientes por programas, sin consecuencia), con sus dobles en memoria. Verificación: `dotnet build` y su uso en 3.2–3.4.
- [x] 3.2 Implementar `ListarCasosPendientesConsecuenciaQuery` y `ConsultarOpcionesConsecuenciaQuery`, que devuelve las consecuencias de la política vigente que el estado de la beca admite. Verificación: pruebas con dobles que nombran `HU-25.2` E8 (política sin "Revocación" → no aparece en las opciones), un coordinador de otro programa (rechazo) y un programa sin política (opciones vacías).
- [x] 3.3 Implementar `ValidarConsecuenciaQuery`, la validación previa sin código. Verificación: pruebas que comprueban que no se llama a `IValidadorOtp` y que rechazan una consecuencia no contemplada o sin siguiente paso.
- [x] 3.4 Implementar `AplicarConsecuenciaHandler`: idempotencia por `operationId`, dominio antes que el código, código solo para `REVOCACION` con `TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA`, `RegistroDecision` `CONSECUENCIA_APLICADA`, `BecaSuspendida.v1` o `BecaRevocada.v1` según el caso, `ConsecuenciaPermanenciaAplicada.v1` y `REVOCACION_NO_CONFIRMADA` si la confirmación falla después de consumir el código. Verificación: pruebas con dobles que nombran `HU-25.2` E1 (sin evento de estado y con `ConsecuenciaPermanenciaAplicada.v1`), E2 (`BecaSuspendida.v1` con `AccionRequerida` = siguiente paso), E7 (código incorrecto → "El código no es válido. Solicita uno nuevo." y beca sin cambios), E11 (`BecaRevocada.v1`), E12 (código vencido → beca sin cambios), el tipo de operación del código y el reintento con el mismo `operationId`.

## 4. Infrastructure S4 (design §2, §4)

- [x] 4.1 Mapear `ConsecuenciaPermanencia` (tabla hija de `becas`, índice único `(beca_id, evaluacion_cumplimiento_id)`) y las proyecciones `referencia_politicas_consecuencias` y `casos_incumplimiento`, y generar la migración `AgregarConsecuenciasPermanencia` (`DesignTimeMigrations=true dotnet ef migrations add`). Verificación: `bash deploy/migrar-bd.sh` aplica la migración en PostgreSQL local, `psql` muestra las tablas y el índice, y una prueba de integración guarda y relee una beca con su consecuencia.
- [x] 4.2 Implementar los adaptadores de consulta (pendientes con *anti join* contra `consecuencias_permanencia` y filtro por programa en SQL) y agregar `IncumplimientoDetectado.v1` y `PoliticaConsecuenciasConfigurada.v1` al consumidor de S4, con Inbox, upsert de la política y descarte de fotos más viejas. Verificación: pruebas de integración que procesan cada evento, el duplicado (`DUPLICADO_OMITIDO`), una política más vieja (se ignora) y la lista de pendientes antes y después de aplicar una consecuencia.

## 5. Api S4 (design §5)

- [x] 5.1 Agregar los endpoints `GET /api/v1/becas/consecuencias/pendientes`, `GET /api/v1/becas/{becaId}/consecuencias/opciones`, `POST /api/v1/becas/{becaId}/consecuencias/validar` y `POST /api/v1/becas/{becaId}/consecuencias`, con el mapeo de errores. Verificación: pruebas en `tests/Integration/ConsecuenciasPermanenciaApiTests.cs` (validador de código simulado) que nombran `HU-25.2` E1, E2, E3, E7, E8, E10, E11 y E12.

## 6. S5: registrar la consecuencia y vista del becario (design §7)

- [ ] 6.1 Domain S5: `EvaluacionCumplimiento.RegistrarConsecuencia(tipo, siguientePaso, aplicadaUtc)` (solo con `NO_CUMPLE`, idempotente si llega repetido, incrementa `Version`). Verificación: pruebas en `EvaluacionCumplimientoTests.cs` para el registro, el duplicado (sin cambios) y el rechazo sobre `CUMPLE`.
- [ ] 6.2 Infrastructure S5: columnas nuevas y migración `AgregarConsecuenciaEvaluacion`, y `ConsecuenciaPermanenciaAplicada.v1` en `ProyectorReferenciasSeguimiento` y `RoutingKeys`. Verificación: `deploy/migrar-bd.sh` aplica la migración y una prueba de integración procesa el evento (dos veces → un solo registro de la consecuencia).
- [ ] 6.3 Application y Api S5: `ListarMisEvaluacionesPermanenciaQuery` y `GET /api/v1/seguimiento/mis-evaluaciones-permanencia?becaId`. Verificación: pruebas que nombran `HU-25.2` E4 (condición, periodo, "Suspensión" y siguiente paso), E5 (mensaje de que cumple), E6 (Pedro no ve la beca de Lucía → 404) y E9 (revocada → mensaje de no reactivación), y que comprueban que la justificación interna no aparece.

## 7. Contratos, DDD y acuerdos (design §6, §8)

- [ ] 7.1 Documentar las rutas nuevas de S4 y S5 en `contracts/openapi.yaml` (la ruta `POST /api/v1/becas/{becaId}/consecuencias` ya existe: ajustar su respuesta) y agregar `ConsecuenciaPermanenciaAplicada.v1` y los nuevos consumidores en `EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`. Verificación: `npx @redocly/cli lint contracts/openapi.yaml` sin errores nuevos.
- [ ] 7.2 DDD: entrada DDD-18 (entidad `ConsecuenciaPermanencia` en `Beca` y `RegistrarConsecuencia` alimentado por el evento) y DDD-19 (`R41` = orden de gravedad; se corrigen las notas "consecuencias progresivas" de `Programa`, `EvaluacionCumplimiento` y §17). Verificación: `grep -n "progresiv" docs/dominio/DDD_v3.3.md` solo devuelve el texto corregido y el registro de cambios.
- [ ] 7.3 Agregar a las tablas de acuerdos de `INTEGRACION_EQUIPO.md` de S4 (Leonel: entidad nueva en `Beca`; todo el equipo: contrato nuevo; Daniel: notificación `HU-29.1` desde S6) y de S5, y documentar los endpoints y la dependencia de la política (cambio 2). Verificación: revisión del diff.

## 8. Verificación integral

- [ ] 8.1 Ejecutar `dotnet build Ascenso.sln --configuration Release` y `dotnet test` de S4, S5, S2 y `building-blocks/tests`. Verificación: 0 advertencias y todo en verde.
- [ ] 8.2 Ejecutar `openspec validate --all --strict`. Verificación: sin errores.

## Workflow follow-up

- Archivar `aplicar-consecuencia-incumplimiento` en la misma rama, hacer commit y push, marcar los tres cambios en la lista del PR #25 y pasar el PR a "listo" cuando haya acuerdo del equipo.
