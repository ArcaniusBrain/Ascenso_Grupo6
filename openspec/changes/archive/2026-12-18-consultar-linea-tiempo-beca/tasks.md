# Tasks

Todas las rutas de código son relativas a `services/Ascenso.S6.ComunicacionesReporteria/`, salvo que se indique otra.

## 1. Domain

- [x] 1.1 Crear `Ascenso.S6.ComunicacionesReporteria.Domain/Modelos/LineaTiempoBeca.cs` con:
  - `CabeceraLineaTiempoBeca` y su método `Completar`, que solo llena valores nulos y nunca sobrescribe uno conocido;
  - `EventoLineaTiempo`;
  - los enums `CategoriaEventoLineaTiempo` y `AudienciaLineaTiempo`.

  Ver la decisión 3 del diseño. Verificación: en `tests/Ascenso.S6.ComunicacionesReporteria.UnitTests/LineaTiempoBecaDominioTests.cs`, pruebas de que `Completar` llena el titular que faltaba, no cambia un `ProgramaId` ya conocido e informa cuando hay un conflicto.
- [x] 1.2 Crear `Domain/Servicios/CatalogoEventosLineaTiempo.cs` con la tabla de la decisión 2:
  - `OFERTA_ACEPTADA` con `becaId` se trata como `OTORGAMIENTO`;
  - cualquier tipo con sujeto `BECA` que no esté en el catálogo va a `OTRO` con su texto original;
  - `DATOS_PAGO_*` y las decisiones de postulación no son relevantes.

  Verificación: pruebas unitarias por categoría. Una de ellas usa un tipo futuro desconocido y comprueba que se conserva.
- [x] 1.3 Crear `Domain/Servicios/OrdenLineaTiempo.cs`: orden por `OcurridoEnUtc` ascendente, desempate por rango de categoría (el otorgamiento primero) y después por `RegistroDecisionId`. Conversión a `-04:00` con `RelojSistemaCaracas.ConvertirACaracas`. Verificación: pruebas unitarias:
  - «Línea de tiempo con varios eventos»: siete eventos sembrados desordenados quedan en orden cronológico;
  - un otorgamiento y una activación con el mismo instante quedan con el otorgamiento primero.
- [x] 1.4 Crear `Domain/Servicios/PoliticaAccesoLineaTiempo.cs` según la decisión 6:
  - BECARIO, solo becas con su titular;
  - COORDINADOR, solo becas de sus programas asignados;
  - cualquier otro rol, acceso denegado;
  - una cabecera incompleta se trata como no visible.

  Verificación: pruebas unitarias con los nombres «Beca de otra persona», «Coordinador de un programa ajeno» y «Becario con más de una beca» (solo aparecen sus dos becas), más DIRECCION, FINANZAS y ENLACE_UNIVERSIDAD denegados.
- [x] 1.5 Crear `Domain/Servicios/PoliticaDetalleEventoLineaTiempo.cs` con la lista blanca por tipo y audiencia de la decisión 7. Nunca devuelve claves fuera de la lista ni el JSON crudo, y para el becario oculta la `justificacion` salvo en `SUSPENSION`. Verificación: pruebas unitarias:
  - «Detalle de un evento de desembolso» muestra el monto;
  - «Detalle de un evento de reporte académico» muestra el periodo;
  - «Beca que quedó Inactiva» muestra el motivo;
  - «Mismos eventos que el coordinador» comprueba que el becario recibe la misma cantidad de eventos, con la misma fecha y el mismo tipo;
  - una clave inesperada en `DatosResumenJson` no aparece;
  - la justificación de una reanudación no llega al becario.

  `dotnet test services/Ascenso.S6.ComunicacionesReporteria/tests/Ascenso.S6.ComunicacionesReporteria.UnitTests` en verde.

## 2. Application

- [x] 2.1 Agregar en `Ascenso.S6.ComunicacionesReporteria.Application/Puertos/` dos puertos (decisión 3):
  - `IProyeccionLineaTiempo`, que inserta el evento de forma idempotente, completa la cabecera y registra y consulta el Inbox;
  - `IConsultaLineaTiempo`, que lista las becas consultables según el alcance y pagina, obtiene la cabecera y la página de eventos con el alcance aplicado, y obtiene un evento con el alcance aplicado.

  Ninguno expone operaciones de modificación o borrado de eventos. Verificación: en `tests/Ascenso.S6.ComunicacionesReporteria.ArchitectureTests/ArquitecturaComunicacionesTests.cs`, una prueba de que los puertos y los casos de uso de `LineaTiempo` no dependen de EF Core, RabbitMQ ni MongoDB.
