# Design

## Context

La motivación y alcance están en `proposal.md`. Estado observado en el repositorio:

- **S6 (`Ascenso.S6.ComunicacionesReporteria`)** ya cuenta con `LecturaMongo` (`MongoDB.Driver` 3.14.2, `Testcontainers.MongoDb` 4.17.0, base `ascenso_lectura`), degradación `503 LECTURA_NO_DISPONIBLE` cuando MongoDB no está configurado, y el patrón `Channel<Guid>` + `BackgroundService` en `ProcesadorReportesImpactoWorker`, `ProcesadorReportesInstitucionalesWorker` y `ProcesadorExportacionesFinancierasWorker` (`RF-23`).
- **Gateway YARP** (`gateway/Ascenso.Gateway/appsettings.json`) ya enruta `/api/v1/reportes/{**catch-all}` hacia `cluster-s6`; no requiere cambios para `/api/v1/reportes/auditoria/...`.
- **Estado de `registro-decisiones` en S6:** hoy no existe el proyector ni el endpoint de `GET /api/v1/registro-decisiones` de `HU-35.2` (**Jesús**); solo existe `s6.linea-tiempo-beca` (**Sebas**), que filtra únicamente decisiones con sujeto `BECA` y descarta las demás.
- **Reutilización de `RF-23`:** `CalculadoraEstadoFinanciero` ya implementa en S6 el cálculo puro de `PresupuestoTotal`, `Comprometido`, `Desembolsado` y `Disponible` alineado con `PresupuestoPrograma` (`S2`), incluyendo `R27`, `R31/A1`, `R32/A2`, `Revocada` terminal y exclusión de `FALLIDO`/`DEVUELTO`.
- **Brecha observada para el campo `método` en desembolsos:** `PagoConfirmadoV1` (`Ascenso.Contracts/Eventos/EventosBecasV1.cs`) incluye `FechaPago`, `Monto`, `Moneda`, `Destinatario`, `DesembolsoId` y `CodigoPeriodo`, pero **no** incluye `Metodo`. En cambio, **`DecisionRegistradaV1`** emitido por S4 en `PAGO_REGISTRADO` (`RegistrarPago.cs`) y en `PAGO_CONFIRMADO` tras incidencia (`ResolverDesembolso.cs`) **sí** incluye `metodo` dentro de `DatosResumenJson`. `ConfirmarPago.cs` no incluye `metodo` en su `datosJson`, pero el `PAGO_REGISTRADO` previo del mismo `pagoId` sí lo lleva.
- **Ausencia de `ProgramaCreado.v1` en S2:** S2 hoy no publica `ProgramaCreado.v1`, por lo que S6 solo conoce un programa cuando ha recibido algún evento suyo en `ef_*` o `aud_decisiones`.
- **Pendiente técnico `D3`:** Firebase Storage desde .NET sigue abierto (`pendientes-v1.3.md`), por lo que el almacenamiento de archivos debe quedar desacoplado detrás de una interfaz sin modificar `Directory.Packages.props`.

## Goals / Non-Goals

