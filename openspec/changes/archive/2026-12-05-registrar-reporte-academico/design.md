# Design

## Context

- **Situación de S5.** `services/Ascenso.S5.SeguimientoAcademico/` solo tiene un `README.md`. La infraestructura compartida ya lo contempla: el schema `s5_seguimiento` con sus roles `s5_seguimiento_migrator` y `s5_seguimiento_app` (`deploy/postgres/init-schemas.sql`) y el `cluster-s5` en YARP (`http://s5-seguimiento:5105`) con las rutas `/api/v1/seguimiento/**` y `/api/v1/reportes-academicos/**`.
- **Sin llamadas síncronas.** S5 no tiene ninguna llamada síncrona en la lista cerrada del `ADR-02`. Todo dato de otro servicio llega por eventos (Inbox) y se guarda en tablas de referencia locales (ACL), igual que S4 con `ReferenciaPersona` y `ReferenciaPrograma` (`ReferenciasLocales.cs`).
- **Lo que ya existe en `Ascenso.Contracts`.** Están `ReporteAcademicoRegistradoV1`, `PeriodoMarcadoActualV1` y `BecaActivadaV1(BecaId, PostulanteId, ProgramaId, CodigoPeriodo)`. Ningún evento publicado trae el `UniversidadId` de una beca, la lista de periodos registrados ni la vía de datos académicos del convenio.
- **Lo que ya existe en `Ascenso.SharedKernel`.** Están `RaizDeAgregado<TId>` con `Version` (`ADR-25`), `IRelojNegocio` y `RelojSistemaCaracas` (UTC-4), `CodigoPeriodo`, `FechaLimite.Vencida` (vencida solo al terminar el día límite, `R20`), `Promedio` (≥ 0, dos decimales), `RegistroDecision` y `TipoDecision.REPORTE_ACADEMICO`.
- **Mensajería y trazabilidad.** `Ascenso.Messaging.Outbox` ofrece `UnidadAtomicaDecisiones`, `AppendOnlyRegistroDecisionInterceptor`, `RegistroDecisionSqlAppendOnly`, `InboxMessage` y el despachador Outbox → RabbitMQ. S6 ya tiene el patrón de consumidor idempotente (`ProyectorEventosImpacto` + `ConsumidorEventosImpactoRabbitMqWorker`).
- **Decisiones ya tomadas con el usuario.** (1) `UniversidadId` sale de S4: `Beca` lo guarda como ID y `BecaActivadaV1` lo publica. (2) Los datos de S2 sin evento (periodos registrados y vía del convenio) usan tablas locales sembradas, y su consumidor queda pendiente. (3) El Escenario 2 / FA-1 de `HU-24.2` queda fuera de la spec por el conflicto con el DDD (ver Open Questions).

## Goals / Non-Goals

**Goals:**
- Dejar S5 inicializado con la misma estructura, pruebas de arquitectura y tubería Outbox/Inbox que S3 y S4, listo para `HU-24.3` y `RF-25`.
- Implementar `PlazoReporte` y `ReporteAcademico` con las reglas en el dominio y los handlers delgados.
- Que la marca de tardío y la autorización por propietario, universidad y programa se apliquen en la consulta y en la escritura de datos, no solo en la interfaz.

**Non-Goals:**
- `HU-24.3` (lote por API, traducción `(universidadId, codigoEstudiante) → BecaId`, diccionario de sinónimos por universidad). Va en el cambio `recibir-reportes-academicos-por-api`.
- `EvaluacionCumplimiento`, `IncumplimientoDetectadoV1` y las consecuencias (`RF-25`).
- El correo de alerta (S6, `RF-29`), los recordatorios previos al vencimiento (`RF-30`) y las pantallas del frontend.
- Publicar eventos nuevos en S2 o S3: son pendientes de integración documentados.

## Decisions

### 1. Inicialización de S5 con S4 como plantilla (`ADR-01`, `ADR-02`, `ADR-04`, `ADR-05`, `ADR-27`)