- [x] 2.2 Crear `Application/CasosDeUso/LineaTiempo/` con:
  - `ListarBecasConsultablesQuery`, `ObtenerLineaTiempoBecaQuery` y `ObtenerEventoLineaTiempoQuery`, con handlers MediatR 12.5.0 delgados que resuelven el alcance, llaman al puerto y aplican el detalle;
  - la validación de paginación (`pagina ≥ 1`, `tamanoPagina` entre 1 y 200, 50 por defecto);
  - el resultado «no encontrado» uniforme de la decisión 6.

  Verificación: en `tests/.../UnitTests/LineaTiempoHandlersTests.cs`, con dobles de los puertos:
  - «Beca recién otorgada» devuelve un solo evento;
  - «Línea de tiempo propia» devuelve cuatro eventos;
  - una beca ajena da «no encontrado»;
  - una paginación fuera de rango da error de validación;
  - un rol no habilitado da acceso denegado.

## 3. Infrastructure

- [x] 3.1 Infraestructura MongoDB compartida con RF-34 (decisión 3). Si `generar-reporte-institucional` ya se aplicó en `main` o en esta rama, **reutilizar** sus paquetes, opciones y registro sin duplicarlos. Si este cambio se aplica primero, hacer aquí la tarea 4.1 de RF-34:
  - agregar `MongoDB.Driver` y `Testcontainers.MongoDb` a `Directory.Packages.props`, referenciados solo por `S6.Infrastructure` y las pruebas de integración de S6;
  - agregar las opciones `LecturaMongo` (`ConnectionString`, `Database`) en `appsettings.json`, sin secretos;
  - agregar `S6_MONGO_CONNECTION_STRING` en `deploy/.env.example`;
  - registrar `IMongoClient` e `IMongoDatabase` en `DependencyInjection.cs`;
  - extender `ArquitecturaComunicacionesTests`: `Domain` y `Application` sin `MongoDB.*`.

  Verificación: `dotnet build Ascenso.sln --configuration Release` en verde, sin entradas duplicadas en `Directory.Packages.props` ni en DI, y `git grep` sin credenciales reales.
- [x] 3.2 Crear `Infrastructure/Lectura/LineaTiempo/LineaTiempoMongo.cs` con `ProyeccionLineaTiempoMongo` y `ConsultaLineaTiempoMongo`, que implementan `IProyeccionLineaTiempo` e `IConsultaLineaTiempo` sobre las colecciones `linea_tiempo_beca`, `linea_tiempo_beca_cabeceras` y `lt_inbox`, con los índices de la decisión 3 creados al arrancar. Detalles:
  - *upsert* del evento por `_id = registroDecisionId`;
  - la cabecera se completa con `$ifNull`;
  - `cantidadEventos` y `estadoActual` se calculan al listar, con una agregación sobre los eventos;
  - el filtro de alcance va en la consulta a MongoDB;
  - el orden es `{ ocurridoEnUtc: 1, rangoCategoria: 1, _id: 1 }` con `skip`/`limit`.

  Registrarlos en `DependencyInjection.cs`. Verificación: en `tests/.../IntegrationTests/LineaTiempoMongoTests.cs`, con `Testcontainers.MongoDb` (el mismo *fixture* que RF-34, si ya existe):
  - los índices existen;
  - la página 2 de 60 eventos con tamaño 50 trae 10, en orden;
  - el coordinador sin el programa asignado obtiene una lista vacía;
  - el becario solo ve sus becas;
  - insertar dos veces el mismo `registroDecisionId` deja un documento y `cantidadEventos = 1`.
- [x] 3.3 Crear `Infrastructure/Mensajeria/ProyectorLineaTiempoBeca.cs` (consumidor `s6.linea-tiempo-beca`) según las decisiones 2 a 4:
  - consulta previa a `lt_inbox`;
  - sobre o *payload*;
  - filtro de la decisión 2;
  - cabecera parcial;
  - efecto idempotente y, **después**, la marca en `lt_inbox`;
  - resultados `PROCESADO`, `DUPLICADO_OMITIDO` y `EVENTO_NO_RELEVANTE`.

  Verificación: en `tests/.../IntegrationTests/ProyectorLineaTiempoBecaTests.cs` (Testcontainers MongoDB):
  - un `OFERTA_ACEPTADA` con `becaId` (JSON igual al que genera `UnidadAtomicaDecisiones.CrearOutboxParaDecision`) crea la cabecera y el otorgamiento;
  - repetir el mismo `eventId` devuelve `DUPLICADO_OMITIDO` sin duplicar documentos;
  - reprocesar un evento cuyo efecto se aplicó pero sin marca Inbox no duplica nada;
  - una `SUSPENSION` sin titular, llegada antes del otorgamiento, queda invisible para el becario hasta que llega el otorgamiento;
  - un `REPORTE_ACADEMICO` de S5 y un `CUMPLIMIENTO_EVALUADO` se proyectan;
  - un `DATOS_PAGO_MODIFICADOS` y un `RETIRO` de postulación devuelven `EVENTO_NO_RELEVANTE` sin marca Inbox.
