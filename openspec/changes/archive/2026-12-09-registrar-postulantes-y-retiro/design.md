# Design

## Context

`Ascenso.S3.PostulacionEvaluacion` (`services/Ascenso.S3.PostulacionEvaluacion/`) ya cuenta en `main` con:
- El agregado `CicloPostulacion` y el servicio de dominio `PoliticaVentanaPostulacion` (`RF-02`).
- `PostulacionEvaluacionDbContext` en el schema `s3_postulacion_evaluacion` con tablas `ciclos_postulacion`, `outbox_messages`, `inbox_messages` y `registro_decisiones` (`AppendOnlyRegistroDecisionInterceptor` + `UnidadAtomicaDecisiones`).
- `ConsultorCatalogoS2Http` (`EstadoCircuitoCatalogoS2`, resiliencia manual `ADR-26` sobre `HttpClient`) y `AddOutboxRabbitMqDispatcher<PostulacionEvaluacionDbContext>(configuration, "s3-postulacion-evaluacion")`.
- Minimal APIs en `Program.cs` con manejo uniforme de `ExcepcionDeDominio` y `DbUpdateConcurrencyException` (`409 Conflict`) en formato RFC 9457 `ProblemDetails`.

Este diseño extiende `S3` para soportar `Postulante`, `Postulacion`, `PoliticaDobleBeneficio`, consumidor RabbitMQ/Inbox y cliente HTTP resiliente hacia `S4`, cumpliendo `DDD_v3.3.md` (§9a, §9b, §15.1, §16.1–16.4f, §17, D-3, D-5, D-6, D-7, D-9, D-11, D-12) y los ADRs `ADR-02`, `ADR-12`, `ADR-16`, `ADR-25`, `ADR-26`, `ADR-27` y `ADR-30`.

## Goals / Non-Goals

**Goals:**
- Modelar `Postulante` y `Postulacion` en `Ascenso.S3.PostulacionEvaluacion.Domain` con invariantes puras, versión explícita (`ADR-25`) y máquina de estados explícita (`TransicionesPostulacion`).
- Evaluar las tres capas de prevención de doble beneficio (`PoliticaDobleBeneficio`, `HU-01.2`, `C2`, `C3`, `C17`, `S6`) con consulta síncrona *fail closed* hacia `S4` (`IConsultaBeneficiosPersona` / `ConsultaBeneficiosPersonaHttp`, `R39`/v1.3 §3.2) y consulta de catálogo/matrícula hacia `S2` (`IConsultorCatalogoS2`).
- Procesar de forma idempotente vía RabbitMQ + Inbox los eventos `UsuarioRegistradoV1` (`ADR-30`) y `Oferta*` / `Beca*` de `S4`.
- Garantizar autorización a nivel de campo para datos socioeconómicos (`HU-01.1`) y aislamiento horizontal en perfil y retiro (`HU-01.1`, `HU-05.1`), con trazabilidad inmutable (`RegistroDecision`, `ADR-12`).
- Mantener la solución sin dependencias NuGet nuevas y actualizar `contracts/openapi.yaml` y catálogos CSV en el mismo PR.

**Non-Goals:**
- No modificar `S1`, `S2`, `S4`, `S5`, `S6`, `Ascenso.Contracts`, `Ascenso.SharedKernel`, `contracts/openapi-interno.yaml` ni `Directory.Packages.props` (no se agrega `Stateless` ni `Microsoft.Extensions.Http.Resilience`).
- No implementar carga de archivos en Firebase Storage (`HU-03.1`), verificación de elegibilidad (`HU-04.1`) ni evaluación por comité (`RF-06`–`RF-10`); solo se inicializan los `DocumentoCargado` faltantes y se prepara la estructura de asignaciones para el control de acceso socioeconómico.
- No agregar `PostulacionRecibidaV1` a `Ascenso.Contracts` en este PR (requiere acuerdo transversal de contratos); se emite el evento de dominio interno `PostulacionRecibidaDominio` y `DecisionRegistradaV1` vía Outbox.

