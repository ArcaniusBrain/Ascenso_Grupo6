# Design

## Context

La motivación está en `proposal.md`, sección «Why». Este es el estado actual de S4 que condiciona el diseño:

- `Beca.Revocar` (`Domain/Agregados/Beca.cs`) deja la beca *Revocada*. `RevocarBecaHandler` (`Application/CasosDeUso/GestionBeca/RevocarBeca.cs`) confirma en una transacción la beca, su `RegistroDecision` `REVOCACION` y `BecaRevocada.v1` en el Outbox. `BeneficiosPersona` no se toca.
- `BeneficiosPersona` (`Domain/Agregados/BeneficiosPersona.cs`) ya expone `ActualizarEstado(becaId, cuentaComoActiva)`, pero nadie lo invoca fuera de las pruebas. `RegistrarAceptacion` solo cuenta los `BeneficioVigente` con `CuentaComoActiva = true`.
- `PoliticaEstadoBeca.CuentaComoActiva(EstadoBeca)` (`Domain/Servicios/`) es la única fuente de verdad en S4 sobre qué estados cuentan como activos (S6): *Otorgada*, *Activa*, *Suspendida* y *Renovada*.
- S4 publica al exchange topic `ascenso.eventos` con el tipo de evento como clave de enrutamiento (`AddOutboxRabbitMqDispatcher`). Ya tiene la tabla `inbox_messages` (`ConfigurarOutboxEInbox`), pero todavía no consume ningún evento.
- S5 ya trae el patrón de consumo: `ConsumidorReferenciasRabbitMqWorker` y `ProyectorReferenciasSeguimiento`, con Inbox por `(consumidor, eventId)`, *ack* al procesar y *nack* con reencolado si falla. Si `RabbitMq:Host` está vacío, el consumidor queda inactivo.

**Agregados y elementos del DDD que intervienen:**

- `Beca`, el productor de `BecaRevocada`.
- `BeneficiosPersona` con `BeneficioVigente`, el consumidor.
- La tabla de eventos de dominio de `DDD_v3.3`, que pone a `BeneficiosPersona` como consumidor de `BecaRevocada` y reserva la misma vía para `BecaInactivada` y `BecaConcluida`.

**ADR que se aplican:** ADR-02 (frontera de S4), ADR-04 (cuatro capas), ADR-05/ADR-13 (Outbox/Inbox, al menos una vez), ADR-16/ADR-25 (versión explícita) y la lámina 34 («una transacción, un agregado»; única excepción D-3).

## Goals / Non-Goals

**Goals:**

- Que `BeneficiosPersona` refleje la revocación en una transacción propia, de forma idempotente y tolerante a reintentos.
- Dejar el caso de uso y el consumidor listos para que RF-26 y RF-27 agreguen *Inactivar* y *Concluir* con solo sumar el tipo de evento.
- Corregir los beneficios de las becas que ya estaban *Revocada*.

**Non-Goals:**

- Consumir `BecaRevocada.v1` en S2 para liberar presupuesto y cupo (HU-22.2, Jesús).
- Implementar la ruta interna `S3 → S4` `GET /internal/v1/beneficios-persona/{personaId}/vigentes`. Está en `contracts/openapi-interno.yaml` pero aún no existe en la Api de S4, y pertenece a la integración de HU-01.2. Se anota como pendiente en `INTEGRACION_EQUIPO.md`.
- Tocar *Suspender* y *Reanudar*: una beca *Suspendida* sigue contando como activa (S6), así que no requieren cambios en `BeneficiosPersona`.

## Decisions

### 1. La regla vive en `BeneficiosPersona`, no en el handler

Se agrega `BeneficiosPersona.ReflejarEstadoBeca(Guid becaId, EstadoBeca nuevoEstado)`. Este método:

1. Calcula si la beca sigue contando con `PoliticaEstadoBeca.CuentaComoActiva(nuevoEstado)`.
2. Delega en el `ActualizarEstado` existente, que no hace nada si la beca no figura entre los beneficios o si el valor no cambia, y solo en ese caso no sube la `Version`.

