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

- [x] 4.1 `SeccionDesembolsos` con `EscaleraDesembolsos`, `TablaResponsive` por periodo y `DetalleDesembolso`. Verificación: `npm run build` en verde y capturas del becario y del coordinador a 360 px y a 1440 px.
  - Verificado el 20-dic-2026 a 1440 y 360 px (y con letra de 24 px): becaria María (`Becaria Maria 77 Tus desembolsos`, `Becaria 09 Escalera en Mi beca`), becario Pedro con su desembolso devuelto como no pagado (`Becario Pedro 78 …`, HU-20.2 E1) y coordinadora en la beca de José, que consulta sin editor (`Coordinadora 80 …`, HU-19.1 FA-9), en `Evidencias/mostrar-desembolsos-pagos/`.
- [ ] 4.2 `EditorCalendario` dentro de la sección para Finanzas, con el aviso de `MotivoNoEditable` y el botón primario «Guardar calendario». Verificación: capturas de una beca *Activa*, una *Otorgada* y una de un programa sin monto.
  - Hecho el 20-dic-2026 en `Evidencias/mostrar-desembolsos-pagos/`: beca *Activa* de Pedro con el editor y «Guardar calendario», y el total que supera lo aprobado: «El total programado para 2026-2 (600) supera lo aprobado en la oferta (500).» (`Finanzas 74 …`, `Finanzas 75 …`, HU-19.1 E5); aviso «No se puede definir el calendario» con el motivo del sistema en una beca *Suspendida* («La beca está suspendida. Sus desembolsos están en pausa.», `Finanzas 04 …`) y en la beca *Renovada* de José para 2027-1 («La beca de este becario aún no está Activa.», `Finanzas 05 …`).
  - Segunda ronda, 20-dic-2026, con datos nuevos creados por las API (programa «Becas Salud», que exige compromiso): la beca *Otorgada* de Valeria Ríos, con el compromiso sin firmar, muestra en la pestaña «Desembolsos» de Finanzas «No se puede definir el calendario» con «La beca de este becario aún no está Activa.» y sin «Guardar calendario» (`Evidencias/mostrar-desembolsos-pagos/ronda2/Finanzas 80 Beca Otorgada calendario no editable E3 1440.png`, `… 360.png` y `… 1440-letra24.png`, HU-19.1 E3). La beca *Activa* de María en el mismo programa muestra el editor con «Guardar calendario» (`… ronda2/Finanzas 81 Beca Activa de Becas Salud con el editor …`).
  - **Sigue abierta: HU-19.1 E10 (programa sin monto ni modalidad) no se puede producir con las reglas del sistema.** S2 rechaza crear un programa sin monto o sin modalidad («Indica el monto de la beca por periodo.», HU-11.1 FA-3; `Programa.Crear` y `ActualizarConfiguracionBase` exigen monto mayor que cero y modalidad), y la HU-11.1 no prevé un programa sin ellos. El mensaje solo aparece si la referencia local de S4 (`s4_becas.referencia_programas`) tuviera el monto o la modalidad vacíos, lo que hoy no puede pasar por ninguna ruta del sistema. Se cubre solo con `CalendarioDesembolsosApiTests` (S4) y las pruebas del frontend.
- [x] 4.3 `/desembolsos` con las pestañas «Desembolsos» (tabla de Figma 10, filtros de mes, programa y estado) y «Calendarios». Verificación: captura comparada con Figma `29:629` a 1440 px, y tarjetas a 360 px.
  - Verificado: la tabla a 1440 px se comparó con Figma `29:629` al archivar (`Finanzas 10 Bandeja de desembolsos`, `Finanzas 15 Calendarios`); el 20-dic-2026 se repitió con las acciones por fila y las tarjetas a 360 px (`Finanzas 20 …`, `Finanzas 43 …`), en `Evidencias/mostrar-desembolsos-pagos/`.
- [x] 4.4 Panel lateral `FormularioRegistrarPago` → `ConfirmacionConCodigo` (`CONFIRMAR_PAGO`), `FormularioResolver` → `ConfirmacionConCodigo` (`RESOLVER_PAGO`) y `ModalMarcarIncidencia`. Verificación: recorrido manual de registro, confirmación, marca y resolución con un código válido e inválido.
  - Verificado el 20-dic-2026 como Finanzas, con los códigos leídos de Mailpit, en `Evidencias/mostrar-desembolsos-pagos/`:
    - registro del pago de Pedro (18 dic): sin método, «Indica el método del desembolso.» (`Finanzas 21 …`, HU-20.1 E10); con método, el panel pasa a «Paso 2 de 2 · Código» (`Finanzas 23 …`); con un código incorrecto, el mensaje del sistema tal cual: «El código no es válido. No se confirmó el desembolso.» (`Finanzas 24 …`, `Finanzas 25 …`); con el correcto, «Operación confirmada.» (`Finanzas 26 …`);
    - confirmación del pago ya registrado de José (15 dic) con código (`Finanzas 30 …`, `Finanzas 31 …`);
    - resolución de la incidencia de Gabriela: sin descripción, «Describe cómo se resolvió el desembolso.» (`Finanzas 40 …`, HU-20.2 E3); con código, «Operación confirmada.» y el desembolso queda *Pagado* (`Finanzas 41 …` a `Finanzas 43 …`);
    - marca del pago de Pedro como devuelto desde el detalle: sin tipo, «Indica si el desembolso fue fallido o devuelto.» (`Finanzas 51 …`, HU-20.2 E7); registrada «por Carlos Finanzas el 20 dic 2026, 21:59» y el desembolso queda «Devuelto, no pagado» con «Resolver» (`Finanzas 52 …`, `Finanzas 53 …`).
    - S6 proyectó los pagos confirmados sin errores: `s6.log` no registra el error de `moneda` nula.
