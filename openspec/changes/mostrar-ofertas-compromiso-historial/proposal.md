# Proposal — `mostrar-ofertas-compromiso-historial` (RF-15, RF-16, RF-17, RF-18 · frontend)

## Why

El backend de S4 ya emite, consulta, expira, acepta y rechaza ofertas (`RF-15`, `RF-16`), registra la firma del compromiso (`RF-17`, `HU-17.2`) y consulta el historial de becas (`RF-18`, `HU-18.1`), pero ninguna de esas operaciones tiene pantalla. Hoy:

- El coordinador no puede generar una oferta desde la plataforma (`HU-15.1` flujo, pasos 1 a 3) ni ver en qué quedó cada una.
- El postulante no tiene dónde abrir su oferta, ver su monto, su duración, sus condiciones y su fecha límite, ni aceptarla o rechazarla (`HU-15.1` Escenarios 5 y 6, `HU-16.1`, `HU-16.2`).
- El becario no ve su compromiso pendiente ni puede elegir «Acepto y firmo» (`HU-17.2`), así que su beca no pasa a *Activa* y sus desembolsos no inician.
- El coordinador y Dirección no pueden buscar el historial por cédula, programa o periodo (`HU-18.1`).

Además, al revisar el código de S4 aparecen cuatro huecos que impiden las pantallas y que son de S4 (Leonel):

1. No existe un listado de las ofertas del postulante: solo se abre una oferta si se conoce su identificador, y el correo de `HU-15.1` Escenario 5 todavía no se envía (S6).
2. No existe un listado de las postulaciones seleccionadas de un programa con el estado de su oferta: el coordinador no tiene a quién elegir para «Generar oferta».
3. La respuesta de «Aceptar» descarta la beca creada y el siguiente paso, aunque el caso de uso los calcula (`HU-16.1` Escenario 1: «ve como siguiente paso firmar el compromiso»).
4. El detalle de la oferta no trae el nombre del programa.

Decisiones y fuentes que motivan el cambio: `C1` (monto fijo por periodo), `C2` y `S6` (no doble beneficio), `S7` (firma electrónica en la plataforma), `S10` (activación sin compromiso), `R11` y respuesta 32 (la oferta pendiente compromete toda la duración), `R20` (23:59 `UTC-4`), `ADR-28` (BFF con cookies), `ADR-06` (carta en Firebase), `ADR-12` (registro de decisiones), `D-3` (la aceptación crea la beca).

## What Changes

- **Coordinador — bandeja «Ofertas»** (`/ofertas`): elige uno de sus programas, ve las postulaciones seleccionadas con la situación de su oferta y genera la oferta con fecha límite, viendo antes el monto fijo por periodo, la duración y las condiciones de permanencia del programa. Abre el detalle de cada oferta en solo lectura.
- **Postulante — «Mis ofertas»** (`/ofertas` y `/ofertas/[id]`): lista sus ofertas, abre el detalle y responde con «Aceptar» (única acción primaria) o «Rechazar» con confirmación y justificación. Una oferta vencida muestra el mensaje literal y ninguna opción. Tras aceptar, ve el siguiente paso: firmar el compromiso o abrir su beca ya activa.
- **Becario — sección «Compromiso»** en `/becas/[id]`: condiciones y estado (pendiente, firmado o no exigido) y el botón «Acepto y firmo». El coordinador del programa lo ve en solo lectura.
- **Coordinador y Dirección — «Historial de becas»** (`/becas/historial`): búsqueda por cédula, programa o periodo, con monto del periodo, marca «completo»/«parcial», estado y la señal de beca activa, mensajes literales y «Quitar filtro».
- **Backend mínimo en S4** (sin cambios de dominio ni eventos):
  - `GET /api/v1/ofertas/mias`: ofertas del titular.
  - `GET /api/v1/ofertas/candidatas?programaId=`: postulaciones seleccionadas del programa con su última oferta, solo para el coordinador del programa.
  - «Aceptar» devuelve también la beca creada, su estado y el siguiente paso.
  - El detalle de la oferta incluye el nombre del programa.
- **HU-17.1** no se planifica aquí: la configuración del compromiso ya existe en `/programas/[id]` (`ProgramaDetalleVista`). Solo se verifica en el recorrido manual.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `ofertas`: presentación de la oferta al coordinador y al postulante, listados de ofertas propias y de postulaciones seleccionadas, y siguiente paso tras aceptar (`HU-15.1`, `HU-15.2`, `HU-16.1`, `HU-16.2`). Solo ADDED.
- `becas`: presentación del compromiso del becario y del historial de becas (`HU-17.2`, `HU-18.1`). Solo ADDED.

## Impact

- **Requisito previo:** `preparar-base-frontend-becas` (tokens `rem`, `TablaResponsive`, `CampoArea`, `CampoFecha`, sesión con `X-Actor-Cedula` y `X-Actor-Programas`, `/becas/[id]` con `lib/becas/secciones.ts`). Esta rama sale de ese plan y se rebasa sobre `main` cuando se fusione.
- **Frontend:** páginas `app/(app)/ofertas/page.tsx`, `app/(app)/ofertas/[id]/page.tsx` y `app/(app)/becas/historial/page.tsx`; componentes en `components/ofertas/` y `components/becas/secciones/CompromisoBeca.tsx`; tipos en `lib/contratos/s4-ofertas.ts`; lógica y pruebas en `lib/ofertas/` y `lib/historial-becas/`; una línea en `lib/becas/secciones.ts` y dos entradas en `lib/navegacion.ts`.
- **S4 (Leonel):** dos consultas nuevas y dos respuestas ampliadas, con pruebas unitarias y de integración. Sin migraciones, sin cambios de dominio ni de eventos.
- **Contratos:** `contracts/openapi.yaml` (dos rutas nuevas, `OfertaAceptadaRespuesta` y `nombrePrograma` en `DetalleOfertaRespuesta`). Sin cambios en `Ascenso.Contracts` ni en el Shared Kernel. El gateway ya enruta `/api/v1/ofertas/{**catch-all}` a S4.
- **Otros integrantes (acuerdos en `INTEGRACION_EQUIPO.md`, no se implementan aquí):**
  - S3 (Diego y Daniel): publicar `PostulacionSeleccionada.v1` y los cambios a *Retirada*, y mostrar la lista de espera (`HU-15.2` Escenarios 2, 3 y 7).
  - S6 (Daniel): correo de oferta emitida con su enlace (`HU-15.1` Escenario 5, `RF-29`).
  - S1 (Jesús): pasar a la persona de postulante a becario al aceptar.
  - S1 y S3: alimentar en S4 la proyección de personas (cédula y nombre) que usan el historial y la bandeja.
