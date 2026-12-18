# Proposal

## Why

Una beca no renovada queda *Inactiva* y no recibe dinero en el siguiente periodo, tanto si el becario no pidió la renovación dentro de la ventana como si se la rechazaron, salvo la excepción que defina el programa (**RF-26**, **HU-26.2**, **C3**). El cliente cerró en la Ronda 5 que la beca no renovada pasa a *Inactiva* **en la fecha de cierre** de la ventana de renovación (**R38**, pendiente A8), y el DDD v3.3 lo fijó como **único disparador** de *Activa* → *Inactiva* por no renovación, con un proceso programado (**DDD-08**, `§15.2`, `§16.2`; v1.3 §9). La beca *Inactiva* **no libera** su presupuesto ni su cupo (**R27**) y **no cuenta** como activa para el no doble beneficio (**C3**, S6).

HU-26.2 se escribió antes de R38 y describe que el coordinador confirma caso por caso; R38 y el DDD lo reemplazan por el cierre automático. Este cambio aplica R38 y conserva lo que la HU fija y R38 no contradice: la lista de becas sin solicitud, la excepción con justificación y el control por programa. Es el tercero de los tres cambios de RF-26 (ver `solicitar-renovacion-beca/design.md`).

Aplica **ADR-08**, **ADR-12**, **ADR-13**, **ADR-16**/**ADR-25**, Hangfire (lámina de decisiones obligatorias) y el Anexo A HU-26.2 (proceso asíncrono, paginado, reanudable e idempotente).

## What Changes

- Proceso programado en S4 (Hangfire) que, cuando una ventana de renovación ya cerró (después de las 23:59 UTC-4 del día de cierre), pasa a *Inactiva* cada beca *Activa* del programa sin solicitud ni excepción para ese periodo, o con la solicitud rechazada, con `RegistroDecision` `INACTIVACION` por beca y `BecaInactivada.v1` (**HU-26.2** E4, R38).
- Las becas con la solicitud pendiente al cierre siguen *Activa* hasta que se resuelva; el proceso las vuelve a revisar en cada corrida.
- Excepción del programa: el coordinador la registra con justificación obligatoria para una beca *Activa* sin solicitud; la beca exceptuada no se inactiva (**HU-26.2** E5, E12).
- Lista para el coordinador de las becas de su programa sin solicitud de renovación para un periodo, con el mensaje de E6 cuando no hay ninguna (**HU-26.2** E6, E14).
- S4 consume su propio `BecaInactivada.v1` para que la beca deje de contar en `BeneficiosPersona` (C3, HU-16.1).
- Nuevo tipo de decisión `EXCEPCION_RENOVACION` en el Shared Kernel.

## Capabilities

### New Capabilities
- `renovaciones`: se agregan los requisitos de resolución de las becas no renovadas (inactivación al cierre de la ventana, solicitudes pendientes que no se interrumpen, excepción del programa, lista de becas sin solicitud, beca *Inactiva* sin renovación y doble beneficio). La capacidad la crea `solicitar-renovacion-beca`; este cambio se archiva el último.

### Modified Capabilities
<!-- Ninguna. -->

## Impact

- **S4** (`services/Ascenso.S4.Becas`): dominio (`InactivarPorNoRenovacion`, `ExcepcionRenovacion`, cierre procesado en `VentanaRenovacion`), aplicación (job y handlers), infraestructura (Hangfire, consumidor, migración) y API.
- **S2** (Jesús): sin cambios; ya ignora `BecaInactivada.v1` para liberar (R27).
- **S3** (Daniel y Diego) y **S6**: ya consumen `BecaInactivada.v1` (contrato sin cambios); S6 avisa al becario si RF-29 lo decide.
- **Shared Kernel (acuerdo de todo el equipo):** valor nuevo `EXCEPCION_RENOVACION` en `TipoDecision` (el catálogo del DDD §14 pasa de 38 a 39 valores).
- **Contratos:** `BecaInactivada.v1` sin cambio de esquema; S4 pasa a ser consumidor. Se actualizan `contracts/openapi.yaml`, `EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`.
- **DDD:** entidad `ExcepcionRenovacion` en `Beca` y regla de inactivación de la beca rechazada al cierre (§11b, §15.2, §14).
- **Persistencia:** migración en `s4_becas` (excepciones y marca de cierre procesado).
