# Proposal — `mostrar-gestion-estado-beca` (RF-21 · RF-22 · frontend)

## Why

El backend de **RF-21** (suspender, reanudar y avisar de la fecha de revisión: **HU-21.1**, **HU-21.2**, **HU-21.3**) y de **RF-22** (revocar con código de un solo uso y liberar presupuesto y cupo: **HU-22.1**, **HU-22.2**) está en `main` (`suspender-beca`, `revocar-beca`, `excluir-beca-revocada-del-doble-beneficio`). Nadie puede usarlo desde la plataforma:

- El coordinador no tiene dónde suspender, reanudar ni revocar una beca de su programa. Las HU piden que abra la beca y elija la acción (HU-21.1 flujo paso 1, HU-21.2 paso 1, HU-22.1 paso 1), y que las acciones no disponibles no se ofrezcan (HU-21.1 E4 y E8, HU-21.2 E3 a E5, HU-22.1 E5, E8 y E9).
- El becario no ve el motivo, lo que debe resolver ni la fecha de revisión de su suspensión (HU-21.1 flujo paso 8 y Escenario 1).
- El coordinador no tiene en la plataforma un lugar donde ver qué suspensiones de sus programas llegaron a su fecha de revisión (HU-21.3 paso 6: «el coordinador abre la beca desde el aviso»). El correo del aviso depende de S6 (RF-29, Daniel), que todavía no consume `RevisionSuspensionAlcanzada.v1`.

Se apoya en las decisiones del cliente: el motivo de la suspensión viaja al becario (**R26**), la fecha se evalúa en UTC-4 con el día completo (**R20**), el aviso de revisión va al coordinador (**R18c**), una beca *Inactiva* también se revoca (**R29**), solo se revoca desde *Activa*, *Suspendida* o *Inactiva* (**R33**), y el incumplimiento de permanencia es incumplimiento grave (**R19**). Se aplican **ADR-10** (código de un solo uso por operación sensible), **ADR-12** (cada decisión deja su `RegistroDecision`, que ya hace S4) y **ADR-28** (BFF con cookie `HttpOnly`).

Diseño: Figma «ASCENSO — Diseño mejorado» (09 · Becario — Mi beca; 10 · Confirmar desembolso con código; 07 y 08 como referencia de bandejas del coordinador). La revocación es irreversible: botón de peligro en rojo.

## What Changes

- **Sección «Estado de la beca» del coordinador** en `/becas/[id]`: muestra la suspensión vigente (motivo, lo que el becario debe resolver, fecha de revisión o marca de indefinida) y ofrece solo las acciones que S4 marca como disponibles: **Suspender**, **Reanudar** y **Revocar**. Si ninguna está disponible, o si «Reanudar» no lo está por una pausa, muestra el motivo que da S4.
- **Suspender** (HU-21.1): ventana con motivo, lo que el becario debe resolver y fecha de revisión o casilla «Indefinida». Los mensajes de error son los del backend, tal cual.
- **Reanudar** (HU-21.2): ventana con la justificación.
- **Revocar** (HU-22.1) en dos pasos: primero motivo e incumplimiento grave, que S4 valida **sin** enviar código; después `ConfirmacionConCodigo` (de la base) con el resumen, la advertencia de que es definitiva y el botón de peligro «Revocar beca».
- **Sección «Tu suspensión» del becario** en `/becas/[id]`: aviso ámbar con el motivo, lo que debe resolver y la fecha de revisión, o la indicación de que se resolverá de forma manual.
- **Bandeja `/suspensiones`** del coordinador (HU-21.3): becas suspendidas de sus programas, con las que ya llegaron a su fecha de revisión primero y marcadas «Revisión pendiente»; cada una abre su detalle.
- **Backend mínimo en S4** (hueco propio): `GET /api/v1/becas/suspensiones/vigentes`, lista de las suspensiones vigentes (no pausas) de los programas del coordinador con la marca de revisión alcanzada en UTC-4. Sin cambios de dominio, de eventos ni de esquema.
- **Sin pantalla:** la exclusión de la beca revocada del doble beneficio (RF-22, solo backend, ya en `main`) y la liberación de presupuesto y cupo (HU-22.2), que el administrador financiero ve en la pantalla existente del programa (`/programas/[id]`, RF-12).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `becas`: se agregan requisitos de presentación de la suspensión, la reanudación, la revocación y el aviso de fecha de revisión según el rol (HU-21.1, HU-21.2, HU-21.3, HU-22.1). Solo ADDED: los requisitos de negocio vigentes no cambian.

## Impact

- **Requisito previo:** `preparar-base-frontend-becas` (unidades `rem`, sesión con `X-Actor-Cedula` y `X-Actor-Programas`, `/becas/[id]` con `lib/becas/secciones.ts`, `TablaResponsive`, `ConfirmacionConCodigo`, `CampoArea`, `CampoFecha` y el resumen de beca `GET /api/v1/becas/{becaId}`). Esta rama sale de esa y se rebasa sobre `main` cuando se fusione.
- **Frontend** (`frontend/src`): `lib/contratos/s4-gestion-estado.ts`, `lib/gestion-estado-beca/` con pruebas Vitest, `components/becas/secciones/GestionEstadoBeca.tsx` y `AvisoSuspensionBecario.tsx`, paneles de suspender, reanudar y revocar, página `app/(app)/suspensiones/page.tsx`, dos entradas en `lib/becas/secciones.ts` y una en `lib/navegacion.ts`.
- **S4 (Sebas):** una consulta de lectura nueva y su ruta, con pruebas unitarias, de persistencia y de API. Sin migración: lee tablas existentes de `s4_becas`.
- **Contratos:** `contracts/openapi.yaml` (ruta nueva de S4). Sin eventos nuevos ni cambios en `Ascenso.Contracts` o el Shared Kernel.
- **Otros integrantes (acuerdos, sin implementar aquí):**
  - **S1 (Jesús):** la ruta pública de desafíos de código no acepta la operación ni el canal como texto, que es como los define `contracts/openapi.yaml` (afecta a `ConfirmacionConCodigo` de la base).
  - **S6 (Daniel, RF-29):** correo de suspensión al becario y aviso de revisión al coordinador, con enlace a `/becas/{id}`.
  - **S2 (Jesús):** consumidor de `BecaRevocada.v1` para liberar presupuesto y cupo (HU-22.2), ya anotado en `INTEGRACION_EQUIPO.md` de S4.
- **BFF y gateway:** sin cambios. El router del BFF y YARP ya envían `/api/v1/becas` a S4 y `/api/v1/otp` a S1.