## Decisions

### 1. Agregado `Postulante` (`Domain/Agregados/Postulante.cs`)
- **Identidad (`ADR-30` / flujo `16.4f`)**: `Postulante` hereda de `RaizDeAgregado<Guid>` (`Version` explícita, `ADR-25`) con `Id == UsuarioId`. Se crea idempotentemente al consumir `UsuarioRegistradoV1` desde `S1` (fuente de verdad de unicidad de `Cedula`, `R1`).
- **Propiedades y Value Objects**:
  - `Cedula` (`Ascenso.SharedKernel.ValueObjects.Cedula`, normalizada y con índice único en `s3_postulacion_evaluacion.postulantes` como defensa en profundidad).
  - `Contacto` (`Ascenso.SharedKernel.ValueObjects.Contacto`).
  - `UniversidadId: Guid?`, `Condicion: CondicionMatricula?` (`MATRICULADO`, `ADMITIDO`).
  - `PerfilAcademico` (`Carrera: string?`, `PeriodoActual: CodigoPeriodo?`).
  - `DatosSocioeconomicos` (`IngresoFamiliar: decimal?`, `MonedaIngreso: string`, `ComposicionFamiliar: int?`).
- **Guardado parcial y completitud por sección (`HU-01.1`)**:
  - `ActualizarSeccionPersonalAcademica(...)` y `ActualizarSeccionSocioeconomica(...)` permiten persistir datos parciales sin exigir todos los campos al alta.
  - La completitud se calcula dinámicamente (`SeccionPersonalAcademicaCompleta`, `SeccionSocioeconomicaCompleta`, `SeccionesCompletas`) y `ObtenerCamposFaltantes()` devuelve la lista legible para mensajes literales (`"Falta completar: carrera."`, `"Completa tu perfil antes de postular. Falta: ingreso familiar declarado."`).
- **`CopiaPerfil` inmutable (`R22`)**:
  - `Postulante.TomarCopia(DateTimeOffset tomadaEnUtc)` exige `SeccionesCompletas() == true` y produce el Value Object `CopiaPerfil` con `TomadaEnUtc`, `UniversidadId`, `Condicion`, `Carrera`, `PeriodoActual`, `IngresoFamiliar`, `MonedaIngreso` y `ComposicionFamiliar`.
  - **Nota sobre DDD v3.3 §9b**: en el diagrama de `DDD_v3.3.md` §9b `UniversidadId` y `Condicion` residen en `Postulante` y no se listan dentro del recuadro UML de `CopiaPerfil`; en este diseño se copian explícitamente en `CopiaPerfil` para que `HU-01.1` y `HU-04.1` verifiquen universidad aliada y condición sobre la foto congelada al momento de postular sin acoplarse a ediciones posteriores del perfil vivo. No contradice ningún ADR.

### 2. Agregado `Postulacion` y máquina de estados `TransicionesPostulacion`
- **Máquina de estados (`Domain/Agregados/TransicionesPostulacion.cs`)**:
  - Clase estática pura en C# siguiendo exactamente el patrón de `TransicionesBeca` en `S4` (sin `Stateless`):
    - `Permitidas`: `(RECIBIDA, EN_VERIFICACION)`, `(RECIBIDA, RETIRADA)`, `(EN_VERIFICACION, EN_EVALUACION)`, `(EN_VERIFICACION, NO_ELEGIBLE)`, `(EN_VERIFICACION, RETIRADA)`, `(NO_ELEGIBLE, EN_EVALUACION)`, `(EN_EVALUACION, OTORGADA)`, `(EN_EVALUACION, RETIRADA)`, `(EN_EVALUACION, RECHAZADA)`.
    - Helpers: `Permite(EstadoPostulacion origen, EstadoPostulacion destino)`, `EsFinal(EstadoPostulacion estado)`, `PermiteRetiroVoluntario(EstadoPostulacion estado)` (`RECIBIDA` o `EN_VERIFICACION`).
