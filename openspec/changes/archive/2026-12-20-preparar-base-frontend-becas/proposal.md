# Proposal

## Why

El backend de Gestión de Becas y Seguimiento Académico está en `main` (RF-15 a RF-28, RF-23, RF-34 y RF-36), pero el frontend solo tiene el reporte institucional. Antes de construir las pantallas de los 15 RF de Leonel y Sebas (9 bloques en paralelo), hacen falta cuatro cosas comunes:

1. **El frontend no es responsive con unidades relativas.** Casi todo está en `px` (`text-[14px]`, `h-[44px]`, `max-w-[1312px]`). Si la persona agranda el tamaño de letra del navegador, la interfaz no escala.
2. **La sesión no lleva la identidad que exige el backend.** S4 autoriza al becario por su cédula (`X-Actor-Cedula`), S5 al enlace por su universidad (`X-Actor-Universidad-Id`) y todos los servicios al coordinador por sus programas (`X-Actor-Programas`). La sesión del BFF no tiene ninguno de los tres datos.
   - S1 guarda la cédula y la universidad, pero no las devuelve al iniciar sesión.
   - S1 no guarda los programas asignados, aunque el DDD v3.3 (cambio #24 y Context Map) dice que `Usuario` los tiene.
   - Sin esto, ningún becario, enlace ni coordinador puede operar desde la web.
3. **No hay pantallas de becas** (`/becas` está en la navegación, pero la página no existe) ni una ruta para consultar una beca. S4 solo ofrece el historial (HU-18.1) y consultas parciales.
4. **Faltan piezas compartidas** del diseño de Figma (pantallas 09 «Mi beca» y 10 «Confirmar desembolso con código»): tabla que se convierte en tarjetas en pantallas angostas, confirmación con código de un solo uso y escalera de desembolsos.

## What Changes

- **Unidades relativas:** tokens de espaciado, tipografía, radios y anchos en `rem` en `globals.css`, con los valores de Figma (16 px = 1 rem). Todos los componentes y vistas existentes pasan de `px` a `rem` 1:1 (se ven igual con el tamaño de letra por defecto). Una prueba impide volver a escribir `px` arbitrarios.
- **Responsive:** la barra de navegación se pliega en un menú en pantallas angostas, la franja de estado ajusta sus márgenes y las tablas se muestran como tarjetas.
- **Identidad en la sesión:**
  - S1 devuelve cédula, universidad y programas asignados al iniciar sesión.
  - S1 guarda los programas asignados del coordinador; Dirección los asigna al dar de alta o editar al usuario (HU-37.1).
  - El BFF los guarda en la cookie sellada y envía `X-Actor-Cedula`, `X-Actor-Universidad-Id` y `X-Actor-Programas`.
- **Becas:**
  - S4 expone `GET /api/v1/becas/{becaId}`: resumen de la beca para su titular, el coordinador de su programa, Dirección y Finanzas.
  - `/becas` lista las becas según el rol, y `/becas/[id]` es «Mi beca» (Figma 09). Cada bloque agrega su sección en un archivo propio.
- **Componentes compartidos:** `TablaResponsive`, `ConfirmacionConCodigo` (Figma 10), `EscaleraDesembolsos` (Figma 09), `CampoArea` y `CampoFecha`.
- **BFF:** el router envía `/api/v1/lineas-tiempo` a S6; hoy la bloquea.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `identidad-acceso`: la sesión lleva la cédula, la universidad del enlace y los programas asignados del coordinador; Dirección asigna los programas (HU-37.1).
- `becas`: consulta del resumen de una beca y su presentación en la plataforma según el rol (HU-17.2, HU-18.1, HU-21.1).
- `frontend-base-bff`: la interfaz escala con el tamaño de letra y se adapta a pantallas angostas.

## Impact

- **Frontend:** `globals.css`, todos los componentes y vistas (conversión a `rem`), sesión, BFF, navegación, páginas `/becas` y `/becas/[id]`, componentes compartidos nuevos y sus pruebas.
- **S1 (Jesús):** migración para los programas asignados, sesión y alta o edición de usuarios. Acuerdo en `INTEGRACION_EQUIPO.md`.
- **S4 (Leonel y Sebas):** una consulta y una ruta nuevas, sin cambios de dominio.
- **Pantallas de otros integrantes:** cambian de `px` a `rem` sin cambio visual con la letra por defecto. Se avisa en `INTEGRACION_EQUIPO.md`.
- **Contratos:** `contracts/openapi.yaml` (resumen de beca, sesión y usuarios). Sin eventos nuevos ni cambios en el Shared Kernel.
- **Orden:** este PR va primero. Los 9 bloques salen de esta rama y se rebasan sobre `main` cuando se fusione.
