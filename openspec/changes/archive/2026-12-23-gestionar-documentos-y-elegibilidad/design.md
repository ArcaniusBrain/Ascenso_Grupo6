# Design

## Context

`Ascenso.S3.PostulacionEvaluacion` ya cuenta en `main` con los agregados `CicloPostulacion`, `Postulante` y `Postulacion`, la entidad interna `DocumentoCargado` (con propiedades mínimas `Id`, `PostulacionId`, `Nombre`, `Obligatorio`, `Estado`), la máquina de estados `TransicionesPostulacion` (que ya incluye `Recibida → EnVerificacion`, `EnVerificacion → EnEvaluacion | NoElegible` y `NoElegible → EnEvaluacion`), los objetos de valor `CopiaPerfil` y `CriterioElegibilidad`, el puerto `IConsultorCatalogoS2`, el registro inmutable `UnidadAtomicaDecisiones` (`IUnidadAtomicaPostulacionEvaluacion`) y la tabla append-only `auditoria_accesos_denegados` (`IRegistroAuditoriaAccesoDenegado`).

En `Ascenso.SharedKernel` ya existen `ReferenciaArchivo`, `FechaLimite`, `Justificacion`, `Promedio`, `IRelojNegocio` y los códigos de `TipoDecision`: `DOCUMENTO_RECHAZADO` (34), `NO_ELEGIBLE` (2) y `ANULACION_NO_ELEGIBLE` (3).

Este diseño completa las capas `Domain`, `Application`, `Infrastructure` y `Api` de **S3 únicamente** para cubrir `RF-03` y `RF-04` (`HU-03.1`, `HU-03.2`, `HU-04.1`, `HU-04.2`) respetando `DDD_v3.3.md` y los ADRs `ADR-02`, `ADR-06`, `ADR-12`, `ADR-16`, `ADR-17` y `ADR-25`.

## Goals / Non-Goals

**Goals:**
- Completar `DocumentoCargado` y el agregado `Postulacion` para carga/resubida con `ReferenciaArchivo` privada, rechazo en `Recibida` con motivo y fecha límite en UTC-4 (`R20`), descarga autorizada mediante enlace temporal y transición automática `Recibida → EnVerificacion` al completarse los documentos obligatorios.
- Implementar el objeto de valor `MotivoNoElegibilidad` y el servicio de dominio extensible `VerificadorElegibilidad` (patrón Specification) evaluando `CicloPostulacion.Criterios`, restricciones de `S2` (`C17`) y promedio certificado vía `IFuenteAcademicaS3` con precedencia API > manual (`C5`, `R35`).
- Implementar `AnularNoElegible` exclusivo del coordinador del programa con justificación obligatoria y protección contra doble anulación.
- Garantizar atomicidad transaccional con `UnidadAtomicaDecisiones` (`ADR-12`), concurrencia optimista mediante `IncrementarVersion()` en toda mutación de `Postulacion` y `DocumentoCargado` (`ADR-25`) y auditoría en `auditoria_accesos_denegados` (`HU-03.1` E8).
- Definir los puertos `IAlmacenamientoArchivos` (adaptador desacoplado compatible con `D3` y pruebas con doble en memoria, sin agregar paquetes NuGet) e `IFuenteAcademicaS3`, agregar la migración EF Core en `s3_postulacion_evaluacion` y actualizar `contracts/openapi.yaml` y `CATALOGO_PUERTOS_ADAPTADORES.csv`.

