# Design

## Context

`Ascenso.S6.ComunicacionesReporteria` (S6) ya cuenta con:
- Persistencia transaccional en PostgreSQL bajo el schema `s6_comunicaciones` (`ComunicacionesDbContext`, migraciones EF Core, configuración explícita de versión según ADR-25 y pruebas de arquitectura que exigen que toda raíz de agregado herede `RaizDeAgregado<Guid>`).
- Proyección local de correlación en PostgreSQL (`s6_comunicaciones.notif_correlacion_referencias`, `CorrelacionReferenciaNotificacionEntidad`) alimentada por `ManejadorEventosNotificaciones` mediante `LectorEventoIntegracion.cs`, donde ya se registran referencias de `POSTULACION`, `OFERTA` y `BECA` con `PostulanteId`, `ProgramaId`, `CicloId` y `EstadoActual` sin consultar schemas de S3 ni S4.
- Infraestructura HTTP en `Api/Endpoints/ComunicacionesHttpHelpers.cs` con resolución de actor (`ActorSolicitudComunicaciones`: `UsuarioId`, `Rol`, `ProgramasAsignados`), paginación y mapeo centralizado de `ExcepcionDeDominio` (`ACCESO_DENEGADO_*` → `403`, `*_NO_ENCONTRADA` → `404`, `PAGINACION_INVALIDA` → `400`, demás reglas → `422`) y `DbUpdateConcurrencyException` → `409 Conflict`.
- Ausencia actual de SignalR, del agregado `Consulta` y de los endpoints completos de mensajería en S6. En `contracts/openapi.yaml`, `GET /api/v1/consultas` actualmente devuelve un único `ConsultaRegistrada` y faltan las rutas de detalle, respuesta y cierre.

## Goals / Non-Goals

**Goals:**
- Implementar el agregado raíz `Consulta : RaizDeAgregado<Guid>` con entidad hija `MensajeConsulta` y objeto de valor `SujetoOpcional` (`SujetoConsulta`), respetando `DDD_v3.3.md` §14, §15.6, **ADR-02**, **ADR-05**, **ADR-06**, **ADR-15**, **ADR-16**, **ADR-25** y **ADR-28**.
- Aplicar autorización en los datos (postulante/becario solo ve sus consultas y sus referencias propias; coordinador solo ve, responde y cierra consultas de sus programas) con todos los mensajes literales exigidos por **HU-32.1** y **HU-32.2**.
- Reutilizar `notif_correlacion_referencias` y `LectorEventoIntegracion.cs` para validar pertenencia de postulaciones (S3) y becas (S4, incluidas `Inactiva` por **R30**) sin acceder a schemas externos ni agregar llamadas síncronas.
- Habilitar avisos en tiempo real mediante SignalR (`NotificacionesHub` en `/hubs/comunicaciones`) usando exclusivamente `Microsoft.AspNetCore.SignalR` incluido en el SDK web de .NET 10.
- Agregar la migración EF Core en `ComunicacionesDbContext`, exponer `Api/Endpoints/ConsultasEndpoints.cs`, actualizar `contracts/openapi.yaml` y registrar los nuevos puertos/adaptadores en `CATALOGO_PUERTOS_ADAPTADORES.csv`.

**Non-Goals:**
- Modificar `S1`, `S2`, `S3`, `S4`, `S5`, `Ascenso.Contracts`, `Ascenso.SharedKernel` o `Directory.Packages.props`.
- Implementar pantallas en `frontend/` ni cambios en `gateway/` (YARP).
- Soportar archivos adjuntos en consultas ni usar Firebase Storage o Firebase Realtime Database (explícitamente prohibido para RF-32 por `ADR-06` y Anexo A).
- Emitir `RegistroDecision` / `DecisionRegistradaV1` por consultas (Anexo A de HU-32.2 aclara que mensajería no constituye una decisión sobre beca de RF-35).

## Decisions

