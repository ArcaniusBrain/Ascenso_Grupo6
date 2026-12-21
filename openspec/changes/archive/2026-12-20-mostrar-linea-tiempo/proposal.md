# Proposal — `mostrar-linea-tiempo` (RF-28 · HU-28.1 · frontend)

## Why

S6 ya proyecta la línea de tiempo de cada beca y la expone en tres consultas de solo lectura (`consultar-linea-tiempo-beca` y `distinguir-fases-pausa-linea-tiempo`, archivados). Pero ni el becario ni el coordinador pueden verla desde la plataforma, y `HU-28.1` lo exige:

- **Flujo, pasos 1 a 7:** el coordinador abre una beca de uno de sus programas y elige «Línea de tiempo»; el becario hace lo mismo con su beca. Los dos ven los eventos en orden cronológico, con fecha, tipo y detalle, y abren un evento para ver su detalle completo.
- **FA-2 y Escenario 7:** si la persona tiene varias becas, elige primero cuál consultar (ver `HU-18.1`).
- **FA-3, FA-4, Escenarios 6 y 8:** nadie ve la línea de tiempo de una beca ajena ni de un programa que no coordina.
- **FA-5 y Escenario 3:** no existe ninguna opción para editar ni eliminar un evento.
- **Escenario 9:** el paso a *Inactiva* se ve con su fecha y su motivo.

Figma `09 · Becario — Mi beca` (nodo `26:642`) pone la línea de tiempo como una columna de «Mi beca» (nodo `26:768`) con los eventos recientes y «Ver todo». La vista completa y el detalle de un evento no tienen pantalla propia en Figma.

Decisiones que se aplican: `C2` (una persona puede tener más de una beca, por eso la consulta es por beca), `R20` (fechas en UTC-4), `ADR-28` (BFF con cookie `HttpOnly`), `ADR-11` (autorización en los datos, ya aplicada por S6), `D-14` y `ADR-07` (lectura desde la proyección de S6).

## What Changes

- **Sección «Línea de tiempo» en `/becas/[id]`**, para el becario titular y el coordinador del programa. Muestra los eventos más recientes en orden cronológico, cada uno abre su detalle, y «Ver todo» lleva a la vista completa.
- **Vista completa `/becas/[id]/linea-tiempo`**, por páginas, en orden cronológico y de solo lectura.
- **Detalle de un evento `/becas/[id]/linea-tiempo/[eventoId]`**: fecha y hora, tipo (`etiqueta`), cambio de estado, motivo o justificación según la audiencia y los campos del detalle con nombres legibles.
- **Mensajes literales de S6**: beca ajena o inexistente (`404`), rol sin acceso (`403`) y base de lectura no disponible (`503`).
- **Backend mínimo en S6 (Sebas):** la consulta de la línea de tiempo acepta el orden descendente, para que la sección pida solo los últimos eventos sin recorrer el histórico. Opcional, sujeto a la revisión del plan: la lista blanca del detalle incluye los campos de la consecuencia por incumplimiento y de la renovación (design D9).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `becas`: requisitos de presentación de la línea de tiempo en la plataforma (solo ADDED, sin modificar los requisitos de `HU-28.1` que ya están en la especificación).

## Impact

- **Requisito previo:** `preparar-base-frontend-becas` aplicado y fusionado. De ahí salen la página `/becas/[id]`, `DetalleBeca`, `lib/becas/secciones.ts`, la lista `/becas` que permite elegir la beca, el resumen `GET /api/v1/becas/{becaId}` de S4, la sesión con `X-Actor-Programas`, los tokens `rem` y la ruta `/api/v1/lineas-tiempo` del router del BFF.
- **Frontend:** tipos en `lib/contratos/s6-linea-tiempo.ts`, lógica en `lib/linea-tiempo/` con pruebas Vitest, sección `components/becas/secciones/LineaTiempo.tsx`, componentes en `components/linea-tiempo/`, dos páginas nuevas bajo `app/(app)/becas/[id]/linea-tiempo/` y una entrada en `lib/becas/secciones.ts`. Sin entrada nueva en `lib/navegacion.ts`.
- **S6 (Sebas):** parámetro `orden` en `GET /api/v1/lineas-tiempo/becas/{becaId}`, con sus pruebas. Opcional: dos tipos más en la lista blanca de `PoliticaDetalleEventoLineaTiempo`. Sin cambios de proyección, de colecciones ni de eventos.
- **Contratos:** `contracts/openapi.yaml` (parámetro `orden`). Sin eventos nuevos ni cambios en `Ascenso.Contracts` ni en `Ascenso.SharedKernel`.
- **Otros servicios:** S1 a S5 sin cambios. El gateway ya publica `s6-lineas-tiempo`.
