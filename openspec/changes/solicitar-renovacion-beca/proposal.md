# Proposal

## Why

La renovación no es automática: el becario con beca *Activa* debe pedirla dentro de una ventana que el coordinador define para cada programa y periodo académico, evaluada en **UTC-4** con el día de cierre incluido **hasta las 23:59** (**RF-26**, **HU-26.1**, **R20**). Hoy S4 no tiene el agregado `VentanaRenovacion` ni la entidad `SolicitudRenovacion`, aunque S2 ya expone la reserva privada de renovación y el contrato interno la documenta.

El cliente cerró en la Ronda 5 que **el monto de la renovación se fija al enviar la solicitud** (**R31**, pendiente A1), y que ese monto se reserva en ese momento como presupuesto no disponible (**HU-12.2**, **C1**, DDD D-1). El equipo cerró que dos solicitudes concurrentes que superan el disponible rechazan la segunda (**C19**). Este cambio es el primero de los tres en que se divide **RF-26** (ver `design.md`): sin la solicitud registrada y su reserva no puede existir la evaluación (`resolver-solicitud-renovacion`) ni el cierre de la ventana (`inactivar-becas-no-renovadas`).

Aplica **ADR-02** (lista cerrada S4 → S2), **ADR-12** (`RegistroDecision` en la misma transacción), **ADR-13** (Outbox), **ADR-16**/**ADR-25** (versión explícita), **ADR-26** (conciliación segura S2 → S4 antes de liberar) y `DDD_v3.3 §11a`, `§11b`, `§15.11`.

## What Changes

- Agregar en S4 el agregado `VentanaRenovacion` (programa, periodo, apertura y cierre) con su regla de fechas y una sola ventana por programa y periodo (**HU-26.1** E1, E2, E10).
- Permitir al becario consultar la ventana de renovación del programa de su propia beca, o saber que aún no hay una definida (**HU-26.1** E3, E9).
- Agregar en `Beca` la entidad `SolicitudRenovacion` (*Pendiente* al crearse) y el método `SolicitarRenovacion`, que exige beca *Activa* y ventana abierta del propio programa (**HU-26.1** E4–E9, E11).
- Reservar en S2 el monto de la renovación **antes** de registrar la solicitud, con compensación si el registro falla (**R31**, D-1, **C19**). Si S2 no tiene disponible, la solicitud no se registra (**HU-26.2** E3 y E10 trasladados al momento de la reserva por R31).
- Registrar `RegistroDecision` `RENOVACION_SOLICITADA` y publicar el evento nuevo `RenovacionSolicitada.v1` en la misma transacción.
- Extender la consulta privada de vínculo (`GET /internal/v1/reservas/{reservaId}/vinculo`) para que reconozca las reservas de renovación, de modo que el conciliador de S2 no las libere como huérfanas (**ADR-26**).
- Rutas públicas nuevas para definir y consultar la ventana y para consultar la renovación de una beca; la ruta existente `POST /api/v1/becas/{becaId}/renovaciones` gana `operationId`.

## Capabilities

### New Capabilities
- `renovaciones`: ventanas de renovación por programa y periodo, y solicitudes de renovación de los becarios con su compromiso de presupuesto (**RF-26**). Es la capacidad del catálogo de `openspec/config.yaml`; aún no existe en `openspec/specs/`.

### Modified Capabilities
<!-- Ninguna. -->

## Impact

- **S4** (`services/Ascenso.S4.Becas`): dominio, aplicación, infraestructura (EF Core, migración, cliente HTTP a S2) y API.
- **S2** (Jesús): sin cambios de código. Se usa la ruta privada ya implementada `POST /internal/v1/fondos/reservas/renovaciones`. Su conciliador de reservas huérfanas empieza a recibir `SOLICITUD_RENOVACION` como vínculo; el consumo de `RenovacionSolicitada.v1` para vincular la reserva es opcional y se acuerda.
- **S6** (Daniel): consumidor previsto de `RenovacionSolicitada.v1` para avisar al coordinador (RF-29). Este cambio no toca S6.
- **Contratos (`Ascenso.Contracts`), acuerdo de todo el equipo:** evento nuevo `RenovacionSolicitadaV1`. Se actualizan `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`.
- **Shared Kernel:** sin cambios. Se reutilizan `VentanaFechas`, `CodigoPeriodo`, `Dinero`, `RegistroDecision` (`RENOVACION_SOLICITADA` ya existe) e `IRelojNegocio`.
- **Agregado `Beca` compartido con Leonel:** se agrega la colección `SolicitudRenovacion` sin tocar desembolsos ni ofertas.
- **DDD:** `docs/dominio/DDD_v3.3.md` recibe la referencia de reserva en `SolicitudRenovacion` y la nota del origen provisional del monto.
- **Persistencia:** migración EF Core en `s4_becas` (tablas de ventanas y de solicitudes).
