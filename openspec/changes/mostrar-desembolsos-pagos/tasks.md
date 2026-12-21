# Tasks — `mostrar-desembolsos-pagos` (RF-19 · RF-20 · frontend)

> Requisito previo: `preparar-base-frontend-becas` (rem, sesión con alcance, `/becas/[id]` con `lib/becas/secciones.ts`, `TablaResponsive`, `ConfirmacionConCodigo`, `EscaleraDesembolsos`, `CampoArea`, `CampoFecha` y `GET /api/v1/becas/{becaId}`). Esta rama sale de `feat/preparar-base-frontend-becas` y se rebasa sobre `main` cuando la base se fusione.

## 1. Backend mínimo en S4 (Domain → Application → Infrastructure → Api)

- [x] 1.1 Domain: `Beca.ProgramarDesembolsos` conserva el desembolso *Programado* que tiene un pago *Registrado* y lo cuenta en `totalConservado` (design D8). Verificación: prueba unitaria en `tests/Unit/CalendarioDesembolsosDominioTests.cs` nombrada por el escenario «Edición con un pago pendiente de confirmar»; `dotnet test` de S4 en verde.
- [x] 1.2 Application: `ListarDesembolsosFinanzasQuery` y `ListarCalendariosFinanzasQuery` con sus DTO (`DesembolsoBandejaDto`, `CalendarioBecaResumenDto`) y el puerto `IConsultaBandejaDesembolsos`. Autorización con `PoliticaAutorizacionCalendarioDesembolsos` como filtro de programas (D2). Verificación: pruebas unitarias de los handlers con dobles: Finanzas global, Finanzas con programas asignados y coordinador con `403`.
- [x] 1.3 Application: `MotivoNoModificable` en `DatosPagoDto` y en `DatosPagoMapper` (D6). Verificación: prueba en `DatosPagoHandlersTests.cs` (beca *Revocada* → «La beca está revocada y no recibirá más desembolsos.»; *Activa* → `null`).
- [x] 1.4 Infrastructure: `ConsultaBandejaDesembolsosEfCore`, lectura `AsNoTracking` de `desembolsos_beca`, `pagos_beca`, `becas` y las proyecciones locales, registrada en `DependencyInjection.cs`. Verificación: prueba de integración con PostgreSQL (`tests/Integration/ConsultaBandejaDesembolsosEfCoreTests.cs`) del filtro por rango, programa y estado, del pago pendiente y de las becas sin calendario.
  - Hecho con SQLite en memoria, como el resto de las pruebas de integración de S4 (no hay PostgreSQL de pruebas en el proyecto).
- [x] 1.5 Api: `BandejaDesembolsosController` con `GET /api/v1/desembolsos` y `GET /api/v1/becas/calendarios`. `ActorHttpHelper` decodifica `X-Actor-Nombre` con `Uri.UnescapeDataString` (D7). Verificación: `tests/Integration/BandejaDesembolsosApiTests.cs` con los escenarios «Desembolsos del mes», «Beca sin calendario» y «Una coordinadora no encuentra la bandeja», y una prueba en `PagosYDatosPagoApiTests.cs` de que marcar una incidencia con `X-Actor-Nombre: Ana%20P%C3%A9rez` deja «Ana Pérez» como autor.
- [x] 1.6 `contracts/openapi.yaml`: las dos rutas nuevas, `MotivoNoModificable` y la cabecera `X-Actor-Nombre` en las rutas de pagos y datos de pago. Verificación: el lint de Redocly no agrega errores a los de `main`.

## 2. Contratos y navegación (frontend)

- [x] 2.1 `frontend/src/lib/contratos/s4-desembolsos.ts`: tipos de calendario, pagos, incidencia, resolución, datos de pago, bandeja y calendarios, copiados de los DTO de S4. Verificación: `npm run typecheck` en verde.
- [x] 2.2 Entrada `desembolsos` en `lib/navegacion.ts` (`rolesPermitidos: ["FINANZAS"]`) y entradas `desembolsos` (`BECARIO`, `COORDINADOR`, `FINANZAS`) y `datos-pago` (`BECARIO`, `FINANZAS`) en `lib/becas/secciones.ts`. Verificación: prueba de navegación (un `COORDINADOR` no ve «Desembolsos») y prueba de secciones por rol (Dirección no ve ninguna de las dos).
  - El registro real es `lib/becas/secciones.tsx` (de la base). Los roles incluyen también `POSTULANTE` como titular, igual que S4 y el resumen de la base (design §15 de la base); están en `lib/desembolsos/roles.ts` para probarlos en `node` (`lib/desembolsos/secciones.test.ts`).
- [x] 2.3 BFF: `X-Actor-Nombre` codificado con `encodeURIComponent` en `lib/bff/proxy.ts` (D7). Verificación: caso nuevo en las pruebas del armado de cabeceras con «María Rodríguez».
  - Ya lo hizo la base (`preparar-base-frontend-becas`, tarea 2.5): cabecera en `construirCabecerasActor`, caso «José Pérez» en `cabeceras.test.ts` y decodificación en `ActorHttpHelper`. Este cambio no lo repite.

