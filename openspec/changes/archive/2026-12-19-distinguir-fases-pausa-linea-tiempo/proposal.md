# Proposal

## Why

La línea de tiempo (RF-28, HU-28.1) muestra con la misma etiqueta «Pausa» una pausa solicitada, una aprobada y una rechazada (RF-27, HU-27.1). Un becario con la pausa rechazada ve «Pausa» en su historial, como si la tuviera. Pasa lo mismo con la verificación académica no favorable (HU-27.2 FA-2): se muestra como «Reactivación», aunque la beca sigue *Suspendida*.

Cada evento debe indicar su tipo y su detalle (RF-28). El fallo aparece ahora porque RF-27 y RF-28 se hicieron en paralelo: RF-27 reutilizó los tipos de decisión de pausa y reactivación con un dato adicional (decisión D-6), y RF-28 todavía no lo lee.

## What Changes

- El evento de pausa se muestra como «Pausa solicitada», «Pausa aprobada» o «Pausa rechazada».
- La verificación académica no favorable se muestra como «Verificación académica no favorable». La favorable sigue como «Reactivación».
- Un registro sin ese dato, o con un valor desconocido, conserva la etiqueta actual («Pausa» o «Reactivación»).
- La documentación del contrato fija `fase` y `resultado` como datos que S6 consume y que no deben renombrarse.

Nada es **BREAKING**: no cambian las rutas, los campos de la respuesta ni los eventos.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `becas`: la línea de tiempo distingue las fases de la pausa y el resultado de la verificación académica (HU-28.1, HU-27.1, HU-27.2).

## Impact

- **S6:** etiquetas de la línea de tiempo en `Domain`, con sus pruebas.
- **Contratos:** solo documentación (`contracts/openapi.yaml` y `contracts/EVENTOS_E_INTERFACES.md`). No cambian `Ascenso.Contracts` ni el Shared Kernel.
- **S4:** ningún cambio de código; ya publica los dos datos.
- **Acuerdos:** aviso a Daniel (S6), que tiene pendiente el acuerdo 5 de RF-27 sobre estos mismos datos.
