# Tasks — `mostrar-ofertas-compromiso-historial` (RF-15, RF-16, RF-17, RF-18 · frontend)

> **Requisito previo:** `preparar-base-frontend-becas` implementado (tokens `rem`, `TablaResponsive`, `CampoArea`, `CampoFecha`, sesión con `X-Actor-Cedula` y `X-Actor-Programas`, `/becas/[id]` con `lib/becas/secciones.ts`). Esta rama sale de ese plan y se rebasa sobre `main` cuando se fusione.
>
> Domain de S4 no cambia: no hay reglas nuevas (las consultas son de solo lectura). Las pruebas nombran el escenario de la spec que cubren.

## 1. Backend mínimo en S4 — Application

- [x] 1.1 `ListarMisOfertasQuery` y su handler (design D4): ofertas del actor titular con `nombrePrograma`, estado visible (*Expirada* si venció a las 23:59 `UTC-4`) y `puedeResponder`; `403` para otro rol. Verificación: pruebas unitarias en `tests/Unit` («Postulante con una oferta pendiente», «Postulante sin ofertas», oferta vencida visible como *Expirada*, coordinador recibe `403`).
- [x] 1.2 `ListarPostulacionesCandidatasQuery` y su handler (design D4): seleccionadas del programa con su oferta pendiente o la más reciente, nombre y cédula opcionales y `puedeGenerarOferta`; `ExigirCoordinadorDePrograma`. Verificación: pruebas unitarias («Coordinador ve las postulaciones seleccionadas de su programa», «Una postulación con oferta pendiente no ofrece generar otra», «La oferta expirada aparece como expirada», «Coordinador de otro programa» con el literal).
- [x] 1.3 `DetalleOfertaDto` con `NombrePrograma` (de `IReferenciaProgramaOferta`). Verificación: prueba unitaria de `ConsultarOfertaHandler` que lo comprueba.

## 2. Backend mínimo en S4 — Infrastructure

- [x] 2.1 Métodos de lectura en `OfertaRepositoryEfCore` (o una consulta `ConsultaOfertasEfCore` con `AsNoTracking`) para listar por `PostulanteId` y para unir `postulaciones_seleccionadas` + `ofertas` + `referencia_personas` + `referencia_programas`, todo en `s4_becas`. Sin migración (no cambia el modelo). Verificación: pruebas de integración de persistencia con PostgreSQL de pruebas (persona sin proyectar devuelve nombre nulo; dos ofertas de la misma postulación devuelven la pendiente).

## 3. Backend mínimo en S4 — Api y contratos

- [x] 3.1 `OfertasController`: `GET mias` y `GET candidatas?programaId=` antes de la ruta `{ofertaId:guid}`, y `Aceptar` devuelve `OfertaAceptadaRespuesta` (`becaId`, `estadoBeca`, `siguientePaso`). Verificación: pruebas en `tests/Integration/OfertasApiTests.cs`: «Aceptación con compromiso exigido» (`siguientePaso = "Firmar compromiso"`, `estadoBeca = Otorgada`), «Aceptación sin compromiso» (`Activa`, sin siguiente paso), «Reintento de la misma aceptación» (mismo `becaId`), `mias` y `candidatas` con `200`/`403`.
- [x] 3.2 `contracts/openapi.yaml`: rutas `/api/v1/ofertas/mias` y `/api/v1/ofertas/candidatas`, esquemas `OfertaPropia`, `PostulacionCandidata` y `OfertaAceptadaRespuesta`, y `nombrePrograma` en `DetalleOfertaRespuesta`. Verificación: el lint de Redocly no agrega errores a los de `main`.
- [x] 3.3 `dotnet test` de S4 en verde. Verificación: salida del comando.

## 4. Frontend — contratos y navegación