**Non-Goals:**
- Modificar `S1`, `S2`, `S4`, `S5`, `S6`, `building-blocks/Ascenso.Contracts`, `building-blocks/Ascenso.SharedKernel` o `Directory.Packages.props`.
- Crear un job automático (Hangfire) para vencer postulaciones tras expirar una fecha límite de resubida (pendiente en Anexo B `HU-03.2` #3).
- Agregar dependencias NuGet de Firebase Storage antes de resolver la prueba técnica `D3`.
- Implementar notificaciones por correo/SignalR en `S6` (`HU-29.1`, `HU-30.1`).

## Decisions

### 1. Modelo de dominio en `Ascenso.S3.PostulacionEvaluacion.Domain`
- **Agregado `Postulacion` y entidad interna `DocumentoCargado` (`DDD_v3.3.md` §9b, §15.1, §15.8):**
  - Ampliar `DocumentoCargado` con `ReferenciaArchivo? Referencia`, `string? NombreArchivoOriginal`, `string? TipoMime`, `long? TamanoBytes`, `DateTimeOffset? CargadoEnUtc`, `Justificacion? MotivoRechazo`, `FechaLimite? FechaLimiteResubida`, `DateTimeOffset? RechazadoEnUtc`, `Guid? RechazadoPorUsuarioId`.
  - Toda mutación en `DocumentoCargado` ocurre exclusivamente a través de métodos de la raíz `Postulacion`, que invocan `IncrementarVersion()` (`ADR-25`, `DDD-07`):
    - `CargarDocumento(Guid documentoId, ReferenciaArchivo referencia, string nombreArchivoOriginal, string? tipoMime, long tamanoBytes, DateOnly hoyNegocioUtc4, DateTimeOffset ahoraUtc)`:
      - Solo permitido mientras `Estado == EstadoPostulacion.Recibida` (en `EnVerificacion` u otros estados se rechaza con excepción de dominio `ESTADO_NO_PERMITE_CARGA_DOCUMENTO`).
      - Si el documento está `Rechazado` y tiene `FechaLimiteResubida`, valida `!FechaLimiteResubida.EstaVencida(hoyNegocioUtc4)` (equivalente UTC-4 día límite incluido hasta 23:59, `R20`, `ADR-17`). Si venció, lanza `ExcepcionDeDominio` con el mensaje exacto `"La fecha límite para volver a subir este documento venció el <fecha>."` (formato español largo, p. ej. `20 de octubre de 2026`).
      - Marca el documento como `Cargado`, limpia el estado de rechazo activo en la entidad (el historial permanente queda en `RegistroDecision` sin sobrescribirse), guarda la nueva `ReferenciaArchivo` privada y recalcula si todos los documentos `Obligatorio == true` están en `Cargado` (o `Validado`).
      - Si todos los obligatorios están cargados, transiciona `Recibida → EnVerificacion` mediante `TransicionesPostulacion` y registra el evento de dominio `DocumentosCompletadosDominio`.
    - `RechazarDocumento(Guid documentoId, Justificacion motivo, FechaLimite fechaLimiteResubida, Guid coordinadorId, DateTimeOffset ahoraUtc)`:
      - Solo permitido en `Estado == EstadoPostulacion.Recibida` y sobre un documento en estado `Cargado`.
      - Exige motivo no vacío (`"Indica el motivo del rechazo."`) y `FechaLimite` válida.
      - Pasa el documento a `Rechazado`, registra `MotivoRechazo`, `FechaLimiteResubida`, `RechazadoEnUtc`, `RechazadoPorUsuarioId` e incrementa `Version`.
    - `IniciarVerificacionSiCompleta(DateTimeOffset ahoraUtc)`:
      - Permite que, si una postulación sigue en `EstadoPostulacion.Recibida` y no tiene ningún documento obligatorio pendiente (p. ej. ciclos sin documentos obligatorios), transicione `Recibida → EnVerificacion` mediante `TransicionesPostulacion`, incremente `Version` y emita `DocumentosCompletadosDominio`. Si falta al menos un documento obligatorio, mantiene `Recibida` y lanza excepción de dominio (`POSTULACION_INCOMPLETA`), bloqueando la verificación.
    - `RegistrarVerificacion(ResultadoVerificacionElegibilidad resultado, DateTimeOffset ahoraUtc)`:
      - Solo permitido desde `EstadoPostulacion.EnVerificacion` (bloquea saltos desde `Recibida` u otros estados; `VerificarElegibilidadCommand` invoca primero `IniciarVerificacionSiCompleta` cuando la postulación aún está en `Recibida`).
      - Si `resultado.EsElegible`: limpia `MotivoNoElegibilidad`, transiciona `EnVerificacion → EnEvaluacion`, guarda `VerificadaEnUtc`, `ViaPromedioVerificado`, `OrigenPromedioVerificado` y emite `PostulacionVerificadaDominio(Id, true, ahoraUtc)`.
      - Si `!resultado.EsElegible`: guarda `MotivoNoElegibilidad`, transiciona `EnVerificacion → NoElegible`, guarda metadatos de verificación/promedio y emite `PostulacionVerificadaDominio(Id, false, ahoraUtc)`.
    - `AnularNoElegible(Guid coordinadorId, Justificacion justificacion, DateTimeOffset ahoraUtc)`:
      - Solo permitido desde `EstadoPostulacion.NoElegible` (impide anular `EnEvaluacion` y bloquea doble anulación).
      - Exige justificación no vacía (`"Indica la justificación para anular este resultado."`).
      - Transiciona `NoElegible → EnEvaluacion` e incrementa `Version`.
  - **Value Object `MotivoNoElegibilidad`:** lista inmutable de criterios incumplidos (`IReadOnlyList<DetalleIncumplimientoElegibilidad>` o `IReadOnlyList<string> CriteriosIncumplidos`) con mensaje legible para el postulante (sin exponer datos socioeconómicos de terceros ni reglas internas sensibles).

### 2. Motor genérico extensible `VerificadorElegibilidad`
- **Servicio de dominio puro (`Domain/Servicios/VerificadorElegibilidad.cs`, patrón Specification, `DDD_v3.3.md` §16.3):**
  - No accede a repositorios ni a servicios externos; recibe `CopiaPerfil`, `IReadOnlyCollection<CriterioElegibilidad>`, `RestriccionesProgramaS2` (universidades/carreras elegibles del programa vigentes al momento de la postulación, respetando `C17` sin retroactividad), estado de universidad aliada (`Matriculado`/`Admitido`) y `PromedioCertificado?` ya resuelto por `IFuenteAcademicaS3`.
  - Despacha la evaluación de cada `CriterioElegibilidad` mediante una colección extensible de evaluadores por `TipoCriterioElegibilidad` (`PROMEDIO_MINIMO`, `CARRERA_ESPECIFICA`, `UMBRAL_INGRESO`) aplicando `OperadorCriterio` (`MAYOR_O_IGUAL`, `MENOR_O_IGUAL`, `IGUAL`, `EN_LISTA`) sin ramas condicionales monolíticas.
  - Evalúa todas las reglas aplicables y construye `MotivoNoElegibilidad` con mensajes claros y deterministas (incluyendo `"La carrera {carrera} no está entre las carreras elegibles de esta convocatoria."` cuando falla la carrera).
  - **Precedencia de promedio (`C5`, `R35`):** `IFuenteAcademicaS3` resuelve el promedio del postulante para la universidad/periodo y garantiza que, cuando la universidad entrega por `API`, ese valor prevalece sobre cualquier registro `MANUAL`, retornando `ViaDatosAcademicos` (`API_UNIVERSIDAD` | `REGISTRO_MANUAL`), `Origen` y `FechaRegistroUtc`.

### 3. Trazabilidad inmutable (`ADR-12`) y auditoría de accesos denegados
- Todas las decisiones de negocio se confirman en una única transacción local con `IUnidadAtomicaPostulacionEvaluacion.ConfirmarConDecisionAsync` (`UnidadAtomicaDecisiones` + `AppendOnlyRegistroDecisionInterceptor`):
  - **Rechazo de documento:** `TipoDecision.DOCUMENTO_RECHAZADO` (34), `ActorDecision.Humano(coordinadorId, rol)`, `Justificacion = motivo`, metadatos con `documentoId`, `nombreDocumento`, `fechaLimiteResubida` (cada rechazo inserta un nuevo registro append-only sin sobrescribir rechazos previos).
  - **Resultado no elegible:** `TipoDecision.NO_ELEGIBLE` (2), `ActorDecision.Sistema("VerificadorElegibilidad")`, `Justificacion` con el resumen de incumplimientos, metadatos con `criteriosIncumplidos`, `via_entrada` (`API_UNIVERSIDAD` | `REGISTRO_MANUAL` | `NO_APLICA`) y `origen_promedio` (`R35`).
  - **Anulación de no elegible:** `TipoDecision.ANULACION_NO_ELEGIBLE` (3), `ActorDecision.Humano(coordinadorId, rol)`, `Justificacion` obligatoria.
- **Eventos de integración:** No se crean ni modifican contratos en `Ascenso.Contracts`. Cada `RegistroDecision` encola automáticamente `DecisionRegistradaV1` (productor `S3`, consumidor `S6`, versión `v1`) en el Outbox de `S3` dentro de la misma transacción.
- **Auditoría de accesos denegados (`HU-03.1` E8):** cuando un evaluador no asignado a la postulación (o rol sin autorización de acceso documental) intenta listar o descargar documentos, el handler registra una `EntradaAuditoriaAccesoDenegado` vía `IRegistroAuditoriaAccesoDenegado` en `s3_postulacion_evaluacion.auditoria_accesos_denegados` antes de responder `403 Forbidden`.

### 4. Puertos e infraestructura (`IAlmacenamientoArchivos`, `IFuenteAcademicaS3`)
- **`IAlmacenamientoArchivos` (`Application/Puertos/IAlmacenamientoArchivos.cs`, `ADR-06`, `D3`):**
  - Operaciones:
    - `Task<ReferenciaArchivo> GuardarAsync(SolicitudGuardadoArchivo solicitud, CancellationToken ct)` — valida y persiste el archivo bajo ruta privada `postulaciones/{postulacionId}/documentos/{documentoId}/{guid}` devolviendo `ReferenciaArchivo` (nunca URL pública). Si falla, propaga una excepción controlada que el handler traduce en `"No pudimos guardar el documento. Intenta de nuevo."` sin modificar `Postulacion`.
    - `Task<EnlaceDescargaTemporal> GenerarEnlaceTemporalAsync(ReferenciaArchivo referencia, TimeSpan vigencia, CancellationToken ct)` — emite URL temporal firmada de corta vigencia (p. ej. 5 minutos configurable).
  - Adaptador por defecto en `Infrastructure/Almacenamiento/AlmacenamientoArchivosPrivadoAdapter.cs` desacoplado detrás del puerto, compatible con el futuro cliente de Firebase Storage una vez cerrada la prueba técnica `D3` (sin agregar paquetes NuGet ni tocar `Directory.Packages.props`), más un doble en memoria (`AlmacenamientoArchivosEnMemoria`) para pruebas unitarias y de integración.
- **`IFuenteAcademicaS3` (`Application/Puertos/IFuenteAcademicaS3.cs`, `C5`, `R35`, `ADR-02`):**
  - Operación: `Task<PromedioCertificadoS3?> ObtenerPromedioAsync(Guid postulanteId, Guid universidadId, string codigoPeriodo, CancellationToken ct)`.
  - Adaptador en `Infrastructure/Academico/FuenteAcademicaS3Configurable.cs` que encapsula la precedencia `API_UNIVERSIDAD > REGISTRO_MANUAL` sin realizar llamadas síncronas a `S5` (respetando la lista cerrada de `ADR-02`).
- **Actualización de catálogo:** registrar `AlmacenamientoArchivosPrivadoAdapter` y `FuenteAcademicaS3Configurable` en `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv`.

### 5. Persistencia y migración EF Core (`PostulacionEvaluacionDbContext`)
- Schema `s3_postulacion_evaluacion` únicamente.
- Extensión de tabla `postulacion_documentos`:
  - `referencia_archivo` (`varchar(500)`, nullable)
  - `nombre_archivo_original` (`varchar(255)`, nullable)
  - `tipo_mime` (`varchar(120)`, nullable)
  - `tamano_bytes` (`bigint`, nullable)
  - `cargado_en_utc` (`timestamptz`, nullable)
  - `motivo_rechazo` (`varchar(1000)`, nullable)
  - `fecha_limite_resubida` (`date`, nullable — consultable independientemente para `HU-30.1` según Anexo A)
  - `rechazado_en_utc` (`timestamptz`, nullable)
  - `rechazado_por_usuario_id` (`uuid`, nullable)
- Extensión de tabla `postulaciones`:
  - `motivo_no_elegibilidad_json` (`text`, nullable — serialización de `MotivoNoElegibilidad`, no usada para reglas de negocio)
  - `verificada_en_utc` (`timestamptz`, nullable)
  - `promedio_via_entrada` (`varchar(30)`, nullable)
  - `promedio_origen` (`varchar(200)`, nullable)
- Nueva migración EF Core (`AgregarDocumentosYElegibilidad`) generada sobre `PostulacionEvaluacionDbContext` tras `20261209025847_AgregarPostulantesYPostulaciones`.

### 6. Endpoints Minimal API y contrato `contracts/openapi.yaml`
- Organizar los nuevos endpoints en `Endpoints/DocumentosYElegibilidadEndpoints.cs` (invocados desde `Program.cs`, preservando `public partial class Program`):
  - `GET /api/v1/postulaciones/{postulacionId}/documentos` — lista documentos con estado, motivo de rechazo, fecha límite e indicador de completitud (`completa`, `faltantesObligatorios`, mensaje resumen de `HU-03.1` E3/E4). Autorización: titular, coordinador del programa o evaluador asignado; acceso indebido de evaluador no asignado audita en `auditoria_accesos_denegados` y devuelve `403`.
  - `POST /api/v1/postulaciones/{postulacionId}/documentos/{documentoId}/cargar` — sube/confirma archivo (solo titular en `Recibida`), guarda vía `IAlmacenamientoArchivos`, actualiza `DocumentoCargado` y transiciona a `EnVerificacion` si se completaron obligatorios.
  - `GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoId}/descarga` — autoriza acceso y devuelve `{ urlTemporal, expiraEnUtc }` sin exponer `ReferenciaArchivo` interna ni URL pública permanente.
  - `POST /api/v1/postulaciones/{postulacionId}/documentos/{documentoId}/rechazar` — solo coordinador del programa en `Recibida`, exige `{ motivo, fechaLimiteResubida }`, registra `DOCUMENTO_RECHAZADO`.
  - `POST /api/v1/postulaciones/{postulacionId}/verificar` — conserva `operationId: S3postapiv1postulacionespostulacionIdverificar` en `contracts/openapi.yaml`; quita la obligatoriedad de `JustificarCommand` en `requestBody` (`required: false` o sin cuerpo requerido) y reemplaza `OperacionConfirmada` en `200` por el esquema de respuesta real de verificación (`VerificacionElegibilidadResultadoDto`: estado resultante, `elegible`, motivos si `NoElegible`, y trazabilidad de promedio `viaEntrada`/`origen`). Ejecuta `IniciarVerificacionSiCompleta` si corresponde y luego `VerificadorElegibilidad` sobre `EnVerificacion`.
  - `POST /api/v1/postulaciones/{postulacionId}/anular-no-elegible` — solo coordinador del programa sobre `NoElegible`, exige `{ justificacion }`, registra `ANULACION_NO_ELEGIBLE`.
- Actualizar `DocumentoCargadoDto` y `PostulacionDto` en `contracts/openapi.yaml` (campos de documento cargado/rechazado y `motivoNoElegibilidad` visible solo al titular y roles autorizados).

## Risks / Trade-offs

- **Dependencia operativa `D3` (Firebase Storage en .NET):** el emulador y los enlaces firmados reales de Firebase Storage están pendientes de prueba técnica (`pendientes-v1.3.md` D3). *Mitigación:* aislar completamente el almacenamiento detrás de `IAlmacenamientoArchivos` sin agregar paquetes NuGet ahora; reemplazar únicamente el adaptador cuando `D3` se cierre.
- **Verificación síncrona vía endpoint vs segundo plano:** `HU-04.1` recomienda ejecución en segundo plano tras completar documentos, pero `openapi.yaml` ya expone `POST /api/v1/postulaciones/{postulacionId}/verificar`. *Mitigación:* encapsular la lógica en `VerificarElegibilidadCommandHandler` para invocarla desde el endpoint y dejar el evento de dominio `DocumentosCompletadosDominio` listo para disparo asíncrono si el equipo lo activa luego.
- **Concurrencia optimista en cargas simultáneas:** dos cargas concurrentes sobre la misma postulación colisionarán por `Version` (`ADR-25`) devolviendo `409 Conflict` hasta que el cliente defina la política en Anexo B (`HU-03.1` #2).
- **Sin restricciones de tamaño/MIME cerradas:** se aplicarán validaciones defensivas mínimas configurables (archivo no vacío) sin hardcodear reglas de negocio no aprobadas por el cliente.

## Preguntas abiertas (Anexo B)

Las siguientes preguntas de `docs/requisitos/historias-de-usuario/anexo-b-preguntas-abiertas.md` siguen abiertas y **no** se fijan como requisitos cerrados en `specs/`:

- **Generales aplicables:**
  - **#2:** Tabla definitiva de permisos por rol (si Dirección u otro rol puede rechazar documentos o anular `NoElegible`). *Criterio temporal:* se limita al coordinador del programa (alcance mínimo exigido en `HU-03.2` y `HU-04.2`).
  - **#13:** Quién realiza el registro manual del promedio cuando la universidad no entrega por API. *Criterio temporal:* el dato entra desacoplado vía `IFuenteAcademicaS3`.
  - **#22:** Si la actualización del perfil vivo mientras el periodo sigue abierto modifica una postulación ya enviada o `NoElegible`. *Criterio temporal:* la verificación se ejecuta exclusivamente sobre `CopiaPerfil` (`R22`).
- **`HU-03.1`:**
  - **HU-03.1 #1:** Tipos de archivo (MIME) y tamaño máximo aceptados por documento. *Criterio temporal:* solo se rechaza archivo vacío; límites configurables en `Infrastructure` sin regla cerrada en dominio.
  - **HU-03.1 #2:** Comportamiento ante dos cargas casi simultáneas del mismo documento. *Criterio temporal:* concurrencia optimista (`ADR-25`) devuelve `409 Conflict` en colisión.
  - **HU-03.1 #3:** Si el postulante puede reemplazar por su cuenta un documento ya cargado no rechazado y hasta cuándo. *Criterio temporal:* solo se admite carga sobre `Faltante` o `Rechazado` mientras la postulación esté en `Recibida`.
  - **HU-03.1 #4:** Disponibilidad de credenciales de la cuenta de Firebase de la Fundación (relacionado con `D3`).
- **`HU-03.2`:**
  - **HU-03.2 #1:** Qué otros roles del equipo de la Fundación podrían rechazar documentos. *Criterio temporal:* solo coordinador del programa.
  - **HU-03.2 #2:** Quién fija la fecha límite de resubida y si coincide con el cierre del ciclo. *Criterio temporal:* la fecha límite se recibe como parámetro explícito en el comando de rechazo.
  - **HU-03.2 #3:** Qué ocurre con la postulación si vence la fecha límite sin resubida (cambio automático de estado vs acción manual). *Criterio temporal:* **no se crea ningún job automático de vencimiento**; solo se bloquea la resubida vencida en `CargarDocumento`.
  - **HU-03.2 #4:** Si es válido rechazar un documento cuando la postulación ya está `EnVerificacion` o `EnEvaluacion` y qué transición provocaría. *Criterio temporal:* el rechazo se restringe estrictamente al estado `Recibida` (como en los escenarios de `HU-03.2`).
  - **HU-03.2 #5:** Si un documento puede rechazarse más de una vez y cómo se define la nueva fecha límite. *Criterio temporal:* cada rechazo exige estado `Cargado` (tras resubida) y genera un nuevo `RegistroDecision` append-only sin sobrescribir los anteriores.
- **`HU-04.1`:**
  - **HU-04.1 #1:** Lista exhaustiva futura de reglas básicas de elegibilidad (el motor `VerificadorElegibilidad` queda extensible para nuevos `TipoCriterioElegibilidad`).
  - **HU-04.1 #2:** Quién carga el promedio manual (ver #13).
  - **HU-04.1 #3:** Qué hacer cuando el ciclo exige `PROMEDIO_MINIMO` y aún no existe promedio disponible (ni por API ni manual): esperar en `EnVerificacion` vs pasar a `NoElegible`. *Criterio temporal:* si el promedio está ausente cuando el ciclo exige `PROMEDIO_MINIMO`, no se inventa transición a `NoElegible`; se informa indisponibilidad/pendiente de promedio manteniendo la postulación en `EnVerificacion` (configurable para ajustar al definir el cliente).
  - **HU-04.1 #4:** Si `UMBRAL_INGRESO` es máximo o mínimo. *Criterio temporal:* el motor evalúa el `OperadorCriterio` explícito del ciclo (`MENOR_O_IGUAL` o `MAYOR_O_IGUAL`) sin asumir dirección fija.
  - **HU-04.1 #5:** Si el motivo lista todas las reglas incumplidas o solo la primera. *Criterio temporal:* `VerificadorElegibilidad` evalúa todos los criterios y devuelve la lista completa en `MotivoNoElegibilidad`.
  - **HU-04.1 #6:** Re-verificación automática si el postulante corrige su perfil (ver #22).
  - **HU-04.1 #7:** Ejecución inmediata vs diferida en segundo plano de la verificación automática.
- **`HU-04.2`:**
  - **HU-04.2 #1:** Si Dirección también puede anular `NoElegible` (ver #2).
  - **HU-04.2 #2:** Si existe plazo límite para anular un resultado `NoElegible`. *Criterio temporal:* sin plazo adicional mientras la postulación esté en `NoElegible`.
  - **HU-04.2 #3:** Disponibilidad del módulo de trazabilidad (`HU-35.1`) — ya resuelto en el repositorio mediante `UnidadAtomicaDecisiones`.