Se crean `Ascenso.S5.SeguimientoAcademico.{Domain,Application,Infrastructure,Api}` y `tests/{Unit,Integration,Architecture}` y se agregan a `Ascenso.sln`. La organización interna es la misma que dejó `reorganizar-estructura-s4`:
- `Domain/{Agregados,Eventos,Repositorios,Servicios}`
- `Application/{CasosDeUso,Puertos}`
- `Infrastructure/{Persistencia,Mensajeria,Seguridad}`

`MediatR` se fija en `12.5.0`. El `DbContext` es `SeguimientoDbContext` sobre el schema `s5_seguimiento`, con `SeguimientoDbContextFactory` para las herramientas de EF. `Program.cs` acepta `--migrar` y el puerto local es `5105`.

Las pruebas de arquitectura copian las reglas de `ArquitecturaS4Tests`:
- `Domain` sin dependencias de EF, MassTransit, ASP.NET ni Firebase.
- `Application` sin dependencias de `Infrastructure`.
- Los handlers no lanzan `ExcepcionDeDominio` propias.

### 2. Agregado `PlazoReporte` (DDD §12, `HU-24.1` E7)

- **Atributos.** `PlazoReporte : RaizDeAgregado<Guid>` con `ProgramaId`, `Periodo (CodigoPeriodo)` y `FechaLimite`.
- **Creación.** La fábrica `PlazoReporte.Registrar(programaId, periodo, fechaLimite)` exige un programa y un periodo válidos.
- **Unicidad.** DDD §986 fija un único plazo por programa y periodo. La aplicación consulta `IPlazoReporteRepository.ObtenerPorProgramaYPeriodo` antes de registrar y responde `409`. Un índice único `(programa_id, codigo_periodo)` protege la carrera entre dos coordinadores.
- **Validaciones de aplicación.** El periodo debe estar en la referencia de periodos registrados (decisión 5) y el coordinador debe tener asignado el programa (decisión 6).
- **`Vencido(momento)`.** Delega en `FechaLimite.Vencida(momento)`, que ya implementa UTC-4 con el día límite hasta las 23:59 (`R20`, D-7). Así hay una sola regla horaria en todo el sistema.
- **Sin `RegistroDecision`.** Registrar el plazo es configuración, no una decisión: no está en el catálogo cerrado de `TipoDecision` (DDD §14).

**Alternativa descartada:** guardar el plazo en `Programa` de S2. El DDD asigna `PlazoReporte` a S5, y S5 no puede leer S2 de forma síncrona.

### 3. Agregado `ReporteAcademico` append-only (DDD §12, `HU-24.1`, `HU-24.2`, lámina 44)

**Atributos.** `ReporteAcademico : RaizDeAgregado<Guid>` con:
- `BecaId`, `Periodo` y `Promedio`.
- `MateriasAprobadas` y `MateriasReprobadas` (enteros ≥ 0).
- `Matricula (EstadoMatriculaClasificado)` y `Origen (OrigenReporte)`.
- `UniversidadOrigenId (Guid?)`: solo para el origen `ENLACE_UNIVERSIDAD`.
- `AutorId`, `EntregadoUtc` y `Tardio`.

**Fábrica.** `ReporteAcademico.Registrar(becaId, periodo, promedio?, aprobadas?, reprobadas?, estadoMatriculaTexto?, origen, universidadOrigenId?, autorId, plazo?, ahora)`:
- **Datos completos.** Si falta cualquiera de los cuatro datos, lanza `ExcepcionDeDominio` con el texto literal "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula." (`HU-24.1` E2, `HU-24.2` E6).
- **Rangos.** Rechaza materias negativas. El promedio usa el VO `Promedio`. **No se fija un máximo**, porque las HU no lo definen.
- **Tardío.** Calcula `Tardio = plazo?.Vencido(ahora) ?? false` (decisión 8) y registra el evento de dominio `ReporteAcademicoRegistrado`.