- **Raíz `Postulacion` (`Domain/Agregados/Postulacion.cs`)**:
  - Hereda de `RaizDeAgregado<Guid>` con `Version` explícita (`ADR-25`).
  - Atributos: `PostulanteId`, `CicloId`, `ProgramaId`, `CodigoPeriodo`, `Estado` (`EstadoPostulacion`), `CopiaPerfil`, `FechaPostulacionUtc`, `FechaRetiroUtc`, `MotivoRetiro` (`MotivoRetiro`: `VOLUNTARIO`, `OFERTA_RECHAZADA`, `OFERTA_EXPIRADA` — D-9), `JustificacionRetiro`, `OfertaPendienteId`, colección `Documentos` (`DocumentoCargado` inicializados en `FALTANTE` a partir de los documentos requeridos del `CicloPostulacion` vía fábrica `Postulacion.Crear(...)`, DDD §17) y colección `EvaluadoresAsignados` (para autorización de datos socioeconómicos).
  - **Retiro voluntario (`HU-05.1`)**: `RetirarVoluntariamente(Guid actorUsuarioId, string? justificacion, DateTimeOffset ahoraUtc)` valida titularidad (`actorUsuarioId == PostulanteId`), valida `TransicionesPostulacion.PermiteRetiroVoluntario(Estado)` —si está `EN_EVALUACION` lanza `ExcepcionDeDominio` con mensaje literal `"Tu postulación ya está en evaluación. No se puede retirar."`; en otros estados no retirables lanza `ExcepcionDeDominio` con código `RETIRO_NO_PERMITIDO`—, cambia `Estado = RETIRADA`, `MotivoRetiro = VOLUNTARIO`, `FechaRetiroUtc = ahoraUtc` e incrementa `Version`.
  - **Transiciones desde eventos de `S4`**: `RegistrarOfertaEmitida(Guid ofertaId)`, `RegistrarOfertaAceptada(Guid ofertaId)` (`EN_EVALUACION` → `OTORGADA`) y `RegistrarOfertaCerrada(Guid ofertaId, MotivoRetiro motivo)` (`EN_EVALUACION` → `RETIRADA` con `OFERTA_RECHAZADA` o `OFERTA_EXPIRADA`).
  - **Eventos de dominio**: `PostulacionRecibidaDominio` y `PostulacionRetiradaDominio`.

### 3. Políticas de dominio (`PoliticaDobleBeneficio` y `PoliticaVentanaPostulacion`)
- **Ventana de postulación**: se reutiliza `PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripcionesUniversidad, reloj)` (C4, R20, UTC-4).
- **`PoliticaDobleBeneficio` (`Domain/Servicios/PoliticaDobleBeneficio.cs`)**:
  - Servicio de dominio puro (sin I/O) que evalúa las tres capas de `HU-01.2` (`C2`, `C3`, `C17`, `S6`):
    - Filtra los beneficios del postulante que correspondan al mismo `CodigoPeriodo` y cuyo estado esté en `{ OTORGADA, ACTIVA, SUSPENDIDA, RENOVADA }` (excluye `CONCLUIDA`, `REVOCADA`, `INACTIVA`).
    - **Capa 1 (nivel programa)**: si hay al menos un beneficio activo en el periodo y `!programaDestino.PermiteAcumulacion` → bloquea con código `DOBLE_BENEFICIO_NO_ACUMULABLE` y mensaje literal `"Ya tienes una beca activa en el periodo {codigoPeriodo}. Este programa no permite acumular becas."`.
    - **Capa 2 (nivel Fundación — programas completos)**: si `programaDestino.Alcance == COMPLETO` y existe al menos un beneficio activo con `Alcance == COMPLETO` en ese periodo → bloquea con código `DOBLE_BENEFICIO_PROGRAMA_COMPLETO` (sin que `PermiteAcumulacion` la anule).
    - **Capa 3 (nivel Fundación — tope de matrícula vigente)**: cuando existe costo de matrícula vigente (`costoMatriculaVigente > 0`), calcula `sumaActivas + programaDestino.MontoPeriodo`; si supera `costoMatriculaVigente` → bloquea con código `DOBLE_BENEFICIO_TOPE_MATRICULA`.