- [x] 4.1 `frontend/src/lib/contratos/s4-ofertas.ts`: tipos de `DetalleOfertaDto`, `OfertaPropiaDto`, `PostulacionCandidataDto`, `EmitirOfertaRequest`, `OfertaEmitidaRespuesta`, `OfertaAceptadaRespuesta`, `RechazarOfertaRequest`, `EstadoCompromisoBecaDto`, `CompromisoFirmadoDto` y `HistorialBecasResponse`, copiados de `contracts/openapi.yaml`. Verificación: `npm run typecheck`.
- [x] 4.2 `lib/navegacion.ts`: entradas `ofertas` y `historial-becas` (design D7) y `rf` de `convocatorias` sin `RF-15`; `lib/becas/secciones.ts`: entrada `compromiso`. Verificación: pruebas de navegación (un `POSTULANTE` ve «Ofertas» y no «Historial»; un `BECARIO` no ve «Historial»; `DIRECCION` ve «Historial») y de secciones por rol (`FINANZAS` no ve «Compromiso»). Caso en `router.test.ts`: `/api/v1/ofertas/mias` resuelve a S4.

## 5. Frontend — lógica en `lib/` con pruebas

- [x] 5.1 `lib/ofertas/situacion.ts`: situación visible de cada fila («Sin oferta», «Pendiente hasta 15 dic 2026» con `formatearFechaCorta`, «Aceptada», «Rechazada», «Expirada»), si se ofrece «Generar oferta» y las cifras de la franja. Verificación: pruebas nombradas por los escenarios del requisito «El coordinador elige a quién ofertar…».
- [x] 5.2 `lib/ofertas/emision.ts`: monto total, validación de la fecha límite en `UTC-4` y `operationId` estable por modal. Verificación: pruebas (fecha de ayer rechazada, hoy aceptada a las 23:00 `UTC-4`, mismo `operationId` en el reintento) y «Oferta generada desde la plataforma» (la solicitud no lleva código de un solo uso); los mensajes de «Programa sin condiciones de permanencia», «Presupuesto insuficiente», «Falla al guardar la carta» y «Postulación en un estado que no admite oferta» se muestran tal cual.
- [x] 5.3 `lib/ofertas/respuesta.ts`: botones según `puedeResponder` y rol, siguiente paso tras aceptar, `operationId` por oferta en `sessionStorage` (adaptador inyectable para probar en `node`), lectura de `ProblemDetails`. Verificación: pruebas «El postulante recibe la oferta», «Oferta expirada al abrirla», «El coordinador ve la oferta sin poder responderla», «Otra persona no abre la oferta» (`403` sin datos), «No confirma el rechazo», «Aceptación con compromiso exigido», «Aceptación sin compromiso», «Reintento de la misma aceptación», «Aceptación bloqueada por no doble beneficio» (`detail` tal cual).
- [x] 5.4 `lib/ofertas/compromiso.ts`: estado visible (pendiente, firmado con fecha, no exigido) y si se ofrece «Acepto y firmo». Verificación: pruebas de cada escenario de los dos requisitos de compromiso en `becas`.
- [x] 5.5 `lib/historial-becas/busqueda.ts`: un solo criterio, parámetros de URL, «Quitar filtro», columnas por modo, señal «Cuenta como activa» y enlace a la beca por rol y programa. Verificación: pruebas de cada escenario del requisito «Búsqueda del historial de becas desde la plataforma», incluidos los cuatro mensajes literales.

## 6. Frontend — componentes y páginas

- [x] 6.1 `app/(app)/ofertas/page.tsx` + `components/ofertas/BandejaOfertasCoordinador.tsx` + `components/ofertas/PanelGenerarOferta.tsx` (design, «Coordinador — bandeja»; panel lateral, Figma 12). Verificación: `npm run build` y captura a 360 px y 1440 px.
  - *Verificado el 20-dic-2026:* `npm run build` en verde en este worktree (`recorrido/verificacion-8.2.txt`); capturas `Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Coordinadora 01 Panel Generar oferta abierto Valeria 1440.png` y `… 360.png`, `Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Coordinadora 07 Bandeja tras generar 1440.png` y `… 360.png`.
