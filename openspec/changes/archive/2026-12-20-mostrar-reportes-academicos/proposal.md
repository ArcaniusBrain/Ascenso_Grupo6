# Proposal — `mostrar-reportes-academicos` (RF-24 · HU-24.1, HU-24.2, HU-24.3 · frontend)

## Why

`RF-24` está completo en el backend de S5 (`registrar-reporte-academico` y `recibir-reportes-academicos-por-api`), pero nadie puede usarlo desde la plataforma:

- **Becario (`HU-24.1`, flujo pasos 2 a 5):** entra a su beca y elige «Entregar reporte académico». Hoy no existe la pestaña «Reporte académico» de la pantalla 09 de Figma.
- **Coordinador (`HU-24.1` paso 1 y Escenarios 3, 7 y 8):** registra la fecha límite de reportes de su programa y ve las alertas de entrega tardía. No hay pantalla para ninguna de las dos cosas.
- **Enlace de universidad (`HU-24.2`):** entra a la lista de becarios de su universidad, elige un becario y un periodo y registra el reporte. No tiene ninguna pantalla.
- **Código de estudiante (`HU-24.3`):** el enlace asigna el código con el que S5 reconoce los reportes que llegan por API (decisión del usuario del 19-dic-2026: lo registra el enlace). Sin pantalla, la vía por API no reconoce a nadie.
- **Matrícula no reconocida (`HU-24.3`, `ADR-29` §4):** el coordinador y el enlace deben ver la alerta. Tampoco hay pantalla.

Motivan además el cambio:

- `C5`: el cliente pidió la tercera vía, por API. Las tres vías coexisten (`HU-24.3`).
- `R20`: las fechas límite se cuentan en UTC-4, con el día de cierre hasta las 23:59.
- `ADR-28`: BFF con cookie `HttpOnly`.
- `ADR-29`: catálogo del estado de matrícula.
- Diseño obligatorio de Figma («ASCENSO — Diseño mejorado»), con unidades relativas y responsive según `preparar-base-frontend-becas`.

## What Changes

- **Pestaña «Reporte académico» en `/becas/[id]`** (Figma 09):
  - El becario ve los reportes de su beca (periodo, fecha de entrega, origen y si fue tardío) y entrega uno nuevo.
  - El coordinador del programa los ve en solo lectura.
  - Nadie ve opciones para editar ni eliminar un reporte.
- **Página `/seguimiento-academico` para el coordinador:** fecha límite de reportes por programa y periodo (consulta y registro), alertas de entrega tardía y alertas de matrícula no reconocida de sus programas.
- **Página `/mi-universidad` para el enlace de universidad:**
  - Lista de los becarios de su universidad, con su código de estudiante.
  - Asignar o corregir el código de estudiante.
  - Alertas de matrícula no reconocida de su universidad.
  - Detalle `/mi-universidad/[becaId]`: reportes del becario y registro de un reporte nuevo.
- **Backend mínimo en S5:** la alerta de matrícula no reconocida trae el programa y admite filtrar por programa, igual que la de entrega tardía. Hoy el coordinador con varios programas no sabe de cuál es cada alerta.
- **Mensajes literales:** los de las HU y el `detail` del backend se muestran tal cual. Ante `403` o `404` no se muestran datos.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `seguimiento-academico`: requisitos de presentación de RF-24 en la plataforma (becario, coordinador y enlace). Solo se agregan requisitos (ADDED).

## Impact

- **Requisito previo:** `preparar-base-frontend-becas`.
  - Unidades `rem`.
  - `TablaResponsive`, `CampoFecha` y `/becas/[id]` con `lib/becas/secciones.ts`.
  - Sesión con `X-Actor-Universidad-Id` y `X-Actor-Programas`.
  - Esta rama sale de esa y se rebasa sobre `main` cuando se fusione.
- **Frontend (`frontend/src`):**
  - Tipos en `lib/contratos/s5-reportes-academicos.ts` y lógica en `lib/reportes-academicos/`, con pruebas Vitest.
  - Sección `components/becas/secciones/ReporteAcademico.tsx` y vistas en `components/reportes-academicos/`.
  - Páginas `app/(app)/seguimiento-academico/` y `app/(app)/mi-universidad/`.
  - Una entrada en `lib/becas/secciones.ts` y dos en `lib/navegacion.ts`.
  - El BFF ya envía `/api/v1/seguimiento` y `/api/v1/reportes-academicos` a S5, y YARP ya tiene sus rutas.
- **S5 (Sebas):** un campo y un filtro opcional nuevos en `GET /api/v1/seguimiento/alertas-matricula-no-reconocida`. No cambia el dominio, no hay migración ni eventos nuevos.
- **Contratos:** `contracts/openapi.yaml`, con el esquema `AlertaMatriculaNoReconocida` y el parámetro `programaId`. No cambian `Ascenso.Contracts` ni el Shared Kernel.
- **S2 (Jesús):** sin cambios. Se leen `GET /api/v1/programas` y `GET /api/v1/universidades/{id}`, que ya admiten a cualquier usuario autenticado.
- **S3 (Daniel):** acuerdo pendiente que ya existe (nombre del becario en S5). Mientras no llegue, la lista del enlace se muestra degradada (design, huecos).
