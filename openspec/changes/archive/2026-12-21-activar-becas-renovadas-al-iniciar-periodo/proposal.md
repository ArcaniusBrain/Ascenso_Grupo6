# Proposal

## Why

Al aprobar una renovación, la beca pasa de *Activa* a *Renovada* (HU-26.2), y debe volver a *Activa* cuando Dirección marca como actual el periodo renovado. Esa regla viene de HU-38.2, de HU-26.2 («Una beca *Renovada* vuelve a *Activa* al iniciar el nuevo periodo (S4)»), del supuesto S4 y de DDD v3.3 §15.2 (`Renovada --> Activa : IniciarNuevoPeriodo()`, DDD-08).

S2 ya publica `PeriodoMarcadoActual.v1`, y el contrato lo declara consumido por S4, pero S4 no lo consume y `Beca` no tiene `IniciarNuevoPeriodo`. Por eso una beca renovada se queda en *Renovada* para siempre. Mientras tanto no se le puede pedir pausa (HU-27.1) ni pagar sus desembolsos (HU-19.1), porque esas operaciones exigen una beca *Activa*. El hueco apareció en el recorrido del frontend de renovación (PR #43, 20-dic-2026).

## What Changes

- `Beca` gana la transición *Renovada* → *Activa* para el periodo renovado. Se registra con su decisión (actor sistema) y publica `BecaActivada.v1`.
- S4 consume `PeriodoMarcadoActual.v1` en su cola actual, con su Inbox, y guarda el inicio de periodo pendiente.
- Una tarea en segundo plano de S4 aplica el cambio por lotes. Cada beca va en su propia transacción y el proceso es idempotente y reanudable (HU-38.2 FA-4, Anexo A). Solo toca las becas *Renovada* para ese periodo.
- No cambia la inactivación de las renovaciones rechazadas: desde R38 y DDD-08/DDD-22 la hace el cierre de la ventana de renovación, que ya existe.
- **No cambia ningún contrato.** `PeriodoMarcadoActual.v1` y `BecaActivada.v1` ya existen. En `EVENTOS_E_INTERFACES.md` solo se agrega a la descripción de `BecaActivada.v1` un caso nuevo en que se publica.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `renovaciones`: la beca *Renovada* vuelve a *Activa* cuando se marca como actual el periodo renovado (HU-38.2, HU-26.2).

## Impact

- **S4 Gestión de Becas:**
  - `Beca.IniciarNuevoPeriodo`.
  - Un procesador de `PeriodoMarcadoActual.v1` en `ConsumidorEventosBecaRabbitMqWorker`.
  - Una tabla de inicios de periodo pendientes, con migración de EF Core.
  - Un trabajo de Hangfire paginado, la consulta de candidatas y sus pruebas.
- **S2 (Jesús, dueño de RF-38):** sin cambios de código. Se registra el acuerdo en `INTEGRACION_EQUIPO.md` de S2 y de S4, porque este cambio implementa la parte de S4 de su HU-38.2.
- **S3, S5 y S6:** ya consumen `BecaActivada.v1` y lo tratan igual que una reanudación. No requieren cambios.
- **Documentación compartida:** se actualiza la descripción de `BecaActivada.v1` en `contracts/EVENTOS_E_INTERFACES.md`. El DDD no cambia, porque ya describe este flujo en §16.4e.
- **Dueño:** Sebas (RF-26), con acuerdo de Jesús (RF-38) y aviso a Leonel (`Beca` compartida).