El handler pasa el estado y no decide nada (handlers delgados).

- *Alternativa descartada:* que el handler calcule `cuentaComoActiva` y llame directo a `ActualizarEstado(becaId, false)`. Funcionaría, pero dejaría en Application la decisión de qué estados cuentan, que es regla de dominio (S6).

### 2. Consistencia eventual dentro de S4 con el propio `BecaRevocada.v1`

`RevocarBecaHandler` no cambia. Un consumidor nuevo de S4 escucha `BecaRevocada.v1` en una cola propia y actualiza `BeneficiosPersona` en una transacción aparte.

- *Alternativa descartada A: actualizar ambos agregados en la transacción de la revocación.* Violaría «una transacción, un agregado». D-3 es la única excepción y solo cubre la aceptación. Habría que modificar el DDD.
- *Alternativa descartada B: un manejador en memoria después del `commit`.* No es durable: si el proceso cae entre la revocación y la segunda transacción, el beneficio queda activo para siempre.
- *Alternativa descartada C: una tarea Hangfire de conciliación.* Es durable y no depende del broker, pero se aparta de «reacciona al evento» del DDD y agrega latencia por intervalo. El equipo eligió el consumidor (decisión de Sebas en la exploración).

### 3. Ubicación por capas, según el molde de S4

```
Domain/
  Agregados/BeneficiosPersona.cs          + ReflejarEstadoBeca(becaId, nuevoEstado)
Application/
  CasosDeUso/DobleBeneficio/
    ExcluirBecaDelDobleBeneficio.cs       command + handler delgado
Infrastructure/
  Mensajeria/
    ProcesadorEventosBeneficios.cs        Inbox + deserializa + envía el command
    ConsumidorEventosBecaRabbitMqWorker.cs BackgroundService (cola s4.beneficios-persona)
  DependencyInjection.cs                  registra el procesador y el worker
  Persistencia/Migrations/                ExcluirBecasRevocadasDelDobleBeneficio (solo datos)
```

- La carpeta se llama `DobleBeneficio` y no `BeneficiosPersona` para que el namespace no choque con el nombre del agregado.
- `IBeneficiosPersonaRepository` ya está en `Domain/Repositorios/` y no cambia.

### 4. Caso de uso `ExcluirBecaDelDobleBeneficio`

El comando es `ExcluirBecaDelDobleBeneficioCommand(Guid BecaId, Guid PostulanteId, EstadoBeca NuevoEstado)`. El handler sigue cuatro pasos:

1. `IBeneficiosPersonaRepository.ObtenerPorPostulanteAsync(PostulanteId)`.
2. Si no existe, termina sin error. Ocurre con becas creadas antes de D-3 o con datos sembrados.
3. Llama a `beneficios.ReflejarEstadoBeca(BecaId, NuevoEstado)`.
4. Confirma con `IUnidadTrabajoBecas.ConfirmarAsync([])`.

No se crea `RegistroDecision`: no es una decisión de una persona, sino la consecuencia técnica de la `REVOCACION` que ya quedó registrada (ADR-12). Tampoco publica eventos.

Ante un conflicto de `Version` (por ejemplo, una aceptación simultánea de la misma persona), el puerto lanza `ExcepcionConflictoConcurrencia`. El consumidor no confirma el mensaje y RabbitMQ lo reentrega: al reintentar se relee el agregado y el cambio se aplica sobre la versión nueva.

### 5. Inbox en la misma transacción que el agregado

`ProcesadorEventosBeneficios` comparte el alcance de DI y el `BecaDbContext` del handler:

1. Si ya existe `InboxMessage(consumidor = "s4.beneficios-persona", eventId)`, devuelve `DUPLICADO_OMITIDO`.
2. Si el tipo de evento no es relevante, devuelve `EVENTO_NO_RELEVANTE` sin registrar nada.
3. Si no, deserializa `BecaRevocadaV1` (payload solo o dentro del sobre, igual que S5) y agrega el `InboxMessage` al contexto sin guardarlo.
4. Envía el command por MediatR. El `SaveChanges` de `ConfirmarAsync` persiste en una sola transacción el agregado y la marca de Inbox.