- [x] 3.4 Crear `Infrastructure/Mensajeria/ConsumidorLineaTiempoBecaRabbitMqWorker.cs`: cola durable `s6.linea-tiempo-beca` enlazada a la *routing key* `DecisionRegistradaV1` en `ascenso.eventos`, con el mismo patrón de *ack*/*nack* que `ConsumidorEventosImpactoRabbitMqWorker` y desactivado si `RabbitMq:Host` está vacío. Registrar el proyector y el *worker*. Verificación:
  - S6 arranca sin *broker* y sin MongoDB configurado (la prueba de `/health` existente sigue en verde);
  - `dotnet build Ascenso.sln --configuration Release` sin advertencias nuevas.

## 4. Api

- [x] 4.1 Mapear en `Ascenso.S6.ComunicacionesReporteria.Api/Program.cs` las tres rutas GET de la decisión 8, con `ResolverActor`, respuestas tipadas con `actualizadoEnUtc` y `ProblemDetails` `400`, `401`, `403` y `404`. Verificación: en `tests/.../IntegrationTests/LineaTiempoBecaApiTests.cs`, con `WebApplicationFactory`, reloj fijo y eventos sembrados por el proyector, una prueba por escenario de `specs/becas/spec.md` con su nombre:
  - «Línea de tiempo con varios eventos»;
  - «Beca recién otorgada»;
  - «Detalle de un evento de desembolso»;
  - «Detalle de un evento de reporte académico»;
  - «Beca que quedó Inactiva»;
  - «Línea de tiempo propia»;
  - «Mismos eventos que el coordinador»;
  - «Beca de otra persona» (`404`);
  - «Becario con más de una beca» (la lista trae dos becas);
  - «Coordinador de un programa ajeno» (`404`, y la beca no está en la lista).
- [x] 4.2 Probar que los eventos son de solo lectura: `PUT`, `PATCH`, `POST` y `DELETE` sobre `/api/v1/lineas-tiempo/becas/{becaId}/eventos/{eventoId}` responden `405`, y el evento sigue igual. Verificación: pruebas «Eventos no editables» e «Intento de modificar un evento por otra vía» en `LineaTiempoBecaApiTests.cs`. `dotnet test services/Ascenso.S6.ComunicacionesReporteria/tests/Ascenso.S6.ComunicacionesReporteria.IntegrationTests` en verde.
- [x] 4.3 Agregar la ruta `s6-lineas-tiempo` (`/api/v1/lineas-tiempo/{**catch-all}` → `cluster-s6`) en `gateway/Ascenso.Gateway/appsettings.json`. Verificación: un nuevo `InlineData("/api/v1/lineas-tiempo/becas/123", "http://s6-comunicaciones:5106/api/v1/lineas-tiempo/becas/123")` en `gateway/tests/Ascenso.Gateway.Tests/GatewayRoutingTests.cs` pasa. El requisito de enrutamiento por prefijo de `gateway-yarp` no cambia.

## 5. Contratos, catálogos y documentación del equipo

- [x] 5.1 Documentar las tres rutas y sus esquemas (`BecasConsultablesResponse`, `LineaTiempoBecaResponse` y `EventoLineaTiempoResponse`) en `contracts/openapi.yaml`, con *tag* `S6` y los `operationId` de la decisión 9. Verificación: el YAML sigue siendo OpenAPI 3.1 válido, y las pruebas de contratos de `building-blocks/tests` siguen en verde.
- [x] 5.2 Actualizar la fila `DecisionRegistrada.v1` de `contracts/EVENTOS_E_INTERFACES.md` y la fila `DecisionRegistrada` de `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`:
  - la cola `s6.linea-tiempo-beca` con su *routing key* `DecisionRegistradaV1`;
  - el campo `becaId` en `DatosResumenJson` de `OFERTA_ACEPTADA`.

  Agregar las filas `IConsultaLineaTiempo` e `IProyeccionLineaTiempo` (adaptador MongoDB) a `CATALOGO_PUERTOS_ADAPTADORES.csv`. Verificación: los CSV conservan el mismo número de columnas en cada fila.
- [x] 5.3 Crear `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` (o, si RF-34 ya lo creó, agregar ahí) la sección RF-28 (cola, consumidor, rutas y condición de *broker*) y la tabla «Acuerdos pendientes con el equipo (antes de fusionar el PR)». La tabla tiene las columnas # · qué se acuerda · con quién · por qué · estado, y todos los estados en **Pendiente**:
  1. Proyección `linea_tiempo_beca` en MongoDB y rutas `/api/v1/lineas-tiempo/*` en S6. Con Daniel y Diego (base de S6) y Jesús (autor del patrón de proyector de RF-33). Por qué: es un servicio de otros integrantes.
  2. Primer uso de MongoDB en S6, compartido con RF-34: los paquetes `MongoDB.Driver` y `Testcontainers.MongoDb` y la conexión `LecturaMongo`. El cambio que se aplique primero los agrega y el otro los reutiliza (ADR-07, D-14; el pendiente B7 con el profesor sigue abierto). Con todo el equipo. Por qué: `Directory.Packages.props` y la configuración de S6 son compartidos.
  3. Ruta YARP `s6-lineas-tiempo`. Con todo el equipo. Por qué: el gateway es compartido.
  4. Cola propia `s6.linea-tiempo-beca`, independiente del futuro consumidor de `registro_decisiones` (HU-35.2). Con Jesús (RF-35). Por qué: los dos consumen `DecisionRegistradaV1` y no deben pisarse.
  5. Reproyección de decisiones publicadas antes de desplegar los consumidores de S6. Con Jesús y Leonel. Por qué: afecta también a HU-35.2 y a RF-36.

  Agregar el enlace en `README.md` de S6. Verificación: revisión del documento en el PR.
- [x] 5.4 Agregar a `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` la sección RF-28 y su tabla «Acuerdos pendientes con el equipo (antes de fusionar el PR)», con todos los estados en **Pendiente**:
  1. `becaId` en `DatosResumenJson` de `OFERTA_ACEPTADA` como campo del contrato, que no debe renombrarse. Con Leonel (`AceptarOferta`, RF-16) y todo el equipo. Por qué: `Ascenso.Contracts` es compartido y S6 depende de ese campo para el otorgamiento.
  2. Los productores de RF-26 y RF-27 (`INACTIVACION`, `RENOVACION_*`, `PAUSA`, `REACTIVACION`) registran con sujeto `BECA`, `programaId`, `propietarioUsuarioId` y, en `INACTIVACION`, `DatosJson.motivo`. Con Leonel (`Beca` compartido). Por qué: la línea de tiempo y el Escenario 9 dependen de esos datos.
  3. Completar `propietarioUsuarioId` en `SUSPENSION`, `REANUDACION` y `REVOCACION`. Con Leonel y Jesús. Por qué: la línea de tiempo no lo necesita, pero la consulta del caso propio de HU-35.2 sí. Es un ajuste opcional, fuera de este cambio.

  Verificación: revisión del documento en el PR.
- [x] 5.5 En `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md`, actualizar la fila «Daniel (S6 — línea de tiempo, HU-28.1)»: `REPORTE_ACADEMICO` y `CUMPLIMIENTO_EVALUADO` ya se proyectan en `linea_tiempo_beca` (consumidor `s6.linea-tiempo-beca`). Verificación: revisión del documento en el PR.

## 6. Verificación integral

- [x] 6.1 Ejecutar `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --configuration Release --no-build` y `openspec validate --all --strict`. Verificación: compilación y pruebas en verde, y validación sin errores.
- [x] 6.2 Prueba manual con `docker compose` (Postgres, RabbitMQ y MongoDB), S4, S5 y S6 levantados. Pasos: aceptar una oferta, suspender la beca y registrar un reporte académico; después, consultar `GET /api/v1/lineas-tiempo/becas/{becaId}` por el gateway como coordinador y como becario. Verificación: se ven los eventos en orden, y se anotan en el PR la respuesta y el `actualizadoEnUtc`. Hecho el 18-dic-2026 en local (base aislada `ascenso_rf28`, gateway, S2, S4, S5 y S6; reserva S4→S2 con `client_credentials` real): los 4 eventos salen en orden para coordinador y becario, `actualizadoEnUtc` 2026-12-18T04:04:48Z; casos negativos 404/403/401/405 correctos. Referencias locales de S4 sembradas por SQL porque S4 no tiene consumidores que las llenen. Evidencia completa para el PR en `EVIDENCIA_RF28_6.2.md`. Se corrigió además `actualizadoEnUtc` de la lista y del detalle.

## Workflow follow-up

- Las preguntas abiertas 1, 2, 4 y 5 de `design.md` quedaron aceptadas provisionalmente por el usuario el 17-dic-2026 y siguen abiertas para el cliente. La 3 (MongoDB) está resuelta. Antes de fusionar, cerrar los acuerdos de las tareas 5.3 y 5.4.
- Archivar con `openspec archive consultar-linea-tiempo-beca` dentro del mismo PR, antes de fusionarlo, con los acuerdos marcados como **Acordado (fecha, quién)**.
