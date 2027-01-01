# Diseño de evaluación y selección

## Context

Fuentes del repositorio: docs/dominio/DDD_v3.3.md (§9, §15.9–10 y Partnership), docs/arquitectura/v1.3, ADR_CORRECTIVOS_V1.3.md, historias de las áreas 2, 6 y 7 y anexos A y B. La rama tiene asignaciones para lectura de expedientes, no su ciclo de vida. Los mensajes declarados en EventosPostulacionEvaluacionV1.cs no demuestran que existan publicadores o consumidores.

## Goals / Non-Goals

Entregar las 13 HU con autorización en servidor y trazabilidad. Excluir edición posterior del comité sin decisión del cliente, configuración propia de S2, reservas y otorgamiento de S4 y cualquier lectura directa de otro esquema. No introducir excepciones a D-3 ni nuevas llamadas síncronas fuera de ADR-02.

## Decisions

### Comité y acceso

**Integración de HU-06.1.** El BFF consulta GET /api/v1/usuarios/evaluadores/{programaId} en S1 con sesión de coordinador y segundo factor verificado. S1 comprueba usuario activo, rol, programa y candidatos activos con permiso evaluaciones.puntuar. La semilla base usa Evaluador y la de desarrollo COMITE. El listado administrativo de usuarios sigue reservado a Dirección. Esta ampliación de S1 requiere revisión del responsable de identidad.

Las rutas /api/v1/evaluaciones y /api/v1/postulaciones de S3 validan el JWT de S1 (firma HS256, emisor, audiencia, caducidad y sub). S1 emite únicamente `programas_asignados` para el alcance por programa. Gateway y servicios leen ese mismo claim. S1 y S3 usan JwtBearer y comprueban los permisos sobre la identidad autenticada. El personal requiere MFA y permisos de su función. El postulante conserva el acceso a sus expedientes con la sesión de S1. El actor y sus programas salen de los claims verificados. Renovar las sesiones anteriores al despliegue.

Configurar SesionToken__SigningKey en Gateway, S1, S3 y S6 con el mismo secreto aleatorio independiente de al menos 32 caracteres, fuera de Git y sin compartirlo con el BFF. Ajustar SesionToken__Issuer y SesionToken__Audience si se personalizan. ASCENSO_COMITE_BFF_KEY se limita a BFF y S1 y debe ser diferente. Solo protege la solicitud de directorio. S1 acredita el directorio por actor, programa, instante, método y hash del cuerpo. S3 exige además la sesión original. Usar TLS. El BFF reenvía la evidencia durante un máximo de 60 segundos con 5 segundos de tolerancia futura. No se agrega una llamada síncrona S3 → S1.

HU-39.1 y HU-06.2 usan GET /api/v1/evaluaciones/casos, POST /api/v1/evaluaciones/postulaciones/{id}/conflicto y PUT /api/v1/evaluaciones/programas/{programaId}/asignaciones/{id}. S3 resuelve PostulanteId desde la postulación. La declaración se confirma antes de las retiradas. Cada escritura adquiere un bloqueo por persona en PostgreSQL y vuelve a leer conflictos. Una declaración repetida o la siguiente asignación permite completar retiradas interrumpidas. Las consultas deniegan acceso por conflicto aunque la retirada materializada esté pendiente. La migración asigna UUID distintos a vínculos previos sin inventar su autor o fecha. Un disparador impide modificar o eliminar conflictos.

El coordinador elige al sustituto conforme a HU-06.2 E10–11 y DDD §15.9. La bandeja muestra los reemplazos de HU-39.1 E6. No se elige automáticamente un candidato. Los avisos externos pertenecen a RF-31. El registro de puntuaciones pertenece a HU-08.1 y deberá consultar la misma restricción antes de escribir.

La raíz almacena la composición inicial y los nombres acreditados. La unicidad por programa impide sobrescrituras incluso ante reintentos. La unidad atómica registra ASIGNACION_EVALUADOR sobre PROGRAMA con estado COMITE_CONFORMADO y su Outbox. Se usa el catálogo cerrado de RF-35 sin agregar tipos al núcleo compartido. El alta no asigna postulaciones.

