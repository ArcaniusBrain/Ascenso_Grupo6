# Frontend ASCENSO (Next.js App Router + BFF · ADR-28)

Aplicación web de la plataforma **ASCENSO** construida con **Next.js App Router**, **React 19**, **TypeScript**, **Tailwind CSS v4** y **npm**.

## Requisitos previos

- Node.js 22+ y `npm`.

## Arranque rápido en local

```bash
cd frontend
cp .env.example .env.local
npm ci
npm run dev
```

Abre `http://localhost:3000`.

## Configuración de entorno (`.env.local`)

- `ASCENSO_SESSION_SECRET`: clave aleatoria de al menos 32 caracteres para cifrar (AES-256-GCM) las cookies `HttpOnly` de sesión.
- `ASCENSO_GATEWAY_URL`: URL del API Gateway (YARP). Si se define, todas las rutas `/api/v1/*` salen por YARP.
- `ASCENSO_S1_URL` .. `ASCENSO_S6_URL`: overrides opcionales por microservicio para desarrollo local sin YARP (solo aplican cuando `ASCENSO_GATEWAY_URL` está vacío).

> Nunca subas `.env.local` al repositorio (está bloqueado por `.gitignore` y por `pr-guardrails.yml`).

## Reglas obligatorias para todo el equipo (ADR-28)

1. **Cero tokens en el navegador:** prohibido usar `localStorage` o `sessionStorage` para JWTs. La sesión vive sellada en la cookie `HttpOnly` `ascenso_session`.
2. **Siempre a través del BFF:**
   - Desde **Server Components**: usa `llamarBackendDesdeBff(...)` en `src/lib/bff/proxy.ts`.
   - Desde **Client Components**: usa `llamarApiBff("/api/v1/...")` en `src/lib/bff/client.ts` (pasa por `/api/bff/[...path]`).
3. **Nunca rutas `/internal/*`:** el BFF bloquea automáticamente con HTTP `403` cualquier intento de acceder a fronteras privadas entre servicios.
4. **Cero reglas de negocio o cálculos financieros en el frontend:** los montos, cupos, estados y validaciones autoritativas vienen siempre del backend.
5. **Reutiliza el sistema visual:** importa los componentes de `src/components/ui/` y el shell `FranjaEstado` de `src/components/layout/`.

## Medidas relativas y pantallas angostas (`preparar-base-frontend-becas`)

1. **Todo en `rem`, nunca en `px`:** usa los tokens de `globals.css` (`text-cuerpo`, `text-h2`, `max-w-contenido`, `rounded-[var(--radius-md)]`) y la escala de Tailwind (`h-11`, `gap-4`). Una medida que no esté en la escala va en `rem` (`w-[35rem]`). `src/lib/unidades.test.ts` falla si aparece un valor en `px` mayor que 2 (los bordes de 1 y 2 px sí se permiten).
2. **Desde 20 rem (320 px):** cada vista se usa sin desplazamiento horizontal. La barra se pliega en «Menú» por debajo de `lg`.
3. **Componentes nuevos en `src/components/ui/`:**
   - `TablaResponsive`: una tabla que se vuelve tarjetas por debajo de `md`.
   - `CampoArea` y `CampoFecha`.
   - `EscaleraDesembolsos`: la escalera de la franja de «Mi beca».
   - `AvisoFranja`: un aviso a todo el ancho que lleva la única acción primaria. Tiene los tonos `info`, `alerta` y `exito` del componente «Aviso» de Figma.
   - `PanelLateral`: el panel de 35 rem de la pantalla 10. **Toda acción con formulario va en este panel** (decisión del 20-dic-2026); el `Modal` centrado queda para confirmaciones cortas.
   - `ConfirmacionConCodigo`: el panel «Confirmar con código» de las operaciones sensibles, con selector de canal, variante de peligro y, en flujos de varios pasos, `paso` y `advertencia`.
4. **«Mi beca» por secciones:** cada bloque agrega una entrada en `src/lib/becas/secciones.tsx` y su componente en `src/components/becas/secciones/`. No se edita `DetalleBeca`. Cada entrada elige `columna`: `principal` (la ancha) o `lateral` (22,5 rem), como en las pantallas 09 y 19. Una sección sin contenido no deja hueco.
5. **Fechas:** `formatearFechaCorta` da «15 dic 2026» y `formatearFechaHora` «15 dic 2026, 09:40» en UTC-4, como en Figma. No se arman formatos propios.
6. **Navegación:** se ven 4 secciones desde `lg`, 5 desde `xl` y 7 desde 90 rem (1440 px); el resto va en «Más». El orden de `SECCIONES_PLATAFORMA` decide cuáles quedan a la vista.
7. **Sesión con alcance:** el BFF envía a cada servicio:
   - `X-Actor-Cedula` (becario);
   - `X-Actor-Universidad-Id` (enlace);
   - `X-Actor-Programas` (coordinación);
   - `X-Actor-Nombre`, codificado con `encodeURIComponent`.

   Una cookie anterior obliga a iniciar sesión de nuevo.

## Comandos de verificación

```bash
npm run lint       # ESLint
npm run typecheck  # TypeScript estricto
npm test           # Pruebas unitarias Vitest (sesión AES-256-GCM + proxy BFF)
npm run build      # Build de producción Next.js
```

Consulta la guía completa del equipo en [`docs/guias-integracion/06-frontend-nextjs-bff.md`](../docs/guias-integracion/06-frontend-nextjs-bff.md).