- [x] 6.2 `components/ofertas/MisOfertas.tsx` en la misma página para `POSTULANTE`/`BECARIO`. Verificación: `npm run build` y captura.
  - *Verificado el 20-dic-2026:* `npm run build` en verde; capturas `Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Postulante Daniela 01 Mis ofertas pendiente 1440.png` y `… 360.png`, y `Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Postulante Andres 08 Mis ofertas tras rechazar 1440.png` y `… 360.png`.
- [ ] 6.3 `app/(app)/ofertas/[id]/page.tsx` + `components/ofertas/DetalleOferta.tsx` + `components/ofertas/PanelRechazarOferta.tsx` (franja turquesa, «Qué sigue», «Aceptar» único primario, aviso del siguiente paso en verde). Verificación: `npm run build` y capturas de pendiente, expirada, aceptada con y sin compromiso, y vista del coordinador.
  - *Sin marcar (20-dic-2026):* `npm run build` pasa y hay capturas de la oferta pendiente (`Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Postulante Daniela 02 Oferta pendiente 1440.png`), rechazada (`Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Postulante Andres 07 Oferta rechazada 1440.png`) y vista por la coordinación (`Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Coordinadora 08 Oferta de Valeria vista por la coordinacion 1440.png`). Faltan tres: (1) aceptada sin compromiso: S4 rechaza la aceptación de Daniela con «No existe un costo de matrícula vigente configurado para validar el tope del periodo.» (`Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Postulante Daniela 03 Aceptar falla sin costo de matricula 1440.png`): `s4_becas.costos_matricula_vigentes` está vacía y S4 no tiene consumidor de `CostoMatriculaVigente.v1`; (2) aceptada con compromiso: ningún programa sembrado exige compromiso; (3) expirada: la oferta de Miguel se generó con fecha límite 20-dic-2026 y vence a las 23:59 `UTC-4`, después del recorrido.
- [ ] 6.4 `components/becas/secciones/CompromisoBeca.tsx` («Acepto y firmo» único primario mientras la beca está *Otorgada*; refresco de la página tras firmar). Verificación: `npm run build` y capturas como titular y como coordinador.
  - *Sin marcar (20-dic-2026):* no hay ninguna beca con compromiso exigido (el único programa, Becas Ingeniería, no lo exige), así que la sección no aparece ni para la titular ni para la coordinación. Se necesita un programa con compromiso y una oferta aceptada en él, y la aceptación está bloqueada (ver 6.3).
- [x] 6.5 `app/(app)/historial-becas/page.tsx` + `components/becas/HistorialBecasVista.tsx` (ruta propia, design D9). Verificación: `npm run build`, capturas de los tres modos y de un vacío, y comprobación de que en `/historial-becas` solo «Historial» queda activa en la barra.
  - *Verificado el 20-dic-2026:* `npm run build` en verde; los tres modos como coordinadora (`Evidencias/mostrar-ofertas-compromiso-historial/recorrido/Coordinadora 10 Historial por cedula 1440.png`, `… 11 Historial por programa …`, `… 12 Historial por periodo …`) y como Dirección (`Direccion 15`, `16` y `17`), los vacíos «No se encontró a una persona con la identificación V-99999999.» (`Coordinadora 13 Historial sin resultados …`) y «No hay becas para el periodo 2030-1.» (`Direccion 18 …`), y la barra con solo «Historial» activa en `/historial-becas` (`aria-current` en `recorrido/informe-coord-agA-plan-coord.json`).
- [x] 6.6 Revisión contra Figma (`78:812` «12 · Coordinador — Ofertas del programa», `78:813` «13 · Postulante — Mi oferta», `78:814` «14 · Dirección — Historial de becas» y `26:642` «Mi beca»): paleta por avance, una superficie por idea, un primario por vista, sin `[Npx]` (prueba `unidades.test.ts` de la base). Verificación: capturas adjuntas al PR.

