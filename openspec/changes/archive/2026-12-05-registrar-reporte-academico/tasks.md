# Tasks

## 1. Contrato `BecaActivadaV1` y `Beca.UniversidadId` en S4 (design §7 y §11)

- [x] 1.1 Agregar `Guid? UniversidadId = null` como último parámetro de `BecaActivadaV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`. Verificación: prueba en `building-blocks/tests` que deserializa un payload v1 sin `UniversidadId` (queda `null`) y otro con el campo.
- [x] 1.2 Domain S4: agregar `Beca.UniversidadId (Guid?)` como parámetro opcional final del constructor y copiarlo de `oferta.UniversidadId` en `BecaFactory.DesdeOferta`. Verificación: prueba unitaria en `tests/Unit` que crea una beca desde una oferta y comprueba el `UniversidadId`; las pruebas existentes de RF-18, RF-21 y RF-22 siguen en verde.
- [x] 1.3 Application S4: publicar `beca.UniversidadId` en `BecaActivadaV1` desde `AceptarOferta` y `ReanudarBeca`. Verificación: pruebas en `OfertasApplicationTests` y `GestionBecaHandlersTests` que leen el payload del Outbox y encuentran el `UniversidadId`.
- [x] 1.4 Infrastructure S4: mapear `universidad_id uuid NULL` en `becas` y generar la migración `AgregarUniversidadBeca` con `dotnet ef migrations add`. La migración completa las becas existentes con `UPDATE ... FROM ofertas`. Verificación: prueba de integración en `PersistenciaOfertasTests` que acepta una oferta y relee la beca con su universidad, y `deploy/migrar-bd.sh` aplica la migración sin errores.
- [x] 1.5 Documentar el cambio: actualizar la fila de `BecaActivada.v1` (consumidor S5 y campo `UniversidadId`) en `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`, y agregar una nota para Leonel en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`. Verificación: revisión del diff en el PR.

## 2. Inicializar S5 (design §1)

- [x] 2.1 Crear los proyectos `Ascenso.S5.SeguimientoAcademico.{Domain,Application,Infrastructure,Api}` y `tests/{Unit,Integration,Architecture}` con la estructura de carpetas de S4, `MediatR` 12.5.0 y referencias a `Ascenso.SharedKernel`, `Ascenso.Contracts` y `Ascenso.Messaging.Outbox`, y agregarlos a `Ascenso.sln`. Verificación: `dotnet build Ascenso.sln --configuration Release` sin errores ni advertencias.
- [x] 2.2 Crear `tests/Architecture/ArquitecturaS5Tests.cs` con las reglas de `ArquitecturaS4Tests`: `Domain` sin EF, MassTransit, ASP.NET ni Firebase, y `Application` sin dependencias de `Infrastructure`. Verificación: `dotnet test services/Ascenso.S5.SeguimientoAcademico/tests/Architecture` en verde.
- [x] 2.3 Reemplazar el `README.md` de S5 con su alcance real (RF-24 parcial, puerto 5105, schema `s5_seguimiento`, `--migrar`). Verificación: revisión del documento.

## 3. Domain S5 (design §2, §3, §8)

- [x] 3.1 Implementar `PlazoReporte` (fábrica `Registrar`, `Vencido(momento)` mediante `FechaLimite`, `Version`) e `IPlazoReporteRepository`. Verificación: pruebas en `tests/Unit/PlazoReporteTests.cs` que nombran HU-24.1 E7, E5 (23:59 UTC-4 no vencido) y E8 (00:05 del día siguiente vencido).
- [x] 3.2 Implementar `EstadoMatriculaClasificado`, el enum `EstadoMatricula` y el servicio de dominio `ClasificadorEstadoMatricula`, con el diccionario por defecto del ADR-29 (ignora mayúsculas, acentos y espacios). Verificación: pruebas unitarias con "Inscrito", "  MATRICULADO ", "baja", "licencia", "graduado" y un texto desconocido (`NO_RECONOCIDO`); en todos los casos se conserva el texto original.
- [x] 3.3 Implementar `ReporteAcademico.Registrar`: completitud con el mensaje literal, materias ≥ 0, `Promedio`, `OrigenReporte`, autor, `UniversidadOrigenId`, `Tardio` frente al plazo, `Tardio = false` sin plazo, evento de dominio `ReporteAcademicoRegistrado`, y ningún método de modificación. Agregar `IReporteAcademicoRepository` (sin `Actualizar` ni `Eliminar`). Verificación: pruebas en `tests/Unit/ReporteAcademicoTests.cs` que nombran HU-24.1 E1, E2, E3, E5 y E8, HU-24.2 E4 y E6, la entrega sin plazo (design §8) y, por reflexión, la ausencia de setters públicos y de métodos de modificación (HU-24.2 E5).

## 4. Application S5 (design §4, §5, §6, §7, §9, §10)

- [x] 4.1 Definir los puertos `IConsultaBecasSeguimiento`, `IConsultaPeriodosRegistrados`, `IConsultaUniversidades` e `IConsultaPersonas`, el actor `ActorActual(UsuarioId, Rol, ProgramasAsignados, UniversidadId)` y `PoliticaAutorizacionSeguimiento` (coordinador por programa, becario por propietario, enlace por universidad, fail closed sin universidad). Verificación: pruebas unitarias de la política por cada rol, incluido un enlace sin `UniversidadId` (rechazo).
- [x] 4.2 Implementar `RegistrarPlazoReporteHandler` y `ConsultarPlazoReporteQuery`: periodo registrado, coordinador del programa, `409` si ya existe. Verificación: pruebas con dobles que nombran HU-24.1 E7, el periodo no registrado y el plazo duplicado.
- [x] 4.3 Implementar `RegistrarReporteAcademicoHandler`: carga la referencia de la beca, autoriza según el rol, deriva el origen del rol, valida el periodo, lee el plazo, invoca el dominio y confirma con `UnidadAtomicaDecisiones` el `RegistroDecision` `REPORTE_ACADEMICO`, `DecisionRegistradaV1` y `ReporteAcademicoRegistradoV1`. Verificación: pruebas con dobles que nombran HU-24.1 E1, E3 y E4 (beca ajena → no encontrada), HU-24.2 E1 y E3 (becario de otra universidad), el payload del evento (`OrigenReporte`, `Tardio`) y que dos entregas de la misma beca y periodo coexisten (design §9).
- [x] 4.4 Implementar las consultas `ListarPeriodosQuery`, `ListarMisBecasQuery`, `ListarBecariosUniversidadQuery`, `ListarReportesBecaQuery` y `ListarAlertasEntregaTardiaQuery` (texto "Reporte académico de {nombre} entregado tarde ({periodo})"). Verificación: pruebas que nombran HU-24.1 E4 y E6, HU-24.2 E3 y HU-24.1 E3 (texto literal de la alerta).

## 5. Infrastructure S5 (design §3, §4, §7)

- [x] 5.1 Implementar `SeguimientoDbContext` (schema `s5_seguimiento`): `reportes_academicos`, `plazos_reporte` (índice único `(programa_id, codigo_periodo)`), las cuatro tablas `referencia_*`, Outbox, Inbox y `registro_decisiones` con el interceptor append-only, más `SeguimientoDbContextFactory`. Verificación: `dotnet build` y prueba de integración con SQLite que guarda y relee un plazo y un reporte.
- [x] 5.2 Generar la migración `InitialCreate` con `RegistroDecisionSqlAppendOnly` y un trigger `BEFORE UPDATE OR DELETE` sobre `reportes_academicos`. Verificación: `deploy/migrar-bd.sh` sobre PostgreSQL local aplica la migración, y un `UPDATE` manual sobre `reportes_academicos` falla.
- [x] 5.3 Implementar los repositorios y los adaptadores de consulta sobre las tablas de referencia, con los filtros por propietario, universidad y programa en la consulta SQL. Verificación: pruebas de integración que siembran becas de dos universidades y dos propietarios y comprueban que cada lista solo trae lo permitido (HU-24.1 E4, HU-24.2 E3).
- [x] 5.4 Implementar `ProyectorReferenciasSeguimiento` (idempotente por `InboxMessage`) para `BecaActivada.v1` (upsert en `referencia_becas`) y `PeriodoMarcadoActual.v1` (alta en `referencia_periodos`), con `ConsumidorReferenciasRabbitMqWorker` siguiendo el patrón de S6. Verificación: pruebas de integración que procesan el mismo `eventId` dos veces (`DUPLICADO_OMITIDO`), un payload de `BecaActivadaV1` sin `UniversidadId` y otro con el campo.
- [x] 5.5 Implementar el sembrador de desarrollo de `referencia_periodos`, `referencia_universidades` y `referencia_personas`, activo solo en `Development`, y registrar `AddS5Infrastructure` (DbContext, Outbox → RabbitMQ, consumidor y `IRelojNegocio`). Verificación: S5 arranca con la configuración vacía (prueba `/health`) y el sembrador no corre fuera de `Development`.

## 6. Api S5 (design §6, §12)

- [x] 6.1 Crear `Program.cs` (puerto 5105, `--migrar`, mapeo de `ExcepcionDeDominio` a `400`/`403`/`404`/`409`/`422`) y la resolución de `ActorActual` desde claims o desde las cabeceras `X-Actor-*` (incluida `X-Actor-Universidad-Id`). Verificación: prueba de integración que llama un endpoint con y sin cabeceras de actor.
- [x] 6.2 Crear los controladores de las rutas de design §12, sin `PUT`, `PATCH` ni `DELETE` sobre reportes. Verificación: prueba de arquitectura o de integración que enumera las rutas y confirma que no existen verbos de modificación sobre `/api/v1/reportes-academicos` (HU-24.2 E5).
- [x] 6.3 Documentar las rutas en `contracts/openapi.yaml` (tag S5) con sus esquemas de petición y respuesta. Verificación: el YAML carga con un parser y sus rutas coinciden con los controladores.
- [x] 6.4 Crear `tests/Integration/ReportesAcademicosApiTests.cs` (`WebApplicationFactory`, SQLite, reloj fijo) con una prueba por escenario de `specs/seguimiento-academico/spec.md`: HU-24.1 E1 a E8 y HU-24.2 E1, E3, E4, E5 y E6. También verifica que el Outbox contiene `ReporteAcademicoRegistradoV1` con `Tardio` correcto y `DecisionRegistradaV1`. Verificación: `dotnet test services/Ascenso.S5.SeguimientoAcademico/tests/Integration` en verde.

## 7. Despliegue, gateway e integración del equipo

- [x] 7.1 Agregar S5 a `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh` (`ConnectionStrings__SeguimientoDb`, rol `s5_seguimiento_migrator`) y actualizar el mensaje final. Verificación: los scripts migran S1 a S6 sin errores sobre una base local limpia.
- [x] 7.2 Comprobar en `gateway/tests/GatewayRoutingTests.cs` que `/api/v1/seguimiento/**` y `/api/v1/reportes-academicos/**` van a `cluster-s5`, y agregar los casos si faltan. Verificación: `dotnet test gateway/tests` en verde.
- [x] 7.3 Crear `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md` con los pendientes: Jesús (eventos de periodo registrado y de convenio con `ViaDatosAcademicos`, conflicto HU-24.2 E2 ↔ DDD #9), Daniel (relación `PostulanteId` ↔ `UsuarioId`, nombre de la persona, consumo de `ReporteAcademicoRegistradoV1` para el correo de alerta) y frontend (cabecera `X-Actor-Universidad-Id` en la BFF). Verificación: revisión del documento en el PR.
- [x] 7.4 Ejecutar la verificación completa: `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --configuration Release --no-build` y `openspec validate --all --strict`. Verificación: build y pruebas en verde, y validación sin errores.

## Workflow follow-up

- Avisar al equipo del cambio en `BecaActivadaV1` (`Ascenso.Contracts`) antes de fusionar, porque exige acuerdo de todos.
- Archivar el cambio con `openspec archive registrar-reporte-academico` dentro del mismo pull request, con las tareas completas y las pruebas en verde.
