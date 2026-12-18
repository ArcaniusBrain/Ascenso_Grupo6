# Design — `mostrar-reporte-institucional` (RF-34 · HU-34.1 · frontend)

## Context

- `frontend/` es Next.js App Router con BFF (`ADR-28`): las páginas de servidor llaman a `llamarBackendDesdeBff` y los componentes de cliente usan `api/bff/[...path]` con cookie `HttpOnly`. No hay JWT en el navegador.
- El molde es `reportes-impacto` (`ReportesImpactoVista.tsx`): sondeo corto de `PREPARANDO → LISTO` sin bloquear la interfaz.
- Las rutas de S6 (`POST /api/v1/reportes/institucional` y `GET /api/v1/reportes/institucional/{solicitudId}`) y los DTO los define `generar-reporte-institucional` (design D8). S2 ya expone `/api/v1/periodos`, `/api/v1/universidades` y `/api/v1/universidades/{id}/carreras`.

## Goals / Non-Goals

**Goals:** una vista de Dirección fiel a Figma que solicita, espera sin bloquear y muestra el consolidado y sus desgloses.

**Non-Goals:** calcular cifras en el cliente; tiempo real por SignalR (es de `RF-40`); exportar a hoja de cálculo (la HU no lo pide).

## Decisions

- **D1. Página de servidor + componente de cliente.** `page.tsx` valida la sesión y carga los periodos (`cargarListaPeriodosServidor`) y las universidades con sus carreras desde S2. `ReporteInstitucionalVista` (cliente) gestiona la solicitud y el sondeo. Es el mismo patrón que `reportes-impacto`, para no abrir otro estilo.
- **D2. Visibilidad por rol en dos capas.** La entrada en `SECCIONES_PLATAFORMA` lleva `rolesPermitidos: ["DIRECCION"]`. Aun así, la autoridad es S6: si devuelve `403`, la vista muestra el `ProblemDetails` y no muestra cifras. Se descarta confiar solo en ocultar el menú (Anexo A HU-35.1 sobre «ocultar el botón no satisface la regla»).
- **D3. Sondeo no bloqueante.** Intervalo corto con tope de intentos, cancelado al desmontar el componente. La navegación del App Router no espera al sondeo. Al volver a la sección, se retoma la última `solicitudId` guardada en el estado de la URL (`?solicitud=`). Se descarta SignalR para no duplicar el canal que decidirá `RF-40` (Anexo A HU-32.2/HU-40.1: un solo mecanismo).
- **D4. Selectores.** Un solo control «Desglosar por» (Ninguno / Periodo / Universidad / Carrera) y un segundo selector con los valores de S2. La carrera depende de la universidad elegida o lista todas las carreras de los convenios. Se envía el **nombre** de la carrera, porque S6 compara nombres normalizados (`generar-reporte-institucional`, design D7).
- **D5. Cifras.** Cuatro tarjetas (una superficie por idea). En el desglose por universidad o carrera, las cifras monetarias que S6 devuelve nulas se muestran como «No se desglosa por universidad/carrera», con el motivo que envía S6 (Anexo B HU-34.1 #3; valor aceptado provisionalmente por el usuario el 17-dic-2026). Montos con `formato.ts` (separador de miles venezolano, como en el resto de la plataforma).
- **D6. Mensajes.** Se muestran tal cual `mensaje` / `ProblemDetails.detail` de S6. Para «No hay datos para la universidad seleccionada.», la vista sustituye el texto genérico por el nombre de la universidad elegida.

- **D7. Lógica probable sin navegador (ajuste al implementar).** `vitest` corre en `node` y el proyecto no tiene `jsdom` ni Testing Library. Por eso la lógica de la vista vive en `lib/reporteInstitucional.ts` y se prueba ahí: armado de la solicitud, opciones de desglose, mensajes, tarjetas, interpretación del `403` y sondeo cancelable. El componente solo la conecta con el estado de React.

## Risks / Trade-offs

- [Las rutas de S6 aún no existen hasta implementar el cambio hermano] → tipos de `lib/contratos/s6.ts` copiados del `openapi.yaml` actualizado; implementar este cambio después.
- [Diferencias de nombre de carrera entre S2 y la copia de S3] → la mitiga S6 con la normalización. Queda en el acuerdo pendiente con Daniel del cambio hermano.

## Open Questions

- Las mismas preguntas del Anexo B HU-34.1 #1–#6 registradas en `generar-reporte-institucional/design.md`. Ninguna cambia la vista, salvo la #3: si el cliente define un prorrateo, las tarjetas monetarias del desglose dejarán de mostrar «No se desglosa».