## 7. Integración con el equipo

- [x] 7.1 `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`: sección del cambio con las rutas nuevas y los acuerdos pendientes H5 (S3), H6 (S6), H7 (S1), H8 (Firebase) y H9 (S1/S3), y el aviso al bloque de renovación sobre la acción primaria con la beca *Otorgada*. Verificación: revisión del diff.

## 8. Recorrido manual y verificación

- [ ] 8.1 Con `deploy/docker-compose.yml`, S2, S4 y el frontend en marcha y la proyección `postulaciones_seleccionadas` sembrada: como coordinador, generar una oferta (y provocar «Esta postulación ya tiene una oferta pendiente.»); como postulante, aceptar una oferta con compromiso, firmar desde la beca y ver la beca *Activa*; rechazar otra oferta cancelando primero; abrir una oferta vencida; como coordinador y Dirección, buscar el historial por cédula, programa y periodo; como becario, abrir `/historial-becas` por URL. Revisar también `/programas/[id]` «Compromiso del becario» (HU-17.1). Capturas a 360 px y 1440 px y con letra de 24 px. Verificación: capturas para el PR.
  - *Sin marcar (20-dic-2026):* hecho de verdad contra el stack local, con capturas a 360 y 1440 px y con letra de 24 px en `Evidencias/mostrar-ofertas-compromiso-historial/recorrido/`: la coordinadora generó las ofertas de Valeria (30 dic) y Miguel (20 dic) desde el panel (`Coordinadora 01` a `07`, con el aviso de fecha vencida en `02`); una segunda sesión con el panel abierto provocó «Esta postulación ya tiene una oferta pendiente.» (`Coordinadora 05 …`); Andrés canceló el rechazo sin llamar al sistema, recibió «La justificación del rechazo debe tener al menos 3 caracteres.» y luego rechazó (`Postulante Andres 03` a `08`); el historial por cédula, programa y periodo como coordinadora y como Dirección (`Coordinadora 09` a `13`, `Direccion 15` a `18`); María por URL recibe «No tienes permiso para consultar el historial de becas.» (`Becaria Maria 01 Historial por direccion directa …`), y `/programas/[id]` muestra «Compromiso del becario» (`Coordinadora 14 …`). Falta: aceptar con compromiso, firmar y ver la beca *Activa* (S4 rechaza toda aceptación por falta de costo de matrícula y ningún programa exige compromiso, ver 6.3 y 6.4) y abrir una oferta vencida (la de Miguel vence el 21-dic-2026 a las 00:00 `UTC-4`).
- [x] 8.2 `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test Ascenso.sln` y `openspec validate --all --strict` en verde. Verificación: salida de los comandos.
  - *Verificado el 20-dic-2026* en este worktree: lint, tipos, 113 pruebas, compilación, `dotnet test Ascenso.sln` (1496 pruebas, 0 con error) y `openspec validate --all --strict` (25/25); salida en `Evidencias/mostrar-ofertas-compromiso-historial/recorrido/verificacion-8.2.txt`.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo y después de `preparar-base-frontend-becas`.

## Estado al archivar (actualizado el 20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR. Los recorridos interactivos se hicieron contra el stack local el 20-dic-2026; las capturas están en `Evidencias/mostrar-ofertas-compromiso-historial/recorrido/`.
- Quedan abiertas 6.3, 6.4 y 8.1 por dos causas ajenas a este bloque:
  - S4 no acepta ninguna oferta: responde «No existe un costo de matrícula vigente configurado para validar el tope del periodo.». La tabla `s4_becas.costos_matricula_vigentes` está vacía y ningún consumidor de S4 proyecta `CostoMatriculaVigente.v1`.
  - Ningún programa sembrado exige compromiso.
- La oferta de Miguel (fecha límite 20-dic-2026) sirve para capturar una oferta vencida desde el 21-dic-2026.