**Goals:**
- Proyectar todas las decisiones `DecisionRegistradaV1` de `S1`–`S5` en una colección MongoDB dedicada `aud_decisiones` (append-only, solo lectura desde exportación) con cola RabbitMQ propia `s6.auditoria-exportacion` e Inbox `aud_inbox`.
- Reutilizar `CalculadoraEstadoFinanciero` (`RF-23`) como fuente única de verdad contable para `USO_FONDOS`, ampliando `ef_pagos` de forma aditiva con `desembolsoId`, `fechaPago`, `destinatario` y `codigoPeriodo`, y correlacionando `metodo` por `pagoId` desde `aud_decisiones` (sin modificar `Ascenso.Contracts` ni `S4`).
- Centralizar en `Domain/Auditoria/` la sanitización (`SanitizadorAuditoria`) y el formateo (`FormateadorExportacionAuditoria`) en `CSV` (UTF-8 con BOM, RFC 4180) por defecto y `JSON` opcional.
- Ejecutar la generación del archivo de forma asíncrona en segundo plano con `Channel<Guid>` + `BackgroundService` y prevalidar síncronamente autorización (`DIRECCION`), tipo, formato, existencia del programa y presencia de decisiones (`FA-1`, `FA-2`, `FA-4`).
- Documentar en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` todos los puntos de contacto, decisiones provisionales y responsables por compañero (**Jesús**, **Daniel y Diego**, **Sebas** y todo el equipo).

**Non-Goals:**
- Modificar `S1`, `S2`, `S3`, `S4`, `S5`, `Ascenso.SharedKernel`, `Ascenso.Contracts`, `Directory.Packages.props` ni `gateway/`.
- Implementar el endpoint `GET /api/v1/registro-decisiones` de `HU-35.2` (**Jesús**).
- Integrar Firebase Storage (`D3`) o generar PDF/XLSX (exigiría nuevos paquetes).
- Habilitar `FINANZAS` para exportar auditoría (Anexo B #2 pendiente; hoy exclusivo `DIRECCION`).
- Implementar vistas en `frontend/` o reproyección automática de eventos históricos previos al despliegue.

## Decisions

### D1. Capacidad y persistencia CQRS en MongoDB (`LecturaMongo`, `ADR-07`, `D-14`)
- Se reutiliza la capacidad `registro-decisiones` del catálogo en `openspec/config.yaml`.
- Se reutiliza `LecturaMongo` (`ascenso_lectura`). No hay tablas PostgreSQL ni migración EF Core.
- Si `LecturaMongo:ConnectionString` está vacío, S6 arranca normalmente sin levantar proyector ni consumidor, y los endpoints `/api/v1/reportes/auditoria/...` responden `503` con código `LECTURA_NO_DISPONIBLE` y el mensaje genérico de `RF-28`, `RF-34` y `RF-23` («La información no está disponible en este momento. Intenta más tarde.»), tras validar autorización.

### D2. Colecciones MongoDB (`aud_*`) y ampliación aditiva de `ef_pagos`
Se sigue el mismo patrón de idempotencia sin transacciones multi-documento de `RF-28`, `RF-34` y `RF-23`: cada efecto es idempotente por clave natural y la marca en `aud_inbox` se escribe **después** del efecto.

| Colección | `_id` | Contenido clave | Notas de inmutabilidad / idempotencia |
|---|---|---|---|
| `aud_decisiones` | `registroDecisionId` | `tipoDecision`, `tipoSujeto`, `sujetoId`, `programaId?`, `propietarioUsuarioId?`, `actorUsuarioId?`, `actorRol`, `actorEsSistema`, `ocurridoEnUtc`, `justificacion`, `estadoAnterior?`, `estadoNuevo?`, `servicioOrigen`, `pagoIdExtraido?`, `metodoPagoExtraido?` | **Append-only**: solo `InsertOne` (ignora clave duplicada `11000`). Nunca se expone `UPDATE` ni `DELETE` en los puertos de exportación ni se almacena `DatosResumenJson` crudo. |
| `aud_exportaciones` | `exportacionId` | `tipo` (`USO_FONDOS`/`REGISTRO_DECISIONES`), `programaId?`, `formato` (`CSV`/`JSON`), `estado` (`PREPARANDO`/`LISTO`/`FALLIDO`), `mensajeEstado`, `nombreArchivo?`, `contentType?`, `tamanoBytes?`, `solicitadoPorUsuarioId`, `solicitadoEnUtc`, `completadoEnUtc?` | Actualizada por el worker al finalizar (`LISTO` o `FALLIDO`). |
| `aud_archivos_exportacion` | `exportacionId` | `nombreArchivo`, `contentType`, `contenidoBytes`, `creadoEnUtc` | Respaldo local desacoplado detrás de `IAlmacenamientoExportacionAuditoria` (hasta cerrar `D3`). |
| `aud_inbox` | `s6.auditoria-exportacion:{eventId}` | `consumidor`, `eventId`, `eventType`, `procesadoEnUtc` | Escrito después de insertar en `aud_decisiones`; ignora duplicado `11000`. |

**Ampliación aditiva de `ef_pagos` (colección existente de `RF-23`, sin romper documentos previos):**
Se añaden campos opcionales en `PagoFinancieroDocumento`:
- `desembolsoId` (`string?`)
- `fechaPago` (`string?`, formato ISO `yyyy-MM-dd` proveniente de `DateOnly`)
- `destinatario` (`string?`, `BECARIO` / `UNIVERSIDAD`)
- `codigoPeriodo` (`string?`)

En `ProyectorEstadoFinanciero.ProcesarEventoAsync`, `PagoConfirmado.v1` ya trae estos valores y los persiste con `Set` en `UpsertPagoConfirmadoAsync` (preservando siempre `incidencia`). `PagoFallido.v1` y `PagoDevuelto.v1` siguen actualizando solo `incidencia` y `becaId`. Los documentos previos de `ef_pagos` siguen leyéndose normalmente por `[BsonIgnoreExtraElements]` y propiedades opcionales.

Índices creados al arrancar (`InicializadorAuditoriaMongo`):
- `aud_decisiones`: `(programaId, ocurridoEnUtc)`, `(ocurridoEnUtc)`, `(pagoIdExtraido)` (filtro parcial o índice simple).
- `aud_exportaciones`: `(estado)` para reencolar `PREPARANDO` al arrancar.

### D3. Cola RabbitMQ propia `s6.auditoria-exportacion` y correlación de `metodo`
Cola durable dedicada: `s6.auditoria-exportacion`, enlazada al exchange topic `ascenso.eventos` con *routing key* `DecisionRegistradaV1` (y aceptando `DecisionRegistrada.v1` como `eventType` en el proyector, idéntico a `ProyectorLineaTiempoBeca`).

| Evento | Productor | Consumidores actuales + RF-36 | Versión | Efecto en `aud_*` |
|---|---|---|---|---|
| `DecisionRegistradaV1` (`DecisionRegistrada.v1`) | `S1`, `S2`, `S3`, `S4`, `S5` (Outbox) | `S6` (`s6.linea-tiempo-beca`, futuro `HU-35.2`, **`s6.auditoria-exportacion`**) | v1 (sin cambio) | Inserción append-only en `aud_decisiones` + extracción de `pagoId` y `metodo` cuando `tipoDecision` sea `PAGO_REGISTRADO` o `PAGO_CONFIRMADO`. |
| Los 15 eventos de `RF-23` (`PagoConfirmado.v1`, etc.) | `S2`, `S4` | `S6` (`s6.estado-financiero` existente) | v1 (sin cambio) | Sin nueva cola; solo se persisten 4 campos ya existentes de `PagoConfirmado.v1` en `ef_pagos`. |

**Extracción de `metodo` sin almacenar `DatosResumenJson` crudo:**
Al recibir `DecisionRegistradaV1` en `ProyectorAuditoriaDecisiones`, si `TipoDecision` es `PAGO_REGISTRADO` o `PAGO_CONFIRMADO` y `DatosResumenJson` es un JSON válido, el proyector extrae únicamente `pagoId` (GUID) y `metodo` (texto recortado no vacío) y **descarta el resto de `DatosResumenJson`**. Así `aud_decisiones` nunca almacena cargas crudas con riesgo de fuga.
Al generar `USO_FONDOS`, `ProyeccionAuditoriaMongo` consulta el mapa `pagoId -> metodo` desde `aud_decisiones` para los pagos del programa (priorizando `PAGO_CONFIRMADO` si trae `metodo` y si no `PAGO_REGISTRADO`). Si no se encuentra `metodo`, usa `"No especificado"`.

### D4. Validación de programa existente ante ausencia de `ProgramaCreado.v1`
`HU-36.1` Escenario 7 / FA-2 exige responder `"El programa indicado no existe."` sin generar archivo cuando se solicita un `programaId` inexistente o inválido.
Como S2 todavía no publica `ProgramaCreado.v1` y S6 no consulta S2 síncronamente (`ADR-02`, `ADR-05`):
- Si `programaId` viene vacío o malformado: `404 PROGRAMA_NO_ENCONTRADO` con mensaje `"El programa indicado no existe."`.
- Si `programaId` tiene formato válido pero **no aparece** en ninguna colección proyectada de `ef_*` (`ef_aportes`, `ef_ofertas`, `ef_becas`, `ef_renovaciones`, `ef_pagos`) ni en `aud_decisiones`: `404 PROGRAMA_NO_ENCONTRADO` con mensaje `"El programa indicado no existe."`.
- Para `USO_FONDOS` sin `programaId` (todos los programas): se recorren todos los `programaId` distintos presentes en `ef_*` (y `aud_decisiones` si tuviera alguno sin movimientos). Si un programa existe pero no tiene desembolsos, incluye su estado financiero y la leyenda literal `"Sin desembolsos registrados"`.
- Se avisa explícitamente a **Jesús (S2)** en `S6/INTEGRACION_EQUIPO.md` que emitir `ProgramaCreado.v1` permitirá distinguir en el futuro un programa recién creado sin eventos de uno inexistente.

### D5. Endpoints REST y flujo de exportación asíncrona (`FA-1` a `FA-6`)
Se exponen bajo `/api/v1/reportes/auditoria/...`, cubiertos ya por la ruta YARP `s6-reportes` (`/api/v1/reportes/{**catch-all}` → `cluster-s6`):

1. `POST /api/v1/reportes/auditoria/exportaciones`
   - Cuerpo: `{ tipo: "USO_FONDOS" | "REGISTRO_DECISIONES", programaId?: guid, formato?: "CSV" | "JSON" }` (`formato` por defecto: `"CSV"`).
   - Validaciones síncronas (antes de encolar):
     1. Autenticación (`401 NO_AUTENTICADO`) y autorización exclusiva `DIRECCION` (`403 ACCESO_DENEGADO_AUDITORIA`, `FA-1`).
     2. Disponibilidad de MongoDB (`503 LECTURA_NO_DISPONIBLE`).
     3. Validación de `tipo` (`422 TIPO_EXPORTACION_INVALIDO`) y `formato` (`422 FORMATO_EXPORTACION_INVALIDO`).
     4. Si `programaId` viene informado (y no vacío), validar que exista en `ef_*` o `aud_decisiones`; si no existe o es `Guid.Empty`, devolver `404 PROGRAMA_NO_ENCONTRADO` (`"El programa indicado no existe."`, `FA-2`).
     5. Si `tipo == REGISTRO_DECISIONES`, verificar que exista al menos 1 decisión para el alcance (`programaId` o global); si no hay, devolver `404 SIN_DECISIONES_PARA_EXPORTAR` (`"No hay decisiones registradas para exportar."`, `FA-4`) sin crear exportación ni archivo.
   - Si pasa prevalidaciones: guarda en `aud_exportaciones` en estado `PREPARANDO` con mensaje `"La exportación se está generando."`, encola `exportacionId` en `IColaExportacionesAuditoria` (`Channel<Guid>`) y responde `202 Accepted` con `Location: /api/v1/reportes/auditoria/exportaciones/{exportacionId}`.
2. `GET /api/v1/reportes/auditoria/exportaciones/{exportacionId}`
   - Solo `DIRECCION`. Devuelve metadatos, `estado` (`PREPARANDO`/`LISTO`/`FALLIDO`) y `mensajeEstado` (`"La exportación se está generando."`, `"La exportación de auditoría está lista para descarga."`, `"No se pudo generar la exportación. Intenta de nuevo."`). `404 EXPORTACION_NO_ENCONTRADA` si no existe.
3. `GET /api/v1/reportes/auditoria/exportaciones/{exportacionId}/archivo`
   - Solo `DIRECCION`.
   - Si `estado == PREPARANDO`: `409 EXPORTACION_NO_LISTA` (`"La exportación se está generando."`).
   - Si `estado == FALLIDO`: `409 EXPORTACION_FALLIDA` (`"No se pudo generar la exportación. Intenta de nuevo."`, nunca entrega archivo incompleto).
   - Si `estado == LISTO`: lee desde `IAlmacenamientoExportacionAuditoria` y devuelve el archivo con `Content-Type` (`text/csv; charset=utf-8` o `application/json; charset=utf-8`) y `Content-Disposition: attachment`.

`ProcesadorExportacionesAuditoriaWorker` (`BackgroundService`):
- Al arrancar, reencola las exportaciones que quedaron en `PREPARANDO`.
- Por cada `exportacionId`, invoca `GenerarExportacionAuditoriaCommand`.
- Si ocurre cualquier excepción no cancelada al leer, sanitizar, formatear o guardar el archivo, **no** guarda archivo parcial y actualiza la exportación a `FALLIDO` con mensaje literal `"No se pudo generar la exportación. Intenta de nuevo."`.

### D6. Sanitización centralizada (`SanitizadorAuditoria`) y formateo (`FormateadorExportacionAuditoria`)
- **Ubicación:** `Ascenso.S6.ComunicacionesReporteria.Domain/Auditoria/`.
- **Lista blanca `USO_FONDOS`:**
  - Por programa: `programaId`, `moneda`, `presupuestoTotal`, `comprometido`, `comprometidoBecas`, `comprometidoOfertasPendientes`, `comprometidoRenovacionesPendientes`, `desembolsado`, `disponible`, `desgloseBecas` (conteos), `sinDesembolsosRegistrados`, `mensajeDesembolsos` (`"Sin desembolsos registrados"` cuando no hay pagos).
  - Por desembolso: `programaId`, `becaId`, `desembolsoId`, `pagoId`, `fechaPago`, `monto`, `moneda`, `metodo`, `destinatario`, `estado` (`CONFIRMADO`/`FALLIDO`/`DEVUELTO`), `codigoPeriodo`.
- **Lista blanca `REGISTRO_DECISIONES`:**
  - Por decisión (ordenada por `ocurridoEnUtc` ascendente, desempate por `registroDecisionId`): `registroDecisionId`, `tipoDecision`, `tipoSujeto`, `sujetoId`, `programaId`, `actorUsuarioId` (o `SISTEMA`), `actorRol`, `actorEsSistema`, `ocurridoEnUtc`, `justificacion`, `estadoAnterior`, `estadoNuevo`, `servicioOrigen`.
  - Nunca incluye `propietarioUsuarioId` ni `DatosResumenJson` crudo.
- **Defensa adicional:** `SanitizadorAuditoria` aplica normalización segura para campos de texto libre (`justificacion`, `metodo`, `destinatario`) y nunca incorpora cédula, ingreso familiar, composición familiar ni números de cuenta bancaria sin máscara (en consonancia con `ServicioAnonimizacionImpacto`).
- **Formateador:**
  - `CSV` (por defecto): UTF-8 con BOM (`0xEF 0xBB 0xBF`), separador `,`, escape RFC 4180 para compatibilidad con Excel y lectores estándar.
  - `JSON` (opcional): documento estructurado en `camelCase` con metadatos de exportación (`tipo`, `programaId`, `generadoEnUtc`, `versionEsquema: 1`).

### D7. Autorización (`PoliticaAutorizacionAuditoria`)
- Exclusivamente `DIRECCION` (`403 ACCESO_DENEGADO_AUDITORIA` para `COORDINADOR`, `FINANZAS`, `EVALUADOR`, `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO` o cualquier otro rol; `401 NO_AUTENTICADO` sin actor).
- Sin OTP adicional (2FA de sesión en Keycloak/S1, `ADR-09`).
- Sin escritura de `RegistroDecision` (exportar no es una decisión de negocio ni altera estado).

### D8. Contratos, catálogo e integración del equipo
- `contracts/openapi.yaml`: documentar las 3 rutas `/api/v1/reportes/auditoria/exportaciones...` y sus esquemas (`SolicitarExportacionAuditoriaRequest`, `ExportacionAuditoriaDto`, `TipoExportacionAuditoria`, `FormatoExportacionAuditoria`).
- `contracts/EVENTOS_E_INTERFACES.md`: agregar sección de coherencia `RF-36` describiendo la cola `s6.auditoria-exportacion`, las colecciones `aud_*` y la ampliación aditiva de `ef_pagos`.
- `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`: registrar el consumo `RF-36` en `DecisionRegistrada.v1` y precisar el uso de `PagoConfirmado.v1` en S6 si aplica.
- `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`: agregar sección `RF-36` con zonas exactas de código, decisiones provisionales y acuerdos atribuidos por compañero:
  - **Jesús (`S2` / `RF-35`):** ausencia de `ProgramaCreado.v1` para distinguir programas nuevos sin eventos vs. inexistentes; convivencia entre la cola `s6.auditoria-exportacion` (`aud_decisiones`) y el futuro consumidor de `HU-35.2` (`registro_decisiones`) sobre `DecisionRegistradaV1`; nota de que `ConfirmarPago.cs` no incluye `metodo` en `datosJson` (hoy resuelto vía `PAGO_REGISTRADO`).
  - **Daniel y Diego (base `S6`):** nuevas rutas `/api/v1/reportes/auditoria/...`, worker `ProcesadorExportacionesAuditoriaWorker`, cola `s6.auditoria-exportacion` y autorización exclusiva `DIRECCION` (provisional Anexo B #2).
  - **Sebas (`LecturaMongo` / `S4`):** reutilización de `LecturaMongo`, ampliación aditiva de `ef_pagos` (`desembolsoId`, `fechaPago`, `destinatario`, `codigoPeriodo`) y estrategia común de reproyección histórica de eventos previos al despliegue.
  - **Todo el equipo:** formato `CSV`/`JSON` + almacenamiento temporal detrás de `IAlmacenamientoExportacionAuditoria` (`D3` / Anexo B #1 y #4) y nivel de detalle con identificadores opacos (Anexo B #5).

### D9. Agregados, puertos, servicios y ADRs aplicados
- **Agregados transaccionales nuevos:** ninguno (modelo CQRS de lectura en S6).
- **Agregados productores (sin modificar):** `PresupuestoPrograma`, `Donante` (`S2`), `Oferta`, `Beca` (`S4`) y `RegistroDecision` transversal (`S1`–`S5`).
- **Servicios de dominio en S6:** `SanitizadorAuditoria`, `FormateadorExportacionAuditoria` y reutilización de `CalculadoraEstadoFinanciero` (`RF-23`).
- **Puertos en Application:** `IConsultaAuditoriaDecisiones` (solo lectura, sin métodos de escritura ni borrado), `IProyeccionAuditoriaFondos`, `IRepositorioExportacionesAuditoria`, `IAlmacenamientoExportacionAuditoria`, `IColaExportacionesAuditoria`, y ampliación mínima de `IProyeccionEstadoFinanciero` (`ListarProgramasConHechosAsync()` y datos de pago detallados).
- **ADRs aplicados:** ADR-02 (sin llamadas síncronas nuevas), ADR-04 (Clean Architecture en S6), ADR-05 y ADR-13 (Outbox/Inbox y aislamiento por cola), ADR-07 (MongoDB), ADR-09 (2FA de sesión), ADR-12 (solo lectura sobre decisiones), ADR-27 (MediatR 12.5.0). Sin contradicciones con el DDD ni con ningún ADR.

## Risks / Trade-offs

- **[Ausencia de `ProgramaCreado.v1` en S2]** → un programa recién creado sin ningún evento en S6 se reportará como `"El programa indicado no existe."`. Mitigación: documentado para **Jesús (S2)** en `S6/INTEGRACION_EQUIPO.md`.
- **[Eventos históricos previos al despliegue]** → las decisiones y pagos emitidos antes de levantar `s6.auditoria-exportacion` (y antes de ampliar `ef_pagos`) no tendrán `metodo` ni los 4 campos nuevos en `ef_pagos`. Mitigación: fallback `"No especificado"` en `metodo`, tolerancia a campos nulos en `ef_pagos` y reproyección histórica común acordada por el equipo (`RF-28 #5`).
- **[Almacenamiento temporal en MongoDB]** → `aud_archivos_exportacion` tiene límite de 16 MB por documento BSON. Mitigación: puerto `IAlmacenamientoExportacionAuditoria` listo para migrar a Firebase Storage al resolver `D3` sin tocar dominio ni casos de uso.
- **[Texto libre en `Justificacion`]** → si un usuario interno incluyera accidentalmente un dato sensible en una justificación, `aud_decisiones` la conserva como exige `RF-35` (inmutable) y la exportación la entrega solo a `DIRECCION` con 2FA de sesión; no se expone `DatosResumenJson` crudo.