**Sin métodos de modificación.** El agregado no expone ningún método que lo cambie. Se protege en tres capas:
- **Dominio y repositorio.** `IReporteAcademicoRepository` solo tiene `ObtenerPorId`, `Agregar` y consultas, sin `Actualizar` ni `Eliminar`.
- **Base de datos.** La migración crea en `s5_seguimiento` un trigger `BEFORE UPDATE OR DELETE` sobre `reportes_academicos` que lanza una excepción, igual que `registro_decisiones`.
- **Pruebas de arquitectura.** Verifican que la API no expone `PUT`, `PATCH` ni `DELETE` sobre reportes.

Con esto se cumple `HU-24.2` E5: el autor original se conserva y nadie, ni otro enlace, puede cambiar el reporte.

**`EstadoMatriculaClasificado` y el servicio de dominio `ClasificadorEstadoMatricula` (`ADR-29`, `C10`).**
- Se guarda siempre el texto original.
- La clasificación ignora mayúsculas, acentos y espacios y usa el diccionario por defecto del `ADR-29`. Los textos sin equivalencia quedan como `NO_RECONOCIDO`, y el reporte se registra igual.
- Se usa la misma regla para el becario y para el enlace, de modo que `RF-25` reciba una sola clasificación.
- El diccionario configurable por universidad y la alerta de clasificación manual llegan con `HU-24.3`.

**`OrigenReporte`.** Valores `BECARIO`, `ENLACE_UNIVERSIDAD` y `API_UNIVERSIDAD` (este último se usa en el cambio siguiente). El "origen Universidad del Norte" de `HU-24.2` E1 se muestra resolviendo `UniversidadOrigenId` contra la referencia de universidades.

### 4. Referencias locales (ACL, no son agregados)

Son tablas en `Infrastructure/Persistencia`, leídas por la aplicación mediante puertos de consulta (`IConsultaBecasSeguimiento`, `IConsultaPeriodosRegistrados`, `IConsultaUniversidades`, `IConsultaPersonas`). Los agregados de S5 **solo guardan IDs**: estos datos viven fuera de ellos.

| Tabla | Columnas | Fuente | Estado |
|---|---|---|---|
| `referencia_becas` | `beca_id`, `programa_id`, `universidad_id?`, `postulante_id`, `propietario_usuario_id`, `codigo_periodo` | Consumidor Inbox de `BecaActivadaV1` (upsert por `beca_id`) | **Real** en este cambio |
| `referencia_periodos` | `codigo_periodo` | Consumidor de `PeriodoMarcadoActualV1` (todo periodo marcado como actual está registrado) + siembra | **Parcial**: falta un evento de "periodo registrado" en S2 |
| `referencia_universidades` | `universidad_id`, `nombre`, `via_datos_academicos` | Siembra | **Pendiente S2**: evento de universidad o convenio |
| `referencia_personas` | `postulante_id`, `nombre_completo` | Siembra | **Pendiente S3**: perfil del postulante (`RF-01`) |

**Propietario de la beca.** `propietario_usuario_id = PostulanteId` sigue la convención que S4 ya usa al registrar decisiones (`propietarioUsuarioId: beca.PostulanteId` en `AceptarOferta`) y que ADR-30 sostiene (el `Postulante` se crea idempotente por `UsuarioId`). Si `RF-01` define otra relación, solo cambia el consumidor, no los agregados.

**Consumidor de eventos.** `ProyectorReferenciasSeguimiento` y `ConsumidorReferenciasRabbitMqWorker` replican el patrón de S6: el registro `InboxMessage(ConsumerName, EventId)` se guarda en la misma transacción que el upsert, y los duplicados se omiten.

**Alternativa descartada:** cargar estas referencias por HTTP a S2 o S3. Viola la lista cerrada del `ADR-02`.

### 5. Periodos ofrecidos (`HU-24.1` E6, FA-3)

