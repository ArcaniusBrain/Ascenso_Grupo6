# Contratos de integración — ASCENSO v1.3

**Propósito:** formalizar el mínimo que permite programar S1–S6 sin modificar las fronteras del DDD v3.2.

## Reglas de identidad de mensajes

Todos los eventos de integración viajan en `Ascenso.Contracts` con un sobre común:

```json
{"eventId":"uuid", "eventType":"OfertaEmitida", "schemaVersion":1,
 "aggregateId":"uuid", "occurredAtUtc":"2026-11-15T00:00:00Z",
 "producer":"S4", "correlationId":"uuid", "causationId":"uuid",
 "payload":{"ofertaId":"uuid","reservaId":"uuid","programaId":"uuid","codigoPeriodo":"2026-2"}}
```

Una nueva propiedad opcional mantiene compatibilidad; cambiar el significado o eliminar una propiedad requiere nueva versión del esquema y estrategia de consumidores. No serializar entidades, `BeneficiosPersona`, credenciales, cuenta bancaria ni datos socioeconómicos. El productor publica **después** del commit mediante Outbox.

## Publicaciones prioritarias

| Evento de integración | S origen | S que consumen | Resultado local |
|---|---|---|---|
| `UsuarioRegistrado.v1` | S1 | S3, S6 | Crear `Postulante` de forma idempotente por `UsuarioId` (DDD-11), bienvenida |
| `CicloPublicado.v1` | S3 | S2, S6 | Crear/actualizar cupo de ciclo, indicadores |
| `PeriodoEvaluacionAbierto.v1` | S3 | S2, S6 | Bloqueo de rúbrica según DDD D-4, aviso |
| `AsignacionEvaluadorActualizada.v1` | S3 | S6 | Alta, reemplazo o baja con versión por asignación |
| `CierreEvaluacionFijado.v1` | S3 | S6 | Fecha local de cierre de revisión por ciclo y versión |
| `VerificarAvisoComite.v1` | S6 | S3 | Consultar elegibilidad por intento sin datos de contacto |
| `VigenciaAvisoComite.v1` | S3 | S6 | Resultado correlacionado con el envío y su verificación |
| `OfertaEmitida.v1` | S4 | S2, S3, S6 | Vincular reserva, marcar oferta, aviso |
| `OfertaAceptada.v1` | S4 | S2, S3, S6 | Confirmar asignación, registrar otorgamiento, aviso |
| `OfertaExpirada.v1` | S4 | S2, S3, S6 | Liberar fondos/cupo, retiro por expiración, sugerir espera |
| `BecaActivada.v1` / `BecaSuspendida.v1` | S4 | S3, S5 (`BecaActivada.v1`), S6 | Proyección de estado en S3 (informativa; HU-01.2 siempre consulta S3→S4), avisos e indicadores. `BecaActivada.v1` también se publica al reanudar una beca suspendida (HU-21.2) y lleva `UniversidadId` opcional (compatible con v1), con el que S5 alimenta su referencia local de becas para autorizar al enlace de universidad (HU-24.2). `BecaSuspendida.v1` lleva `Motivo` y `AccionRequerida` opcionales para el correo al becario (HU-21.1); `FechaRevision` nula = indefinida. Al aprobar una pausa (RF-27, HU-27.1) se publica con `TipoSuspension = "PAUSA"`, `Motivo = "Pausa"`, `AccionRequerida` nula y `FechaRevision` = fecha de vencimiento de la pausa; al reactivarla tras verificar el estatus académico (HU-27.2) se publica `BecaActivada.v1`. También se publica cuando una beca *Renovada* vuelve a *Activa* al marcarse como actual su periodo renovado (HU-38.2, `PeriodoMarcadoActual.v1`) |
| `RevisionSuspensionAlcanzada.v1` | S4 | S6 | Avisar al coordinador del programa que llegó (UTC-4) la fecha de revisión de una suspensión vigente (HU-21.3) o el día de vencimiento de una pausa (HU-27.2); un aviso por suspensión o pausa, **sin cambiar el estado de la beca**. `TipoSuspension` opcional (compatible con v1): `"SUSPENSION"` o `"PAUSA"`; nulo en mensajes anteriores = `"SUSPENSION"` |
| `BecaRevocada.v1` | S4 | S2, S3, S4, S6 | Liberación eventual segura en S2, proyección en S3, informes. S4 consume su propio evento (cola `s4.beneficios-persona`, Inbox) para excluir la beca del doble beneficio en `BeneficiosPersona` (HU-16.1, S6) |
| `RenovacionSolicitada.v1` | S4 | S2, S6 | Solicitud de renovación pendiente con el monto del último tramo, fijado al enviarla (R31). `ReservaId` solo viene cuando el periodo excede la duración original de la beca: S2 puede vincular esa reserva (opcional; el conciliador de ADR-26 ya la vincula). S6 avisa al coordinador (RF-29) |
| `BecaInactivada.v1` | S4 | S3, S4, S6 | Actualizar proyección en S3 y panel en S6; **no liberar cupo/presupuesto** (R27). S4 lo publica al cerrar la ventana de renovación (beca sin solicitud o con la renovación rechazada, `Motivo` = código `NO_RENOVADA`, `CodigoPeriodo` = periodo de la ventana, y el texto legible va en la justificación del `RegistroDecision`; RF-26, HU-26.2, R38) y al vencer una pausa sin reactivarse (`Motivo` = código `PAUSA_VENCIDA`; RF-27, HU-27.2, C3), y consume su propio evento (cola `s4.beneficios-persona`, Inbox) para que la beca deje de contar en `BeneficiosPersona` (C3) |
| `PagoConfirmado.v1` | S4 | S2, S6 | Registro/indicadores financieros idempotentes |
| `ReporteAcademicoRegistrado.v1` | S5 | S6 | Proyección de seguimiento y aviso al coordinador de la entrega tardía (`Tardio = true`, HU-24.1); `OrigenReporte` = `BECARIO`, `ENLACE_UNIVERSIDAD` o `API_UNIVERSIDAD` |
| `CumplimientoEvaluado.v1` | S5 | S4; S6 opcional (panel, HU-40.1) | S5 lo publica en **toda** evaluación de cumplimiento (`Resultado` = `CUMPLE` o `NO_CUMPLE`). S4 proyecta la última evaluación de cada beca (descarta las más antiguas por `EvaluadoUtc`) para aprobar la renovación solo con una evaluación favorable (RF-26, HU-26.2) |
| `RenovacionAprobada.v1` | S4 | S2, S6 | La beca pasa a Renovada con el monto fijado al solicitar. Si trae `ReservaId` (renovación que excede la duración original), S2 confirma la reserva (de renovaciones pendientes a otorgado); sin `ReservaId` no hay acción en S2. S6 avisa al becario (HU-29.1). No lleva la justificación del coordinador |
| `RenovacionRechazada.v1` | S4 | S2, S6 | Si trae `ReservaId`, S2 libera la reserva como respaldo de la liberación síncrona de S4 (motivo `RECHAZO`, idempotente). S6 avisa al becario (HU-29.1). No lleva la justificación del coordinador |
| `IncumplimientoDetectado.v1` | S5 | S4, S6 | Crear alerta, **no revocar automáticamente**. S5 lo publica al registrar una evaluación de cumplimiento "No cumple" (`HU-25.1`); S4 lo proyecta en `s4_becas.casos_incumplimiento` (cola `s4.beneficios-persona`, Inbox) como caso pendiente y el coordinador decide la consecuencia (`HU-25.2`) |
| `ConsecuenciaPermanenciaAplicada.v1` | S4 | S5, S6 | S4 lo publica al aplicar la consecuencia por incumplimiento (`HU-25.2`), junto con el `RegistroDecision` `CONSECUENCIA_APLICADA` y, si cambia el estado, `BecaSuspendida.v1` o `BecaRevocada.v1`. Lleva `EvaluacionCumplimientoId`, `BecaId`, `CodigoPeriodo`, `CondicionesIncumplidas`, `Consecuencia` (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`), `SiguientePaso` y `AplicadaUtc`, **sin la justificación interna**. S5 lo registra en `EvaluacionCumplimiento` (Inbox) para la vista del becario; S6 notifica al becario (`HU-29.1`, acuerdo pendiente) |
| `PeriodoMarcadoActual.v1` | S2 | S4, S5, S6 | Iniciar nuevo periodo por lotes; S5 registra el periodo en su referencia local de periodos registrados (HU-24.1) |
| `PostulacionSeleccionada.v1` | S3 | S4, S6 | Habilitar la emisión de la oferta con clave `(postulacionId, cicloId)` |
| `CostoMatriculaVigente.v1` | S2 | S4 | Proyectar el costo vigente por universidad y periodo (C2) |
| `CondicionesPermanenciaConfiguradas.v1` | S2 | S5, S4 (S4 también en `RF-26`) | Foto completa de las condiciones de permanencia del programa (`HU-11.2`): promedio mínimo, horas de servicio, reportes exigidos, pausa máxima y descripción de renovación. S5 la proyecta para evaluar el cumplimiento (`RF-25`, `HU-25.1`). S4 proyecta solo `DuracionMaxPausaMeses` en `s4_becas.referencia_pausa_programas` (consumidor Inbox `s4.referencia-pausa-programas`) para validar la solicitud de pausa (`RF-27`, `HU-27.1`). Ambos descartan una foto con `ActualizadoEnUtc` anterior a la ya proyectada |
| `PoliticaConsecuenciasConfigurada.v1` | S2 | S4 (`aplicar-consecuencia-incumplimiento`) | Foto completa de la política de consecuencias del programa (`HU-25.1`): códigos contemplados (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`) y descripción. S4 la proyecta en `s4_becas.referencia_politicas_consecuencias` (cola `s4.beneficios-persona`, Inbox) para ofrecer y aceptar solo las consecuencias de la política vigente (`HU-25.2` FA-3, E8) y descarta una foto con `ActualizadoEnUtc` anterior |
| `CompromisoRequerido.v1` | S2 | S4 | Proyectar en `s4_becas.referencia_programas` si el programa exige compromiso y sus condiciones vigentes (RF-17, HU-17.1 → HU-17.2), separado de las condiciones de permanencia |
| `SugerenciaListaEspera.v1` | S3 | S6 | Notificar al coordinador el siguiente elegible sugerido; S6 no decide |
| `PostulacionRecibida.v1` | S3 | S6 | Proyectar en `ci_postulaciones` (MongoDB) la postulación con la universidad y la carrera de la copia del perfil, para el reporte institucional (HU-34.1). Sin cédula ni datos socioeconómicos |
| `PeriodoAbierto.v1` | S2 | S5, S6 | S6: proyectar en `ci_periodos` todos los periodos del calendario, no solo el actual (HU-34.1 FA-4). S5: registrar el periodo en su referencia local, para aceptar reportes de cualquier periodo registrado (HU-24.1 FA-3, HU-24.3 FA-4) |
| `ConvenioUniversidadActualizado.v1` | S2 | S5 | Foto del convenio vigente de una universidad (`UniversidadId`, `Nombre`, `ViaDatosAcademicos` = `API` o `MANUAL`, `ActualizadoEnUtc`), al registrarla o actualizarla. S5 solo acepta reportes por API con la vía `API` (HU-24.3 FA-1) y descarta una foto anterior a la proyectada. Sin los términos ni el contacto designado |
| `LoteAcademicoRecibido.v1` | S5 | S5 | Interno: procesar en segundo plano un envío por API ya guardado (HU-24.3). Cola propia `s5.lotes-academicos` con Inbox. Solo lleva `UniversidadId`, `LoteId` y `RecibidoUtc` |
| `DecisionRegistrada.v1` | S1, S2, S3, S4, S5 | S6 | Proyectar de forma idempotente `registro_decisiones` (HU-35.2) y `linea_tiempo_beca` (HU-28.1) sin cruzar schemas (ADR-05, ADR-12). La línea de tiempo usa la cola `s6.linea-tiempo-beca`, enlazada a la *routing key* real `DecisionRegistradaV1`, y proyecta en MongoDB las decisiones con sujeto `BECA`. Para `OFERTA_ACEPTADA` (sujeto `POSTULACION`), `DatosResumenJson.becaId` es parte del contrato: S6 lo usa como otorgamiento de esa beca y no debe renombrarse (aditivo, el esquema v1 no cambia). También son parte del contrato `DatosResumenJson.fase` en `PAUSA` (`SOLICITADA`, `APROBADA`, `RECHAZADA`) y `DatosResumenJson.resultado` en `REACTIVACION` (`FAVORABLE`, `NO_FAVORABLE`): S6 los usa para nombrar el evento en la línea de tiempo (HU-27.1, HU-27.2) |

