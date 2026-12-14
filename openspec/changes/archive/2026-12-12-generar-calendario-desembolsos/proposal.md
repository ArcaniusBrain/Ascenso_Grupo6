# Proposal

## Why

Cuando una beca pasa a estado *Activa* (tras aceptar una oferta sin compromiso según `S10` o tras firmar el compromiso según `HU-17.2`), el personal financiero requiere definir su calendario de desembolsos por periodo sin superar el monto aprobado en la oferta (`RF-19`, `HU-19.1`), respetando el modelo de monto fijo por periodo (`C1`), la modalidad de pago fijada por el programa (`R9`), las fechas de periodo definidas por universidad (`C4`), el estado *Inactiva* (`C3`), el aplazamiento durante suspensiones (`R12`, `DDD-09`) y la zona horaria de negocio `UTC-4` (`R20`). Hoy `S4` cuenta con el agregado `Beca`, sus tramos aprobados (`TramoBeca`), su ciclo de suspensión/revocación (`RF-21`, `RF-22`) y el bloqueo `ExigirDesembolsosPermitidos()` (`RF-17`), pero aún no modela la entidad `Desembolso` ni los endpoints para generar, editar y consultar el calendario de desembolsos.

Este cambio implementa `RF-19` (`HU-19.1`) dentro de `S4` respetando las fronteras de arquitectura (`ADR-02`, `ADR-04`, `ADR-05`, `ADR-08`, `ADR-16`, `ADR-25`, `DDD_v3.3 §11b, §15.4`), protegiendo los estados ya pagados o con incidencia para el futuro `RF-20` y conectando las transiciones de `Desembolso` ante suspensión, reanudación y revocación de la beca.

## What Changes

- **Dominio de `Beca` (`DDD_v3.3 §11b, §15.4`, `DDD-09`):**
  - Incorporar la entidad interna `Desembolso` y las enumeraciones `EstadoDesembolso` (*Programado*, *Aplazado*, *Pagado*, *ConIncidencia*, *Cancelado*) y `DestinatarioDesembolso` (*Becario*, *Universidad*) dentro del agregado `Beca`, exigiendo monto positivo (`> 0`) en cada desembolso programado.
  - Implementar `Beca.ProgramarDesembolsos(...)` para definir o editar los desembolsos en estado *Programado* de un periodo únicamente cuando la beca está *Activa* y el programa tiene monto y modalidad configurados (`FA-1`), derivando el destinatario exclusivamente desde la modalidad del programa (`R9`) y garantizando en una misma transacción que la suma de desembolsos del periodo (conservando los ya *Pagado*, *ConIncidencia* o *Cancelado* pensando en `RF-20`) no supere lo aprobado en el `TramoBeca` correspondiente.
  - Conectar en `Beca.Suspender(...)` (`Programado -> Aplazado` para desembolsos con fecha dentro de la suspensión, `R12`/`DDD-09`), `Beca.Reanudar(...)` (`Aplazado -> Programado`) y `Beca.Revocar(...)` (`Programado | Aplazado | ConIncidencia -> Cancelado`).
- **Casos de uso y control de acceso (`Application` / `Api`):**
  - Exponer `PUT /api/v1/becas/{becaId}/calendario-desembolsos` exclusivo para el rol `FINANZAS` (alcance global o acotado si el token/cabecera informa `ProgramasAsignados`) con control de concurrencia optimista explícito sobre `Beca.Version` (`ADR-25`).
  - Exponer `GET /api/v1/becas/{becaId}/calendario-desembolsos` para el rol `FINANZAS`, el becario titular (exclusivamente su propio calendario) y el coordinador asignado al programa.
- **Persistencia y proyecciones locales (`s4_becas`):**
  - Persistir `s4_becas.desembolsos_beca`, ampliar `s4_becas.referencia_programas` con `monto_por_periodo` y `modalidad` nullable (para validar `FA-1` sin llamadas síncronas a `S2`) e incorporar la proyección local mínima `s4_becas.referencia_universidades` (para resolver el nombre de la universidad en pagos directos).
- **Contratos e integración:**
  - Documentar las rutas y esquemas del calendario de desembolsos en `contracts/openapi.yaml`.
  - Documentar en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` las conexiones entre `RF-19`, `RF-21`/`RF-22` (Sebas), las proyecciones esperadas de `S2` (Jesús) y las garantías para `RF-20` (Leonel).

## Capabilities

### New Capabilities
- `desembolsos-pagos`: definición, edición y consulta del calendario de desembolsos por becario sin superar lo aprobado en la oferta por periodo, con control de acceso por rol/titularidad, concurrencia optimista y transiciones automáticas ante suspensión, reanudación y revocación (`RF-19`, `HU-19.1`, `DDD-09`).

### Modified Capabilities

## Impact

- **Servicios afectados:** únicamente `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/` en `Domain`, `Application`, `Infrastructure`, `Api`, pruebas `Unit`/`Integration`/`Architecture`, migración EF Core y `INTEGRACION_EQUIPO.md`).
- **Contratos:** se añaden `GET /api/v1/becas/{becaId}/calendario-desembolsos` y `PUT /api/v1/becas/{becaId}/calendario-desembolsos` con sus esquemas en `contracts/openapi.yaml`.
- **Sin modificaciones en otros servicios ni bloques compartidos:** `S1`, `S2`, `S3`, `S5`, `S6`, `Ascenso.SharedKernel` (`TipoDecision` permanece sin cambios) y `Ascenso.Contracts` (no introduce eventos de integración externos) no se modifican.