### 1. Modelo de dominio (`Ascenso.S6.ComunicacionesReporteria.Domain`)
Se alinea con `DDD_v3.3.md` §14 y §15.6:
- **Agregado raíz `Consulta : RaizDeAgregado<Guid>`:**
  - Propiedades: `Id`, `Version` (heredada de `RaizDeAgregado<Guid>`, **ADR-25**), `AutorUsuarioId: Guid`, `ProgramaId: Guid`, `Asunto: string`, `Estado: EstadoConsulta` (`ABIERTA`, `RESPONDIDA`, `CERRADA`), `Sujeto: SujetoOpcional?` (multiplicidad `0..1`, **R44**), `CreadaEnUtc: DateTimeOffset`, `ActualizadaEnUtc: DateTimeOffset`, `CerradaEnUtc: DateTimeOffset?`, y colección encapsulada `IReadOnlyCollection<MensajeConsulta> Mensajes`.
  - Fábrica `Consulta.Crear(...)`: valida asunto y mensaje no vacíos (sin espacios solamente), asigna `EstadoConsulta.ABIERTA`, agrega el mensaje inicial como texto plano literal (anti-XSS: no interpreta ni transforma HTML/scripts, se almacena literal y se serializa como JSON), registra `CreadaEnUtc` / `ActualizadaEnUtc` con `IRelojNegocio` inyectado y deja `Version = 1`.
  - `Responder(Guid autorUsuarioId, string autorRol, string texto, DateTimeOffset ahoraUtc)`:
    - Rechaza texto nulo/vacío con `ExcepcionDeDominio("Escribe una respuesta antes de enviarla.", CodigoRespuestaVacia)`.
    - Rechaza responder sobre una consulta en estado `CERRADA` (`CodigoConsultaCerrada`).
    - Agrega una nueva instancia de `MensajeConsulta`, transiciona `Estado` a `EstadoConsulta.RESPONDIDA` (si ya estaba `RESPONDIDA`, mantiene `RESPONDIDA` permitiendo respuestas adicionales de seguimiento), actualiza `ActualizadaEnUtc` e invoca **`IncrementarVersion()`** (**ADR-25**, obligatorio incluso cuando el cambio ocurre sobre una entidad hija).
  - `Cerrar(DateTimeOffset ahoraUtc)`:
    - Transiciona `Estado` a `EstadoConsulta.CERRADA` (rechaza si ya está `CERRADA`), establece `CerradaEnUtc = ahoraUtc`, `ActualizadaEnUtc = ahoraUtc` e invoca **`IncrementarVersion()`** (**ADR-25**).
- **Entidad hija `MensajeConsulta`:** `Id: Guid`, `ConsultaId: Guid`, `AutorUsuarioId: Guid`, `AutorRol: string`, `Texto: string` (texto plano), `EnviadoEnUtc: DateTimeOffset`.
- **Objeto de valor `SujetoOpcional`:** `Tipo: TipoSujetoConsulta` (`POSTULACION`, `BECA`), `ReferenciaId: Guid`.
- **Servicio de dominio `PoliticaAccesoConsultas`:**
  - `ExigirTitularOCoordinadorDePrograma(...)`: valida que el postulante/becario sea `Consulta.AutorUsuarioId`, o que el coordinador tenga `Consulta.ProgramaId` en `ProgramasAsignados`; si es coordinador de otro programa lanza `ExcepcionDeDominio("No tienes permiso para gestionar este programa.", "ACCESO_DENEGADO_CONSULTAS")`.
  - `ExigirCoordinadorDePrograma(...)`: restringe respuesta y cierre al coordinador cuyo alcance incluya `Consulta.ProgramaId`, lanzando `"No tienes permiso para gestionar este programa."` (`403 Forbidden`).
  - `ExigirReferenciaPropia(...)`: bloquea referencias ajenas lanzando `ExcepcionDeDominio(..., "ACCESO_DENEGADO_CONSULTAS")` (`403 Forbidden`).
- **Actualización de prueba de arquitectura:** incorporar `typeof(Consulta)` al listado `raicesEsperadas` de `ArquitecturaComunicacionesTests.cs`.

### 2. Reutilización de proyección/correlación local en S6 y manejo de R30 y R44
- **Sin acceso a schemas de S3/S4 ni llamadas síncronas nuevas (ADR-02, ADR-05):** se reutiliza `s6_comunicaciones.notif_correlacion_referencias` poblada por `ManejadorEventosNotificaciones` + `LectorEventoIntegracion.cs`.
- **Puerto `IConsultaReferenciasConsultas` (Application) / `ConsultaReferenciasLocalAdapter` (Infrastructure):**
  - `ListarReferenciasPorUsuarioAsync(Guid usuarioId, CancellationToken ct)`: retorna todas las entradas `POSTULACION` y `BECA` del usuario (incluyendo becas en estado `Inactiva`, **R30**).
  - `ObtenerReferenciaAsync(TipoSujetoConsulta tipo, Guid referenciaId, CancellationToken ct)`: retorna titular (`PostulanteId`), `ProgramaId` y `EstadoActual` para validar propiedad y resolver el programa.