Consulte `04_MATRICES/MAPEO_34_EVENTOS_DOMINIO.csv` para los 34 eventos del DDD. **No todos se exponen en RabbitMQ**; el dominio registra y el módulo decide si existe un hecho externo relevante.

## Garantías por evento

1. `eventId` global único e inmutable; registro de consumo `(consumer, eventId)` atómico con el efecto.
2. Retries con backoff y cola de errores; no ack antes de guardar proyección, efecto o Inbox.
3. `occurredAtUtc` identifica instante; el cómputo de vencimientos aplica la zona de negocio UTC-4 definida por R20.
4. No usar orden global del broker como supuesto. Proyectores manejan reordenamiento por clave/version y reejecución.
5. El retraso de proyección no bloquea comandos; toda decisión financiera vuelve al dueño S2/S4.

## Reserva de presupuesto

- **Oferta nueva (R32 / A2):** solicitar `POST /internal/v1/fondos/reservas` desde S4 (no público); solo identificadores de programa, postulación, ciclo y operación. S2 calcula el importe por **toda la duración de la beca** (`Programa.MontoPorPeriodo * Programa.DuracionPeriodos`) y el calendario vigente.
- **Renovación (R31 / A1 + R32 / A2, solo el exceso sobre la duración original):** el monto de la renovación es el del último tramo de la beca y se fija al enviar la solicitud. Si el periodo renovado está **dentro** de la duración original de la beca, S4 **no** llama a S2: la oferta ya reservó toda la duración (R32) y la solicitud queda sin `reservaId`. Solo si el periodo **excede** esa duración, S4 solicita `POST /internal/v1/fondos/reservas/renovaciones` al enviar la solicitud, con ese monto y clave única `(becaId, codigoPeriodo)` (decisión del usuario del 17-dic-2026, RF-26).
- El S2 calcula y confirma de forma autoritativa `PresupuestoPrograma.ReservarOferta()` / `ReservarRenovacion()`; igualdad del importe con el disponible sí es válida.
- El S4 no confirma oferta ni solicitud de renovación que exceda la duración original si no tiene `reservaId` persistido. Las renovaciones dentro de la duración original no tienen `reservaId`, y los eventos de renovación que lo llevan nulo no exigen acción de S2.
- En error, compensar sin duplicados (`POST /internal/v1/fondos/reservas/{reservaId}/liberar`). El reconciliador de S2 espera 30 minutos de gracia y consulta `GET /internal/v1/reservas/{reservaId}/vinculo` en S4 (ADR-26); si S4 no responde o confirma vínculo existente, **no libera**.
- El dominio de S2 protege dinero y ambos cupos en una única actualización versionada (`Version` explícita, ADR-25).

