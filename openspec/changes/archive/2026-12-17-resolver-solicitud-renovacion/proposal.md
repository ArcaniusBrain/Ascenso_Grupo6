# Proposal

## Why

El coordinador debe aprobar o rechazar cada solicitud de renovación pendiente de sus programas según el cumplimiento académico del becario, para que solo se renueven las becas que cumplen y que el programa puede financiar (**RF-26**, **HU-26.2**). Al aprobar, la beca pasa de *Activa* a *Renovada*; al rechazar, sigue *Activa* y el presupuesto comprometido vuelve a estar disponible.

La aprobación depende del resultado de la evaluación de permanencia (**RF-25**, **HU-25.1**), que vive en S5. Hoy S5 solo publica `IncumplimientoDetectado.v1` cuando el resultado es "No cumple" (rama `feat/evaluar-cumplimiento-permanencia`), así que S4 no puede distinguir una evaluación favorable de una inexistente, y S4 no puede consultar a S5 de forma síncrona (**ADR-02**). Por **R31** el monto (el del último tramo, decisión del usuario del 17-dic-2026) quedó fijado al enviar la solicitud, y el presupuesto ya está comprometido: por la oferta si el periodo está dentro de la duración original (**R32**), o por la reserva hecha al solicitar si la excede (cambio `solicitar-renovacion-beca`). Aprobar no vuelve a descontar presupuesto (**HU-12.2**, "sin descontar dos veces").

Aplica **ADR-02**, **ADR-08** (máquina de estados explícita), **ADR-12**, **ADR-13**, **ADR-16**/**ADR-25**, **ADR-26**, DDD D-1 y `DDD_v3.3 §11b`, `§15.2`, `§15.11`, `§16.2`. Es el segundo de los tres cambios de RF-26 (ver `design.md` de `solicitar-renovacion-beca`).

## What Changes

- S5 publica en cada evaluación de cumplimiento el evento nuevo `CumplimientoEvaluado.v1` (resultado "Cumple" o "No cumple") y S4 lo proyecta como la última evaluación conocida de cada beca.
- `Beca.AprobarRenovacion`: exige la solicitud *Pendiente*, la beca *Activa* y una última evaluación "Cumple"; agrega el tramo del periodo renovado con el monto comprometido y pasa la beca a *Renovada* (**HU-26.2** E1, E2, E7, E8).
- `Beca.RechazarRenovacion`: la solicitud queda *Rechazada* con autor, fecha y justificación; la beca no cambia de estado y, si la solicitud tenía reserva propia (renovación que excede la duración original), se libera en S2 (**HU-26.2** E13).
- `RegistroDecision` `RENOVACION_APROBADA` y `RENOVACION_RECHAZADA` en la misma transacción, con los eventos nuevos `RenovacionAprobada.v1` (S2 confirma el otorgamiento si trae `ReservaId`, S6 avisa al becario) y `RenovacionRechazada.v1` (S2 libera como respaldo si trae `ReservaId`, S6 avisa).
- Rutas para que el coordinador liste las solicitudes pendientes de sus programas, vea una con la última evaluación de cumplimiento, y la apruebe o la rechace (**HU-26.2** E9, FA-8).
- **HU-26.2 E15** (monto asignado por el coordinador al aprobar) queda fuera: el usuario decidió el 17-dic-2026 que el monto es el del último tramo y no se cambia al aprobar; E15 sigue como pregunta abierta para el cliente (pregunta 1 de RF-26).

## Capabilities

### New Capabilities
- `renovaciones`: se agregan los requisitos de evaluación de la solicitud de renovación (aprobación con cumplimiento favorable, rechazo con liberación del presupuesto, beca que dejó de estar *Activa* y coordinador de otro programa). La capacidad la crea `solicitar-renovacion-beca`; este cambio se archiva después.

### Modified Capabilities
<!-- Ninguna. -->

## Impact

- **S4** (`services/Ascenso.S4.Becas`): dominio, aplicación, infraestructura (proyección local del cumplimiento, consumidor RabbitMQ con Inbox, migración) y API.
- **S5** (`services/Ascenso.S5.SeguimientoAcademico`, también de Sebas): publicar `CumplimientoEvaluado.v1` desde el handler de evaluación de RF-25. **Depende de que `feat/evaluar-cumplimiento-permanencia` esté en `main`.**
- **S2** (Jesús): consumidores de `RenovacionAprobada.v1` (confirmar la reserva con `ConfirmarReservaCommand`, que ya existe) y `RenovacionRechazada.v1` (liberar si la liberación síncrona falló), que solo actúan cuando el evento trae `ReservaId` (renovación que excede la duración original). S4 libera de forma síncrona con la ruta privada ya existente.
- **S6** (Daniel): aviso al becario de la decisión (RF-29, HU-29.1) con los dos eventos nuevos.
- **Contratos (`Ascenso.Contracts`), acuerdo de todo el equipo:** `CumplimientoEvaluadoV1`, `RenovacionAprobadaV1` y `RenovacionRechazadaV1`; se actualizan `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`.
- **Shared Kernel:** sin cambios (`RENOVACION_APROBADA` y `RENOVACION_RECHAZADA` ya existen).
- **DDD:** relación **Seguimiento → Gestión de Becas** en el Context Map por el evento nuevo.
- **Persistencia:** migraciones en `s4_becas` (resolución de la solicitud y referencia de cumplimiento).