`GET /api/v1/seguimiento/periodos` devuelve los periodos de `referencia_periodos`. Registrar un plazo o un reporte con un periodo que no está ahí responde `422` con "El periodo académico no está registrado.". Este texto es técnico porque la HU solo dice que el periodo "no se ofrece".

### 6. Autorización (`HU-24.1` E4, `HU-24.2` E3, `HU-37.1`, Anexo A)

**Actor.** `ActorActual(UsuarioId, Rol, ProgramasAsignados, UniversidadId)` se resuelve desde los claims (`sub`, rol, `programas`, `universidad_id`) o, detrás de YARP, desde `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Programas` y la cabecera nueva `X-Actor-Universidad-Id`. `PoliticaAutorizacionSeguimiento` (en `Application`) aplica las reglas por rol:

| Rol | Puede | Filtro aplicado en la consulta |
|---|---|---|
| `COORDINADOR` | Registrar y consultar plazos, y ver alertas de entrega tardía | `ProgramasAsignados` |
| `BECARIO` | Listar sus becas, entregar y consultar sus reportes | `referencia_becas.propietario_usuario_id = actor.UsuarioId` |
| `ENLACE_UNIVERSIDAD` | Listar becarios y registrar sus reportes | `referencia_becas.universidad_id = actor.UniversidadId`; una beca sin `universidad_id` no aparece |

**Sin exponer existencia.** Una beca ajena se trata como inexistente (`404`), para no revelar que existe. Las consultas de lista filtran en SQL, no en memoria (Anexo A `HU-24.1` y `HU-24.2`).

### 7. Transacción, trazabilidad y eventos (`ADR-12`, `ADR-13`, D-6)

**Cada registro de reporte es una transacción sobre un solo agregado.** El handler hace, en orden:
1. Carga la referencia de la beca y la autoriza.
2. Obtiene el `PlazoReporte` (solo lectura).
3. Invoca `ReporteAcademico.Registrar`.
4. Llama a `UnidadAtomicaDecisiones.ConfirmarAsync`, que guarda juntos:
   - El reporte.
   - Un `RegistroDecision` `REPORTE_ACADEMICO`: sujeto `BECA`, actor usuario, `programaId`, y `datosJson` con periodo, origen y tardío, sin notas ni datos personales.
   - `DecisionRegistradaV1`.
   - `ReporteAcademicoRegistradoV1`.

| Evento | Productor | Consumidores | Versión | Cambio |
|---|---|---|---|---|
| `ReporteAcademicoRegistrado.v1` | S5 | S6 (alerta y proyección); S5 en `RF-25` | 1 | Sin cambios. Se publica por primera vez, con `OrigenReporte` y `Tardio`. |
| `DecisionRegistrada.v1` | S5 | S6 | 1 | Sin cambios. S5 pasa a ser productor (línea de tiempo `HU-28.1`). |
| `BecaActivada.v1` | S4 | S3, S6 y **S5 (nuevo)** | 1 (compatible) | **+ `Guid? UniversidadId = null`** al final del record |
| `PeriodoMarcadoActual.v1` | S2 | S6 y **S5 (nuevo)** | 1 | Sin cambios |

Se actualizan `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`.

### 8. Entrega sin plazo registrado (decisión provisional)

Si no hay `PlazoReporte` para el programa y el periodo, el reporte **se registra con `Tardio = false`**: no hay fecha que superar. Se apoya en la regla de `HU-24.1` "la alerta no impide recibir el reporte". Se descartó rechazar la entrega porque bloquearía al becario por una omisión del coordinador. Queda como pregunta abierta para confirmar con el cliente.

### 9. Varios reportes de la misma beca y periodo (decisión provisional)

Mientras el Anexo B no responda, **se aceptan y coexisten**: cada entrega es un reporte append-only nuevo, con su autor, su origen y su fecha. Se eligió porque no pierde información y es reversible: `RF-25` podrá elegir cuál evalúa cuando se responda la pregunta. `R35`/`A5` ya fija que prevalece la API, lo que importará cuando exista `HU-24.3`. Bloquear el segundo reporte obligaría a inventar un mensaje y una prioridad entre becario y enlace.

