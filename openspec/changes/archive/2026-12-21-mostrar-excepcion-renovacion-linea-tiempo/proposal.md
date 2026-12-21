# Proposal

## Why

Cuando el coordinador registra la excepción del programa a una beca sin solicitud de renovación (HU-26.2 E5 y E12, DDD-22), S4 genera una decisión `EXCEPCION_RENOVACION`. El catálogo de la línea de tiempo de S6 (RF-28, HU-28.1) no conoce ese tipo. Por eso el evento sale con su nombre interno («EXCEPCION_RENOVACION»), sin detalle y en la categoría *OTRO*, y no entre las renovaciones. HU-28.1 exige que cada evento muestre su fecha, su tipo y su detalle.

El problema apareció en el recorrido del frontend de la línea de tiempo (PR #45, 20-dic-2026). Se corrige ahora, antes de la entrega, porque el becario y el coordinador ya ven esa etiqueta cruda en «Mi beca».

## What Changes

- El catálogo de la línea de tiempo de S6 clasifica `EXCEPCION_RENOVACION` en la categoría de renovación y le da el nombre legible «Excepción de renovación».
- El detalle del evento muestra el periodo de la excepción (`codigoPeriodo`) al coordinador y al becario. Como en los demás tipos, salvo la suspensión, la justificación la ve solo el personal interno.
- Los eventos de excepción que ya se proyectaron en MongoDB con la categoría *OTRO* se muestran con su categoría correcta al leerlos. No hace falta volver a proyectarlos.
- No cambia S4 ni los contratos: el tipo ya existe en `TipoDecision` del Shared Kernel y ya viaja en `DecisionRegistrada.v1`.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `becas`: la línea de tiempo de una beca muestra la excepción de renovación con su nombre, su categoría y su detalle (HU-28.1, HU-26.2).

## Impact

- **S6 Comunicaciones y Reportería:** `CatalogoEventosLineaTiempo` (categoría y etiqueta), `PoliticaDetalleEventoLineaTiempo` (campos del detalle) y la lectura de `LineaTiempoMongo` (corrección de la categoría guardada). Más las pruebas unitarias y de integración de la línea de tiempo.
- **Sin cambios** en S4, en el frontend, en `Ascenso.Contracts` ni en el Shared Kernel. Por eso no hace falta acuerdo con el equipo.
- **Dueño:** Sebas (RF-26 y RF-28).
