# Tasks — `mostrar-linea-tiempo` (RF-28 · HU-28.1 · frontend)

> **Requisito previo: `preparar-base-frontend-becas`** aplicado y fusionado en `main`: `/becas`, `/becas/[id]`, `DetalleBeca`, `lib/becas/secciones.ts`, resumen de beca de S4, sesión con `X-Actor-Programas`, tokens `rem`, `unidades.test.ts` y `/api/v1/lineas-tiempo` en el router del BFF. Antes de empezar, rebasar `feat/mostrar-linea-tiempo` sobre `main` y comprobar que `router.test.ts` resuelve `/api/v1/lineas-tiempo/becas/{id}` a S6.

## 1. Backend mínimo en S6 (orden descendente, design D3)

- [x] 1.1 Domain: `OrdenLineaTiempo.Ordenar(eventos, descendente)` invierte el orden total (fecha, otorgamiento primero en un empate, id). Verificación: prueba unitaria en `LineaTiempoBecaDominioTests` con un empate otorgamiento/activación en los dos sentidos.
- [x] 1.2 Application: `ObtenerLineaTiempoBecaQuery` recibe el sentido; un valor distinto de `asc` o `desc` lanza `PAGINACION_INVALIDA` con «El orden debe ser asc o desc.». El handler ordena la página en el sentido pedido. Verificación: pruebas en `LineaTiempoHandlersTests` (por defecto ascendente, `desc` y valor inválido).
- [x] 1.3 Infrastructure: `IConsultaLineaTiempo.ObtenerLineaTiempoAsync` y `ConsultaLineaTiempoMongo` invierten el `sort` con el mismo índice. Verificación: prueba en `LineaTiempoMongoTests` (Testcontainers) con 7 eventos: `desc` y `tamanoPagina=4` devuelve los 4 últimos, y la página 2 los 3 primeros.
- [x] 1.4 Api y contrato: parámetro `orden` en `GET /api/v1/lineas-tiempo/becas/{becaId}` y en `contracts/openapi.yaml` (`enum: [asc, desc]`, por defecto `asc`). Verificación: casos en `LineaTiempoBecaApiTests` (`orden=desc` → `200` con el más reciente primero; `orden=x` → `400`) y el lint de Redocly sin errores nuevos.

## 2. Contratos y declaración de la sección (frontend)

- [x] 2.1 `frontend/src/lib/contratos/s6-linea-tiempo.ts`: `EventoLineaTiempoDto`, `LineaTiempoBecaResponse`, `EventoLineaTiempoResponse` y `CategoriaEventoLineaTiempo`, copiados de `contracts/openapi.yaml` y del DTO de `LineaTiempoBeca.cs`. Verificación: `npm run typecheck` en verde.
- [x] 2.2 Entrada `linea-tiempo` en `lib/becas/secciones.ts` (etiqueta «Línea de tiempo», roles `BECARIO` y `COORDINADOR`, componente `LineaTiempo`; design D1 y D8). Verificación: prueba de las secciones por rol de la base, ampliada: el becario y el coordinador la ven; Dirección y Finanzas no.

## 3. Lógica en `lib/linea-tiempo/` con pruebas Vitest (design D4–D7, D11)

- [x] 3.1 `consulta.ts` y `paginacion.ts`: `leerPagina` (no numérico o menor que 1 → 1), `armarRutaLineaTiempo` y `armarPaginacion` (anterior, siguiente, «Página X de Y», sin control con una sola página). Verificación: `consulta.test.ts` y `paginacion.test.ts`, incluida la prueba «Escenario 1: siete eventos en orden cronológico en una sola página».
- [x] 3.2 `fechas.ts`: `fechaCorta` y `fechaConHora` en `America/Caracas` a partir de `ocurridoEn` con `-04:00`. Verificación: `fechas.test.ts` con un evento a las 23:30 de UTC-4, que no cambia de día aunque el proceso corra en UTC.
  - *Ajuste 20-dic-2026:* `fechas.ts` se borró; se usan `formatearFechaCorta` y `formatearFechaHora` de `lib/formato.ts` (base, con su prueba en otras zonas horarias en `formato.fecha.test.ts`) y `presentacion.test.ts` comprueba el evento de las 23:30.