- **Suscripción y manejo explícito de `BecaInactivada.v1` (R30, HU-32.1 Escenario 8):** agregar explícitamente el routing key `"BecaInactivada.v1"` a `RoutingKeysSoportadas` y su manejo en `ManejadorEventosNotificaciones` deserializando `Ascenso.Contracts.Eventos.BecaInactivadaV1` mediante `LectorEventoIntegracion.cs` con idempotencia en `InboxMessages`, para actualizar `s6_comunicaciones.notif_correlacion_referencias` con `TipoReferencia = "BECA"`, `ReferenciaId = evento.BecaId`, `PostulanteId = evento.PostulanteId`, `ProgramaId = evento.ProgramaId` y `EstadoActual = "Inactiva"`. `ConsultaReferenciasLocalAdapter` incluye todas las becas propias en estado `"Inactiva"` como referencias elegibles para asociar consultas.
- **Regla de elegibilidad y sujeto opcional (HU-32.1 + R44 / B6):**
  - Antes de crear la consulta, el handler verifica con `IConsultaReferenciasConsultas.ListarReferenciasPorUsuarioAsync(actor.UsuarioId)` que el usuario tenga al menos una postulación o beca. Si la lista está vacía, lanza `ExcepcionDeDominio("Para enviar una consulta necesitas tener una postulación o una beca.", "SIN_POSTULACION_NI_BECA")` (`422`).
  - Si el comando incluye `sujeto` (`tipo`: `POSTULACION` o `BECA`, `referenciaId`): se busca en `IConsultaReferenciasConsultas`. Si no existe se devuelve `404`; si `PostulanteId != actor.UsuarioId` se lanza `ACCESO_DENEGADO_CONSULTAS` (`403`); si es propia, se fija `SujetoOpcional` y se deriva `ProgramaId` de la referencia.
  - Si el comando omite `sujeto` (**R44** / excepción v1.3 sobre B6): la consulta se crea con `Sujeto = null`. Para garantizar el aislamiento por programa del coordinador (**HU-32.2**), el `ProgramaId` se toma del `programaId` opcional validado contra los programas de las referencias propias del usuario, o se infiere automáticamente si todas las referencias del usuario pertenecen a un único programa (si el usuario tiene referencias en varios programas y no indica `sujeto` ni `programaId`, se devuelve `422` indicando especificar programa o referencia).

### 3. Persistencia transaccional en PostgreSQL (`s6_comunicaciones`) y control de concurrencia (ADR-06, ADR-16, ADR-25)
- **Prohibición de Firebase:** todo el contenido de `Consulta` y `MensajeConsulta` vive exclusivamente en PostgreSQL (`s6_comunicaciones.consultas` y `s6_comunicaciones.consulta_mensajes`).
- **Configuración EF Core en `ComunicacionesDbContext`:**
  - `consultas`: PK `id` (`ValueGeneratedNever()`), `version` configurada con `ConfigurarVersionExplicita<Consulta, Guid>()`, columnas `autor_usuario_id`, `programa_id`, `asunto`, `estado` (string), `sujeto_tipo` (string nullable), `sujeto_referencia_id` (uuid nullable), `creada_en_utc`, `actualizada_en_utc`, `cerrada_en_utc`. Índices en `(autor_usuario_id, actualizada_en_utc)` y `(programa_id, estado, actualizada_en_utc)`.
  - `consulta_mensajes`: PK `id` (`ValueGeneratedNever()`), FK `consulta_id` con borrado en cascada, `autor_usuario_id`, `autor_rol`, `texto`, `enviado_en_utc`. Índice en `(consulta_id, enviado_en_utc)`.
  - Nueva migración EF Core `AgregarModuloConsultas` generada sobre `ComunicacionesDbContext`.
- **Control de concurrencia optimista (`409 Conflict`):**
  - Los comandos `ResponderConsultaCommand` y `CerrarConsultaCommand` aceptan `VersionEsperada: int?`. Si se informa y difiere de `consulta.Version`, el handler lanza un conflicto de concurrencia mapeado a `409 Conflict` (`CONCURRENCIA_CONFLICTO`).
  - Además, al persistir con `SaveChangesAsync`, EF Core verifica el token `Version` en la cláusula `WHERE`; ante colisión simultánea entre dos coordinadores, `DbUpdateConcurrencyException` es traducida automáticamente a `409 Conflict` por `ComunicacionesHttpHelpers.MapearExcepcionDeDominio`, evitando pérdida silenciosa de respuestas o estados contradictorios (HU-32.2 Escenario 7).