HU-06.1 empieza en S3.Domain con Comite como RaizDeAgregado<Guid> y MiembroComite como valor. Un comité por programa, miembros distintos y exactamente una jefatura. Usar ExcepcionDeDominio, versión explícita (ADR-25), unicidad persistida y RegistroDecision con actor y fecha. En Application usar MediatR 12.5 (ADR-27), ActorActual y la comprobación de programa asignado. Conciliar COMITE de S1 con EVALUADOR en S3 antes de autorizar. Validar también a los candidatos con una referencia de identidad acordada con S1. El token del coordinador por sí solo no acredita a los candidatos. Mantener 2FA y no exigir OTP de desembolso.

HU-39.1 registra ConflictoInteres inmutable y único por UsuarioId y PostulanteId. Denegar participación al detectar conflicto incluso mientras se procesan retiradas. En HU-06.2 conservar la raíz Postulacion de Daniel y validar el conjunto completo de asignaciones en una transacción, con ExcepcionAutorizada para una sola. AsignacionEvaluador pasa de Vigente a RetiradaPorConflicto y el reemplazo referencia la anterior. Migrar la clave compuesta actual a una identidad de asignación conservando filas, referencias y unicidad vigente. Filtrar vigencia y conflicto en detalle, listados, documentos, descarga y puntuación. Probar carreras entre asignar y declarar. Una transacción por raíz, con relectura de restricciones al escribir e invalidación idempotente por postulación tras confirmar el conflicto.

### Periodo, evaluación y selección

Jesús mantiene Programa y Rubrica en S2 (HU-07.1). S3 necesita una versión autorizada con criterios, rangos, pesos y parámetros de consolidación antes de abrir. Acordar su distribución y cómo detectar versiones obsoletas con S2. Dirección abre en CicloPostulacion, fija RubricaAplicada y cierreRevision independiente del cierre de convocatoria. Coordinar el bloqueo en S2 al abrir, sin esperar puntuaciones. Probar cambios concurrentes antes de habilitar apertura.

Evaluacion conserva la copia aplicada y Puntuacion por criterio, comentario y autor autenticado. Distinguir Borrador y Enviada. Aislar evaluadores y filtrar respuestas hasta el final del día de cierre UTC-4. Al completarse los envíos requeridos, ConsolidadorPuntuaciones aplica la estrategia configurada sobre totales definidos y registra una única consolidación en Postulacion. Reintentar conflictos de versión solo tras releer entradas. No asumir promedio por defecto.

Calcular el ranking a petición con CupoNuevos, monto fijo del programa y GET /internal/v1/fondos/{programaId}/disponibilidad de S2. El contrato solo da Disponible y CupoDisponible. Acordar origen del monto y alcance del cupo. No descontar compromisos dos veces. Revalidar al confirmar, serializar confirmaciones por ciclo y hacer reanudable cada decisión por postulación con correlación estable. S4 conserva la reserva definitiva. Registrar justificación y actor de casos límite. Seleccion y ListaEspera pertenecen a Postulacion, sin transición por seleccionar o esperar. Conservar puesto y comprobar universidad y periodo en cada sugerencia. Obtener calendario mediante referencia autorizada de S2. Correlacionar expiración y liberación, contemplar CicloId nulo y evitar duplicar sugerencias.

### Contratos y entrega de eventos

Conservar Outbox junto con cambios y RegistroDecision, Inbox idempotente y consumidores RabbitMQ (ADR-13). Deduplicar por mensaje y operación de negocio. No publicar expedientes ni puntuaciones en avisos. Los nombres propuestos requieren acuerdo antes de implementarse.

| Mensaje | Productor → consumidores | Uso |
|---|---|---|
| RubricaProgramaPublicada.v1 (propuesto) | S2 → S3 | Versión y contenido aprobado, sujeto a coordinación con Jesús |
| PeriodoEvaluacionAbierto.v1 | S3 → S2, S6 | Bloqueo y apertura. Mantener compatibilidad |
| CierreEvaluacionFijado.v1 | S3 → S6 | Ciclo y vencimiento ausente del evento de apertura |
| AsignacionEvaluadorActualizada.v1 | S3 → S6 | Identidad de asignación, usuario, ciclo, programa, vigencia y versión, incluido reemplazo |
| PostulacionSeleccionada.v1 | S3 → S4 | Alimentar ReferenciaPostulacionSeleccionada |
| OfertaExpirada.v1 / OfertaRechazada.v1 | S4 → S3 entre otros | Conservar procesamiento actual y revisar espera |
| CupoLiberado.v1 | S2 → S3 | Revalidar disponibilidad y siguiente elegible |
| SugerenciaListaEspera.v1 | S3 → S6 | Avisar al coordinador sin otorgar |

