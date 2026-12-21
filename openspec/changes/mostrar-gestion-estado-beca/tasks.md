# Tasks — `mostrar-gestion-estado-beca` (RF-21 · RF-22 · frontend)

> **Requisito previo: `preparar-base-frontend-becas`** (sesión con `X-Actor-Cedula` y `X-Actor-Programas`, `/becas/[id]` con `lib/becas/secciones.ts`, `ConfirmacionConCodigo`, `TablaResponsive`, `CampoArea`, `CampoFecha`, tokens `rem` y `GET /api/v1/becas/{becaId}`). Rama `feat/mostrar-gestion-estado-beca`, rebasada sobre `main` cuando la base se fusione.

## 1. Backend mínimo en S4 (hueco H1, design D7)

- [x] 1.1 Application: `ListarSuspensionesVigentesQuery` con su handler delgado, el puerto `IConsultaSuspensionesBeca` y el DTO `SuspensionVigenteProgramaDto`. El handler autoriza con `ExigirProgramasCoordinados` y pasa `IRelojNegocio.HoyCaracas`. Verificación: pruebas unitarias en `tests/Unit` (coordinador con programas recibe la lista del puerto; becario, Finanzas y coordinador sin programas reciben `ACCESO_DENEGADO_BECA`; el handler pasa el día de UTC-4 del reloj falso).
- [x] 1.2 Infrastructure: `ConsultasSuspensionesEfCore`, registrado en `DependencyInjection.cs`, con el molde de `ConsultasPausasEfCore.ListarBecasEnPausaAsync`. Verificación: prueba de persistencia en `tests/Integration` con PostgreSQL. Cubre:
  - solo suspensiones abiertas de tipo `Suspension` de becas *Suspendida* de los programas pedidos (excluye pausas, becas reanudadas y otros programas: HU-21.3 E4 y E6);
  - `RevisionAlcanzada` falsa con `hoyCaracas` = 14/11/2026 y verdadera con 15/11/2026 (HU-21.3 E1 y E5);
  - indefinida sin `RevisionAlcanzada` (HU-21.3 E3);
  - nombre del becario y del programa desde las referencias locales.
- [x] 1.3 Api: `GET /api/v1/becas/suspensiones/vigentes` (`200`, `401` y `403`), sin chocar con `{becaId:guid}`. Verificación: prueba de API en `SuspensionBecaApiTests.cs` (coordinador con `X-Actor-Programas`: `200` y la lista; becario: `403`; sin actor: `401`).
- [x] 1.4 Contrato: ruta y esquema `SuspensionVigentePrograma` en `contracts/openapi.yaml`. Verificación: el lint de Redocly no suma errores a los de `main`, y `dotnet test services/Ascenso.S4.Becas` en verde.

## 2. Contratos y navegación (frontend)

- [x] 2.1 Tipos en `frontend/src/lib/contratos/s4-gestion-estado.ts`, copiados de `contracts/openapi.yaml` (design D6). Verificación: `npm run typecheck` en verde.
- [x] 2.2 Entrada `suspensiones` en `lib/navegacion.ts` («Suspensiones», `["COORDINADOR"]`, `RF-21`) y dos entradas en `lib/becas/secciones.ts`: `gestion-estado` (`COORDINADOR`) y `suspension-becario` (`BECARIO`) (design D2 y D8). Verificación: prueba de navegación (un `BECARIO` no ve «Suspensiones») y prueba de secciones por rol (`DIRECCION` y `FINANZAS` no ven ninguna de las dos).

## 3. Lógica en `lib/gestion-estado-beca/` con pruebas Vitest (design D3 a D6)

- [x] 3.1 `acciones.ts`: `armarAccionesGestion`. Verificación: pruebas nombradas por escenario:
  - *Activa*: «Suspender» y «Revocar», con «Revocar» en `peligro`.
  - HU-21.1 E8: *Suspendida*, «Reanudar» y «Revocar» sin notas.
  - HU-21.2 E3: pausa, con la nota de reactivación tras pausa.
  - HU-21.1 E4 y HU-22.1 E8: *Otorgada*, sin botones y con las notas.
  - HU-21.2 E4 y E5, HU-22.1 E5 y E9: *Revocada* y *Concluida*, con notas sin repetir.
  - `ReactivarTrasPausa` se ignora.
- [x] 3.2 `suspension.ts`. Verificación: pruebas de `armarSolicitudSuspension` (indefinida envía `fechaRevision: null`; nunca ambas), de la fecha de revisión `"2026-11-15"` mostrada como «15 nov 2026» (`formatearFechaCorta`, ajuste de D4) sin depender de la zona del proceso (se prueba con `TZ` distinto), de `textoRevision` (HU-21.1 E5) y de `debeMostrarSuspensionBecario` (no con tipo `PAUSA` ni con beca *Activa*).
- [x] 3.3 `revocacion.ts`: máquina de pasos e interpretación de respuestas (design D5). Verificación: pruebas nombradas:
  - HU-22.1 E4 y E7: `422` de validar no pasa al paso del código y conserva el `detail` literal.
  - HU-22.1 E1: `204` → código → `200` → hecha.
  - HU-22.1 E3: `OTP_INVALIDO` con «El código no es válido. Solicita uno nuevo.».
  - FA-7: `429` deshabilita confirmar y reenviar.
  - R42: `REVOCACION_NO_CONFIRMADA` descarta el código y renueva el `operationId`.
  - `503` y `409` de estado.