### 4. Tiempo real con SignalR (`NotificacionesHub` en `/hubs/comunicaciones`, ADR-15 y ADR-28)
- **Sin paquetes externos:** `Microsoft.AspNetCore.SignalR` forma parte de `Microsoft.NET.Sdk.Web` en .NET 10, por lo que no se modifica `Directory.Packages.props` ni se agregan dependencias NuGet.
- **Hub `NotificacionesHub`** (en `Api/Hubs/NotificacionesHub.cs`, mapeado en `Program.cs` con `app.MapHub<NotificacionesHub>("/hubs/comunicaciones")`):
  - Registra `builder.Services.AddSignalR();`.
  - Métodos de suscripción autenticados/autorizados (`UnirseAConsulta(Guid consultaId)`, `SalirDeConsulta(Guid consultaId)`): validan el actor y su permiso sobre `consultaId` (titular o coordinador del programa) antes de agregar la conexión al grupo `consulta:{consultaId}`.
  - Al conectarse, las sesiones autorizadas también pueden recibir avisos en su grupo de usuario `usuario:{usuarioId}`.
- **Puerto `INotificadorTiempoRealConsultas` (Application) / `NotificadorTiempoRealSignalR` (Api/Infrastructure):**
  - Tras confirmar la transacción en PostgreSQL (`SaveChangesAsync`), emite avisos ligeros de cambio (`ConsultaCreada`, `RespuestaRegistrada`, `ConsultaCerrada`) con `consultaId`, `estado`, `version`, `mensaje` (cuando aplica) y `actualizadaEnUtc`.
  - Cumple **ADR-15** y **ADR-28**: SignalR solo transporta avisos de cambio, nunca actúa como almacenamiento autoritativo; ante reconexión del cliente Next.js (vía YARP con token de corta vigencia del BFF), el cliente vuelve a consultar `GET /api/v1/consultas/{consultaId}`.

### 5. Endpoints HTTP, OpenAPI y Catálogo de Puertos
- **Endpoints modulares en `Api/Endpoints/ConsultasEndpoints.cs`:**
  - `GET /api/v1/consultas`: bandeja paginada (`pagina`, `tamanoPagina`, filtro opcional `estado` y `programaId`). Filtra en la consulta a base de datos por `AutorUsuarioId` (postulante/becario) o por `ProgramasAsignados` (coordinador). Devuelve `{ items, pagina, tamanoPagina, total }`.
  - `POST /api/v1/consultas`: crea una nueva consulta (`201 Created`).
  - `GET /api/v1/consultas/{consultaId}`: devuelve cabecera, sujeto opcional, `version` y lista cronológica de `mensajes` (`200 OK`, `403`, `404`).
  - `POST /api/v1/consultas/{consultaId}/responder`: registra respuesta del coordinador (`200 OK`, `403`, `404`, `409`, `422`).
  - `POST /api/v1/consultas/{consultaId}/cerrar`: cierra la consulta (`200 OK`, `403`, `404`, `409`, `422`).
- **Actualización de `contracts/openapi.yaml`:**
  - Corregir `GET /api/v1/consultas` (hoy devuelve un único `ConsultaRegistrada`) para devolver el esquema paginado `BandejaConsultasPaginada` (`items`, `pagina`, `tamanoPagina`, `total`).
  - Ampliar `RegistrarConsultaCommand` con `sujeto` opcional (`tipo`, `referenciaId`) y `programaId` opcional (respetando **R44**).
  - Agregar rutas y esquemas para `GET /api/v1/consultas/{consultaId}`, `POST /api/v1/consultas/{consultaId}/responder` y `POST /api/v1/consultas/{consultaId}/cerrar` con respuestas `200/201/400/401/403/404/409/422`.
- **Actualización de `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv`:**
  - Registrar `IRepositorioConsultas`, `IConsultaReferenciasConsultas` y `INotificadorTiempoRealConsultas` con sus adaptadores en S6.
- **Eventos de integración:** este cambio no crea ni modifica eventos en `Ascenso.Contracts`. Reutiliza exclusivamente el consumo existente en S6 (`LectorEventoIntegracion.cs`).

## Risks / Trade-offs

- **Consistencia eventual de `notif_correlacion_referencias`:** dado que S6 no puede consultar síncronamente ni leer schemas de S3/S4 (ADR-02, ADR-05), una postulación o beca recién creada depende de que su evento de integración ya haya sido proyectado en `s6_comunicaciones.notif_correlacion_referencias`. *Mitigación:* la proyección es idempotente y ya opera sobre RabbitMQ + Inbox en S6; las pruebas de integración verificarán el flujo completo desde eventos proyectados.
- **Conflicto optimista (`409 Conflict`) en respuestas simultáneas:** ante dos coordinadores respondiendo al mismo tiempo con la misma `Version`, el segundo recibe `409 Conflict` en lugar de fusionar silenciosamente. *Mitigación:* protege la invariante de consistencia de ADR-25 y permite al cliente refrescar el hilo actualizado (vía SignalR o `GET`) y reenviar sin perder ninguna respuesta.
- **Ruptura de contrato en `GET /api/v1/consultas`:** corregir el esquema de `ConsultaRegistrada` único a bandeja paginada es un cambio incompatible sobre el contrato stub v1.3, pero necesario porque el frontend todavía no consume este endpoint y la especificación actual no permite listar múltiples consultas.