En el mismo PR de implementación actualizar contratos públicos, EVENTOS_E_INTERFACES.md, Ascenso.Contracts y catálogos CSV de puertos y eventos. Versionar cambios incompatibles. Conservar POST de ciclos/{cicloId}/abrir-evaluacion y seleccion, postulaciones/{postulacionId}/evaluaciones y GET indicadores bajo /api/v1. Completar comentarios, envío, seleccionados y justificación ausentes de los esquemas. Acordar rutas de comité, conflictos, consultas y espera antes de exponerlas.

### Comunicaciones e indicadores

Extender ManejadorEventosNotificaciones, RegistroEnvio y RecordatoriosDiarios (ADR-14 y ADR-20). Mantener proyección local de asignaciones con versión, ignorar eventos antiguos y verificar vigencia al despachar. Excluir bajas del comité. Un fallo de canal permite reintento sin revertir S3.

S6 proyecta en MongoDB a partir de PostulacionRecibida.v1, cambios de estado, PagoConfirmado.v1, compromisos y liberaciones de S2, becas de S4 y señales de S5. Revisar cobertura de retiros, renovaciones y riesgo antes de calcular. Reutilizar ProyectorEstadoFinanciero y ProyectorConsolidadoInstitucional. Publicar por SignalR tras persistir (ADR-15), autorizar Dirección en consulta y hub, recuperar instantánea con actualizadoEnUtc al reconectar. Usar Next.js BFF (ADR-28), YARP y sistema Figma del equipo. MongoDB nunca decide selección.

#### Panel de Dirección (HU-40.1)

- La cola durable `s6.indicadores` procesa `CicloPublicado.v1` y referencias de postulaciones recibidas y seleccionadas (S3), cumplimiento e incumplimientos (S5) y los eventos financieros de RF-23 (S2 y S4). El proyector conserva en `indicadores` la identidad del evento, fechas de origen y procesamiento, y las ventanas de ciclo. No replica fichas personales ni notas. La consulta devuelve ciclos dentro de su ventana local UTC-4.
- El Inbox de RF-23 confirma la escritura de cada hecho financiero antes de recalcular el programa. Se usa la misma calculadora sobre las colecciones locales de S6 y se guarda el resumen en `indicadores_saldos` con revisión optimista. El ejecutado corresponde a pagos confirmados sin incidencia. El disponible descuenta otorgamientos, ofertas y renovaciones adicionales pendientes según RF-23. No se suman monedas ni se interpreta la falta de aportes como presupuesto cero.
- Al iniciar S6 se reconstruyen los saldos desde las colecciones de RF-23. Para recuperar ciclos y señales históricas ausentes se requiere reproducir los eventos originales con sus identificadores desde los productores. Una cola recién creada no recupera eventos publicados antes del enlace. La marca temporal indica el procesamiento local y no certifica el estado del broker.
- Dirección requiere JWT S1 firmado (`SesionToken:SigningKey`, emisor y audiencia de S1), MFA y `reportes.institucional`. El BFF conserva el token en servidor y usa SignalR Long Polling vía YARP en `/hubs/indicadores`. Cada invalidación sin datos y cada reconexión provocan una consulta completa. Para varias réplicas se requiere afinidad de conexión y distribución de notificaciones entre instancias.
- Pendiente con Dirección y responsables de S3/S4: definición de postulante activo, retiros, población y numerador de aprobación. S5 debe acordar la condición de riesgo y su cese. Confirmar con S2 y S4 la cobertura histórica de aportes, reservas, liberaciones, revocaciones y devoluciones en RF-23. Los identificadores de programa se muestran mientras no exista un nombre autorizado en los hechos disponibles.
- Pruebas de MongoDB usan Testcontainers por defecto. La alternativa `ASCENSO_TEST_MONGO_PORT` solo admite un proceso de loopback con directorio temporal `ascenso_rf40_<guid N>` y bases aleatorias por prueba.

## Risks / Trade-offs

La entrega asíncrona puede retrasar el bloqueo de rúbrica o dejar avisos obsoletos. Exigir pruebas de desorden, repetición y reconciliación antes de activar estos flujos. Si falta un contrato obligatorio, mantener pendiente el caso afectado. No usar valores ficticios.