### 4. Puertos e integración HTTP síncrona (`S3 → S2` y `S3 → S4`)
- **Ampliación de `IConsultorCatalogoS2` y `ConsultorCatalogoS2Http`**:
  - Se conservan los tres métodos actuales y se agregan:
    - `ObtenerProgramaAsync(Guid programaId, CancellationToken ct)` → `GET /api/v1/programas/{programaId}` (devuelve `ResumenProgramaS2`: existencia, `Alcance`, `PermiteAcumulacion`, `MontoPeriodo`, `Moneda`, restricciones de universidad/carrera).
    - `ObtenerUniversidadAliadaAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct)` → `GET /api/v1/universidades/{universidadId}` (devuelve `ResumenUniversidadS2`: existencia/activa, carreras habilitadas y `CostoMatriculaVigente` para `codigoPeriodo` + moneda).
  - Reutiliza `EstadoCircuitoCatalogoS2` y `EnviarGetConResilienciaAsync` (`ADR-26`, fail closed `503`).
- **Puerto `IConsultaBeneficiosPersona` y `ConsultaBeneficiosPersonaHttp` (`S3 → S4`)**:
  - Interfaz en `Application/Puertos/IConsultaBeneficiosPersona.cs`:
    - `Task<ResultadoBeneficiosPersonaS4> ConsultarBeneficiosVigentesAsync(Guid postulanteId, string codigoPeriodo, CancellationToken ct = default);`
  - Implementación en `Infrastructure/Integracion/ConsultaBeneficiosPersonaHttp.cs` con `EstadoCircuitoBeneficiosS4` (mismo patrón manual que `ConsultorCatalogoS2Http.cs`, `ADR-26`, sin `Microsoft.Extensions.Http.Resilience`):
    - Timeout **3 s** por intento, máximo **2 reintentos** en GET idempotente, circuit breaker **3 fallos → 15 s abierto**, headers de correlación/actor o token `client_credentials` configurable (`Integracion:S4:BaseUrl`, `Integracion:S4:BearerToken`).
    - **Fail closed (`R39` / v1.3 §3.2)**: cualquier timeout, error de red, circuito abierto o respuesta distinta de HTTP `200` lanza `ExcepcionDeDominio` con código `SERVICIO_BENEFICIOS_NO_DISPONIBLE` (mapeado a HTTP `503 Service Unavailable`), rechazando la postulación sin dejarla pendiente.
- **Contrato interno esperado de `S4` para `HU-01.2` (documentación sin modificar `S4` ni `contracts/openapi-interno.yaml`)**:
  - Endpoint definido en `contracts/openapi-interno.yaml`:
    - `GET /internal/v1/beneficios-persona/{personaId}/vigentes` (query opcional `?codigoPeriodo={codigoPeriodo}`), protegido con OAuth2 `client_credentials` y scope `beneficios.consultar`. `personaId` es el `PostulanteId` (UUID opaco, nunca cédula en URL).
  - Contrato actual en `openapi-interno.yaml`:
    ```json
    {
      "tieneBecaActiva": true,
      "consultadoEnUtc": "2026-10-01T14:00:00Z"
    }
    ```
  - Contrato ampliado esperado cuando `S4` implemente el endpoint para soportar las 3 capas de `C2`/`C3`/`S6` manteniendo retrocompatibilidad con `tieneBecaActiva`:
    ```json
    {
      "tieneBecaActiva": true,
      "consultadoEnUtc": "2026-10-01T14:00:00Z",
      "beneficios": [
        {
          "becaId": "uuid",
          "ofertaId": "uuid-o-null",
          "programaId": "uuid",
          "codigoPeriodo": "2026-2",
          "alcance": "COMPLETO",
          "montoPeriodo": 2000.00,
          "moneda": "USD",
          "estado": "ACTIVA"
        }
      ]
    }
    ```
  - Estrategia defensiva en `ConsultaBeneficiosPersonaHttp`: si `beneficios` llega presente, se entrega completo a `PoliticaDobleBeneficio`; si `S4` respondiera únicamente `tieneBecaActiva: true` sin arreglo `beneficios`, el adaptador marca `DetalleIncompletoConBecaActiva = true` y `PoliticaDobleBeneficio` bloquea conservadoramente en Capa 1 (y nunca permite pasar en silencio una restricción de Capa 2/3).

