# Proposal — `mostrar-reporte-institucional` (RF-34 · HU-34.1 · frontend)

## Why

`generar-reporte-institucional` deja en S6 el cálculo asíncrono del reporte consolidado institucional, pero Dirección necesita abrirlo y desglosarlo desde la plataforma (flujo de `HU-34.1`, pasos 1, 5, 6 y 7) eligiendo **entre** los periodos del calendario académico (`HU-38.1`) y las universidades y carreras de los convenios (`HU-14.1`), sin esperar a que termine el cálculo (`HU-34.1` E10, FA-2). Es el segundo cambio de la rama `feat/generar-reporte-institucional` (un pull request para `RF-34` completo). Va separado para que la revisión del backend y la del frontend sean independientes y para respetar el diseño obligatorio de Figma.

## What Changes

- Nueva sección **«Institucional»** (`/reporte-institucional`) en `frontend/`, visible solo para `DIRECCION` en la navegación (`SECCIONES_PLATAFORMA`). Si otro rol entra por URL directa, ve el acceso denegado que devuelve S6.
- La vista muestra las cuatro cifras de la vista general (postulantes, becarios activos, presupuesto gestionado y desembolsado) y permite desglosar por periodo, universidad o carrera con selectores alimentados desde S2 por el BFF.
- Solicitud asíncrona al BFF, con sondeo breve no bloqueante mientras S6 responde «El reporte se está preparando.». La navegación al resto de pantallas no espera.
- Muestra literal de los mensajes de S6: periodo inexistente, sin datos para el valor elegido y acceso denegado.
- Diseño según Figma (`ASCENSO — Diseño mejorado`): una superficie por idea y un solo botón primario («Generar reporte»).

## Capabilities

### New Capabilities

- Ninguna nueva: se agregan requisitos de presentación a `reportes`, la capacidad que crea `generar-reporte-institucional` en la misma rama.

### Modified Capabilities

- `reportes`: se añaden requisitos sobre cómo Dirección abre y desglosa el reporte desde la plataforma (ADDED, sin modificar los del cambio hermano).

## Impact

- **Frontend** (`frontend/src`): página `app/(app)/reporte-institucional/page.tsx`, componente `components/reportes/ReporteInstitucionalVista.tsx`, tipos en `lib/contratos/s6.ts`, entrada en `lib/navegacion.ts` y pruebas `vitest`.
- **BFF y gateway:** sin cambios. El router del BFF (`lib/bff/router.ts`) ya envía el prefijo `/api/v1/reportes` a S6, y YARP ya tiene la ruta `s6-reportes` (`/api/v1/reportes/{**catch-all}`).
- **Backend:** ninguno; depende de las rutas de `generar-reporte-institucional` y de las rutas públicas existentes de S2 (`/api/v1/periodos`, `/api/v1/universidades`, `/api/v1/universidades/{id}/carreras`).
- **Orden:** se implementa y archiva **después** de `generar-reporte-institucional`, porque su delta agrega requisitos a la capacidad que ese cambio crea.