## Contrato HTTP

`openapi.yaml` contiene 29 operaciones principales versionadas, con DTO de comando y errores HTTP. Es **núcleo de arquitectura**, no reemplaza la lista completa de operaciones de las 73 HU ni implica endpoints ya desplegados. Si una HU requiere otra operación, añadir endpoint en su S sin modificar el límite arquitectónico. Los detalles de actor y estado se validan en el servidor.

## Correcciones contractuales v1.1

- `PostulacionSeleccionada.v1`: S3 publica para S4/S6, con postulación y ciclo; S4 crea una sola oferta pendiente por `(postulacionId, cicloId)`. S2 reserva con clave idéntica; `ofertaId` por sí solo no es clave de unicidad.
- `CostoMatriculaVigente.v1`: S2 publica universidad, `CodigoPeriodo`, monto y vigencia; S4 proyecta versión local e invalida su uso si falta dato vigente (C2).
- `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1`: S3 consume para proyección de consulta, pero HU-01.2 **siempre confirma con consulta interna S3→S4** antes de aceptar una postulación. Una réplica retrasada nunca habilita la postulación.
- `OfertaExpirada.v1`: S3 calcula sugerencia de lista de espera con datos transaccionales; S6 únicamente notifica.
- Las 25 raíces siguen gobernadas por su propietario S1–S6, no por S6/las proyecciones MongoDB.


