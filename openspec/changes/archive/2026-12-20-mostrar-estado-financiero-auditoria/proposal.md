# Proposal

## Why

El backend de **RF-23** (`generar-reporte-financiero`, **HU-23.1**) y de **RF-36** (`exportar-auditoria-fondos-decisiones`, **HU-36.1**) está en `main` desde el PR #35 (S6, Leonel), pero ninguna persona puede usarlo desde la plataforma:

1. **Finanzas y Dirección no pueden ver el estado financiero de un programa** (HU-23.1, flujo pasos 1 a 4) ni exportarlo para el donante (pasos 5 a 7). La pantalla 10 de Figma (`29:629`) ya muestra la pestaña «Estado financiero» en la navegación de Finanzas, pero la página no existe.
2. **Dirección no puede exportar el uso de los fondos ni el registro de decisiones** para una auditoría externa (HU-36.1, flujo pasos 1 a 6).
3. **El BFF no sabe entregar un archivo.** `api/bff/[...path]` lee la respuesta del servicio como texto y solo reenvía `Content-Type`: pierde el nombre del archivo (`Content-Disposition`) y la marca de codificación UTF-8 del CSV, de modo que Excel mostraría mal las tildes. Sin esto no se cumple «descarga el archivo y lo comparte con el donante» (HU-23.1 paso 7) ni «Dirección la descarga» (HU-36.1 paso 6).

Decisiones que se respetan: exportación desde la misma instantánea consultada (Anexo A HU-23.1), procesamiento en segundo plano sin bloquear la plataforma (HU-23.1 FA-3, HU-36.1 FA-5), acceso por función (RF-37, HU-37.1), 2FA de sesión sin OTP por acción (Anexo A HU-36.1), BFF con cookies `HttpOnly` (`ADR-28`), diseño obligatorio de Figma y unidades relativas de la base (`preparar-base-frontend-becas`).

## What Changes

- **Estado financiero** (`/estado-financiero`, Finanzas y Dirección):
  - Selector de programa con los programas de S2.
  - Franja con la ecuación del Figma 08: presupuesto total − comprometido − desembolsado = disponible.
  - Desglose del comprometido (becas, ofertas pendientes y renovaciones pendientes) y conteo de becas por estado.
  - Botón primario «Exportar» que exporta **la misma instantánea mostrada**, en CSV (por defecto) o JSON.
- **Exportación para auditoría** (`/auditoria`, solo Dirección): elegir qué exportar (uso de los fondos o registro de decisiones), un programa o todos, y el formato; un único botón primario «Exportar».
- **Seguimiento de exportaciones de la sesión:** sondeo no bloqueante de cada exportación, aviso cuando está lista, botón «Descargar» y mensajes del sistema tal cual. Las exportaciones en curso se retoman al volver a la pantalla.
- **BFF:** el proxy reenvía los archivos byte a byte, con `Content-Type`, `Content-Disposition` y `Cache-Control: no-store`, sin alterar la marca de codificación.
- **Navegación:** dos entradas nuevas en `lib/navegacion.ts` («Estado financiero» y «Auditoría»).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `reportes`: presentación del estado financiero por programa, su exportación y descarga desde la plataforma (HU-23.1). Solo ADDED.
- `registro-decisiones`: presentación de la exportación para auditoría del uso de los fondos y del registro de decisiones, y su descarga (HU-36.1). Solo ADDED.

## Impact

- **Requisito previo:** `preparar-base-frontend-becas` (tokens `rem`, `TablaResponsive`, barra de navegación plegable y sesión). Esta rama sale de su commit `cacef34` y se rebasa sobre `main` cuando ese cambio se fusione.
- **Frontend** (`frontend/src`):
  - Páginas `app/(app)/estado-financiero/page.tsx` y `app/(app)/auditoria/page.tsx`.
  - Componentes en `components/fondos-auditoria/`.
  - Tipos en `lib/contratos/s6-fondos-auditoria.ts` y lógica con pruebas en `lib/fondos-auditoria/`.
  - BFF: `lib/bff/proxy.ts`, `app/api/bff/[...path]/route.ts`, un archivo nuevo `lib/bff/respuestaProxy.ts` y una función de descarga en `lib/bff/client.ts`.
  - Navegación: `lib/navegacion.ts`.
- **Servicios:** ninguno. S6 ya expone las siete rutas y YARP ya enruta `/api/v1/reportes/{**catch-all}` a S6. S2 ya lista los programas.
- **Contratos:** sin cambios en `contracts/openapi.yaml`, `Ascenso.Contracts` ni el Shared Kernel.
- **Equipo:** aviso en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` (secciones RF-23 y RF-36) de que la pantalla consume las rutas, y de los acuerdos pendientes que la afectan (S2 sin `ProgramaCreado.v1`, Jesús).