- [x] 3.4 `bandeja.ts` y `errores.ts`. Verificación:
  - orden (pendientes por fecha, programadas, indefinidas) y etiqueta y tono de la columna Revisión (HU-21.3 E1, E3 y E5);
  - `403` sin filas;
  - lectura de `detail` y `code` de un `ProblemDetails`.

## 4. Componentes y páginas

- [ ] 4.1 `components/becas/secciones/GestionEstadoBeca.tsx`: suspensión vigente, botones y notas (design D3), con estados de carga, `403` y error. Verificación: `npm run build` en verde y recorrido 5.1 (coordinador ve las acciones de una beca *Activa* y *Suspendida*).
- [ ] 4.2 Ventanas `SuspenderBeca.tsx` y `ReanudarBeca.tsx` en `components/becas/gestion-estado/`. Tienen un primario por ventana, mensajes literales de S4 y `router.refresh()` al confirmar. Verificación: recorrido 5.1 con HU-21.1 E1, E2 y E9 y HU-21.2 E1, E2 y E6 (dos pestañas).
- [ ] 4.3 `RevocarBeca.tsx`: ventana de motivo e incumplimiento grave con la advertencia, `ConfirmacionConCodigo` con `REVOCAR_BECA` y confirmar en `peligro`. Si la base no trae `varianteConfirmar`, se agrega como propiedad opcional (design, riesgos). Verificación: recorrido 5.1 con HU-22.1 E1, E3, E4 y E7. Si H2 sigue abierto, se registra en el PR que el paso del código falla con el `detail` de S1.
- [ ] 4.4 `components/becas/secciones/AvisoSuspensionBecario.tsx` (antes `SuspensionBecario.tsx`; hueco `aviso` de «Mi beca», Figma 21): aviso ámbar con motivo, lo que debe resolver y fecha o indefinida. Verificación: recorrido 5.1 como becario con HU-21.1 E1 y E5, y como Lucía, que no ve la suspensión de Pedro (E6).
- [ ] 4.5 `app/(app)/suspensiones/page.tsx` (servidor: sesión, `llamarBackendDesdeBff` y `403`) y `components/becas/BandejaSuspensiones.tsx` con `TablaResponsive`. Verificación: `npm run build` en verde y recorrido 5.1 con HU-21.3 E1, E3 y E6, más el estado vacío.

## 5. Integración, recorrido y cierre

- [ ] 5.1 Recorrido manual con `deploy/docker-compose.yml`, S1, S4 y el frontend en marcha:
  - como coordinador del programa: suspender, reanudar, revocar y abrir la bandeja;
  - como coordinador de otro programa;
  - como becario titular y como otro becario;
  - como Dirección y Finanzas, que no ven acciones.

  Verificación: capturas a 360 px y 1440 px de ancho, y con letra de 24 px, adjuntas al PR (carpeta local `Evidencias/`).
- [x] 5.2 Revisión contra Figma (09 `26:642`, 10 `29:629`, 07 `16:268` y 08 `26:507`): paleta, tipografía, una superficie por idea, un primario por vista y rojo solo en revocar. Verificación: capturas comparadas en el PR y aprobación del usuario.
  - Hecha el 20-dic-2026 contra las pantallas propias del bloque, 18 `78:874`, 19 `78:875`, 20 `78:876` y 21 `78:877`, con `get_design_context` (ajustes en design.md, «Notas de implementación»). Las capturas del recorrido manual siguen en 5.1.
- [x] 5.3 `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`, sección de este cambio:
  - consulta nueva de S4;
  - acuerdo **H2** con Jesús (S1: aceptar `operacion` y `canal` como texto en `POST /api/v1/otp/challenges`);
  - acuerdo **H3** con Daniel (S6: correo de suspensión y aviso de revisión con enlace a `/becas/{id}`);
  - recordatorio **H4** con Jesús (S2: consumidor de `BecaRevocada.v1`);
  - aviso a los bloques de pausas y permanencia sobre `lib/contratos/s4-gestion-estado.ts`.

  Verificación: revisión del diff.
- [ ] 5.4 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test Ascenso.sln` y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo, después de `preparar-base-frontend-becas`.

## Estado al archivar (20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR, con tareas sin marcar. Las que quedan abiertas arriba siguen abiertas; ninguna se marcó sin su verificación.
- Las verificaciones que piden captura de la pantalla tienen evidencia con datos de prueba sembrados en S2, S4, S5 y S6, a 360 y 1440 px, en `Evidencias/mostrar-gestion-estado-beca/`. Esas pantallas se compararon con su marco de Figma.
- Los recorridos interactivos (abrir paneles, enviar formularios, confirmar con código) no se ejecutaron: quedan para la revisión del PR.
- La integración local de la base con los 9 bloques pasó `dotnet test Ascenso.sln` (1549 pruebas), el frontend (385 pruebas, lint, tipos y compilación) y `openspec validate --all --strict`.