## Migration Plan

1. Desplegar S6 con el consumidor `s6.auditoria-exportacion`, las colecciones `aud_*` y la ampliación aditiva de `ef_pagos` (índices creados automáticamente al arrancar; sin migración EF Core ni cambios en otros servicios).
2. No se requieren cambios en `gateway/` ni en `Ascenso.Contracts`.
3. Reproyectar eventos históricos si el despliegue ocurre sobre una base con datos previos.
4. Reversión: retirar el registro de `AddAuditoria` y `ProcesadorExportacionesAuditoriaWorker` en S6; los demás servicios y proyecciones no se ven afectados.

## Open Questions

Preguntas abiertas del **Anexo B (`HU-36.1`)** que **no** se fijan como definitivas en la spec:

1. **Anexo B `HU-36.1` #1 (Formato y estructura exigidos por el ente regulador):** pendiente de confirmación del cliente. Provisional aceptado (19-dic-2026): `CSV` UTF-8 con BOM por defecto y `JSON` opcional.
2. **Anexo B `HU-36.1` #2 (Acceso de `FINANZAS` a `USO_FONDOS`):** pendiente de confirmación del cliente. Provisional aceptado (19-dic-2026): exclusivo `DIRECCION`.
3. **Anexo B `HU-36.1` #3 (División en dos historias):** se implementa como una sola HU con `tipo` = `USO_FONDOS` o `REGISTRO_DECISIONES`, respetando la decisión del equipo y la spec actual.
4. **Anexo B `HU-36.1` #4 (Persistencia del archivo exportado / `D3` Firebase Storage):** pendiente de confirmación y cierre de `D3`. Provisional aceptado (19-dic-2026): guardado temporal en MongoDB detrás de `IAlmacenamientoExportacionAuditoria`.
5. **Anexo B `HU-36.1` #5 (Nivel de detalle individual para el ente regulador):** pendiente de confirmación del cliente. Provisional aceptado (19-dic-2026): solo identificadores opacos, cifras, fechas, método, destinatario, estado y trazabilidad autorizada; cero datos socioeconómicos, cédulas ni cuentas bancarias sin máscara.
6. **Pendiente de integración con S2 (`Jesús`):** S2 hoy no publica `ProgramaCreado.v1`.