### 5. Mensajería RabbitMQ / Inbox y Outbox (`S3`)
- **Outbox (saliente)**:
  - Se mantiene `AddOutboxRabbitMqDispatcher<PostulacionEvaluacionDbContext>(configuration, "s3-postulacion-evaluacion")`.
  - Crear postulación (`TipoDecision.POSTULACION_RECIBIDA`) y retirar postulación (`TipoDecision.RETIRO`) se ejecutan dentro de `UnidadAtomicaDecisiones.ConfirmarAsync(...)`, persistiendo atómicamente el agregado, el `RegistroDecision` append-only (`ProgramaId`, `PropietarioUsuarioId = PostulanteId`, `C12`/`C13`) y el `OutboxMessage` de `DecisionRegistradaV1` (`ADR-12`, D-6).
  - Dado que `TipoDecision` en `Ascenso.SharedKernel` es un catálogo cerrado de 38 valores y no incluye un tipo para acceso denegado, `UnidadAtomicaDecisiones` / `registro_decisiones` se reserva exclusivamente para `TipoDecision.POSTULACION_RECIBIDA` y `TipoDecision.RETIRO`. Los intentos indebidos de acceso a datos socioeconómicos por evaluadores no asignados (`HU-01.1` E9) y de acceso/retiro horizontal indebido (`HU-01.1` E8, `HU-05.1` E7) se registran en una tabla append-only propia de `s3_postulacion_evaluacion` (`auditoria_accesos_denegados`) junto con log estructurado (`ILogger`).
- **Inbox (entrante)**:
  - Nuevo `ConsumidorEventosPostulacionRabbitMqWorker` (`BackgroundService`) + `ProcesadorEventosIntegracionS3` (scoped) siguiendo el patrón de `S6`:
    - Si `RabbitMq:Host` está vacío, el worker finaliza limpiamente sin bloquear tests ni desarrollo local sin broker.
    - Cola durable `s3.postulacion-evaluacion` enlazada al exchange `ascenso.eventos` con routing keys de contratos ya existentes en `Ascenso.Contracts`:
      - `UsuarioRegistrado.v1` (productor `S1`, consumidor `S3`) → crea `Postulante` idempotentemente (`Id = UsuarioId`, `Cedula`, `Contacto`, `ADR-30`).
      - `OfertaEmitida.v1`, `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1` (productor `S4`, consumidor `S3`) → sincroniza estado de `Postulacion` (`OTORGADA` / `RETIRADA` con `MotivoRetiro`).
      - `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1` (productor `S4`, consumidor `S3`) → procesa e inserta `InboxMessage` para trazabilidad/consistencia sin sustituir nunca la validación síncrona *fail closed* hacia `S4` en `HU-01.2`.
    - Deduplicación por `(ConsumerName = "s3-postulacion-evaluacion", EventId)` en `s3_postulacion_evaluacion.inbox_messages` dentro de la misma transacción que la mutación del agregado.

