# Design — `generar-reporte-institucional` (RF-34 · HU-34.1 · S6)

## Context

La motivación está en `proposal.md`. Estado actual observado en `main`:

- **S6** ya tiene la base de `RF-33` (`reportes-impacto-donantes`): `SolicitudReporteImpacto`, cola `Channel<Guid>` + `BackgroundService`, proyector `ProyectorEventosImpacto` con Inbox y consumidor RabbitMQ (`s6.proyeccion-impacto`). Sus proyecciones viven en **PostgreSQL** (`s6_comunicaciones.proyeccion_*`), aunque `ADR-07` y `DDD D-14` fijan MongoDB. S6 **no tiene adaptador MongoDB**; `deploy/docker-compose.yml` ya levanta `mongo:7` (base `ascenso_lectura`).
- **Eventos disponibles** en `Ascenso.Contracts`: `AporteRegistrado.v1` (con `CodigoPeriodo`), `PeriodoMarcadoActual.v1`, `BecaActivada.v1` (con `CodigoPeriodo` y `UniversidadId?`), `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1` (contrato sin publicador todavía), `PagoConfirmado.v1`, `PagoFallido.v1`, `PagoDevuelto.v1`.
- **Faltan** para `HU-34.1`:
  1. Ningún evento de integración de postulaciones: S3 tiene el evento de dominio `PostulacionRecibidaDominio` y la copia del perfil `CopiaPerfil` (`UniversidadId`, `Carrera` en texto), pero no publica nada hacia S6.
  2. Ningún evento con **todos** los periodos del calendario: S2 tiene `PeriodoAbiertoEvento` de dominio, pero solo publica `PeriodoMarcadoActual.v1`. Sin eso, S6 no distingue un periodo pasado nunca marcado como actual de uno inexistente (`FA-4`).
  3. `BecaActivada.v1` no enlaza la beca con su postulación, y el desglose por universidad y carrera debe salir de la copia de la postulación.
  4. Los eventos de suspensión, revocación, inactivación y pagos no traen `CodigoPeriodo`. El proyector de `RF-33` deduce el periodo del pago por la fecha o «el periodo más reciente», que no sirve para un desglose por periodo.
- `PagoFallido.v1` y `PagoDevuelto.v1` marcan un pago **ya confirmado** con el mismo `PagoId` (`MarcarIncidenciaDesembolso`); la resolución crea un pago nuevo confirmado (`ResolverDesembolso`).
- `PresupuestoPrograma.Aportes` de S2 es la suma de los aportes registrados (`RegistrarAporte`); no existe otro monto de presupuesto asignado al programa.

## Goals / Non-Goals

**Goals:**
- Proyección `consolidado_institucional` en MongoDB, idempotente, tolerante a duplicados y a desorden de llegada.
- Cálculo de las cuatro cifras en un servicio de dominio puro de S6, con las definiciones abiertas del Anexo B concentradas en una sola política.
- API asíncrona para Dirección (solicitar y consultar), con los mensajes literales de la HU.
- Contratos aditivos (v1 compatibles) y su publicación mínima en S2, S3 y S4.

