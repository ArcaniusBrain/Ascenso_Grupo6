# Design

## Context

La motivación está en `proposal.md`; los requisitos, en `specs/becas/spec.md`. Este documento parte de lo que hay hoy en `main`.

- **Productores ya en marcha.** Toda decisión deja un `RegistroDecision` inmutable y, en la misma transacción, un `OutboxMessage` con `DecisionRegistradaV1` (`UnidadAtomicaDecisiones.CrearOutboxParaDecision`, ADR-12, D-6):
  - El sobre se publica en el exchange topic `ascenso.eventos` con *routing key* `DecisionRegistradaV1` (`nameof`, no `DecisionRegistrada.v1` como dice la tabla del contrato).
  - Decisiones con sujeto `BECA` que ya existen: en **S4**, `ACTIVACION`, `COMPROMISO_FIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `PAGO_REGISTRADO`, `PAGO_CONFIRMADO`, `PAGO_FALLIDO` y `PAGO_DEVUELTO`; en **S5**, `REPORTE_ACADEMICO`, más `CUMPLIMIENTO_EVALUADO` en la rama de RF-25, aún sin fusionar.
  - **El otorgamiento no tiene sujeto `BECA`.** `AceptarOferta` registra `OFERTA_ACEPTADA` sobre la `POSTULACION` y pone `becaId`, `ofertaId`, `periodo` y `exigeCompromiso` en `DatosJson`. Si el programa no exige compromiso, en el mismo instante registra `ACTIVACION` sobre la beca.
  - **No todas las decisiones de beca llevan titular.** `SUSPENSION`, `REANUDACION` y `REVOCACION` llevan `ProgramaId`, pero no `PropietarioUsuarioId`. Las de pagos, compromiso, activación y S5 llevan los dos. `PropietarioUsuarioId` es el `PostulanteId`, que coincide con el `UsuarioId` de S1 (DDD-11).
- **S6 hoy:**
  - tiene un solo proyector, `ProyectorEventosImpacto` (RF-33), con un *worker* RabbitMQ que hace *ack*/*nack* e Inbox `(consumidor, eventId)` en `s6_comunicaciones`;
  - sus proyecciones son tablas `proyeccion_*` de PostgreSQL detrás de un puerto, «listo para adaptador MongoDB» (diseño de `reportes-impacto-donantes`, decisión 4). Todavía no hay adaptador MongoDB: el primero lo planifica RF-34 (`generar-reporte-institucional`);
  - nadie consume aún `DecisionRegistradaV1`;
  - la Api usa *minimal APIs* y resuelve el actor con `ResolverActor`: `UsuarioId`, `Rol` y `ProgramasAsignados` desde la cabecera `X-Actor-Programas`.
- **Gateway:** `/api/v1/becas/{**catch-all}` va a S4. S6 tiene `/reportes`, `/notificaciones`, `/consultas`, `/indicadores` y `/consentimientos-donantes`.
- **Restricciones:** v1.3 §7.2 (D-14, proyecciones de S6 escritas solo por proyectores idempotentes; MongoDB es el motor elegido), ADR-02 y ADR-05 (ningún servicio lee el schema de otro; sin llamadas síncronas nuevas), ADR-11 (autorización en los datos), ADR-13 (Outbox/Inbox) y ADR-17/R20 (UTC-4 con `IRelojNegocio`).

## Goals / Non-Goals

**Goals:**
- Proyectar de forma idempotente y tolerante al desorden la línea de tiempo de cada beca a partir de `DecisionRegistradaV1` de S4 y S5.
- Exponer tres consultas de solo lectura y paginadas que filtren por alcance en la propia consulta.
- Mantener las reglas (catálogo de tipos, acceso, orden y detalle por audiencia) en el dominio de S6, con pruebas unitarias.

**Non-Goals:**
- La proyección `registro_decisiones` y la ruta `/api/v1/registro-decisiones` de HU-35.2 (RF-35, Jesús). Este cambio no la implementa ni la bloquea: usa su propia cola y su propio consumidor.
- Los productores de RF-26 y RF-27 (renovaciones, pausa, reactivación, paso a *Inactiva*). La línea de tiempo los mostrará cuando existan, sin cambios aquí.
- Las pantallas de Next.js para HU-28.1 y los nombres de programa en la lista. El cliente obtiene esos nombres de la ruta pública de programas de S2.
- Reproyectar decisiones publicadas antes del despliegue del consumidor (ver Riesgos).
- Cambiar `Ascenso.SharedKernel`, `Ascenso.Contracts` (código) o los productores de S4 y S5.

## Decisions

### 1. La línea de tiempo vive en S6 como proyección, no en una consulta de S4

- **Decisión:** S6 proyecta `linea_tiempo_beca` desde `DecisionRegistradaV1` y expone la consulta. S4 sigue siendo el dueño funcional de RF-28 y la fuente autoritativa de sus decisiones, como fija la matriz: «S6 proyección para línea temporal, S4 eventos autoritativos».
- **Por qué:**
  - la línea de tiempo necesita decisiones de **S4 y de S5** (reportes académicos y evaluación de cumplimiento);
  - S4 no puede leer el schema de S5 (ADR-05) y no hay llamada síncrona S4 → S5 en la lista cerrada (ADR-02);
  - el DDD v3.3 ya la modela así: §18, «Línea de tiempo de la beca | `linea_tiempo_beca` | `RegistroDecision` | `IConsultaLineaTiempo` | HU-28.1», y D-10;
  - el contrato ya nombra a S6 como consumidor para HU-28.1;
  - el Anexo A de HU-28.1 pide leer el registro único filtrado por beca, sin *join* en lectura.
- **Alternativas descartadas:**
  - *S4 lee su propio `RegistroDecision`* con `ConsultorRegistroDecisionesEfCore`: perdería los reportes académicos y el Escenario 1 no se cumpliría.
  - *S4 consume `DecisionRegistradaV1` de S5 en una tabla propia*: S4 escribiría un modelo de lectura, contra D-14 («solo S6 escribe proyecciones»).
  - *Composición en el BFF* (S4 + S5): sería el *join* en lectura que prohíbe el Anexo A y obligaría a ordenar y paginar dos fuentes.

### 2. Qué decisiones entran en la línea de tiempo

- **Decisión:** el proyector acepta un `DecisionRegistradaV1` si cumple una de estas condiciones:
  1. `TipoSujeto == "BECA"`, con `becaId = SujetoId`; o
  2. `TipoDecision == "OFERTA_ACEPTADA"` y `DatosResumenJson.becaId` es un GUID válido. Esa decisión se muestra como **otorgamiento** de esa beca.

  Todo lo demás devuelve `EVENTO_NO_RELEVANTE` y no deja marca Inbox, igual que `ProyectorEventosImpacto`. Por ejemplo: `DATOS_PAGO_*`, cuyo sujeto es `DATOS_PAGO` y que además es auditoría de lectura, y las decisiones de postulación.
- **Catálogo de tipos.** `CatalogoEventosLineaTiempo` (Domain) traduce `TipoDecision` a un tipo visible y a una categoría:

  | Categoría | Tipos de decisión |
  |---|---|
  | `OTORGAMIENTO` | `OFERTA_ACEPTADA` (con `becaId`) |
  | `COMPROMISO` | `COMPROMISO_FIRMADO` |
  | `CAMBIO_ESTADO` | `ACTIVACION`, `REANUDACION`, `REACTIVACION`, `SALIDA_DE_INACTIVA`, `CONCLUSION`, `REVOCACION` |
  | `SUSPENSION` | `SUSPENSION`, `PAUSA` |
  | `INACTIVACION` | `INACTIVACION` |
  | `DESEMBOLSO` | `PAGO_REGISTRADO`, `PAGO_CONFIRMADO`, `PAGO_FALLIDO`, `PAGO_DEVUELTO` |
  | `SEGUIMIENTO_ACADEMICO` | `REPORTE_ACADEMICO`, `CUMPLIMIENTO_EVALUADO`, `CONSECUENCIA_APLICADA` |
  | `RENOVACION` | `RENOVACION_SOLICITADA`, `RENOVACION_APROBADA`, `RENOVACION_RECHAZADA` |
  | `OTRO` | Cualquier tipo que venga con sujeto `BECA` y no esté en el catálogo, como un tipo futuro. Se guarda con su texto original, para no perder eventos si se amplía `TipoDecision`. |

- **Cada paso de pago es un evento propio.** Un desembolso puede aparecer como registrado y después como confirmado. Así se respeta el Anexo A («toda HU que … registre algo relevante sobre ella debe escribir en ese registro») y no se colapsan hechos distintos. Ver la pregunta abierta 5.
- **Alternativa descartada:** pedir a S4 una decisión nueva `OTORGAMIENTO` con sujeto `BECA`. Cambiaría `TipoDecision` (Shared Kernel, 38 valores cerrados por DDD §14) y el productor de Leonel, cuando el dato ya viaja en `OFERTA_ACEPTADA`. Solo se documenta `becaId` como campo del contrato (decisión 9).

### 3. Modelo de lectura y persistencia

- **Domain** (`Domain/Modelos/LineaTiempoBeca.cs`, sin EF ni Mongo):
  - `CabeceraLineaTiempoBeca(BecaId, ProgramaId?, PropietarioUsuarioId?, OtorgadaEnUtc?, ActualizadoEnUtc)`.
  - `EventoLineaTiempo(RegistroDecisionId, BecaId, TipoDecision, Categoria, OcurridoEnUtc, EstadoAnterior?, EstadoNuevo?, Justificacion, ActorRol, ActorEsSistema, ServicioOrigen, DatosResumenJson?)`.
  - Reglas puras: `CatalogoEventosLineaTiempo`, `PoliticaAccesoLineaTiempo`, `OrdenLineaTiempo` y `PoliticaDetalleEventoLineaTiempo` (decisiones 5 a 7).
  - `CabeceraLineaTiempoBeca.Completar(programaId, propietarioUsuarioId)` solo llena valores nulos: nunca sobrescribe uno conocido con otro distinto. Si llega un valor que contradice al guardado, conserva el primero y el proyector lo registra como advertencia.
- **Infrastructure: MongoDB** (ADR-07, D-14, v1.3 §7.2 y `CLAUDE.md`). Es decisión del usuario del 17-dic-2026. Usa la base `ascenso_lectura` de `docker-compose` y estas colecciones:

  | Colección | Clave (`_id`) | Contenido | Índices |
  |---|---|---|---|
  | `linea_tiempo_beca` | `registroDecisionId` | Un documento por evento: `becaId`, `tipoDecision`, `categoria`, `rangoCategoria` (0 para el otorgamiento y 1 para el resto), `ocurridoEnUtc`, `estadoAnterior`, `estadoNuevo`, `justificacion`, `actorRol`, `actorEsSistema`, `servicioOrigen` y `datosResumen` | `{ becaId: 1, ocurridoEnUtc: 1, rangoCategoria: 1, _id: 1 }` para paginar sin recorrer el histórico (Anexo A, escalabilidad; ADR-22 «RegistroDecision por (sujeto, fecha)») |
  | `linea_tiempo_beca_cabeceras` | `becaId` | `programaId?`, `propietarioUsuarioId?`, `otorgadaEnUtcTicks?` y `actualizadoEnUtcTicks`. `estadoActual` (el último `EstadoNuevo` por fecha) y `cantidadEventos` no se guardan: se calculan al listar con una agregación sobre los eventos de la página de becas, para que un reproceso no los descuadre | `{ programaId: 1 }` y `{ propietarioUsuarioId: 1 }` |
  | `lt_inbox` | `(consumidor, eventId)`, índice único | Registro de consumo (Inbox de ADR-05 y ADR-13) | único `{ consumidor: 1, eventId: 1 }` |

  Los índices se crean al arrancar, con el mismo mecanismo que RF-34. No hay migración EF Core: `ComunicacionesDbContext` y `s6_comunicaciones` no cambian.
- **Puertos en Application:**
  - `IProyeccionLineaTiempo`, para la escritura del proyector;
  - `IConsultaLineaTiempo`, para la lectura. Es el nombre de DDD §18.

  Los dos tienen adaptador en `Infrastructure/Lectura/LineaTiempo/`, junto a la conexión compartida `Infrastructure/Lectura/` de RF-34 (`ProyeccionLineaTiempoMongo` y `ConsultaLineaTiempoMongo`). La prueba de arquitectura comprueba que `Domain` y `Application` no referencian `MongoDB.*`.
- **Idempotencia sin transacción distribuida.** Es el mismo patrón que la decisión D3 de RF-34 (`generar-reporte-institucional`). MongoDB standalone no ofrece transacciones de varios documentos, así que cada efecto es idempotente por construcción:
  - el evento se inserta con *upsert* por `_id = registroDecisionId`;
  - la cabecera se completa con una actualización con *pipeline* (`$ifNull`), que solo llena campos nulos;
  - `otorgadaEnUtcTicks` conserva el más antiguo (`$min`) y `actualizadoEnUtcTicks` el más reciente (`$max`);
  - las fechas se guardan como *ticks* UTC (orden exacto, sin perder precisión) y además como fecha legible.

  La marca en `lt_inbox` se escribe **después** del efecto. Si el proceso cae entre los dos pasos, el reproceso repite un efecto idempotente. No se usa el Inbox de PostgreSQL de RF-33, porque obligaría a coordinar dos almacenes sin transacción común.
- **Infraestructura de MongoDB compartida con RF-34, sin duplicarla.** RF-34 (`generar-reporte-institucional`, rama `feat/generar-reporte-institucional`) planifica el primer adaptador MongoDB de S6 (tarea 4.1). Comprende:
  - `MongoDB.Driver` y `Testcontainers.MongoDb` en `Directory.Packages.props`, referenciados solo por `S6.Infrastructure` y las pruebas de integración de S6;
  - las opciones `LecturaMongo` (`ConnectionString`, `Database`) en `appsettings.json`, sin secretos;
  - la variable `S6_MONGO_CONNECTION_STRING` en `deploy/.env.example`;
  - el registro de `IMongoClient` e `IMongoDatabase` en `DependencyInjection.cs`;
  - la extensión de `ArquitecturaComunicacionesTests`.

  **El cambio que se aplique primero agrega los paquetes y la conexión, y el otro los reutiliza.** Este cambio agrega solo sus colecciones, índices y adaptadores.
- **Alternativa descartada: tablas `proyeccion_*` en `s6_comunicaciones`, como RF-33.** Contradice ADR-07, D-14 y `CLAUDE.md`, y v1.3 §7.2 descarta expresamente la lectura en PostgreSQL. El usuario eligió MongoDB el 17-dic-2026. El pendiente **B7** (¿acepta el profesor MongoDB?) sigue abierto con el profesor y afecta por igual a RF-34.

### 4. Proyector y cola

- `ProyectorLineaTiempoBeca` (Infrastructure/Mensajeria), consumidor y cola `s6.linea-tiempo-beca`, enlazada a la *routing key* `DecisionRegistradaV1`:
  1. comprueba en `lt_inbox` si `(s6.linea-tiempo-beca, eventId)` ya se procesó; si es así, devuelve `DUPLICADO_OMITIDO`;
  2. deserializa el sobre `IntegrationEventEnvelope<DecisionRegistradaV1>`, o el *payload* solo;
  3. aplica la decisión 2;
  4. crea o completa la cabecera: el otorgamiento fija `OtorgadaEnUtc`, y cualquier evento con `ProgramaId` o `PropietarioUsuarioId` completa lo que falte;
  5. inserta el evento con *upsert* (`$setOnInsert`) por `_id = registroDecisionId`;
  6. escribe la marca en `lt_inbox` después del efecto (decisión 3).
- **Desorden:** el orden de llegada no importa. El orden visible sale de `OcurridoEnUtc` al leer, y la cabecera admite datos parciales. Un evento de suspensión que llega antes que el otorgamiento crea la cabecera con `ProgramaId` y sin titular. El becario no la ve hasta que llega un evento con titular (*fail closed*, decisión 6).
- `ConsumidorLineaTiempoBecaRabbitMqWorker` copia el patrón de `ConsumidorEventosImpactoRabbitMqWorker`:
  - un alcance de DI por mensaje;
  - *ack* después de guardar, *nack* con reencolado si hay un error;
  - queda inactivo si `RabbitMq:Host` está vacío.

  Se usa una cola separada de `s6.proyeccion-impacto` para que un fallo de una proyección no detenga la otra, y para que HU-35.2 pueda tener su propio consumidor del mismo evento.

### 5. Orden cronológico estable

- `OrdenLineaTiempo` ordena por `OcurridoEnUtc` ascendente. Si dos eventos tienen el mismo instante, decide primero por la categoría (`OTORGAMIENTO` antes que el resto) y después por `RegistroDecisionId`.
- El desempate por categoría existe porque `AceptarOferta` registra `OFERTA_ACEPTADA` y `ACTIVACION` con el mismo `ahoraUtc`: sin él, la activación podría aparecer antes del otorgamiento.
- Todas las productoras sellan la fecha con `IRelojNegocio.AhoraUtc` (Anexo A, «orden cronológico consistente»).
- Las fechas se devuelven como `ocurridoEn` con desfase `-04:00` (`RelojSistemaCaracas.ConvertirACaracas`, R20), así el cliente no tiene que conocer la zona.
- La paginación usa el mismo orden en MongoDB (`sort { ocurridoEnUtc: 1, rangoCategoria: 1, _id: 1 }` con `skip`/`limit`), apoyada en el índice compuesto de la decisión 3. `rangoCategoria` se calcula al proyectar: 0 para el otorgamiento y 1 para el resto.

### 6. Autorización por rol y alcance, aplicada en la consulta

- `PoliticaAccesoLineaTiempo` resuelve un `AlcanceLineaTiempo` por rol:
  - **BECARIO:** sus becas, es decir `propietario_usuario_id = actor.UsuarioId`.
  - **COORDINADOR:** las becas de sus programas, es decir `programa_id ∈ actor.ProgramasAsignados`. Sin programas asignados, la lista queda vacía.
  - **Cualquier otro rol** (DIRECCION, FINANZAS, ENLACE_UNIVERSIDAD, COMITE_EVALUADOR, POSTULANTE): `403`. Es provisional, por el Anexo B HU-28.1 #2 (pregunta abierta 2).
- El alcance se convierte en un filtro de la consulta a MongoDB dentro de `IConsultaLineaTiempo` (ADR-11, Anexo A «autorización»). Por ejemplo, `{ _id: becaId, propietarioUsuarioId: actor }` o `{ programaId: { $in: programas } }` sobre `linea_tiempo_beca_cabeceras`. Los eventos se leen solo si esa cabecera filtrada existe. Nunca se carga la beca y se filtra después.
- Una beca fuera del alcance, o que todavía no está proyectada, responde **`404`** con el mismo mensaje en los dos casos: «La beca no existe o no tienes acceso a su línea de tiempo.». Así no se revela si la beca existe (Escenarios 6 y 8).
- Una cabecera sin `ProgramaId` no la ve ningún coordinador, y una sin `PropietarioUsuarioId` no la ve ningún becario.
- **Alternativa descartada:** `403` para la beca ajena, como en el historial de S4 (HU-18.1). Allí se busca por cédula y la persona ya es conocida. Aquí el identificador es un GUID de beca, y un `403` confirmaría que existe.

### 7. Detalle por audiencia (provisional para el becario)

- `PoliticaDetalleEventoLineaTiempo` arma el detalle a partir de una **lista blanca de campos por tipo** tomados de `DatosResumenJson`. Nunca devuelve el JSON crudo ni claves que no estén en la lista. Los productores ya excluyen cuentas sin máscara y datos socioeconómicos (contrato del evento), y la lista blanca los protege si algún día un productor agrega campos.
- **Coordinador (audiencia INTERNA):** fecha, tipo, categoría, estado anterior y nuevo, `justificacion`, rol del actor o «Sistema», y los campos de la lista blanca.

  | Tipo | Campos de la lista blanca |
  |---|---|
  | Otorgamiento | `periodo`, `exigeCompromiso` |
  | Desembolso | `monto`, `moneda`, `metodo`, `fecha`, `destinatario` |
  | Reporte académico | `codigoPeriodo`, `origen`, `tardio` |
  | Suspensión | `accionRequerida`, `fechaRevision`, `indefinida` |
  | Inactivación | `motivo` (acuerdo S4 #2) |
  | Cumplimiento | los campos que fije RF-25 al fusionarse |

- **Becario (audiencia BECARIO), provisional** hasta que se responda el Anexo B HU-28.1 #1:
  - ve **los mismos eventos** (Escenario 5), con fecha, tipo, categoría y estado nuevo;
  - ve los campos de la lista blanca dirigidos a él: monto y fecha del desembolso, periodo del reporte, acción requerida y fecha de revisión de la suspensión, y motivo del paso a *Inactiva*;
  - de `justificacion` solo ve el motivo de la **suspensión**, porque el cliente ya confirmó que el aviso de suspensión al becario lo incluye (HU-21.1; Anexo A HU-29.1). El resto de justificaciones internas, como «Constancia médica recibida», y el rol del actor no se le muestran.

  Elegimos la opción que más protege la confidencialidad y que se puede revertir sin cambiar specs ni rutas: solo cambia la lista blanca.

### 8. Rutas públicas de S6 (sin cambios en `openapi-interno.yaml`)

| Ruta | Respuesta | Uso |
|---|---|---|
| `GET /api/v1/lineas-tiempo/becas?programaId=&pagina=&tamanoPagina=` | `BecasConsultablesResponse { actualizadoEnUtc, items[{ becaId, programaId, otorgadaEn, estadoActual, cantidadEventos }], total }` | Elegir la beca (Escenarios 7 y 8). `estadoActual` es el último `EstadoNuevo` conocido. |
| `GET /api/v1/lineas-tiempo/becas/{becaId}?pagina=&tamanoPagina=` | `LineaTiempoBecaResponse { actualizadoEnUtc, becaId, programaId, eventos[{ eventoId, ocurridoEn, tipo, etiqueta, categoria, estadoAnterior, estadoNuevo, justificacion, actorRol, detalle }], total, pagina, tamanoPagina }` | Línea de tiempo (Escenarios 1, 2, 4, 5 y 9). |
| `GET /api/v1/lineas-tiempo/becas/{becaId}/eventos/{eventoId}` | `EventoLineaTiempoResponse` con el detalle completo según la audiencia | Abrir un evento (pasos 4 y 7 del flujo). |

- **Paginación:** `pagina ≥ 1`, `tamanoPagina` entre 1 y 200, 50 por defecto. Es el mismo criterio técnico que `/api/v1/registro-decisiones`.
- **Errores** (`ProblemDetails`, RFC 9457):
  - `400` si la paginación no es válida;
  - `401` sin actor;
  - `403` si el rol no está habilitado;
  - `404` según la decisión 6;
  - `503` (`LECTURA_NO_DISPONIBLE`) si la base de lectura MongoDB no está configurada, con el mensaje genérico «La información no está disponible en este momento. Intenta más tarde.». Es el mismo código, título y mensaje que usan las demás proyecciones de lectura de S6 (RF-34).
- **Sin `PUT`, `PATCH`, `POST` ni `DELETE`** bajo `/api/v1/lineas-tiempo`. La ruta existe solo para GET, y el *routing* responde `405` a cualquier otro verbo (Escenario 3 y «Intento de modificar un evento por otra vía»).
- **Gateway:** se agrega `"s6-lineas-tiempo": { "ClusterId": "cluster-s6", "Match": { "Path": "/api/v1/lineas-tiempo/{**catch-all}" } }`. Se eligió un prefijo propio en vez de `/api/v1/becas/{becaId}/linea-tiempo` para no mezclar rutas de S6 bajo el prefijo que el gateway ya envía a S4.
- **Handlers MediatR 12.5.0** (ADR-27): `ListarBecasConsultablesQuery`, `ObtenerLineaTiempoBecaQuery` y `ObtenerEventoLineaTiempoQuery`. Son delgados: resuelven el alcance con la política, llaman al puerto y aplican la política de detalle. No crean `RegistroDecision`, porque consultar no es una decisión.

### 9. Contratos y catálogos

- `contracts/openapi.yaml`: las tres rutas con *tag* `S6`, `operationId` `S6getapiv1lineastiempobecas`, `S6getapiv1lineastiempobecasbecaid` y `S6getapiv1lineastiempobecasbecaideventoseventoid`, y sus esquemas.
- `contracts/EVENTOS_E_INTERFACES.md`, fila de `DecisionRegistrada.v1`:
  - la línea de tiempo usa la cola `s6.linea-tiempo-beca` con *routing key* `DecisionRegistradaV1`;
  - para `OFERTA_ACEPTADA`, `DatosResumenJson` lleva `becaId`, que S6 usa como otorgamiento.

  Es aditivo: el esquema `v1` no cambia.
- `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`: la misma precisión en la fila `DecisionRegistrada`.
- `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_PUERTOS_ADAPTADORES.csv`: una fila `IConsultaLineaTiempo,Application/S6,Infrastructure S6: MongoDB (ConsultaLineaTiempoMongo),...`, y otra para `IProyeccionLineaTiempo`.
- **Agregados y eventos de dominio del DDD:** ninguno se modifica. La línea de tiempo es un modelo de lectura (D-10), no un agregado. No hay `Version` porque nada se escribe desde comandos. No aplica la frontera transaccional de un agregado: el proyector solo escribe la proyección y la marca en `lt_inbox`.

## Risks / Trade-offs

- **[Decisiones publicadas antes de desplegar el consumidor se pierden]** El exchange topic descarta los mensajes si la cola no está declarada. → En desarrollo se reconstruye el entorno con `docker compose`. Reproyectar (republicar el Outbox de `DecisionRegistrada` desde S4 y S5) queda como pendiente del equipo, junto con HU-35.2, que tiene el mismo problema.
- **[La forma de `DatosResumenJson` no está tipada]** Si S4 cambia el nombre de `becaId` en `OFERTA_ACEPTADA`, el otorgamiento desaparece en silencio. → Se documenta como campo del contrato (decisión 9). Una prueba de contrato en S6 deserializa un `OFERTA_ACEPTADA` real con `becaId`, y se registra el acuerdo con Leonel.
- **[Cabecera sin titular por eventos de S4 sin `PropietarioUsuarioId`]** → El otorgamiento siempre lo trae y completa la cabecera. Mientras falte, aplica *fail closed* para el becario. Se avisa en `INTEGRACION_EQUIPO.md` de S4 que conviene completarlo en `SUSPENSION`, `REANUDACION` y `REVOCACION`, porque HU-35.2 sí filtra el caso propio por registro.
- **[Primer uso de MongoDB en el repositorio, compartido con RF-34]** Si los dos cambios agregan los paquetes y la conexión por su cuenta, habrá conflictos de *merge* o registros duplicados en DI. → Rige la regla «el primero que se aplique agrega, el otro reutiliza» (decisión 3), que figura como acuerdo en `INTEGRACION_EQUIPO.md` de S6. Las pruebas del adaptador usan `Testcontainers.MongoDb`, que necesita Docker; los *runners* de GitHub lo tienen.
- **[Sin transacción entre el efecto y el Inbox en MongoDB]** → Los efectos son idempotentes por construcción y la marca de Inbox se escribe después (decisión 3). Un reproceso no duplica eventos, y `cantidadEventos` y `estadoActual` se calculan al leer.
- **[Consistencia eventual]** Un evento recién registrado puede tardar segundos en verse. → Las respuestas traen `actualizadoEnUtc` (v1.3 §7.2), y DDD §18 acepta atrasos de segundos en las consultas. En las tres rutas, `actualizadoEnUtc` es la hora de la última proyección: la de la beca en la línea de tiempo y en el detalle de un evento, y la más reciente entre las becas visibles en la lista (la hora de la consulta solo si no hay ninguna). Corregido tras la prueba manual 6.2, que mostró que la lista y el detalle devolvían la hora de la consulta.
- **[Los nombres de programa no están en S6]** → La lista devuelve `programaId` y el cliente obtiene el nombre de S2. Si el equipo prefiere que S6 lo proyecte, se hará en un cambio aparte, con un evento de S2.

## Migration Plan

1. Configurar `LecturaMongo` en S6, o reutilizarlo si RF-34 ya lo agregó. No hay migración EF Core.
2. Desplegar S6. Al arrancar crea las colecciones e índices de la decisión 3, y el *worker* declara la cola `s6.linea-tiempo-beca` y la enlaza a `DecisionRegistradaV1`.
3. Publicar la ruta nueva del gateway.
4. **Rollback:** retirar la ruta del gateway y desplegar la versión anterior de S6. Las colecciones `linea_tiempo_beca*` y `lt_inbox` pueden quedar, porque nadie más las lee, o se pueden borrar a mano. La proyección se reconstruye volviendo a consumir los eventos.

## Open Questions

Ninguna cambia las specs: los requisitos de `specs/becas/spec.md` no fijan qué campos ve cada rol ni qué otros roles acceden. Cada respuesta solo cambia una política de dominio o una lista blanca.

**Aceptado provisionalmente por el usuario (17-dic-2026):** las preguntas 1, 2, 4 y 5 se implementan con el valor provisional indicado. Siguen abiertas para el cliente (Anexo B) o para el equipo, y si la respuesta las cambia, solo se ajusta la política o la lista blanca correspondiente.

1. **Anexo B HU-28.1 #1 (depende de la pregunta 2 de permisos por rol, pendiente):** ¿el detalle del becario incluye las justificaciones internas del coordinador o solo la información dirigida a él? Provisional: la decisión 7. *Aceptado provisionalmente por el usuario (17-dic-2026); sigue abierta para el cliente.*
2. **Anexo B HU-28.1 #2 (pregunta 2, pendiente):** ¿acceden el enlace de universidad, el administrador financiero y la dirección? Si acceden, ¿ven montos? Provisional: `403` para todos ellos (decisión 6). Relacionadas: Anexo B HU-35.2 #2 y HU-37.1 #1 (matriz de permisos). *Aceptado provisionalmente por el usuario (17-dic-2026); sigue abierta para el cliente.*
3. **Persistencia (resuelta):** el usuario decidió el 17-dic-2026 que la proyección va en MongoDB (decisión 3). Solo sigue abierto **B7**: que el profesor acepte MongoDB. Es un pendiente del equipo, compartido con RF-34.
4. **Equipo, RF-26 y RF-27:** el motivo del paso a *Inactiva* («beca no renovada» o «pausa vencida sin reactivar») irá en `DatosJson.motivo` de `INACTIVACION`. Lo fija el productor cuando se implementen HU-26.2 y HU-27.2. Mientras tanto, el Escenario 9 se prueba con un evento sembrado. *Aceptado provisionalmente por el usuario (17-dic-2026); queda como acuerdo con Leonel.*
5. **Interpretación:** ¿un desembolso es un solo evento (el confirmado) o cada paso de pago es un evento (registrado, confirmado, fallido, devuelto)? El Escenario 1 cuenta «tres desembolsos» como tres eventos. Provisional: cada paso es un evento (decisión 2), y las pruebas del Escenario 1 siembran tres pagos confirmados. Si el cliente prefiere ocultar `PAGO_REGISTRADO`, basta con sacarlo del catálogo. *Aceptado provisionalmente por el usuario (17-dic-2026); sigue abierta para el cliente.*
