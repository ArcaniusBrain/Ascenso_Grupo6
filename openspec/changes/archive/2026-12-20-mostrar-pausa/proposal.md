# Proposal — `mostrar-pausa` (RF-27 · HU-27.1, HU-27.2 · frontend)

## Why

S4 ya implementa la pausa de la beca (`pausar-y-reactivar-beca`, archivado el 17-dic-2026): solicitud del becario, decisión del coordinador, reactivación tras verificar el estatus académico y vencimiento automático. Pero nada de eso se puede usar desde la plataforma:

- El becario no tiene dónde elegir «Solicitar pausa» (`HU-27.1` paso 1), aunque Figma 09 «Mi beca» lo pone como acción secundaria en la franja.
- El coordinador no tiene una bandeja con las solicitudes pendientes de sus programas (`HU-27.1` paso 6) ni con las becas en pausa que puede reactivar (`HU-27.2` paso 1, FA-3, FA-4).
- Al reactivar, la plataforma debe mostrar la información académica más reciente del becario (`HU-27.2` paso 2). S4 no llama a S5 (`ADR-02`), así que la interfaz la trae de S5.

Decisiones que se respetan: transición *Activa* → *Suspendida* con el motivo «Pausa» (S5), vencimiento en UTC-4 hasta las 23:59 (R20), registro de cada decisión (RF-35, `ADR-12`), verificación en dos pasos del coordinador (`ADR-09`), BFF con cookies (`ADR-28`) y las decisiones D-1 a D-7 de `pausar-y-reactivar-beca`, aceptadas por el usuario el 17-dic-2026.

## What Changes

- **Becario, en «Mi beca» (`/becas/[id]`):**
  - Botón secundario sobre color «Solicitar pausa» en la franja, solo con la beca *Activa*.
  - Formulario con motivo, duración en meses y explicación. Los errores se muestran tal cual los devuelve S4.
  - Panel «Pausa» con la pausa vigente y su fecha de vencimiento, y con las solicitudes y su resolución.
- **Coordinador:**
  - Nueva sección «Pausas» (`/pausas`) con dos listas: «Solicitudes pendientes» y «Becas en pausa».
  - Desde cada fila puede aprobar o rechazar con justificación, o reactivar.
  - El mismo panel «Pausa» aparece en el detalle de una beca de sus programas.
- **Reactivación:** antes de registrar el resultado (favorable o no favorable) y la justificación, la plataforma muestra el reporte académico más reciente que tiene S5.
- **Sin cambios de backend:** las rutas de S4, S5 y S2 que se usan ya existen y autorizan a los roles correctos (ver el inventario en `design.md`).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `becas`: requisitos de presentación de la solicitud, la resolución y la reactivación de la pausa en la plataforma (solo ADDED, sin tocar los requisitos de dominio que dejó `pausar-y-reactivar-beca`).

## Impact

- **Requisito previo:** `preparar-base-frontend-becas`. Usa sus tokens en `rem`, `TablaResponsive`, `CampoArea`, la sesión con `X-Actor-Cedula` y `X-Actor-Programas`, la página `/becas/[id]` con `DetalleBeca` y `lib/becas/secciones.ts`, y el resumen `GET /api/v1/becas/{becaId}`. Esta rama sale de `feat/preparar-base-frontend-becas` y se rebasa sobre `main` cuando esa se fusione.
- **Frontend (`frontend/src`):**
  - Archivos nuevos: `lib/contratos/s4-pausas.ts`, `lib/pausas/*.ts` con sus pruebas Vitest, `components/becas/secciones/SeccionPausa.tsx`, `components/pausas/*` y `app/(app)/pausas/page.tsx`.
  - Archivos compartidos, una entrada en cada uno: `lib/becas/secciones.ts` y `lib/navegacion.ts`.
- **Servicios:**
  - S4 y S5 (Sebas): sin cambios.
  - S2 (Jesús): se lee `GET /api/v1/programas` y `GET /api/v1/programas/{id}`, que ya existen; no hace falta acuerdo.
- **Contratos:** sin cambios en `contracts/openapi.yaml`, en eventos ni en el Shared Kernel.
- **`INTEGRACION_EQUIPO.md` de S4:** se anota que la interfaz de RF-27 consume las seis rutas de pausa.