**Non-Goals:**
- Migrar las proyecciones de `RF-33` de PostgreSQL a MongoDB. Queda como acuerdo pendiente con Jesús.
- El panel en tiempo real (`RF-40`, Diego) y SignalR. Este diseño deja las colecciones de hechos reutilizables, pero no construye contadores en vivo.
- La vista en `frontend/`: es el cambio hermano `mostrar-reporte-institucional`.
- Publicar la reactivación *Inactiva → Activa* y la conclusión de la beca: pertenecen a `RF-26`/`RF-27`.
- Supresión de grupos pequeños (Anexo B `HU-34.1` #4, abierta).
- La prueba de carga del RNF de escalabilidad (12 → 25+ programas). Se verifica aparte (`PRUEBAS_Y_CRITERIOS.md`).

## Decisions

### D1. Capacidad `reportes` del catálogo
Se usa `reportes`, el nombre del catálogo de `openspec/config.yaml`. `reportes-impacto-donantes` (RF-33) quedó fuera del catálogo; unificarlo es otro cambio, porque mover requisitos archivados no es parte de RF-34.

### D2. MongoDB para la proyección; colecciones de *hechos* y no contadores
Base `ascenso_lectura` (la de `docker-compose`), con estas colecciones con prefijo `ci_`:

| Colección | Clave | Contenido | Se alimenta de |
|---|---|---|---|
| `ci_periodos` | `codigoPeriodo` | Periodo registrado e historial de «marcado actual» (`marcadoActualDesdeUtc[]`) | `PeriodoAbierto.v1`, `PeriodoMarcadoActual.v1` |
| `ci_postulaciones` | `postulacionId` | `postulanteId`, `programaId`, `codigoPeriodo`, `universidadId`, `carrera`, `carreraNormalizada`, `recibidaEnUtc` | `PostulacionRecibida.v1` |
| `ci_becas` | `becaId` | `postulanteId`, `programaId`, `postulacionId?`, `universidadIdBeca?`, `transiciones[]` = `{codigoPeriodo, estado, ocurridoEnUtc, eventId}` | `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1` (y `BecaConcluida.v1` cuando exista) |
| `ci_pagos` | `pagoId` | `becaId`, `programaId?`, `codigoPeriodo?`, `monto`, `moneda`, `confirmado`, `incidencia` (`FALLIDO`/`DEVUELTO`/nula) | `PagoConfirmado.v1`, `PagoFallido.v1`, `PagoDevuelto.v1` |
| `ci_aportes` | `aporteId` | `programaId`, `codigoPeriodo`, `monto`, `moneda` | `AporteRegistrado.v1` |
| `ci_inbox` | `(consumidor, eventId)` único | Registro de consumo | Todos |
| `consolidado_institucional` | `solicitudId` | Solicitud, estado (`PREPARANDO`/`LISTO`/`FALLIDO`), criterio de desglose, cifras, `actualizadoEnUtc` | Caso de uso y worker |

- **Por qué hechos y no contadores incrementales:** el Anexo A pide que «activo» sea derivado y no una marca que pueda desincronizarse. Con hechos, el reporte se recalcula completo desde datos idempotentes, el desorden de llegada no corrompe nada y los desgloses se combinan sin multiplicar contadores. Alternativa descartada: contadores atómicos por (periodo, universidad, carrera). Un reenvío fuera de orden los descuadra y la HU no exige tiempo real (eso es `RF-40`).
- **Alternativa descartada: PostgreSQL como en `RF-33`.** Contradice `ADR-07`/`D-14` y `CLAUDE.md`. La v1.3 §7.2 descarta expresamente la lectura en PostgreSQL. **El usuario confirmó MongoDB para las proyecciones nuevas de S6 (17-dic-2026).**
- **Adaptador compartido con `RF-28`:** `consultar-linea-tiempo-beca` (rama `feat/consultar-linea-tiempo-beca`) también proyecta en MongoDB. El cambio que se aplique primero (RF-28 o RF-34) agrega a S6 `MongoDB.Driver`, `Testcontainers.MongoDb`, las opciones `LecturaMongo` y el registro de la conexión, y el otro los reutiliza sin duplicarlos.
- **Fuera de este cambio:** migrar a MongoDB las proyecciones de `RF-33` (hoy en PostgreSQL). Queda solo como acuerdo pendiente con Jesús; ninguna tarea de este cambio la implementa.

### D3. Idempotencia sin transacción distribuida
MongoDB standalone (`docker-compose`) no ofrece transacciones de varios documentos. Por eso cada efecto es idempotente por construcción:
- Upsert por clave natural.
- Las transiciones de beca se agregan con `$addToSet` por `eventId`.
- Un pago pasa a incidencia y nunca vuelve a contar.

El registro en `ci_inbox` se escribe **después** del efecto. Si el proceso cae entre ambos, el reproceso repite un efecto idempotente. Se conserva `ci_inbox` (Inbox de ADR-05/13) para omitir rápido los duplicados y para auditar el consumo. Se descarta el Inbox en PostgreSQL de `RF-33` porque obligaría a coordinar dos almacenes sin transacción común.

### D4. «Becario activo» derivado y ubicado en el periodo
- `EstadoBecaEnPeriodo(P)` = última transición con `codigoPeriodo ≤ P`, ordenada por `(codigoPeriodo, ocurridoEnUtc)` y no por orden de llegada (`EVENTOS_E_INTERFACES.md`, garantía 4). La comparación de códigos `AAAA-N` vive en un value object del dominio de S6.
- Vista general (sin periodo) = estado en el periodo actual proyectado. Si no hay periodo actual, se toma la última transición.
- Las transiciones sin `CodigoPeriodo` (mensajes publicados antes de este cambio, y las suspensiones y revocaciones, porque S4 no conoce el periodo actual) se ubican en el periodo que S6 tenía como actual en su `occurredAtUtc`, según `ci_periodos.marcadoActualDesdeUtc`.
- **Ajuste al implementar (17-dic-2026):** un cambio de estado rige desde que ocurre. Si el evento trae un periodo posterior al que S6 tenía como actual en ese instante, la transición se ubica en ese periodo actual. Caso real: `ReanudarBeca` publica `BecaActivada.v1` con el **último** tramo de la beca; sin este ajuste, una beca reanudada seguiría contando como *Suspendida* en el periodo en curso. Los pagos conservan siempre el periodo de su desembolso.
- Mapeo: `BecaActivada` → *Activa* (también al reanudar y, con `RF-27`, al reactivar), `BecaSuspendida` → *Suspendida*, `BecaRevocada` → *Revocada*, `BecaInactivada` → *Inactiva*.

### D5. Política de conteo única, con valores provisionales tomados de los escenarios
`PoliticaConteoConsolidado` (dominio de S6) concentra las definiciones que el Anexo B deja abiertas:
- `EstadosQueCuentanComoActivo` = { *Activa* } (definición estricta que usan los escenarios; Anexo B #1).
- `ContarBecariosPor` = personas distintas por `PostulanteId` (los escenarios «cuentan personas distintas»; Anexo B #5).
- `ContarPostulantesPor` = personas distintas por `PostulanteId` (Anexo B #2).

*Inactiva*, *Revocada* y *Concluida* **nunca** cuentan; eso no depende de la política (C3 y HU-34.1). `PostulanteId` es 1:1 con la cédula (S1 garantiza cédula única, R1; S3 crea un `Postulante` por `UsuarioId`, DDD-11), así que se deduplica por cédula sin transportarla en los eventos. Cambiar una definición cuando el cliente responda es cambiar un valor de la política y sus pruebas, no el proyector. Las preguntas siguen abiertas más abajo.

### D6. Cifras monetarias
- **Presupuesto gestionado** = suma de `AporteRegistrado.v1` (es lo que `PresupuestoPrograma.Aportes` acumula en S2). Por periodo, se suman los aportes con ese `CodigoPeriodo`.
- **Presupuesto desembolsado** = suma de pagos con `confirmado = true` e `incidencia = null`. La resolución de una incidencia llega como un `PagoConfirmado.v1` nuevo, con otro `PagoId`, y sí cuenta. Por periodo, se usa el `CodigoPeriodo` del pago o el respaldo de D4.
- Montos agrupados por moneda, sin conversión. Los escenarios solo usan USD.
- **Desglose por universidad o carrera:** solo postulantes y becarios activos; las cifras monetarias vuelven nulas con `motivoSinDesglose`. Es provisional, en espera del Anexo B #3. Así no se inventa un prorrateo.

### D7. Universidad y carrera desde la copia de la postulación
- Postulantes: `ci_postulaciones.universidadId` / `carrera`.
- Becarios: se enlaza `ci_becas.postulacionId` (nuevo opcional en `BecaActivada.v1`) con `ci_postulaciones` **al calcular**, no al proyectar, para tolerar el orden de llegada. Si la beca no trae `postulacionId` (mensajes antiguos), se usa `universidadIdBeca` y la carrera queda «sin dato».
- La carrera en S3 es texto libre de la copia del perfil, y los convenios de S2 tienen `CarreraElegible` con nombre. El desglose compara `carreraNormalizada` (sin espacios extremos, en minúsculas y sin diacríticos). Los nombres para mostrar y la lista de opciones los obtiene el frontend de S2 (`GET /api/v1/universidades`, `/carreras`, `/periodos`) por el BFF. S6 no replica el catálogo de universidades.

### D8. Generación asíncrona (mismo patrón que `RF-33`)
- `POST /api/v1/reportes/institucional`, con cuerpo `{ desglose: NINGUNO|PERIODO|UNIVERSIDAD|CARRERA, valor? }`:
  - Valida el rol.
  - Si el desglose es `PERIODO`, valida que el periodo exista en `ci_periodos`. Si no, responde `404` `ProblemDetails`, código `PERIODO_INEXISTENTE`, con «El periodo 2028-1 no existe en el calendario académico.» y sin cifras.
  - Crea la solicitud `PREPARANDO` en `consolidado_institucional`, la encola en `IColaReportesInstitucionales` (`Channel<Guid>`) y responde `202` con «El reporte se está preparando.».
- `GET /api/v1/reportes/institucional/{solicitudId}` → `PREPARANDO` (con el mensaje) o `LISTO` (con las cifras y `actualizadoEnUtc`, consistencia eventual, v1.3 §7.2).
  - Sin datos: `LISTO` con cifras en 0 y `mensajeSinDatos`, por ejemplo «No hay datos para la carrera Arquitectura.». Para el periodo y la universidad se usa la misma forma: «No hay datos para el periodo <código>.» y «No hay datos para la universidad seleccionada.». El frontend reemplaza el texto genérico por el nombre de la universidad.
- `ProcesadorReportesInstitucionalesWorker` (`BackgroundService`) llama al caso de uso de cálculo. Al arrancar, vuelve a encolar las solicitudes en `PREPARANDO`.
- Se descarta Hangfire: no es un trabajo programado. Se descarta el cálculo síncrono porque el Anexo A lo prohíbe expresamente.
- **Sin MongoDB configurado** (`LecturaMongo:ConnectionString` vacío): S6 arranca igual, pero `POST` y `GET /api/v1/reportes/institucional...` responden `503` con código `LECTURA_NO_DISPONIBLE` y el mensaje genérico «La información no está disponible en este momento. Intenta más tarde.», los mismos de `RF-28`, después de la comprobación de rol. No hay proyector ni consumidor, y el worker queda inactivo porque no hay solicitudes pendientes. Se descartó devolver un reporte vacío desde un adaptador en memoria, porque mostraría cifras en 0 que parecen reales; decisión del usuario del 17-dic-2026. El adaptador en memoria queda solo como doble de prueba.
- Consultar no es una decisión, así que no hay `RegistroDecision` ni OTP. Tampoco hay agregado transaccional: la solicitud vive en el lado de lectura.

### D9. Autorización
Solo `DIRECCION`; cualquier otro rol (incluido `COORDINADOR`) recibe `403` sin cifras. Se reutiliza la lectura de rol de `Program.cs` de S6. El segundo factor de sesión lo garantiza Keycloak/S1 (ADR-09); S6 no pide OTP.

### D10. Eventos de integración nuevos o modificados

| Evento | Productor | Consumidores | Versión | Cambio |
|---|---|---|---|---|
| `PostulacionRecibida.v1` | S3 (`CrearPostulacionHandler`, misma transacción con Outbox) | S6 | 1 (nuevo) | `PostulacionId`, `PostulanteId`, `ProgramaId`, `CicloId`, `CodigoPeriodo`, `UniversidadId`, `Carrera`, `RecibidaEnUtc`. Sin cédula ni datos socioeconómicos (`EVENTOS_E_INTERFACES.md`: «Sin PII excesiva») |
| `PeriodoAbierto.v1` | S2 (`AbrirPeriodoHandler`) | S6 | 1 (nuevo) | `CalendarioId`, `CodigoPeriodo`, `AbiertoEnUtc` |
| `BecaActivada.v1` | S4 | S3, S5, S6 | 1 (propiedad opcional) | `+ PostulacionId?` |
| `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1` | S4 | S2, S3, S4, S6 (según el evento) | 1 (propiedad opcional) | `+ CodigoPeriodo?`. S4 no lo llena hoy al suspender o revocar, porque no proyecta el periodo actual; S6 usa el respaldo de D4. `BecaInactivada.v1` lo llenará `RF-26`/`RF-27` con el periodo para el que la beca queda inactiva |
| `PagoConfirmado.v1`, `PagoFallido.v1`, `PagoDevuelto.v1` | S4 | S2, S6 | 1 (propiedad opcional) | `+ CodigoPeriodo?` (el periodo del desembolso) |

Todas son propiedades opcionales al final del `record`, con valor por defecto `null`: los consumidores actuales no cambian (regla de compatibilidad de `EVENTOS_E_INTERFACES.md`). Se actualizan `contracts/EVENTOS_E_INTERFACES.md`, `CATALOGO_EVENTOS_INTEGRACION.csv` y `MAPEO_34_EVENTOS_DOMINIO.csv` (`PeriodoAbierto` y `PostulacionRecibida` pasan a integración con S6).

### D11. Agregados, servicios y ADR que intervienen
- **Agregados productores** (sin cambios de invariantes): `CalendarioAcademico` (S2), `Postulacion` (S3), `Beca` (S4).
- **S6:** servicio de dominio `CalculadoraConsolidadoInstitucional`, política `PoliticaConteoConsolidado`, value object `CodigoPeriodoComparable`, interfaz de consulta `IConsultaInstitucional` (DDD §18.2).
- **ADR aplicados:** ADR-02 (sin llamadas síncronas nuevas), ADR-05/13 (Outbox/Inbox), ADR-07 (MongoDB), ADR-09 (2FA de sesión), ADR-25 (versión explícita: no aplica, porque no hay agregado nuevo), ADR-27 (MediatR 12.5.0).
- No se contradice ningún ADR ni el DDD.

## Risks / Trade-offs

- [El cálculo completo sobre los hechos crece con el volumen] → índices por `codigoPeriodo`, `universidadId`, `carreraNormalizada` y `programaId`. Los hechos se cargan con filtros por periodo, universidad o carrera y el servicio de dominio cuenta en memoria. Si el volumen lo exige, se puede pasar a un *aggregation pipeline*. Cada solicitud queda guardada como instantánea. La prueba de carga del RNF queda fuera de este cambio.
- [Mensajes antiguos sin `CodigoPeriodo` o sin `PostulacionId`] → respaldo de D4/D7, documentado. Recomendar reprocesar las proyecciones tras el despliegue.
- [Carrera en texto libre en S3] → normalización de D7. Queda acuerdo pendiente con Daniel para que la copia guarde el nombre del catálogo de S2 (o su `CarreraElegibleId`).
- [Primer uso de MongoDB en el repo] → adaptador aislado en `Infrastructure` detrás de puertos de `Application`. La prueba de arquitectura confirma que `Domain`/`Application` no referencian `MongoDB.Driver`. Pruebas del adaptador con `Testcontainers.MongoDb`, que requieren Docker; los runners de GitHub lo tienen.
- [El proyector de `RF-33` no descuenta `PagoFallido`/`PagoDevuelto`] → defecto existente de `RF-33`; se reporta a Jesús y no se corrige aquí.
- [Definiciones abiertas del Anexo B] → aisladas en `PoliticaConteoConsolidado` (D5/D6); si cambian, cambia la política y no el modelo.

## Migration Plan

1. Fusionar primero los contratos (propiedades opcionales y eventos nuevos): no rompen a ningún consumidor.
2. Desplegar S6 con el consumidor nuevo (cola `s6.consolidado-institucional`). Las colecciones `ci_*` se crean solas, con índices al arrancar. No hay migración EF.
3. Activar la publicación en S2, S3 y S4.
4. Para poblar el histórico, reprocesar los eventos (plan ETL de v1.3 §11) o aceptar que el reporte arranca desde el despliegue.
5. Reversión: apagar el consumidor y la ruta. Los productores siguen funcionando, porque las propiedades son opcionales.

## Open Questions

Preguntas del Anexo B (`HU-34.1`) que **no** se especifican en `specs/`. Los valores provisionales de D5/D6, tomados de los escenarios de la HU, están **aceptados provisionalmente por el usuario (17-dic-2026)** y son los que usa la implementación. Siguen abiertas como preguntas para el cliente: si responde otra cosa, se cambia `PoliticaConteoConsolidado` y sus pruebas.

1. **Anexo B HU-34.1 #1:** ¿«becario activo» usa la definición amplia de S6 (*Otorgada*, *Activa*, *Suspendida*, *Renovada*) o la estricta (solo *Activa*)? Valor: estricta. Aceptado provisionalmente por el usuario (17-dic-2026).
2. **Anexo B HU-34.1 #2:** ¿«total de postulantes» cuenta personas (deduplicadas por cédula) o postulaciones? Valor: personas. Aceptado provisionalmente por el usuario (17-dic-2026).
3. **Anexo B HU-34.1 #3:** ¿cómo se desglosa por universidad y carrera el presupuesto, que se asigna por programa? Valor: no se desglosa (solo conteos). Aceptado provisionalmente por el usuario (17-dic-2026).
4. **Anexo B HU-34.1 #4:** ¿tamaño mínimo de grupo para no identificar a una persona? Valor: sin supresión. Aceptado provisionalmente por el usuario (17-dic-2026).
5. **Anexo B HU-34.1 #5:** ¿«becarios activos» cuenta personas o becas? Valor: personas. Aceptado provisionalmente por el usuario (17-dic-2026).
6. **Anexo B HU-34.1 #6 / R22 (por confirmar):** ¿una actualización del perfil cambia la postulación ya enviada y su desglose? Valor: se usa la copia al enviar; si S3 llegara a publicar una corrección de la copia, se proyectaría en otro cambio. Aceptado provisionalmente por el usuario (17-dic-2026).
7. **Interpretación del equipo, por confirmar con el cliente:** una postulación retirada o rechazada sigue contando como postulante de su periodo (la HU no la excluye). Aceptado provisionalmente por el usuario (17-dic-2026).