- [x] 4.5 `SeccionDatosPago`: vista del becario (registrar o modificar con `MODIFICAR_DATOS_PAGO`) y de Finanzas («Consultar datos de pago» con historial). Verificación: recorrido manual de los Escenarios 8, 2, 7 y 9 de HU-20.3.
  - Verificado el 20-dic-2026, con los códigos leídos de Mailpit, en `Evidencias/mostrar-desembolsos-pagos/`:
    - E8: María, sin datos, registra la cuenta terminada en 1234 y ve `****1234` con «Última actualización María Fernanda Rojas, 20 dic 2026, 22:00» (`Becaria Maria 60 …` a `Becaria Maria 65 …`);
    - E2: con una cuenta nueva y un código incorrecto, «El código no es válido. No se modificaron los datos de pago.» y sigue `****1234` (`Becaria Maria 66 …` a `Becaria Maria 68 …`);
    - E7: cancelar en el paso del código deja `****1234` (`Becaria Maria 69 …`, `Becaria Maria 70 …`); después cambió a la cuenta terminada en 5678 con el código correcto (`Becaria Maria 71 …`);
    - E9: Finanzas pide «Consultar datos de pago», ve `****5678` sin «Registrar» ni «Modificar», y el historial muestra «Carlos Finanzas, 20 dic 2026, 22:02, Consulta para pagar desde la beca»; María lo ve en «Quién consultó tus datos» (`Finanzas 72 …`, `Finanzas 73 …`, `Becaria Maria 76 …`).
  - Error encontrado y corregido en esta rama: tras confirmar el **primer** registro, el panel del código cambiaba su título a «Confirmar cambio» y mostraba «Cuenta: terminada en» sin los cuatro dígitos (`Becaria Maria 64 Registro confirmado`), porque el título salía de la consulta ya actualizada y el resumen del número que se borra al confirmar. Ahora el modo y el resumen se fijan al pedir el código (`confirmacionDatosPago` en `lib/desembolsos/datosPago.ts`, con su prueba en `datosPago.test.ts`). La captura es anterior a la corrección: el frontend del recorrido corre desde la copia de integración.

> Las tareas 4.1 a 4.5 están implementadas, con `npm run build` en verde y pruebas de la lógica en `lib/desembolsos/` y de `DetalleDesembolso`. El recorrido manual se hizo el 20-dic-2026; solo 4.2 sigue abierta, por falta de datos.

## 5. Acuerdos

- [x] 5.1 `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`:
  - las dos consultas nuevas, `MotivoNoModificable`, `X-Actor-Nombre` y la corrección de D8 (Leonel);
  - H8, los nombres del personal en el calendario del becario;
  - acuerdo pendiente con Jesús por H6 (`ChallengeRequest` como texto en S1) y H7 (canal del código), con aviso a la base.

  Verificación: revisión del diff.

## 6. Verificación

- [x] 6.1 Recorrido manual con `deploy/docker-compose.yml` como becario, coordinador, Finanzas y Dirección (sin acceso), a 360 px y 1440 px y con letra de 24 px. Verificación: capturas para el PR.
  - Verificado el 20-dic-2026 con los contenedores `ascenso-*` (PostgreSQL, RabbitMQ, MongoDB, Keycloak y Mailpit), S1 a S6 locales y el frontend, a 1440 y 360 px y con letra de 24 px, en `Evidencias/mostrar-desembolsos-pagos/`: becario (4.1 y 4.5), coordinadora (`Coordinadora 80 …`; por dirección directa, `/desembolsos` muestra solo «No tienes permiso para acceder o modificar este calendario de desembolsos.», `Coordinadora 81 …`), Finanzas (4.2 a 4.5) y Dirección: sin «Desembolsos» en la navegación, el mismo mensaje sin desembolsos en `/desembolsos` y sin las pestañas «Desembolsos» ni «Datos de pago» en la beca (`Direccion 85 …`, `Direccion 86 …`).
- [x] 6.2 `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test` de S4 y `openspec validate --all --strict` en verde. Verificación: salida de los comandos.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo, después de `preparar-base-frontend-becas`.

## Estado al archivar (actualizado el 20-dic-2026, segunda ronda)

- Archivado a pedido de Sebas, en el mismo PR. Los recorridos se hicieron el 20-dic-2026; las capturas están en `Evidencias/mostrar-desembolsos-pagos/` y las de la segunda ronda en `Evidencias/mostrar-desembolsos-pagos/ronda2/`.
- Queda abierta solo la 4.2, por HU-19.1 E10: un programa sin monto ni modalidad no se puede crear en S2 (HU-11.1 exige ambos). La beca *Otorgada* (E3) ya está capturada. Hay que decidir con Leonel si E10 se da por cubierto con las pruebas automáticas. Ninguna tarea se marcó sin su verificación.