### 6. Persistencia EF Core (`PostulacionEvaluacionDbContext`)
- Schema `s3_postulacion_evaluacion`.
- Nuevos `DbSet`: `Postulantes`, `Postulaciones`, `AuditoriaAccesosDenegados`.
- `ConfigurarVersionExplicita()` (`ADR-25`) en `Postulante` y `Postulacion`.
- Tablas nuevas en migración EF Core (`AgregarPostulantesYPostulaciones`):
  - `postulantes`: `id` (PK), `cedula_normalizada` (unique), `correo`, `telefono`, `universidad_id`, `condicion`, `carrera`, `periodo_actual`, `ingreso_familiar`, `moneda_ingreso`, `composicion_familiar`, `creado_en_utc`, `actualizado_en_utc`, `version`.
  - `postulaciones`: `id` (PK), `postulante_id` (FK a `postulantes`), `ciclo_id` (FK a `ciclos_postulacion`), `programa_id`, `codigo_periodo`, `estado`, `motivo_retiro`, `fecha_postulacion_utc`, `fecha_retiro_utc`, `justificacion_retiro`, `oferta_pendiente_id`, columnas `copia_*` (owned `CopiaPerfil` con `universidad_id`, `condicion`, `carrera`, `periodo_actual`, `ingreso_familiar`, `moneda_ingreso`, `composicion_familiar`, `tomada_en_utc`), `version`.
  - `postulacion_documentos`: `id`, `postulacion_id` (FK), `nombre`, `obligatorio`, `estado` (`FALTANTE`).
  - `postulacion_evaluadores_asignados`: `postulacion_id`, `evaluador_usuario_id` (PK compuesta, soporte para autorización socioeconómica `HU-01.1` E5/E9).
  - `auditoria_accesos_denegados` (append-only propia de `s3_postulacion_evaluacion`, sin `UPDATE`/`DELETE`): `id` (PK), `actor_usuario_id`, `actor_rol`, `recurso_tipo`, `recurso_id`, `accion`, `motivo`, `correlation_id`, `ocurrido_en_utc`.

### 7. Endpoints Minimal API (`Program.cs`), Autorización y Contratos
- Rutas en `services/Ascenso.S3.PostulacionEvaluacion/Ascenso.S3.PostulacionEvaluacion.Api/Program.cs`:
  - `GET /api/v1/postulantes/mi-perfil` (`POSTULANTE`): devuelve perfil + banderas de completitud por sección y campos faltantes; si el `Postulante` aún no fue creado por el consumidor de `UsuarioRegistradoV1`, responde `202 Accepted` con estado `"COMPLETANDO_REGISTRO"` (`ADR-30`).
  - `PUT /api/v1/postulantes/mi-perfil` (`POSTULANTE`): actualiza una o ambas secciones (guardado parcial), valida universidad aliada en `S2` si se informó `universidadId`, valida unicidad de cédula y devuelve perfil + campos faltantes por sección.
  - `POST /api/v1/postulaciones` (`POSTULANTE`): crea postulación (`201 Created`) con `CopiaPerfil` y documentos faltantes tras validar perfil completo, `PoliticaVentanaPostulacion` y `PoliticaDobleBeneficio` (`S3 → S4` fail closed).
  - `GET /api/v1/postulaciones`: `POSTULANTE` obtiene solo sus postulaciones; `COORDINADOR`/`EVALUADOR` filtra según programas/asignaciones aplicando *field-level authorization* sobre `datosSocioeconomicos`.
  - `GET /api/v1/postulaciones/{postulacionId}`: control horizontal estricto (`403` si un postulante consulta la de otro); `datosSocioeconomicos` se devuelven **solo** al titular o al evaluador/coordinador asignado a esa postulación (nunca a `ADMIN_FINANCIERO` ni a evaluador no asignado; el intento de evaluador no asignado queda registrado en la tabla append-only `auditoria_accesos_denegados` de `s3_postulacion_evaluacion` y en log estructurado).
  - `POST /api/v1/postulaciones/{postulacionId}/retirar` (`POSTULANTE` titular): requiere confirmación explícita (`confirmado: true`, y acepta `justificacion` opcional o mínima para compatibilidad con `openapi.yaml`); `200 OK` con `{ id, estado: "RETIRADA", fechaRetiroUtc, correlationId, version }` o `409 Conflict` ante estado no retirable / colisión optimista (`DbUpdateConcurrencyException`).
  - `GET /api/v1/ciclos/{cicloId}/retiros` (`COORDINADOR` con acceso al programa del ciclo): devuelve lista de postulaciones retiradas del ciclo (con `fechaRetiroUtc` y `motivoRetiro`), e incluye mensaje `"No hay postulaciones retiradas en este ciclo."` cuando la lista está vacía.