## Coherencia de contratos v1.2 (HU-20.2, HU-25.2, HU-38.2)

- API pública: `MarcarPeriodoCommand` y `AceptarOfertaCommand` distintos.
- HU-20.2: marcar incidencia (`FALLIDO|DEVUELTO`) y resolver mediante nuevo pago con descripción, fecha, método, destinatario y OTP `RESOLVER_PAGO`. No se modelan otras formas de resolución porque HU Plan B las deja abiertas.
- Datos bancarios: la solicitud incluye `numeroCuenta` exclusivamente por TLS; el cifrado ocurre en el adaptador de persistencia de S4. Nunca registrar la cuenta sin máscara.
- Interservicios: S3 consulta S4 mediante `personaId` interno opaco y permisos `beneficios.consultar`; no se transmite cédula en path.
- Universidad: S5 guarda recepción idempotente y Outbox antes de responder 202; luego un worker procesa el lote y su ACL es dueña de la tabla de correspondencia `universidadId+codigoEstudiante → persona`; el reporte se registra en cada beca de esa persona en la universidad (R40, DDD-23). El código lo asigna el enlace de la universidad.


## Coherencia de contratos v1.3 (HU-24.3, HU-25.2, HU-32.1 y OTP)

- OTP: `POST /api/v1/otp/challenges` responde con `ChallengeResponse` (`challengeId` y `expiraEnUtc`), que es lo que después exige `OtpDeOperacion`.
- HU-25.2: `AplicarConsecuenciaCommand` lleva la consecuencia elegida (`LLAMADO_ATENCION`, `SUSPENSION` o `REVOCACION`, enumeración `Consecuencia` del DDD), el siguiente paso y, para la suspensión, la fecha de revisión (nula significa indefinida, HU-21.1). El OTP solo es obligatorio al revocar (HU-22.1). El servidor rechaza una consecuencia que la política vigente del programa no contempla.
- HU-24.3: cada reporte del lote lleva promedio, materias aprobadas, materias reprobadas y estado de matrícula en **texto libre** (R37/A7). S5 conserva el texto original y lo clasifica internamente en `INSCRITO`, `RETIRADO`, `CONGELADO`, `EGRESADO` o `NO_RECONOCIDO` (DDD v3.3, ADR-29/C10). El resultado por fila (registrado o rechazado, con su motivo) se consulta en `GET /api/v1/universidades/{universidadId}/reportes-academicos/lotes/{loteId}`.
- HU-32.1: `POST /api/v1/consultas` usa `RegistrarConsultaCommand`, que antes no tenía ruta.
- Se retira `ReservaResponse` del contrato público porque pertenece al contrato interno.
- Eventos catalogados en `04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`: `CostoMatriculaVigente`, `SugerenciaListaEspera` y `LoteAcademicoRecibido`. Este último es interno de S5 y no sale por RabbitMQ hacia otros servicios.