### 10. Alerta de entrega tardía al coordinador (`HU-24.1` E3)

`GET /api/v1/seguimiento/alertas-entrega-tardia?programaId&periodo` devuelve los reportes `Tardio = true` de los programas asignados al coordinador, con el texto `Reporte académico de {nombre} entregado tarde ({periodo})`. El nombre se toma de `referencia_personas`.

La alerta **se deriva del reporte**, no es otro agregado: el DDD no define uno. El aviso por correo lo hace S6 al consumir `ReporteAcademicoRegistradoV1` (`Tardio = true`), lo que queda pendiente para Daniel.

**Alternativa descartada:** un agregado `AlertaEntregaTardia` en S5. Duplica el dato `Tardio` y obliga a gestionar su ciclo de vida, que no está definido.

### 11. Cambio en S4: `Beca.UniversidadId` (decisión A del usuario)

**Dominio.**
- `Beca` gana `UniversidadId (Guid?)`, solo el ID, como parámetro opcional final del constructor. Así no se rompen las pruebas de `RF-18`, `RF-21` y `RF-22`.
- `BecaFactory.DesdeOferta` lo copia de `oferta.UniversidadId`. La beca no adquiere ninguna regla nueva.

**Aplicación.** `AceptarOferta` y `ReanudarBeca` publican `beca.UniversidadId` en `BecaActivadaV1`.

**Persistencia.** Columna `s4_becas.becas.universidad_id uuid NULL`. La migración `AgregarUniversidadBeca` completa las becas existentes con `UPDATE becas b SET universidad_id = o.universidad_id FROM ofertas o WHERE b.oferta_id = o.id`. Las dos tablas están en el mismo schema, así que no se cruza ningún límite (ADR-05).

**Por qué no S3.** Se descartó tomar la universidad de S3: ningún evento de S3 la trae y habría que correlacionar postulación → oferta → beca.

### 12. API pública (`contracts/openapi.yaml`, tag S5)

| Ruta | Actor | Respuestas |
|---|---|---|
| `POST /api/v1/seguimiento/plazos-reporte` `{programaId, codigoPeriodo, fechaLimite}` | Coordinador del programa | 201, 403, 409 plazo ya registrado, 422 periodo no registrado |
| `GET /api/v1/seguimiento/plazos-reporte?programaId&codigoPeriodo` | Coordinador del programa | 200, 403, 404 |
| `GET /api/v1/seguimiento/periodos` | Autenticado | 200 |
| `GET /api/v1/seguimiento/mis-becas` | Becario | 200 (solo las propias) |
| `GET /api/v1/seguimiento/universidad/becarios` | Enlace | 200 (solo los de su universidad) |
| `POST /api/v1/reportes-academicos` `{becaId, codigoPeriodo, promedio, materiasAprobadas, materiasReprobadas, estadoMatricula}` | Becario dueño o enlace de la universidad de la beca | 201 `{reporteId, tardio, origen}`, 403, 404, 422 datos incompletos o periodo |
| `GET /api/v1/reportes-academicos?becaId` | Becario dueño, enlace de su universidad o coordinador del programa | 200 |
| `GET /api/v1/seguimiento/alertas-entrega-tardia?programaId&periodo` | Coordinador | 200 |

El origen (`BECARIO` o `ENLACE_UNIVERSIDAD`) **lo decide el rol del actor**, no el cuerpo de la petición. No hay `PUT`, `PATCH` ni `DELETE` sobre reportes. YARP ya enruta ambos prefijos, así que solo se agregan pruebas en `GatewayRoutingTests` si faltan.

## Risks / Trade-offs