- **Actualización de contratos y verificación de enrutamiento en el mismo PR**:
  - `contracts/openapi.yaml`: agregar `/api/v1/postulantes/mi-perfil` (`GET`, `PUT`), `GET /api/v1/postulaciones`, `GET /api/v1/postulaciones/{postulacionId}` y `GET /api/v1/ciclos/{cicloId}/retiros`. Al actualizar `POST /api/v1/postulaciones` y `POST /api/v1/postulaciones/{postulacionId}/retirar`, **conservar exactamente los `operationId` existentes** (`S3postapiv1postulaciones` y `S3postapiv1postulacionespostulacionIdretirar`) alineando sus esquemas de request/response con `Ascenso.S3.PostulacionEvaluacion.Api`.
  - **Enrutamiento verificado sin cambios necesarios**: los prefijos `/api/v1/postulantes/*`, `/api/v1/postulaciones/*` y `/api/v1/ciclos/*` ya están enrutados hacia `S3` tanto en `gateway/Ascenso.Gateway/appsettings.json` (`s3-postulantes`, `s3-postulaciones`, `s3-ciclos` → `cluster-s3`) como en `frontend/src/lib/bff/router.ts` (`PREFIJOS_SERVICIOS` → `"S3"`).
  - Catálogos CSV en `docs/arquitectura/v1.3/04_MATRICES/`: verificar y sincronizar entradas de puertos/endpoints/eventos de `S3` si corresponde.

## Preguntas Abiertas del Anexo B (`docs/requisitos/historias-de-usuario/anexo-b-preguntas-abiertas.md`)

Lo pendiente del Anexo B **no** se inventa en `spec.md`; se documenta aquí con su número y el comportamiento conservador adoptado mientras el cliente responde:

### Generales aplicables
- **Anexo B General #2**: tabla completa de permisos por rol (coordinador, evaluador, admin financiero, Dirección, enlace universidad). *Criterio actual*: se aplican las reglas explícitas de `HU-01.1` (E5, E8, E9) y `HU-05.1` (E4, E7).
- **Anexo B General #22** (también HU-01.1 #2): si el postulante actualiza su perfil con el periodo abierto, ¿cambia la postulación ya enviada o conserva siempre la copia original? *Criterio actual*: se conserva inmutable la `CopiaPerfil` original (según `HU-01.1` E17 y `R22`).

### HU-01.1
- **HU-01.1 #1**: ¿qué datos de acceso usa la cuenta (correo, usuario, otro)? *(Propiedad de `S1`/`identidad-acceso`, fuera de `S3`).*
- **HU-01.1 #2**: actualización de perfil con periodo abierto vs copia original (ver General #22).
- **HU-01.1 #3**: rango y formato válidos para `ingreso_familiar_declarado` (¿admite cero?, ¿máximo?, ¿moneda?) y `composicion_familiar`. *Criterio actual*: `ingreso >= 0` (moneda `USD` por defecto, coherente con `C16`) y `composicionFamiliar >= 1`, sin fijar tope máximo arbitrario.
- **HU-01.1 #4**: ¿puede un mismo postulante tener dos postulaciones al mismo programa y periodo? ¿un reintento por pérdida de conexión es idempotente o crea una segunda postulación? *Criterio actual*: no se bloquea más allá de las reglas definidas; se deja documentado para confirmación antes de fijar restricción de unicidad `(PostulanteId, CicloId)`.
- **HU-01.1 #5**: ¿una postulación `Retirada` o `No elegible` bloquea volver a postular al mismo programa en un ciclo futuro? *Criterio actual*: no bloquea (`HU-01.2` E10 y `R23`).
- **HU-01.1 #6**: decisión de planeación sobre dividir `HU-01.1` en dos historias (cuenta+perfil / postular). *(Informativa).*
- **HU-01.1 #7**: ¿los intentos de acceso indebido (FA-8, FA-9) generan alerta activa al equipo o basta negar acceso y registrar trazabilidad? *Criterio actual*: niega acceso y registra trazabilidad append-only en `auditoria_accesos_denegados` (propia de `s3_postulacion_evaluacion`) y en log estructurado.
- **HU-01.1 #8**: discrepancia entre FA-3 (la universidad no aliada simplemente no aparece) y E4 (muestra mensaje explicativo). *Criterio actual*: el backend rechaza cualquier universidad no aliada con el mensaje literal de E4.