## Preguntas Abiertas (Anexo B y Pendientes v1.3)

Las siguientes preguntas permanecen abiertas y **no** se fijan como requisitos cerrados en `specs/consultas/spec.md` hasta recibir definición formal del cliente o del profesor:

### General (Anexo B — Pregunta #2)
- **Anexo B #2:** ¿Qué puede ver y hacer cada rol? Falta la tabla completa de permisos de coordinador, evaluador, administrador financiero, Dirección y enlace de universidad (afecta escenarios de permisos transversales).

### HU-32.1 (Anexo B — 5 preguntas abiertas)
1. **Anexo B · HU-32.1 #1:** ¿Se permite enviar una consulta asociada a una postulación ya cerrada (*Retirada*, *Rechazada*, *No elegible*) o a una beca en estado final (*Concluida*, *Revocada*)? RF-32 no lo restringe ni lo habilita. *(Diseño actual: no bloquea estados históricos mientras figuren como referencias propias del usuario en S6, hasta confirmación).*
2. **Anexo B · HU-32.1 #2:** ¿Hay un límite de longitud o de formato para el mensaje de una consulta, y puede adjuntarse un archivo? RF-32 no lo define; si se admitieran adjuntos, habría que decidir si van a Firebase Storage. *(Diseño actual: solo texto plano sin adjuntos).*
3. **Anexo B · HU-32.1 #3:** ¿Puede el postulante o becario editar o eliminar una consulta ya enviada? *(Diseño actual: no se exponen operaciones de edición ni eliminación).*
4. **Anexo B · HU-32.1 #4:** ¿Las consultas generan notificación al coordinador por los canales de RF-29, o solo aparecen en su lista de consultas (HU-32.2)? *(Diseño actual: aparecen en la lista y emiten aviso en tiempo real por SignalR; no disparan correo/SMS automático de RF-29).*
5. **Anexo B · HU-32.1 #5:** ¿Cuál es el texto exacto del aviso cuando se intenta enviar una consulta vacía? HU-32.2 fija `"Escribe una respuesta antes de enviarla."`, mientras que HU-32.1 FA-2 solo indica pedir escribir el mensaje.

### HU-32.2 (Anexo B — 5 preguntas abiertas)
1. **Anexo B · HU-32.2 #1:** ¿Puede el postulante o becario cerrar su propia consulta? *(Diseño actual: solo el coordinador del programa puede cerrar, acorde a los escenarios de HU-32.2).*
2. **Anexo B · HU-32.2 #2:** ¿Una consulta respondida o cerrada vuelve a abierta cuando la persona escribe de nuevo, o se abre una consulta nueva? *(Diseño actual: una consulta `CERRADA` no admite nuevas respuestas y requiere abrir una consulta nueva).*
3. **Anexo B · HU-32.2 #3:** ¿Qué debe ver el segundo coordinador cuando otro acaba de responder o cerrar la misma consulta: un aviso de que el caso cambió, o se acepta su respuesta sin más? *(Diseño actual: el backend responde `409 Conflict` por control de concurrencia optimista ADR-25 para que el cliente recargue y no pierda datos).*
4. **Anexo B · HU-32.2 #4:** ¿Además del coordinador del programa, quién del equipo de la Fundación puede responder o cerrar consultas (dirección, finanzas, soporte)? RF-32 dice "el equipo de la Fundación" sin precisar roles adicionales. *(Diseño actual: restringido al coordinador del programa según los escenarios de HU-32.2).*
5. **Anexo B · HU-32.2 #5:** ¿El historial de una consulta debe conservarse como registro no editable ni eliminable, al modo de RF-35, o admite depuración? *(Diseño actual: solo inserción de mensajes sin endpoints de edición/borrado, sin acoplarlo a `RegistroDecision` de RF-35).*

### Pendiente arquitectónico (Profesor — `pendientes-v1.3.md`)
- **B10 (al profesor):** SignalR no figura en la lámina de decisiones obligatorias; pendiente de confirmación formal por el profesor, manteniéndose **ADR-15** vigente mientras tanto.
