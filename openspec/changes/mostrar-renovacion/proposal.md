# Proposal — `mostrar-renovacion` (RF-26 · HU-26.1 y HU-26.2 · frontend)

## Why

El backend de la renovación ya está en `main` (cambios archivados `solicitar-renovacion-beca`, `resolver-solicitud-renovacion` e `inactivar-becas-no-renovadas`), pero nadie puede usarlo desde la plataforma:

- **El becario** no ve la ventana de renovación de su programa ni puede pedir la renovación (HU-26.1 pasos 5 a 7). En Figma, es el **aviso** de la pantalla 09 «Mi beca», con la única acción primaria «Solicitar renovación», más la pestaña «Renovación».
- **El coordinador** no puede definir la ventana (HU-26.1 pasos 1 a 4), revisar las solicitudes pendientes con la última evaluación de cumplimiento y el presupuesto del programa, aprobarlas o rechazarlas (HU-26.2 pasos 1 a 5), ni ver las becas sin solicitud y registrar la excepción del programa (HU-26.2 pasos 6 y 7).

Decisiones que aplica la pantalla tal como están en el backend:

- **Monto de la renovación:** el del último tramo de la beca, fijado al enviar la solicitud (R31, C1). El coordinador no lo cambia. Esto deja fuera HU-26.2 Escenario 15 (Anexo B HU-26.2 #4).
- **Reserva en S2:** solo del exceso sobre la duración original de la beca (R31 + R32).
- **Inactivación automática al cierre de la ventana** (R38, DDD-08, DDD-22).

Este cambio es uno de los 9 bloques del frontend que salen de `preparar-base-frontend-becas` (ADR-28, Figma «ASCENSO — Diseño mejorado»).

## What Changes

- **Becario, en `/becas/[id]`:**
  - Aviso a todo el ancho en «Mi beca» (Figma 09) cuando la ventana está abierta y la beca aún no tiene solicitud. Lleva la fecha de cierre «hasta las 23:59» y el único botón primario de la vista, «Solicitar renovación».
  - Sección «Renovación» con la ventana vigente de su programa, el estado de su solicitud y los mensajes literales de HU-26.1:
    - sin ventana;
    - ventana no abierta;
    - beca no activa.
- **Coordinador:**
  - Bandeja nueva `/renovaciones` con las solicitudes de sus programas: por defecto las pendientes, con filtro por programa y estado.
  - Detalle `/renovaciones/[becaId]/[solicitudId]` con la solicitud, la última evaluación de cumplimiento y el presupuesto disponible del programa. Desde ahí aprueba o rechaza con justificación.
  - Página `/renovaciones/ventanas`:
    - elige programa y periodo;
    - define la ventana o ve la ya definida (FA-2);
    - lista las becas sin solicitud, con la acción «Registrar excepción» y su justificación.
  - En `/becas/[id]`, la misma sección «Renovación», con un enlace a la solicitud pendiente.
- **Lógica sin navegador** en `lib/renovacion/` con pruebas Vitest. Incluye las fechas de la ventana formateadas sin desplazarlas por la zona horaria del dispositivo (Anexo A HU-26.1, huso horario).
- **Backend:** ninguno. Las 10 rutas de S4 y las 3 de S2 que usa la pantalla ya existen y se verificaron en el código (design.md §2).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `renovaciones`: requisitos de presentación de la ventana, la solicitud, la resolución y la excepción en la plataforma (solo ADDED).

## Impact

- **Requisito previo:** `preparar-base-frontend-becas`. Este plan usa de la base:
  - la sesión con `X-Actor-Cedula` y `X-Actor-Programas`;
  - `/becas/[id]` con `lib/becas/secciones.ts` y `DetalleBeca`;
  - `GET /api/v1/becas/{becaId}` (resumen);
  - los tokens `rem`;
  - `TablaResponsive`, `CampoArea` y `CampoFecha`.

  Se implementa después de fusionar la base.
- **Frontend (`frontend/src`):**
  - `lib/contratos/s4-renovacion.ts`;
  - `lib/renovacion/*` y sus pruebas;
  - `components/becas/secciones/Renovacion.tsx`;
  - `components/renovacion/*`;
  - páginas `app/(app)/renovaciones/**`;
  - una entrada en `lib/navegacion.ts`, una en `lib/becas/secciones.ts` y una línea en `DetalleBeca` para el aviso;
  - un caso nuevo en `router.test.ts`.
- **Servicios:** S4 y S2 solo se leen; no cambian. S2 (Jesús) presta `GET /api/v1/periodos`, `GET /api/v1/programas` y `GET /api/v1/programas/{id}/presupuesto` sin cambios. Se anota en `INTEGRACION_EQUIPO.md` de S4.
- **Contratos:** sin cambios en `contracts/openapi.yaml`, en `Ascenso.Contracts` ni en el Shared Kernel.
- **Orden:** después de la base. El cambio es independiente de los otros 8 bloques, salvo por los archivos compartidos (design.md §9).