- [x] 3.3 `presentacion.ts`: `textoFila` (etiqueta más monto o periodo), `ordenCronologico` (invierte la respuesta `desc` para la sección), `filaEstado` («Estado del pago» en desembolsos, «Estado de la beca» en el resto) y `tituloJustificacion` («Motivo» en suspensión e inactivación). Verificación: `presentacion.test.ts` con las pruebas «Escenario 2: solo el otorgamiento», «Escenario 4: cuatro eventos de la sección en orden cronológico», «Escenario 5: mismos eventos para becario y coordinador», «Pausa rechazada: se muestra la etiqueta, no la categoría» y «Desembolso confirmado, $ 500».
- [x] 3.4 `campos.ts`: `camposDetalle` con la tabla de nombres y formatos de design D5 (montos, Sí/No, fechas, listas, códigos conocidos, claves y códigos desconocidos tal cual, `null` omitido). Verificación: `campos.test.ts` con valores reales de los productores, incluidas «Escenario 9: motivo RENOVACION_RECHAZADA → Beca no renovada: renovación rechazada», «Detalle de un desembolso: monto $ 500» y «Motivo de la suspensión para el becario».
- [x] 3.5 `errores.ts`: `interpretarRespuestaLineaTiempo` (`401` → ir a `/login`; `400`, `403`, `404` y `503` → mensaje `detail` tal cual y ningún evento; error de red → mensaje del `503`). Verificación: `errores.test.ts` con «Escenario 6: beca de otra persona sin eventos», «Escenario 8: programa ajeno sin eventos» y «Lectura no disponible: La información no está disponible en este momento. Intenta más tarde.».

## 4. Backend opcional en S6 (lista blanca, design D9)

- [x] 4.1 Antes de aplicar, confirmar con el usuario la pregunta abierta 3. Verificación: respuesta anotada en `design.md`.
  - *Sin marcar:* la pregunta abierta 3 no se confirmó con el usuario; por encargo, la lista blanca no se amplía y la decisión queda en Sebas (anotado en `design.md`, pregunta abierta 3).
- [x] 4.2 *(Solo si se aprueba.)* `PoliticaDetalleEventoLineaTiempo`: `CONSECUENCIA_APLICADA` (`tipo`, `codigoPeriodo`, `condicionesIncumplidas`, `siguientePaso`, las dos audiencias) y `RENOVACION_*` (`codigoPeriodo`, `monto`, `moneda` interna; `codigoPeriodo` becario). Verificación: pruebas unitarias de las dos audiencias en `LineaTiempoBecaDominioTests` y una prueba de `campos.ts` con esas claves.
  - *No aplica (cerrada el 20-dic-2026):* por decisión de Sebas del 20-dic-2026 no se amplía la lista blanca de S6 (`design.md`, pregunta abierta 3). No se implementó.
- [x] 4.3 `INTEGRACION_EQUIPO.md` de S6: el parámetro `orden`, el hueco H3 (`estadoActual` con el estado de un pago) como pendiente para un `fix/` aparte y, si se aplicó, la lista blanca nueva. Verificación: revisión del diff.

## 5. Componentes y páginas (design D1, D4–D8, D10)

- [x] 5.1 `components/linea-tiempo/FilaEvento.tsx` y `ListaEventos.tsx` (`<ol>`, fila como enlace al detalle con nombre accesible completo, fecha que pasa debajo del texto por debajo de `md`), solo con tokens `rem`. Verificación: `npm run lint`, `unidades.test.ts` y una prueba que comprueba que `components/linea-tiempo/` no contiene acciones de editar ni eliminar («Escenario 3: eventos no editables»).
- [x] 5.2 `components/becas/secciones/LineaTiempo.tsx`: pide `orden=desc&tamanoPagina=4`, pinta los eventos en orden cronológico con `SeccionPanel` («Línea de tiempo») y el enlace «Ver todo» (no primario); ante un error, `Aviso` con el mensaje de S6 sin «Ver todo», sin afectar el resto de «Mi beca»; `Suspense` con filas esqueleto. Verificación: `npm run build` y captura contra Figma `26:768` a 1440 px.
  - *Verificado el 20-dic-2026:* `npm run build` en verde (`recorrido/verificacion-compilacion.txt`). La captura a 1440 px `Evidencias/mostrar-linea-tiempo/Becaria 09 Seccion linea de tiempo 1440.png` se comparó con Figma 09 «Mi beca», que contiene `26:768`: título «Línea de tiempo», filas con texto y fecha a la derecha, y «Ver todo» terciario. El orden cronológico (el más antiguo arriba) sigue `design.md`. Con datos del recorrido: `Evidencias/mostrar-linea-tiempo/recorrido/Becaria Maria 02 Mi beca seccion linea de tiempo 1440.png`.
