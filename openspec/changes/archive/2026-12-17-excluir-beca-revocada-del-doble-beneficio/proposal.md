# Proposal

## Why

Al revocar una beca (**RF-22**, **HU-22.1**), S4 la deja *Revocada*, pero su beneficio dentro del agregado `BeneficiosPersona` sigue marcado como activo. La regla de no doble beneficio (**HU-16.1**, decisión del cliente **C2**) solo cuenta como activas las becas *Otorgada*, *Activa*, *Suspendida* y *Renovada* (supuesto **S6**). Por eso, hoy una beca revocada sigue bloqueando a la persona: le impide aceptar la oferta de otro programa «completo» y su monto sigue sumando contra el tope de matrícula del periodo. Es una deuda de `revocar-beca` que Leonel anotó en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` (sección RF-16).

El DDD ya fija cómo se resuelve. Su tabla de eventos de dominio (`DDD_v3.3`, «`BecaRevocada` → `BeneficiosPersona`») pone a `BeneficiosPersona` como consumidor de `BecaRevocada`. La regla «una transacción, un agregado» (lámina 34) impide hacerlo dentro de la transacción de la revocación, porque su única excepción es la aceptación (**D-3**). Conviene cerrarlo ahora, antes de RF-26 y RF-27. *Inactivar* y *Concluir* necesitarán el mismo mecanismo, y este cambio lo deja listo para reutilizar.

## What Changes

- **Domain:** `BeneficiosPersona` gana un método que refleja el nuevo estado de una de sus becas. Decide si sigue contando como activa con `PoliticaEstadoBeca.CuentaComoActiva`, la única fuente de verdad que ya existe en S4. Si la beca no figura entre sus beneficios, no hace nada. Solo cambia la versión cuando el valor cambia.
- **Application:** un caso de uso nuevo, `ExcluirBecaDelDobleBeneficio`. Su handler es delgado: carga la `BeneficiosPersona` del postulante, invoca el dominio con el estado *Revocada* y confirma.
- **Infrastructure:**
  - un consumidor RabbitMQ en S4 de su propio evento `BecaRevocada.v1`, con Inbox idempotente en la misma transacción que el agregado (**ADR-13**). Es el mismo patrón que el consumidor de S5.
  - una migración de datos que apaga los beneficios de las becas que ya estaban *Revocada* antes de este cambio.
- **Contratos (solo documentación):** S4 se agrega como consumidor de `BecaRevocada.v1` en `contracts/EVENTOS_E_INTERFACES.md` y en `CATALOGO_EVENTOS_INTEGRACION.csv`. El esquema del evento no cambia.
- **Spec:** el requisito de no doble beneficio de `ofertas` gana un escenario explícito: una beca *Revocada* no cuenta.

No hay cambios **BREAKING**: no cambian las rutas HTTP, los mensajes al usuario ni el esquema de los eventos.

## Capabilities

### New Capabilities
<!-- Ninguna. -->

### Modified Capabilities
- `ofertas`: el requisito «Regla simultánea de no doble beneficio y consistencia bajo concurrencia (HU-16.1)» agrega que una beca *Revocada* no cuenta como activa: ni bloquea la aceptación de otro programa «completo» ni suma para el tope de matrícula del periodo.

## Impact

- **Servicios afectados:** solo **S4** (`services/Ascenso.S4.Becas`):
  - Domain: `Agregados/BeneficiosPersona.cs`.
  - Application: `CasosDeUso/DobleBeneficio/`, una carpeta nueva.
  - Infrastructure: `Mensajeria/`, carpeta nueva igual a la de S5; registro en `DependencyInjection.cs`; migración de datos.
  - Pruebas: `tests/{Unit,Integration,Architecture}`.
- **S2, S3 y S6:** sin cambios de código. La liberación del presupuesto (HU-22.2) sigue pendiente del consumidor de S2 (Jesús) y no forma parte de este cambio.
- **`Ascenso.Contracts`:** no se modifica. `BecaRevocadaV1` ya trae `BecaId` y `PostulanteId`. Solo cambia la lista de consumidores en la documentación del contrato. Como es aditivo, basta con avisar al equipo.
- **`Ascenso.SharedKernel` y `Ascenso.Messaging.Outbox`:** no se modifican. Se reutilizan `InboxMessage`, `RabbitMqOptions` y la tabla `inbox_messages`, que ya existe en `s4_becas`.
- **Agregado compartido con Leonel:** `BeneficiosPersona` lo usa `AceptarOferta` (RF-16). Se avisa y se anota en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`, y la nota pendiente de RF-16 se marca como resuelta.