- **[Cambio en un contrato compartido (`BecaActivadaV1`)]** → El parámetro es opcional y va al final. Se agrega una prueba de compatibilidad de deserialización (payload v1 sin `UniversidadId`). Hay que avisar al equipo y a Leonel, porque `Beca` es compartido, y anotarlo en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.
- **[Referencias sembradas no reflejan la realidad en un despliegue integrado]** → Cada tabla sembrada queda listada en `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md` con su evento pendiente y su dueño. Las pruebas de integración siembran explícitamente.
- **[Becas activadas antes de este cambio no llegan a S5]** → El consumidor solo procesa eventos nuevos. Para el entorno de desarrollo, la siembra cubre los casos de prueba. Un re-publicado o una carga inicial queda fuera del alcance.
- **[Un enlace sin `universidad_id` en el token]** → Fail closed: `403`. La BFF todavía no envía `X-Actor-Universidad-Id` (`frontend/src/lib/bff/proxy.ts`), lo que queda como pendiente de frontend.
- **[Las decisiones provisionales 8 y 9 pueden cambiar]** → Son reglas aisladas: la 8 está en una línea de la fábrica y la 9 es la ausencia de una validación. Cambiarlas no toca el modelo persistido.
- **[Clasificador con diccionario fijo]** → Algunos textos reales quedarán como `NO_RECONOCIDO` sin consecuencia automática (`ADR-29` #4). El diccionario por universidad llega con `HU-24.3`.

## Migration Plan

1. Aplicar la migración de S4 `AgregarUniversidadBeca` (`deploy/migrar-bd.*`). Es aditiva, con columna nullable y relleno desde `ofertas`.
2. Aplicar la migración inicial de S5 (`InitialCreate`): `registro_decisiones` append-only, `outbox_messages`, `inbox_messages`, agregados, referencias y trigger de inmutabilidad de reportes.
3. Desplegar S4 antes que S5. Los consumidores actuales ignoran el campo nuevo.
4. **Rollback.** Revertir el código de S4 sin revertir la columna (es nullable y nadie más la lee) y apagar S5. Si existe, `UniversidadId` en el payload es ignorado por los consumidores antiguos.

## Open Questions

Se registran sin especificarlas, según la regla de no invención:

1. **Conflicto `HU-24.2` E2 / FA-1 ↔ DDD v3.3 cambio #9.** La HU rechaza al enlace cuando "el convenio no incluye intercambio de datos académicos", pero el DDD eliminó `NINGUNA` y `ViaDatosAcademicos` solo admite `API` o `MANUAL`. Hay que resolverlo con Jesús (S2) y el equipo: restaurar `NINGUNA` o ajustar la HU. Mientras tanto, S5 no bloquea por la vía del convenio.
2. **Anexo B `HU-24.1` #1 y `HU-24.2` #2.** ¿Se puede corregir o reenviar? ¿Qué fuente prevalece entre becario y enlace? Provisional: decisión 9.
3. **Anexo B `HU-24.1` #2.** ¿Puede entregar un becario cuya beca no está *Activa*? Provisional: no se filtra por estado, porque el PRD no lo restringe.
4. **Anexo B general #13 / `HU-24.1` #3 / `R13`.** ¿Quién registra a mano las notas que envía el estudiante? Este cambio no modela ese actor.
5. **Anexo B general #3.** ¿Quién crea la cuenta del enlace de universidad? No bloquea a S5, que solo lee el rol y la universidad del token.
6. **Anexo B general #2.** Falta la tabla completa de permisos por rol. Se aplican solo los permisos que las HU nombran.
7. **Nueva, para el cliente.** ¿Qué ocurre si el becario entrega antes de que el coordinador registre la fecha límite? Provisional: decisión 8.
8. **Nueva, para el cliente.** ¿Se puede corregir una fecha límite ya registrada? Este cambio solo permite registrarla una vez por programa y periodo.
9. **Equipo (Daniel, `RF-01`).** Confirmar que `PostulanteId` coincide con el `UsuarioId` del becario (convención usada por S4) y qué evento publicará el nombre de la persona.
10. **Equipo (Jesús, S2).** Eventos de "periodo registrado" y de universidad o convenio con `ViaDatosAcademicos` para reemplazar las siembras.