- [x] 5.3 `app/(app)/becas/[id]/linea-tiempo/page.tsx` y `loading.tsx`: sesión (sin sesión → `/login`), línea de tiempo de S6 y resumen de S4 en paralelo, título y subtítulo, «Actualizado: …», lista, paginación de 50, «No hay eventos en esta página.» con enlace a la primera, y enlace «Volver a la beca». Verificación: `npm run build` y recorrido 6.1.
  - *Verificado el 20-dic-2026:* `npm run build` en verde. Parte del recorrido 6.1 que toca esta vista: vista completa como titular y como coordinador (`Evidencias/mostrar-linea-tiempo/recorrido/Becaria Ana 02 Linea de tiempo completa 1440.png`, `Coordinador 02 Linea de tiempo de Ana …`, `Becaria Maria 03 …`) con «Actualizado: …» y «Volver a la beca», y página fuera de rango con «No hay eventos en esta página.» e «Ir a la primera página» (`Becaria Ana 04 Pagina sin eventos 1440.png`).
- [x] 5.4 `app/(app)/becas/[id]/linea-tiempo/[eventoId]/page.tsx` y `loading.tsx`: detalle con `FilaDato` y `Estado` (design D5), sin acciones, enlace «Volver a la línea de tiempo» que conserva `?pagina=`. Verificación: `npm run build` y recorrido 6.1.
  - *Verificado el 20-dic-2026:* `npm run build` en verde. Detalle sin acciones, con «Volver a la línea de tiempo»: la suspensión de Ana con su motivo, vista por la titular y por el coordinador, que además ve «Registrado por» y «Estado anterior» (`Evidencias/mostrar-linea-tiempo/recorrido/Becaria Ana 03 Detalle de la suspension con motivo 1440.png`, `Coordinador 03 Detalle de la suspension de Ana 1440.png`), y un desembolso de María con «$ 250» (`Becaria Maria 04 Detalle de un desembolso 1440.png`).

## 6. Recorrido manual y cierre

- [x] 6.1 Con `deploy/docker-compose.yml` (S4, S5, S6 con MongoDB y RabbitMQ) y el frontend, sembrar una beca con otorgamiento, tres desembolsos, un reporte, una suspensión, una pausa rechazada y un paso a *Inactiva*, y recorrer:
  - como becario titular: sección, vista completa y detalle de la suspensión con su motivo;
  - como becario con dos becas: elegir en `/becas` y ver solo los eventos de la elegida;
  - como coordinador del programa: los mismos eventos, con justificación y quién registró;
  - como becario ajeno, coordinador de otro programa y Dirección, por dirección directa: el mensaje de S6 sin eventos;
  - con S6 sin MongoDB: «La información no está disponible en este momento. Intenta más tarde.» en la sección, y el resto de «Mi beca» visible.

  Verificación: capturas a 360 px y a 1440 px, y con letra de 24 px, adjuntas al PR.

  - *Verificado el 20 y 21-dic-2026* (a 360 y 1440 px y con letra de 24 px). En `Evidencias/mostrar-linea-tiempo/recorrido/`: la becaria titular (Ana) ve la sección, la vista completa y el detalle de la suspensión con su motivo (`Becaria Ana 01` a `03`); el coordinador del programa ve los mismos eventos, con justificación y quién registró (`Coordinador 01` a `04`); la becaria ajena recibe «La beca no existe o no tienes acceso a su línea de tiempo.» (`Becaria Ana 05`); y Dirección recibe «No tienes permiso para consultar la línea de tiempo de becas.» (`Direccion 01`). En `ronda2/`: María, con dos becas, elige en `/becas` y ve solo los eventos de la elegida (`Becaria Maria 10` a `13`); la coordinadora de Becas Salud abre por dirección directa una beca de Becas Ingeniería (`Coordinadora Salud 01`); la pausa rechazada aparece en la línea de tiempo (`Becaria Gabriela 20`); y el paso a *Inactiva* aparece en la línea de tiempo (`Becaria Maria 40` y `41`). Ese paso lo produjo la tarea real de cierre de ventanas de S4, después de adelantar por SQL el cierre de la ventana 2027-1 de Becas Salud. Con el contenedor de MongoDB detenido, la sección muestra «La información no está disponible en este momento. Intenta más tarde.» y el resto de «Mi beca» sigue visible (`Becaria Maria 30` y `31`). Al volver MongoDB, la sección se recupera (`Becaria Maria 32`). Diferencia con la tarea: los eventos no están todos en una sola beca, sino repartidos entre las becas de Ana, María y Gabriela.
- [x] 6.2 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test services/Ascenso.S6.ComunicacionesReporteria` y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar este cambio en el mismo PR, antes de fusionarlo, después de que la base esté archivada en `main`.
