# Integración del Equipo — S5 · Seguimiento Académico (`Ascenso.S5.SeguimientoAcademico`)

Este documento registra cómo se conecta el trabajo de **Sebas** en S5 (`RF-24`) con el de los demás integrantes. Indica los puntos exactos en el código y qué piezas están simuladas o sembradas hasta la integración.

---

## `RF-24` · Registrar el reporte académico (`registrar-reporte-academico`)

- **Estado:** `HU-24.1` implementada. `HU-24.2` implementada salvo el Escenario 2 / FA-1 (convenio sin intercambio de datos), que queda como pregunta abierta (ver abajo). `HU-24.3` (lotes por API) está implementada en `recibir-reportes-academicos-por-api` (ver su sección al final).
- **Schema PostgreSQL:** `s5_seguimiento`, con la migración `InitialCreate`. Incluye `registro_decisiones` append-only (`RF-35`) y un trigger que impide `UPDATE` y `DELETE` sobre `reportes_academicos` (`HU-24.2` E5).
- **Agregados:** `PlazoReporte` (un plazo por programa y periodo, con índice único) y `ReporteAcademico` (append-only, calcula `Tardio` en UTC-4 con `FechaLimite`, conserva el texto del estado de matrícula y su clasificación según `ADR-29`).
- **Trazabilidad:** cada reporte deja un `RegistroDecision` `REPORTE_ACADEMICO` y publica `DecisionRegistrada.v1` y `ReporteAcademicoRegistrado.v1`, todo en la misma transacción.
- **Endpoints públicos** (documentados en `contracts/openapi.yaml`; YARP ya enruta los prefijos a `cluster-s5`):
  - `POST /api/v1/seguimiento/plazos-reporte` y `GET /api/v1/seguimiento/plazos-reporte`: coordinador del programa.
  - `GET /api/v1/seguimiento/periodos`: cualquier usuario autenticado.
  - `GET /api/v1/seguimiento/mis-becas`: becario.
  - `GET /api/v1/seguimiento/universidad/becarios`: enlace de universidad.
  - `GET /api/v1/seguimiento/alertas-entrega-tardia`: coordinador.
  - `POST /api/v1/reportes-academicos` y `GET /api/v1/reportes-academicos?becaId=`: becario dueño, enlace de la universidad de la beca o coordinador del programa (solo lectura).
- **Actor:** se toma de los claims (`sub`, rol, `programas`, `universidad_id`) o, detrás de YARP, de las cabeceras `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` y **`X-Actor-Universidad-Id`** (nueva).

### Referencias locales (ACL, no son agregados)

| Tabla en `s5_seguimiento` | Fuente | Estado |
|---|---|---|
| `referencia_becas` | `BecaActivada.v1` de S4 (consumidor `ProyectorReferenciasSeguimiento`, cola `s5.referencias-seguimiento`) | **Conectado** |
| `referencia_periodos` | `PeriodoAbierto.v1` y `PeriodoMarcadoActual.v1` de S2, más la siembra de desarrollo | **Conectado** |
| `referencia_universidades` | `ConvenioUniversidadActualizado.v1` de S2, más la siembra de desarrollo | **Conectado**. Las universidades registradas antes de `recibir-reportes-academicos-por-api` llegan cuando se vuelve a guardar su convenio |
| `referencia_personas` | Siembra de desarrollo (`SembradoDesarrollo:Personas`) | **Pendiente S3** |

La siembra solo corre en `Development`, es idempotente y toma los datos de `appsettings.Development.json`, sin identificadores inventados.

**Formato de los mensajes.** El consumidor acepta el payload solo (como publica S2) o envuelto en `IntegrationEventEnvelope` (como publican S4 y S5), porque los productores no usan hoy el mismo formato.

### Conexiones por compañero