## Migration Plan

Aplicar migraciones EF incrementales en S3 y, si cambia la persistencia de avisos, en S6. Ensayar con datos previos y comparar recuentos y accesos. Desplegar consumidores compatibles antes de productores y después las vistas. Para revertir, desactivar entradas nuevas y volver a consumidores compatibles preservando historial, decisiones y mensajes pendientes.

## Open Questions

Referencias al Anexo B por HU y orden de pregunta dentro de cada sección. No convertir estas dudas en criterios adicionales.

- HU-06.1 #1–2 y HU-06.2 #1 (R17): cambios posteriores del comité, bajas y destino de notas previas.
- HU-07.1 #1–2 y HU-07.2 #1: precisión de pesos, número de criterios y bloqueo con ciclos simultáneos.
- HU-08.1 #1–3 y HU-08.2 #1–2: corrección, salida de evaluación, cambios del plazo, disparador de cierre y visibilidad interna.
- HU-09.1 #1–5 (R15) y HU-09.2 #1: fórmula del total, igualdad del umbral, discrepancias entre varios, recálculo, autor automático y regeneración del ranking.
- HU-10.1 #1–2 y HU-10.2 #1–4: sustitución del decisor con conflicto, concurrencia, rechazo, instante de vencimiento, visibilidad propia y numeración.
- HU-31.1 #1–4 mantiene pendientes las decisiones de canal, anticipación, recordatorio tras completar todo y aviso de retirada. S6 reutiliza canales y anticipación de RF-29/30, omite la retirada y por defecto excluye ciclos completados (`Notificaciones:RecordarEvaluacionCompleta`).
- Por cada intento S6 emite `VerificarAvisoComite.v1` y espera `VigenciaAvisoComite.v1` de S3 mediante Inbox y Outbox. Sin respuesta queda en VALIDANDO. Una baja invalida el envío y una confirmación vencida requiere otra consulta. La vigencia técnica es configurable mediante `Notificaciones:VigenciaVerificacionComite` (un minuto).
- HU-39.1 #1–6 (R17): posibles retiros, notas previas, alcance de la intervención y sustituciones fuera de los escenarios explícitos.
- HU-40.1 #1–4: fórmulas de activos, aprobación y riesgo, alcance inicial, privacidad de grupos pequeños y otros permisos. Mantener la restricción de Dirección de E7.

## Implementación HU-09 y HU-10

S3 conserva en Postulacion el resultado con los identificadores originales de evaluación y asignación, la selección y el puesto fijo con vencimiento por universidad. Un cambio de asignaciones invalida el resultado para el ranking sin eliminar la evidencia. La política de recálculo continúa pendiente. El promedio requiere PROMEDIO en la copia de rúbrica y totales autorizados por IPoliticaTotal. El adaptador de producción no estima los totales pendientes de R15. Una discrepancia nula indica que falta un umbral o una regla aplicable. La igualdad y la dispersión entre más de dos evaluadores quedan sin decisión automática.

El catálogo aporta MontoPeriodo. IFondosSeleccion consulta el saldo neto y CupoDisponible de S2 con Integracion:S2:BaseUrl e Integracion:S2:TokenFondos (token de servicio fondos.consultar, suministrado externamente). No se envía el JWT de usuario a la ruta privada ni se reservan fondos. El cliente debe gestionar la renovación del secreto de servicio en despliegue. S3 toma el menor límite entre convocatoria, cupo restante y becas financiables. El UUID estabiliza la presentación, no resuelve empates en el corte. La selección se confirma por lote dentro de la transacción del ciclo. El cliente reenvía la revisión y conserva la correlación para reintentos. El orden de espera se confirma explícitamente y solo admite reordenar puntuaciones iguales.

RF-35 usa CrearAutomatica para la consolidación y Crear para las decisiones humanas. S3 emite PostulacionSeleccionada.v1 por postulación. El consumidor usa Inbox por evento y una segunda clave por reserva para correlacionar liberaciones con expiraciones o rechazos. Sin ciclo identificable no se propone candidato. SugerenciaListaEspera.v1 no crea una oferta. El vencimiento efectivo se comprueba en la consulta y al proponer con la fecha del calendario recibida al confirmar.