## 3. Lógica en `lib/desembolsos/` con pruebas Vitest

- [x] 3.1 `estados.ts`: etiqueta, tono y acciones de cada estado (Programado, con pago pendiente, Aplazado, Pagado, ConIncidencia con Fallido o Devuelto, Cancelado). Verificación: pruebas «El becario ve un desembolso fallido como no pagado» y acciones por estado de la bandeja.
- [x] 3.2 `calendario.ts`: agrupación por periodo, filas fijas y editables, total informativo y armado del `PUT` con `versionEsperada` (D5). Verificación: pruebas «Calendario mensual igual al monto del periodo», «Edición simultánea» (el `409` conserva lo escrito y pide recargar) y que no se envían las filas fijas.
- [x] 3.3 `pagos.ts`: cuerpos de registro, confirmación, marca y resolución; `operationId` por apertura; validaciones locales con los literales de HU-20.2 FA-1 y FA-2; reinicio del código tras un error posterior al consumo (R42). Verificación: pruebas «Falta indicar el tipo», «Resolución sin descripción», «Código reutilizado o vencido» y «Confirmación doble».
- [x] 3.4 `bandeja.ts`: rango del mes en UTC-4 con reloj inyectado, filtros a *query string* y resumen «N programados por registrar». Verificación: pruebas del 31 dic 2026 a las 23:59 UTC-4 (sigue en diciembre) y del conteo.
- [x] 3.5 `datosPago.ts`: validación, armado del `PUT`, `404` como «sin datos», motivo de no modificación y limpieza del número de cuenta. Verificación: pruebas «Primer registro», «Cancelación» (no hay petición) y «Beca revocada».

## 4. Componentes y páginas

- [ ] 4.1 `SeccionDesembolsos` con `EscaleraDesembolsos`, `TablaResponsive` por periodo y `DetalleDesembolso`. Verificación: `npm run build` en verde y capturas del becario y del coordinador a 360 px y a 1440 px.
- [ ] 4.2 `EditorCalendario` dentro de la sección para Finanzas, con el aviso de `MotivoNoEditable` y el botón primario «Guardar calendario». Verificación: capturas de una beca *Activa*, una *Otorgada* y una de un programa sin monto.
- [ ] 4.3 `/desembolsos` con las pestañas «Desembolsos» (tabla de Figma 10, filtros de mes, programa y estado) y «Calendarios». Verificación: captura comparada con Figma `29:629` a 1440 px, y tarjetas a 360 px.
- [ ] 4.4 Panel lateral `FormularioRegistrarPago` → `ConfirmacionConCodigo` (`CONFIRMAR_PAGO`), `FormularioResolver` → `ConfirmacionConCodigo` (`RESOLVER_PAGO`) y `ModalMarcarIncidencia`. Verificación: recorrido manual de registro, confirmación, marca y resolución con un código válido e inválido.
- [ ] 4.5 `SeccionDatosPago`: vista del becario (registrar o modificar con `MODIFICAR_DATOS_PAGO`) y de Finanzas («Consultar datos de pago» con historial). Verificación: recorrido manual de los Escenarios 8, 2, 7 y 9 de HU-20.3.

> Las tareas 4.1 a 4.5 están implementadas, con `npm run build` en verde y pruebas de la lógica en `lib/desembolsos/` y de `DetalleDesembolso`. Quedan sin marcar porque su verificación pide capturas y recorrido manual, que hace Sebas.

## 5. Acuerdos

- [x] 5.1 `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`:
  - las dos consultas nuevas, `MotivoNoModificable`, `X-Actor-Nombre` y la corrección de D8 (Leonel);
  - H8, los nombres del personal en el calendario del becario;
  - acuerdo pendiente con Jesús por H6 (`ChallengeRequest` como texto en S1) y H7 (canal del código), con aviso a la base.

  Verificación: revisión del diff.

## 6. Verificación

- [ ] 6.1 Recorrido manual con `deploy/docker-compose.yml` como becario, coordinador, Finanzas y Dirección (sin acceso), a 360 px y 1440 px y con letra de 24 px. Verificación: capturas para el PR.
- [x] 6.2 `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test` de S4 y `openspec validate --all --strict` en verde. Verificación: salida de los comandos.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo, después de `preparar-base-frontend-becas`.

## Estado al archivar (20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR, con tareas sin marcar. Las que quedan abiertas arriba siguen abiertas; ninguna se marcó sin su verificación.
- Las verificaciones que piden captura de la pantalla tienen evidencia con datos de prueba sembrados en S2, S4, S5 y S6, a 360 y 1440 px, en `Evidencias/mostrar-desembolsos-pagos/`. Esas pantallas se compararon con su marco de Figma.
- Los recorridos interactivos (abrir paneles, enviar formularios, confirmar con código) no se ejecutaron: quedan para la revisión del PR.
- La integración local de la base con los 9 bloques pasó `dotnet test Ascenso.sln` (1549 pruebas), el frontend (385 pruebas, lint, tipos y compilación) y `openspec validate --all --strict`.