## Coherencia RF-34 (HU-34.1, reporte institucional)

- Nuevos `PostulacionRecibida.v1` (S3 → S6: `postulacionId`, `postulanteId`, `programaId`, `cicloId`, `codigoPeriodo`, `universidadId`, `carrera`, `recibidaEnUtc`) y `PeriodoAbierto.v1` (S2 → S6: `calendarioId`, `codigoPeriodo`, `abiertoEnUtc`).
- Propiedades opcionales nuevas, compatibles con v1 (los mensajes anteriores se leen con `null`): `postulacionId` en `BecaActivada.v1`, y `codigoPeriodo` en `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1` y `PagoDevuelto.v1`.
- S6 los consume en la cola `s6.consolidado-institucional` (Inbox `ci_inbox`) junto con `PeriodoMarcadoActual.v1` y `AporteRegistrado.v1`, y escribe solo las colecciones `ci_*` de MongoDB. Cuando falta `codigoPeriodo`, ubica el hecho en el periodo que tenía como actual en `occurredAtUtc`.


## Coherencia RF-23 (HU-23.1, estado financiero por programa)

- No se agrega ni modifica ningún esquema en `Ascenso.Contracts`; todos los eventos consumidos ya existen en versión `v1`.
- S6 consume en la cola dedicada `s6.estado-financiero` (Inbox `ef_inbox`) los 15 eventos siguientes: `AporteRegistrado.v1` (S2), `OfertaEmitida.v1`, `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1`, `BecaActivada.v1`, `BecaSuspendida.v1`, `BecaInactivada.v1`, `BecaRevocada.v1`, `RenovacionSolicitada.v1`, `RenovacionAprobada.v1`, `RenovacionRechazada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1` y `PagoDevuelto.v1` (S4).
- Escribe únicamente en las colecciones `ef_*` de MongoDB (`ef_aportes`, `ef_ofertas`, `ef_becas`, `ef_renovaciones`, `ef_pagos`, `ef_snapshots`, `ef_exportaciones`, `ef_archivos_exportacion`, `ef_inbox`), con tolerancia a desorden de llegada y sin datos socioeconómicos individuales.