Si el handler termina sin cambios, porque la persona no existe o el valor ya era el mismo, el procesador guarda solo la marca de Inbox.

La cola es `s4.beneficios-persona` y se enlaza a la clave `BecaRevocada.v1`. Más adelante se le sumarán `BecaInactivada.v1` y `BecaConcluida.v1` (RF-26 y RF-27).

### 6. Migración de datos para las revocaciones anteriores

La migración EF Core `ExcluirBecasRevocadasDelDobleBeneficio` no tiene operaciones de esquema. Ejecuta SQL en `s4_becas`, todo dentro del mismo schema:

```sql
UPDATE s4_becas.beneficios_persona AS bp SET version = version + 1
 WHERE EXISTS (SELECT 1 FROM s4_becas.beneficios_vigentes AS bv JOIN s4_becas.becas AS b ON b.id = bv.beca_id
               WHERE bv.beneficios_persona_id = bp.id AND bv.cuenta_como_activa AND b.estado = 'Revocada');
UPDATE s4_becas.beneficios_vigentes AS bv SET cuenta_como_activa = false
  FROM s4_becas.becas AS b WHERE b.id = bv.beca_id AND bv.cuenta_como_activa AND b.estado = 'Revocada';
```

Primero se sube la `version` de los agregados afectados, para que una aceptación en vuelo choque. Después se apagan los beneficios. El `Down` no revierte datos y queda vacío con un comentario: volver a encender beneficios de becas revocadas reintroduciría el defecto.

### 7. Contratos

- `BecaRevocadaV1` no cambia.
- En `contracts/EVENTOS_E_INTERFACES.md` y en `CATALOGO_EVENTOS_INTEGRACION.csv`, los consumidores de `BecaRevocada` pasan de «S2, S3, S6» a «S2, S3, S4, S6». El uso se describe como «S4: excluir la beca del doble beneficio (`BeneficiosPersona`)».
- No hay rutas HTTP nuevas, así que `openapi.yaml` no cambia.

## Risks / Trade-offs

- **[Ventana de consistencia eventual]** Entre la revocación y el consumo, la beca sigue contando y una aceptación en ese lapso puede bloquearse por doble beneficio. → Es el lado seguro (*fail closed*): nunca permite un doble beneficio indebido. El lapso es el del Outbox más el broker (segundos). El escenario de la spec dice «después de la revocación» y las pruebas lo verifican tras procesar el evento.
- **[Sin broker en desarrollo o pruebas]** Si `RabbitMq:Host` está vacío, el consumidor no corre y la revocación no apaga el beneficio. → Las pruebas de integración invocan directamente `ProcesadorEventosBeneficios`. En un entorno con broker funciona solo. Se documenta en `INTEGRACION_EQUIPO.md`.
- **[Mensaje que falla siempre]** Un payload corrupto se reencolaría sin fin. → Es el mismo comportamiento que el consumidor de S5. No se agrega cola de mensajes muertos en este cambio. Se registra el error con `EventId` y `EventType`.
- **[Conflicto con `AceptarOferta` de Leonel]** Ambos escriben `BeneficiosPersona`. → La `Version` explícita serializa los dos caminos y el consumidor reintenta. Se avisa a Leonel y se anota en `INTEGRACION_EQUIPO.md`.

## Migration Plan

1. Desplegar S4 con la migración (`deploy/migrar-bd.ps1` / `.sh`, que ya incluyen S4). La migración corrige las revocaciones anteriores.
2. Al arrancar con `RabbitMq:Host` configurado, el worker declara la cola `s4.beneficios-persona` y su enlace. Las revocaciones nuevas se procesan desde ese momento. Los eventos `BecaRevocada.v1` publicados antes no llegan a esta cola nueva, pero la migración ya cubrió esas becas.
3. Para revertir: quitar el registro del worker. Los datos corregidos se conservan a propósito (decisión 6).