| Compañero | Qué conecta / comparte | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Jesús** (S2 — calendario y universidades) | Periodos registrados y vía de datos académicos del convenio. | `ProyectorReferenciasSeguimiento` (consume `PeriodoMarcadoActual.v1`); tablas `referencia_periodos` y `referencia_universidades` | 1) y 2) **Resueltos** con `PeriodoAbierto.v1` (`RF-34`) y `ConvenioUniversidadActualizado.v1` (`HU-24.3`). 3) **Conflicto a resolver:** `HU-24.2` E2 / FA-1 rechaza al enlace cuando "el convenio no incluye intercambio de datos académicos", pero el DDD v3.3 (cambio #9) quitó `NINGUNA` y `ViaDatosAcademicos` solo admite `API` o `MANUAL`. Mientras no se decida, S5 no bloquea por la vía del convenio. |
| **Daniel** (S3 — postulante) | Nombre del becario para la alerta (`HU-24.1` E3) y dueño de la beca. | `referencia_personas`; `ReferenciaBecaSeguimiento.PropietarioUsuarioId` | 1) ~~Confirmar que `PostulanteId` coincide con el `UsuarioId` del becario.~~ **Ya se cumple en el código:** S3 crea el `Postulante` con `Id == UsuarioId` (`ProcesadorEventosIntegracionS3`, `ADR-30`); ver `mostrar-reportes-academicos`. 2) Indicar qué evento publicará el nombre de la persona para reemplazar la siembra (sigue **pendiente**; hueco H2 de `mostrar-reportes-academicos`). |
| **Daniel** (S6 — notificaciones, `RF-29`) | Aviso al coordinador de la entrega tardía. | `ReporteAcademicoRegistrado.v1` (`Tardio`, `OrigenReporte`) en `building-blocks/Ascenso.Contracts/Eventos/EventosSeguimientoV1.cs` | Consumir el evento y avisar al coordinador del programa cuando `Tardio = true`. S5 ya expone la alerta para consulta en `GET /api/v1/seguimiento/alertas-entrega-tardia`. |
| **Sebas** (S6 — línea de tiempo, `HU-28.1`) | Reportes académicos y evaluaciones de cumplimiento en la línea de tiempo de la beca. | `DecisionRegistrada.v1` (`REPORTE_ACADEMICO`, `CUMPLIMIENTO_EVALUADO`) | **Resuelto** (`consultar-linea-tiempo-beca`): ya se proyectan en `linea_tiempo_beca` (MongoDB, consumidor `s6.linea-tiempo-beca`). Conservar el sujeto `BECA`, `programaId` y `propietarioUsuarioId` en esas decisiones. |
| **Leonel** (S4 — `Beca` compartido) | `Beca.UniversidadId` y `BecaActivada.v1` con `UniversidadId`. | Ver `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` | Conservar `UniversidadId` en cualquier nueva vía de creación de becas. |
| **Frontend** (BFF Next.js) | Cabecera del enlace de universidad. | `frontend/src/lib/bff/proxy.ts` | Enviar `X-Actor-Universidad-Id` desde la sesión del enlace. Sin ella, S5 responde `403` (fail closed). |

### Decisiones provisionales (`design.md` §8 y §9)