### HU-01.2
- **HU-01.2 #1**: si la regla de programas "completos" prevalece sobre `permiteAcumulacion`. *(Cerrada en `C17`: `permiteAcumulacion` se fuerza a `false` si `COMPLETO`; además Capa 2 se evalúa siempre sin anulación).*
- **HU-01.2 #2**: mensaje exacto al bloquear por Capa 2 ("completo") o Capa 3 (tope de suma). *Criterio actual*: se devuelven códigos explícitos (`DOBLE_BENEFICIO_PROGRAMA_COMPLETO`, `DOBLE_BENEFICIO_TOPE_MATRICULA`) y descripción clara sin fijar copy definitivo en `spec.md`.
- **HU-01.2 #3**: qué hacer si no hay costo de matrícula registrado para la universidad del postulante en ese periodo. *Criterio actual*: si `S2` no reporta costo de matrícula para ese periodo, se aplican Capas 1 y 2 y se registra advertencia técnica hasta que el cliente defina si debe bloquear.
- **HU-01.2 #4**: dónde y quién configura `permiteAcumulacion`. *(Cerrada en `C17`: atributo de `Programa` en `S2`).*
- **HU-01.2 #5**: si el bloqueo considera también becas activas en el mismo programa o solo en programas distintos. *Criterio actual*: la política evalúa todas las becas activas del periodo independientemente del programa.

### HU-05.1
- **HU-05.1 #1**: mensaje exacto al intentar retirar en `No elegible`, `Otorgada`, `Rechazada` o `Retirada`. *Criterio actual*: se bloquea con código `RETIRO_NO_PERMITIDO` y mensaje descriptivo del estado actual (reservando el mensaje literal únicamente para `EN_EVALUACION` según E2).
- **HU-05.1 #2**: si un retiro puede revertirse con la ventana abierta o si el mismo ciclo admite nueva postulación tras retiro. *Criterio actual*: `RETIRADA` es estado final en `TransicionesPostulacion` (DDD §15.1); no se revierte.
- **HU-05.1 #3**: si los intentos de retiro sobre postulación ajena (FA-4 / E7) generan alerta activa además de trazabilidad. *Criterio actual*: niega con `403` y registra trazabilidad en `auditoria_accesos_denegados` y log estructurado.

## Risks / Trade-offs

- **Consistencia eventual `S1 → S3` (`ADR-30`)**: si el postulante consulta `/api/v1/postulantes/mi-perfil` milisegundos después de registrarse en `S1` antes de que RabbitMQ entregue `UsuarioRegistradoV1`, `S3` responde `202 Accepted` para que el frontend reintente.
- **Acoplamiento temporal con el contrato interno de `S4`**: mientras `S4` no implemente el endpoint `/internal/v1/beneficios-persona/{personaId}/vigentes` con el arreglo `beneficios[]`, `S3` valida el flujo completo en pruebas con dobles/stubs y maneja de forma segura y retrocompatible el esquema mínimo de `openapi-interno.yaml`.
- **Resiliencia HTTP manual (`ADR-26`)**: implementar timeout, reintentos y circuit breaker manualmente sobre `HttpClient` (patrón `ConsultorCatalogoS2Http`) evita agregar paquetes a `Directory.Packages.props`, pero exige cobertura unitaria dedicada para validar reintentos, apertura de circuito y *fail closed*.
- **Impacto en `ArchitectureTests` de `S3`**: `ArquitecturaPostulacionEvaluacionTests.cs` tiene la lista `raicesEsperadas` fijada a `CicloPostulacion`; al agregar `Postulante` y `Postulacion` se debe actualizar esa prueba en la misma implementación.