## Coherencia RF-36 (HU-36.1, exportación para auditoría)

- No se agrega ni modifica ningún esquema en `Ascenso.Contracts`; todos los eventos consumidos ya existen en versión `v1`.
- S6 agrega la cola durable `s6.auditoria-exportacion` (Inbox `aud_inbox`), enlazada a la *routing key* `DecisionRegistradaV1` en `ascenso.eventos` (y aceptando también `DecisionRegistrada.v1`), para proyectar todas las decisiones en `aud_decisiones` en modo *append-only* y de solo lectura desde la exportación. No almacena `DatosResumenJson` crudo: únicamente extrae `pagoId` y `metodo` en `PAGO_REGISTRADO` y `PAGO_CONFIRMADO` para correlacionar el método en `USO_FONDOS`.
- En el proyector existente `s6.estado-financiero` (`RF-23`), `ef_pagos` se amplía de forma aditiva con cuatro campos opcionales ya presentes en `PagoConfirmado.v1` (`desembolsoId`, `fechaPago`, `destinatario`, `codigoPeriodo`), sin romper documentos previos ni alterar la preservación de `incidencia`.
- Escribe únicamente en las colecciones `aud_*` de MongoDB (`aud_decisiones`, `aud_exportaciones`, `aud_archivos_exportacion`, `aud_inbox`) y la ampliación aditiva de `ef_pagos`.