- **Entrega sin fecha límite registrada:** el reporte se registra sin marca de tardío. Pendiente de confirmar con el cliente.
- **Varios reportes de la misma beca y periodo:** se aceptan y coexisten, todos append-only (Anexo B `HU-24.1` #1 y `HU-24.2` #2). `RF-25` decidirá cuál evalúa.
- **Estado de la beca:** no se filtra para entregar (Anexo B `HU-24.1` #2).

---

## `RF-25` · Evaluar el cumplimiento de las condiciones de permanencia (`evaluar-cumplimiento-permanencia`)

- **Estado:** `HU-25.1` implementada en su parte de evaluación (Escenarios 3, 4, 5, 6, 8, 10 y 11). La política de consecuencias (E1, E2, E7 y E9) va en `definir-politica-consecuencias` (S2) y `HU-25.2` en `aplicar-consecuencia-incumplimiento` (S4).
- **Migración:** `AgregarEvaluacionCumplimiento`, con las tablas `evaluaciones_cumplimiento` (índice único por `reporte_id`), `resultados_condicion` y `referencia_condiciones_programa`.
- **Agregado:** `EvaluacionCumplimiento`, uno por reporte. Guarda una copia de las etiquetas evaluadas, el resultado `CUMPLE` o `NO_CUMPLE`, el evaluador y la fecha. No cambia el estado de la beca.
- **Trazabilidad:** cada evaluación deja un `RegistroDecision` `CUMPLIMIENTO_EVALUADO` y publica `DecisionRegistrada.v1`. Con "No cumple" publica además `IncumplimientoDetectado.v1`. Todo va en la misma transacción.
- **Endpoints públicos** (solo el coordinador del programa; documentados en `contracts/openapi.yaml`):
  - `GET /api/v1/seguimiento/evaluaciones-cumplimiento/pendientes?programaId=&codigoPeriodo=`
  - `GET /api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento`
  - `POST /api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento` con `{ resultados: [{ condicion, cumple }] }`
- **Etiquetas de las condiciones:** "Promedio mínimo {n}" (coma decimal), "Horas de servicio {n}" si el programa las exige, y cada reporte exigido con el texto de `HU-11.2`. El frontend debe enviar exactamente las etiquetas que devuelve el `GET`.

### Referencias locales nuevas

| Tabla en `s5_seguimiento` | Fuente | Estado |
|---|---|---|
| `referencia_condiciones_programa` | `CondicionesPermanenciaConfiguradas.v1` de S2 (mismo consumidor `ProyectorReferenciasSeguimiento`). Descarta fotos más viejas que la guardada. | **Conectado**. Los programas configurados antes de este cambio se pueden sembrar en desarrollo con `SembradoDesarrollo:Condiciones` |

### Conexiones por compañero

| Compañero | Qué conecta / comparte | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Jesús** (S2 — programas) | Condiciones de permanencia del programa (`HU-11.2`). | `ConfigurarCondicionesProgramaHandler` publica `CondicionesPermanenciaConfiguradas.v1`; ver `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md` | Revisar y aprobar el contrato nuevo en `Ascenso.Contracts`. Acordar `definir-politica-consecuencias` (política en `Programa`). |
| **Leonel / Sebas** (S4 — `aplicar-consecuencia-incumplimiento`) | Casos "No cumple" pendientes de consecuencia. | `IncumplimientoDetectado.v1` (`EvaluacionCumplimientoId`, `ReporteId`, `BecaId`, `CodigoPeriodo`, `CondicionesIncumplidas`) | Resuelto en `aplicar-consecuencia-incumplimiento` (ver la sección siguiente): S4 lleva la lista de pendientes y aplica la consecuencia; S5 la registra al consumir `ConsecuenciaPermanenciaAplicada.v1`. `R41` = orden de gravedad (DDD-19). |
| **Daniel** (S6 — alertas y panel `HU-40.1`) | Becarios en riesgo y línea de tiempo. | `IncumplimientoDetectado.v1` y `DecisionRegistrada.v1` (`CUMPLIMIENTO_EVALUADO`) | Consumir ambos eventos (`design.md`, pregunta abierta 7). |

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Contrato nuevo `CondicionesPermanenciaConfiguradasV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs` | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige acuerdo de todos (`openspec/config.yaml`). | **Pendiente** |
| 2 | Publicación del evento en S2 desde `ConfigurarCondicionesProgramaHandler` (`HU-11.2`), sin cambios de dominio, ruta ni migración | Jesús (dueño de S2) | El cambio vive en un servicio de otro integrante. | **Pendiente** |
| 3 | Relación **Fondos → Seguimiento** (*Customer / Supplier*) en el Context Map y entrada **DDD-16** en `docs/dominio/DDD_v3.3.md` | Todo el equipo | El DDD es un documento compartido; el cambio es aditivo y no toca agregados ni invariantes. | **Pendiente** |
| 4 | Campos `DuracionMaxPausaMeses` y `DescripcionRenovacion` dentro del evento, aunque S5 no los usa | Leonel y Sebas (S4, `RF-26` y `RF-27`) | Evitan una `v2` del evento cuando S4 los necesite. Si el equipo prefiere un evento mínimo, se quitan antes de fusionar. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

**Política de consecuencias (`definir-politica-consecuencias`):** vive en S2 (`Programa`), no en S5. Sus acuerdos (contrato `PoliticaConsecuenciasConfiguradaV1`, cambio de dominio con Jesús y DDD-17) están en la tabla de `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md`.

### Decisiones provisionales (`evaluar-cumplimiento-permanencia/design.md` §6 y preguntas abiertas)

- **Programa sin condiciones conocidas:** el detalle trae las condiciones vacías y el registro responde `422` con "Este programa no tiene condiciones de permanencia definidas." (literal de `HU-25.1` FA-2, reutilizado en la evaluación).
- **Condiciones evaluadas:** se usan las vigentes del programa, no las informadas en la oferta. Pendiente de confirmar con el cliente.
- **Varios reportes del mismo periodo:** cada reporte recibe su propia evaluación.

---

## `RF-25` · Consecuencia aplicada y vista del becario (`aplicar-consecuencia-incumplimiento`, `HU-25.2`)

- **Estado:** `HU-25.2` implementada del lado de S5 (Escenarios 4, 5, 6 y 9). La consecuencia la aplica S4 (Escenarios 1, 2, 3, 7, 8, 10, 11 y 12); ver `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.
- **Dominio (DDD §12, DDD-18):** `EvaluacionCumplimiento.RegistrarConsecuencia(tipo, siguientePaso, aplicadaUtc)`. Solo se admite con resultado `NO_CUMPLE`, es idempotente (si ya hay una consecuencia no cambia nada) y sube `Version`. Enumeración local `Consecuencia` con los mismos nombres que S2 y S4. No recibe la justificación interna.
- **Migración:** `AgregarConsecuenciaEvaluacion`, con las columnas *nullable* `consecuencia`, `siguiente_paso` y `consecuencia_aplicada_utc` en `evaluaciones_cumplimiento`.
- **Consumidor:** `ProyectorReferenciasSeguimiento` suma el `case` y la *routing key* `ConsecuenciaPermanenciaAplicada.v1` (S4), con Inbox. No deja `RegistroDecision`, porque la decisión ya está registrada en S4.
- **Endpoint público** (solo el becario dueño; una beca ajena responde `404`, E6): `GET /api/v1/seguimiento/mis-evaluaciones-permanencia?becaId=`. Devuelve por evaluación el resultado, las condiciones incumplidas, el periodo, la consecuencia, el siguiente paso y un `mensaje`:
  - Con "Cumple": "Cumples las condiciones de permanencia del periodo {periodo}." (E5).
  - Con `REVOCACION`: "Tu beca no puede reactivarse. Para continuar, debes postular de nuevo." (E9).
  - Ambos son textos técnicos: la HU describe qué se indica, pero no fija el literal.

### Conexiones por compañero

| Compañero | Qué conecta / comparte | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Sebas** (S4) | Consecuencia aplicada sobre la beca. | `ConsecuenciaPermanenciaAplicada.v1` (`EvaluacionCumplimientoId`, `BecaId`, `CodigoPeriodo`, `CondicionesIncumplidas`, `Consecuencia`, `SiguientePaso`, `AplicadaUtc`) | Ninguno. |
| **Daniel** (S6) | Notificación al becario (`HU-29.1`). | El mismo evento, que también llega a S6. | Ver el acuerdo 3 de S4. |

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 5 | Contrato nuevo `ConsecuenciaPermanenciaAplicadaV1` (S4 → S5, S6) en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs` | Todo el equipo | `Ascenso.Contracts` es compartido (`openspec/config.yaml`). Es el mismo acuerdo 2 de S4. | **Pendiente** |
| 6 | Entidad nueva `ConsecuenciaPermanencia` en `Beca` (S4) que alimenta `RegistrarConsecuencia` | Leonel (`Beca` compartido) | Es el mismo acuerdo 1 de S4. | **Pendiente** |
| 7 | Notificación al becario de la consecuencia (`HU-29.1`) desde S6 | Daniel (S6) | Es el mismo acuerdo 3 de S4. | **Pendiente** |
| 8 | Entradas **DDD-18** y **DDD-19** (`R41` = orden de gravedad) en `docs/dominio/DDD_v3.3.md` | Todo el equipo | El DDD es compartido. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## `RF-26` · Resultado de cada evaluación para la renovación (`resolver-solicitud-renovacion`, `HU-26.2`)

- **Estado:** `RegistrarEvaluacionCumplimientoHandler` publica `CumplimientoEvaluado.v1` (`EvaluacionCumplimientoId`, `ReporteId`, `BecaId`, `CodigoPeriodo`, `Resultado` = `CUMPLE`/`NO_CUMPLE`, `EvaluadoUtc`) en **toda** evaluación, en la misma transacción. `IncumplimientoDetectado.v1` no cambia y se sigue publicando solo con "No cumple".
- **Por qué:** S4 necesita distinguir una evaluación favorable de una inexistente para aprobar la renovación (HU-26.2 FA-1) y no puede consultar a S5 de forma síncrona (ADR-02).

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 9 | Contrato nuevo `CumplimientoEvaluadoV1` (S5 → S4) en `building-blocks/Ascenso.Contracts/Eventos/EventosSeguimientoV1.cs` | Todo el equipo | `Ascenso.Contracts` es compartido. Es el mismo acuerdo 1 de la sección `resolver-solicitud-renovacion` de S4. | **Acordado (18-dic-2026, Jesús)** |
| 10 | Consumo opcional de `CumplimientoEvaluado.v1` para el panel de becarios en riesgo (`HU-40.1`) | Diego y Daniel (S6) | Evita que S6 infiera "Cumple" por ausencia de `IncumplimientoDetectado.v1`. | **Pendiente** |

---

## `RF-24` · Recibir reportes por API de las universidades (`recibir-reportes-academicos-por-api`, `HU-24.3`, Sebas)

- **Estado:** `HU-24.3` implementada (Escenarios 1 a 7). Con ella, `RF-24` queda completo en el backend.
- **Rutas para sistemas externos** (YARP `s5-lotes-universidad`):
  - `POST /api/v1/universidades/{universidadId}/reportes-academicos`: guarda el envío y responde `202`.
  - `GET /api/v1/universidades/{universidadId}/reportes-academicos/lotes/{loteId}`: resultado de cada reporte.
- **Rutas internas:** `PUT /api/v1/seguimiento/universidad/becarios/{becaId}/codigo-estudiante` (enlace) y `GET /api/v1/seguimiento/alertas-matricula-no-reconocida` (coordinador y enlace).
- **Credencial:** `Api/Seguridad/AutenticacionUniversidadApi.cs` verifica el token de Keycloak (firma, emisor, audiencia, vigencia, permiso `universidad.reportes.crear` y claim `universidad_id`). Estas rutas no leen las cabeceras `X-Actor-*`. El esquema solo se usa aquí.
- **Proceso:** `LoteAcademicoRecibido.v1` por Outbox a la cola `s5.lotes-academicos`. Cada reporte va en su propia transacción; si el proceso se cae, continúa con las filas pendientes.
- **Persistencia:** migración `AgregarLotesPorApi` (`lotes_reportes`, `lotes_reportes_filas`, `codigos_estudiante` e índice único parcial de un reporte por API por beca y periodo).
- **Frontend:** ~~pendiente~~ **resuelto** en `mostrar-reportes-academicos` (`/mi-universidad` asigna el código y muestra la alerta de matrícula; `/seguimiento-academico` la muestra al coordinador).

### Aviso de seguridad para todo el equipo

**Ni el gateway ni los servicios verifican la firma del token en las demás rutas.** El gateway reenvía las cabeceras `X-Actor-*` tal como llegan y los servicios confían en ellas, así que quien alcance el gateway puede actuar como cualquier usuario. `ValidadorScopeInternoOtp` (S1) tampoco comprueba la firma. Este cambio solo protege las rutas de las universidades; el resto necesita un cambio propio antes de exponer el sistema.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 11 | Contratos nuevos `ConvenioUniversidadActualizadoV1` (S2 → S5) y `LoteAcademicoRecibidoV1` (interno de S5) | Todo el equipo | `Ascenso.Contracts` es compartido (`openspec/config.yaml`). | **Pendiente** |
| 12 | Publicación del convenio en S2 al registrar o actualizar una universidad, sin cambios de dominio, ruta ni migración | Jesús (S2) | El cambio vive en un servicio de otro integrante. | **Pendiente** |
| 13 | Ruta YARP `s5-lotes-universidad`, cliente `ascenso-universidad-dev` en el realm y sus dos variables en `deploy/` | Jesús (gateway y despliegue) | Son archivos compartidos. | **Pendiente** |
| 14 | Paquete `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.0 en `Directory.Packages.props` | Todo el equipo | Es un archivo crítico para `pr-guardrails`. | **Pendiente** |
| 15 | En el lote, solo `codigoEstudiante` es obligatorio por reporte; el resultado agrega `fila` y `estadoMatriculaReconocido` | Todo el equipo | Cambia `contracts/openapi.yaml`; con todos los campos obligatorios no se cumplía `HU-24.3` FA-3. | **Pendiente** |
| 16 | Entrada **DDD-23**: el código de estudiante identifica a la persona y lo asigna el enlace | Todo el equipo | El DDD es compartido. | **Pendiente** |
| 17 | Verificar el token en todas las rutas (ver el aviso de seguridad) | Jesús y todo el equipo | Afecta al gateway y a los seis servicios; va en otro cambio. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## `RF-24` · Pantallas de reportes académicos (`mostrar-reportes-academicos`, `HU-24.1` a `HU-24.3`, Sebas)

- **Estado:** frontend de `RF-24` implementado: pestaña «Reporte académico» de «Mi beca» (becario y coordinador), `/seguimiento-academico` (coordinador) y `/mi-universidad` con `/mi-universidad/[becaId]` (enlace).
- **Cambio en S5 (aditivo, sin dominio, migración ni eventos):** `AlertaMatriculaNoReconocidaDto` trae `ProgramaId`, y `GET /api/v1/seguimiento/alertas-matricula-no-reconocida` admite `programaId` opcional. Con el coordinador exige que el programa sea suyo (`403` `PROGRAMA_NO_ASIGNADO`, igual que `alertas-entrega-tardia`); con el enlace filtra dentro de su universidad. `contracts/openapi.yaml` actualizado (campo requerido y parámetro opcional).
- **Identidad del becario:** el acuerdo con Daniel sobre `PostulanteId == UsuarioId` ya se cumple en S3 (`ADR-30`).
- **Contratos del frontend:** `frontend/src/lib/contratos/s5-reportes-academicos.ts` define `ReporteAcademicoDto` y los demás tipos de `RF-24`. El bloque de `RF-25` (evaluación de permanencia) debe importarlos de ahí en lugar de duplicarlos; si agrega la fila «Reporte académico · Entregado» de «Condiciones de permanencia» (Figma 09), lee estos mismos reportes.

### Conexiones por compañero

| Compañero | Qué conecta / comparte | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Daniel** (S3 — postulante) | Nombre del becario en la lista del enlace y en las alertas. | `referencia_personas` (hoy solo con la siembra de desarrollo) | Hueco H2: mientras S3 no publique el nombre, la lista del enlace muestra «becario sin nombre registrado» con un aviso informativo. |
| **Jesús** (S2 — convenios) | `HU-24.2` E2 / FA-1: convenio sin intercambio de datos académicos. | `ViaDatosAcademicos` (solo `API` o `MANUAL` desde DDD v3.3 #9) | **Conflicto abierto** (punto 3 de la fila de Jesús en `registrar-reporte-academico`). La vista ofrece siempre el registro; si S5 respondiera `403` `CONVENIO_SIN_INTERCAMBIO`, muestra el mensaje tal cual sin datos. |
| **Bloque `RF-25`** (frontend) | `ReporteAcademicoDto`. | `frontend/src/lib/contratos/s5-reportes-academicos.ts` | Importar los tipos de ese archivo. |
## `RF-25` · Resultado de cada condición en la vista del becario (`mostrar-permanencia`, `HU-25.2`, Sebas)

- **Campo aditivo `resultados`** en `EvaluacionPermanenciaBecarioDto` (`GET /api/v1/seguimiento/mis-evaluaciones-permanencia?becaId=`): cada condición evaluada con `{condicion, cumple}`, en el orden de la evaluación. Reutiliza `ResultadoCondicionDto`. Sin cambios de dominio, migración, eventos, Shared Kernel ni `Ascenso.Contracts`; no incluye la justificación (Anexo B `HU-25.2` #2). Documentado en `contracts/openapi.yaml` (`EvaluacionPermanenciaBecario.resultados`).
- **Quién lo consume:** la sección «Condiciones de permanencia» de «Mi beca» (`frontend/src/components/becas/secciones/CondicionesPermanencia.tsx`, Figma 09), una fila por condición con su chip «Cumple» o «No cumple». Solo para el rol `BECARIO` dueño; a cualquier otra persona S5 sigue respondiendo `404` (E6).
- **Pruebas:** `MisEvaluacionesPermanenciaHandlerTests` (`HU25_2_E5_BecarioQueCumple_VeCadaCondicionCumplida`, `HU25_2_E4_CondicionIncumplida_VeResultadoPorCondicion`) y `EvaluacionCumplimientoApiTests` (`HU25_2_E4_E5_ElBecarioRecibeElResultadoDeCadaCondicion`).
- **Frontend del coordinador:** la bandeja `/permanencia` lee `GET /api/v1/seguimiento/evaluaciones-cumplimiento/pendientes` y la pantalla `/permanencia/reportes/{reporteId}` lee y registra `…/evaluacion-cumplimiento`, sin cambios en S5.
