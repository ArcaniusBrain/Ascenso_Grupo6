# Proposal — `mostrar-desembolsos-pagos` (RF-19 · RF-20 · HU-19.1, HU-20.1, HU-20.2, HU-20.3 · frontend)

## Why

El backend de desembolsos y pagos de S4 está en `main` (RF-19 y RF-20, capacidad `desembolsos-pagos`), pero nadie puede usarlo desde la plataforma:

- **Finanzas** no puede definir el calendario de un becario (HU-19.1), registrar y confirmar un pago con código de un solo uso (HU-20.1), ni marcar y resolver un pago fallido o devuelto (HU-20.2).
- **El becario** no ve sus desembolsos (HU-19.1 Escenario 4, HU-20.2 Escenario 1) ni puede registrar o modificar sus datos de pago (HU-20.3).
- **El coordinador** no puede consultar el calendario de las becas de su programa, aunque S4 ya lo autoriza.

El diseño está en Figma: **10 · Finanzas — Confirmar desembolso con código** (nodo `29:629`) y las pestañas «Desembolsos» y «Datos de pago» de **09 · Becario — Mi beca** (nodo `26:642`).

Al revisar el backend contra esas pantallas aparecen cuatro huecos de S4 que este cambio resuelve, y uno de S1 que queda como acuerdo:

1. **No hay una lista de desembolsos de varios becarios.** La tabla de Figma 10 (Becario, Programa, Fecha prevista, Monto, Destinatario, Estado) no tiene consulta que la alimente. S4 solo expone el calendario de una beca.
2. **Finanzas no puede llegar a la beca para definir su primer calendario.** El historial de becas de HU-18.1 excluye al rol financiero (y ampliarlo es la pregunta abierta #1 de HU-18.1). Una beca sin calendario no aparece en ninguna lista de Finanzas. El flujo de HU-19.1 empieza con «El administrador financiero abre el becario».
3. **El nombre de quien registra, confirma, marca o consulta queda como un identificador.** S4 toma el nombre de la cabecera `X-Actor-Nombre`, pero el BFF no la envía. HU-20.2 Escenario 1 y HU-20.3 Escenarios 1, 6 y 8 exigen el nombre del administrador o del becario.
4. **Editar el calendario borra un pago registrado pendiente de confirmar.** `Beca.ProgramarDesembolsos` reemplaza todos los desembolsos *Programado* del periodo, incluido el que ya tiene un pago registrado (HU-20.1 paso 4). Se pierde el pago sin decisión que lo anule.
5. **(S1, Jesús)** `POST /api/v1/otp/challenges` solo acepta la operación y el canal como números, aunque `contracts/openapi.yaml` los declara como texto. Afecta a `ConfirmacionConCodigo` de la base.

## What Changes

- **Sección «Desembolsos» en `/becas/[id]`** (becario titular, coordinador del programa y Finanzas):
  - escalera y lista del calendario con fecha, monto, destinatario y estado, incluidos *Fallido* y *Devuelto*;
  - para Finanzas, editor del calendario por periodo con la modalidad, el monto del periodo y lo aprobado; registro del pago, confirmación con código, marca de incidencia y resolución desde cada desembolso.
- **Sección «Datos de pago» en `/becas/[id]`:**
  - el becario titular ve su cuenta enmascarada y la registra o modifica con código de un solo uso;
  - Finanzas la consulta solo cuando lo pide, porque cada consulta queda auditada (HU-20.3 Escenario 6), y no se le ofrece registrar ni modificar.
- **Página `/desembolsos` para Finanzas** (Figma 10), con dos pestañas:
  - «Desembolsos»: tabla de desembolsos de sus programas por mes, con las acciones Registrar pago, Confirmar, Resolver y Ver detalle, y el panel «Confirmar desembolso» con código;
  - «Calendarios»: becas de sus programas por periodo con lo aprobado y lo programado, para abrir la beca y definir su calendario.
- **Backend mínimo en S4** (servicio de Leonel y Sebas):
  - `GET /api/v1/desembolsos` (bandeja de desembolsos de Finanzas) y `GET /api/v1/becas/calendarios` (becas con su calendario por periodo), solo lectura;
  - `MotivoNoModificable` en la consulta de datos de pago;
  - lectura de `X-Actor-Nombre` codificada en UTF-8 por porcentaje;
  - editar el calendario conserva el desembolso con un pago registrado pendiente de confirmar.
- **BFF:** envía `X-Actor-Nombre` con el nombre de la sesión, codificado por porcentaje.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `desembolsos-pagos`: se agregan los requisitos de presentación por rol (calendario, bandeja de Finanzas, registro y confirmación, incidencias y resolución, datos de pago), el nombre visible del autor y la conservación del pago registrado al editar el calendario (solo ADDED).

## Impact

- **Requisito previo:** `preparar-base-frontend-becas` (unidades `rem`, sesión con `X-Actor-Cedula` y `X-Actor-Programas`, `/becas/[id]` con `lib/becas/secciones.ts`, `TablaResponsive`, `ConfirmacionConCodigo`, `EscaleraDesembolsos`, `CampoArea`, `CampoFecha` y el resumen `GET /api/v1/becas/{becaId}`). Esta rama sale de `feat/preparar-base-frontend-becas` y se rebasa sobre `main` cuando la base se fusione.
- **Frontend:** `app/(app)/desembolsos/page.tsx`, `components/becas/secciones/SeccionDesembolsos.tsx`, `components/becas/secciones/SeccionDatosPago.tsx`, `components/desembolsos/*`, tipos en `lib/contratos/s4-desembolsos.ts`, lógica en `lib/desembolsos/` con pruebas Vitest, una entrada en `lib/navegacion.ts`, dos en `lib/becas/secciones.ts` y una cabecera en `lib/bff/proxy.ts`.
- **S4 (Leonel y Sebas):** dos consultas de solo lectura nuevas, un campo nuevo en `DatosPagoDto`, la decodificación de `X-Actor-Nombre` y una corrección de dominio en `Beca.ProgramarDesembolsos`. Sin migraciones, sin eventos nuevos ni cambios en `Ascenso.Contracts` o el Shared Kernel.
- **S1 (Jesús):** acuerdo pendiente sobre el formato de `ChallengeRequest` (texto, como dice el contrato). Sin código de S1 en este cambio.
- **Contratos:** `contracts/openapi.yaml` (las dos rutas nuevas, `MotivoNoModificable` y la cabecera `X-Actor-Nombre`).
- **Gateway y router del BFF:** sin cambios; `/api/v1/desembolsos`, `/api/v1/becas` y `/api/v1/otp` ya se envían a S4 y S1.
