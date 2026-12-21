# Tasks — `mostrar-reportes-academicos` (RF-24 · HU-24.1, HU-24.2, HU-24.3 · frontend)

> **Requisito previo: `preparar-base-frontend-becas`.** Hace falta implementado: tokens `rem`, `TablaResponsive`, `CampoFecha`, `/becas/[id]` con `lib/becas/secciones.ts`, y la sesión con `X-Actor-Universidad-Id` y `X-Actor-Programas`. La rama `feat/mostrar-reportes-academicos` sale de `feat/preparar-base-frontend-becas` y se rebasa sobre `main` cuando esa se fusione.

## 1. Backend mínimo en S5: programa en la alerta de matrícula no reconocida (design D9, hueco H1)

- [x] 1.1 **Application.** `AlertaMatriculaNoReconocidaDto` agrega `ProgramaId` y `ListarAlertasMatriculaQuery` agrega `ProgramaId?`:
  - con el coordinador, `ExigirCoordinadorDePrograma` si se indica y filtra a ese programa;
  - con el enlace, filtra dentro de su universidad;
  - sin filtro, se comporta como hoy.

  Verificación: pruebas unitarias en `ReportesAcademicosHandlersTests` o `LotesReportesHandlersTests`, nombradas por escenario:
  - «El coordinador filtra por programa»;
  - «Un coordinador filtra por un programa que no coordina», que espera `PROGRAMA_NO_ASIGNADO`;
  - «El enlace ve solo las de su universidad».
- [x] 1.2 **Infrastructure.** `IConsultaReportesSeguimiento.ListarMatriculaNoReconocidaAsync` acepta el programa y lo aplica en la consulta de datos (Anexo A `HU-24.2`). Verificación: prueba de persistencia en `PersistenciaSeguimientoTests` con dos programas y dos universidades.
- [x] 1.3 **Api y contrato.**
  - `SeguimientoController.ListarAlertasMatricula` recibe `[FromQuery] Guid? programaId`.
  - `contracts/openapi.yaml`: `programaId` requerido en `AlertaMatriculaNoReconocida` y parámetro opcional `programaId`.

  Verificación:
  - prueba de integración en `LotesReportesApiTests`: `200` con el campo, `403` con un programa ajeno y el enlace sin cambios;
  - el lint de Redocly no suma errores a los de `main`;
  - `dotnet test` de S5 en verde.

## 2. Contratos y navegación (frontend)

- [x] 2.1 `frontend/src/lib/contratos/s5-reportes-academicos.ts` con los tipos copiados de `contracts/openapi.yaml` y verificados contra los DTO de S5 (design D1): `ReporteAcademicoDto`, `RegistrarReporteAcademicoRequest`, `ReporteRegistradoDto`, `PlazoReporteDto`, `RegistrarPlazoReporteRequest`, `AlertaEntregaTardiaDto`, `AlertaMatriculaNoReconocidaDto` (con `programaId`), `BecaSeguimientoDto` y `CodigoEstudianteDto`. Verificación: `npm run typecheck` en verde.
- [x] 2.2 En `lib/navegacion.ts`, las entradas `seguimiento-academico` (`COORDINADOR`) y `mi-universidad` (`ENLACE_UNIVERSIDAD`) (design D8). En `lib/becas/secciones.ts`, la entrada `reporte-academico` para `BECARIO` y `COORDINADOR` (D3). Verificación:
  - prueba de navegación: un `BECARIO` no ve ninguna de las dos entradas y un `ENLACE_UNIVERSIDAD` solo ve «Mi universidad» y las de `"*"`;
  - prueba de secciones: `DIRECCION` y `FINANZAS` no ven la pestaña;
  - un caso nuevo en `router.test.ts` comprueba que `/api/v1/seguimiento/universidad/becarios` y `/api/v1/reportes-academicos` resuelven a S5.

## 3. Lógica en `lib/reportes-academicos/` con pruebas (design D6 y D7)

- [x] 3.1 `formulario.ts`: lee el promedio con coma o punto y las materias como enteros, y arma el cuerpo con `null` en lo ausente. Si falta algo, devuelve «Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.» y no envía. Verificación: pruebas «HU-24.1 Escenario 2» (sin estado de matrícula), «HU-24.2 Escenario 6» (sin materias reprobadas) y «HU-24.1 Escenario 1» (`16,5` se envía como `16.5`).
- [x] 3.2 Fechas con los formateadores de la base (`formatearFechaHora` y `formatearFechaCorta` de `lib/formato.ts`; antes `fechas.ts`): fecha con hora en UTC-4 (`America/Caracas`) y `DateOnly` sin corrimiento, con el sufijo «, 23:59 (UTC-4)» en la fecha límite (`plazos.ts`). Verificación:
  - `2027-02-21T04:05:00Z` se lee «21 feb 2027, 00:05» (Escenario 8);
  - `2027-02-20` se lee «20 feb 2027» aunque el proceso corra con `TZ=America/Los_Angeles`.
- [x] 3.3 `presentacion.ts`: filas de reportes (origen tal cual; «Entrega tardía» o «A tiempo»; sin acciones de fila), de alertas (mensaje tal cual y programa) y de becarios (nombre nulo como «becario sin nombre registrado»; «Sin código»; nombre de programa o identificador corto si S2 no respondió). Verificación:
  - pruebas «HU-24.2 Escenario 5» (las filas no exponen acciones de editar ni eliminar);
  - «HU-24.3 Escenario 1» (origen «Universidad del Norte (integración)»);
  - «HU-24.1 Escenario 3» (mensaje literal de la alerta).
- [x] 3.4 `plazos.ts` y `respuestas.ts`:
  - fecha límite: `200` muestra la fecha, `404` muestra el formulario, `409` muestra el `detail` y vuelve a consultar;
  - errores: `401` redirige, `403` y `404` sin datos, `409` y `422` con el `detail`.

  Verificación: pruebas «HU-24.1 Escenario 7», «HU-24.1 Escenario 4» (`404` sin reportes), «HU-24.2 Escenario 3» (beca ajena) y «enlace sin universidad» (`403` con el `detail` tal cual).

## 4. Componentes y páginas

- [x] 4.1 `components/reportes-academicos/TablaReportesAcademicos.tsx` (sobre `TablaResponsive`) y `PanelReporteAcademico.tsx`:
  - panel lateral en `md` y pantalla completa por debajo;
  - periodo, promedio, materias y estado de matrícula con `datalist` de `ADR-29`;
  - Cancelar y «Enviar reporte».

  Verificación: `npm run build` en verde y la prueba de unidades sin `[Npx]`.
- [x] 4.2 `components/becas/secciones/ReporteAcademico.tsx` (design D3): carga los reportes y los periodos; el becario tiene el único primario «Entregar reporte académico» y el coordinador ve la tabla sin botón; estados cargando, vacío, `404` y éxito. Verificación: capturas de la pestaña como becario y como coordinador, comparadas con Figma 09 (`26:642`).
  - Verificado el 20-dic-2026: becaria Ana sin reportes, entrega y tabla con «A tiempo» (`Evidencias/mostrar-reportes-academicos/Becaria Ana Reporte academico sin reportes 1440.png`, `… Becaria Ana Reporte entregado a tiempo 1440.png` y `… 360.png`); María en solo lectura de su reporte 2026-2 (`… Becaria Maria Reporte academico entregado 2026-2 1440.png` y `… 360.png`); coordinadora sin botón (`… Coordinadora Pestana Reporte academico de Luis solo lectura 1440.png` y `… 360.png`). Comparadas con la 09: misma franja de «Mi beca», pestañas y superficie única con regla. «Entregar reporte académico» es secundario por la decisión de Sebas del 20-dic-2026 anotada en design.md.
- [x] 4.3 `app/(app)/seguimiento-academico/page.tsx` y `components/reportes-academicos/SeguimientoCoordinadorVista.tsx` (design D4):
  - fecha límite con el único primario «Registrar fecha límite»;
  - alertas de entrega tardía y de matrícula no reconocida, con filtros y «Ver beca»;
  - aviso si el coordinador no tiene programas.

  Verificación: capturas comparadas con Figma 07 y 08 (`16:268`, `26:507`) como referencia de la bandeja.
  - Verificado el 20-dic-2026: sin filtros, filtrada por «Becas Ingeniería» y 2026-2, y 2026-1 sin resultados (`Evidencias/mostrar-reportes-academicos/Coordinadora Seguimiento sin filtros 1440.png`, `… Alertas filtradas Becas Ingenieria 2026-2 1440.png`, `… Alertas filtradas 2026-1 sin resultados 1440.png`); fecha límite registrada (2026-2) y formulario con el único primario (2026-1, `… Fecha limite 2026-1 sin registrar formulario 1440.png`); «Ver beca» abre la ficha (`… Ver beca desde la alerta 1440.png`); 360 y letra de 24 px (`… Seguimiento 360.png`, `… Seguimiento letra 24px 1440.png`). Comparadas con la 07 y la 08 (tabla con reglas, acción secundaria por fila, columna lateral) y con su pantalla propia, la 22.
- [x] 4.4 `app/(app)/mi-universidad/page.tsx` y `components/reportes-academicos/BecariosUniversidadVista.tsx` (design D5):
  - encabezado con el nombre de la universidad;
  - tabla de becarios con «Abrir» y «Asignar código» o «Corregir código»;
  - panel de código con «Guardar código», que vuelve a cargar la lista;
  - aviso de matrícula no reconocida;
  - aviso de nombres faltantes (H2).

  Verificación: capturas que muestran el `409` del código en uso con el código anterior intacto.
  - Verificado el 20-dic-2026: «Asignar código» a Ana con `UCAB-2024-03315` y la lista recargada (`Evidencias/mostrar-reportes-academicos/Enlace Asignar codigo Ana panel 1440.png`, `… Enlace Codigo de Ana asignado 1440.png`); el código de José en la beca de Ana devuelve «Ese código de estudiante ya está asignado a otro becario de la universidad.» (`… Enlace Codigo en uso 409 1440.png`) y Ana conserva `UCAB-2024-03315` (`… Enlace Codigo anterior intacto tras 409 1440.png`). Lista a 360 y 24 px y panel a 360 (`… Enlace Mi universidad lista …`, `… Enlace Panel de codigo 360.png`).
- [x] 4.5 `app/(app)/mi-universidad/[becaId]/page.tsx`: `notFound()` si la beca no está en la lista del enlace; datos de la beca; tabla de reportes; único primario «Registrar reporte académico» con el panel de 4.1. Verificación: capturas del registro (origen «Universidad del Norte») y del acceso a una beca de otra universidad.
  - Hecho el 20-dic-2026: registro incompleto con «Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.» y registro de un reporte de Luis (2026-2) con origen «Universidad Católica Andrés Bello» (`Evidencias/mostrar-reportes-academicos/Enlace Registro incompleto 1440.png`, `… Enlace Reporte de Luis registrado 1440.png`, `… 360.png` y `… letra 24px 1440.png`).
  - Beca de otra universidad, segunda ronda del 20-dic-2026: se creó por la API de S2 la «Universidad del Norte» (con su convenio y la carrera Medicina) y María obtuvo una beca *Activa* allí, en «Becas Salud» (`f095ab24-1382-4931-a175-21b17593e619`). El enlace de la UCAB no la ve en su lista y, al abrirla por dirección directa, recibe la página 404 (`Evidencias/mostrar-reportes-academicos/ronda2/Enlace 40 Mi universidad sin la beca de la Universidad del Norte …`, `Enlace 41 Beca de Maria en la Universidad del Norte 404 1440.png`, `… 360.png` y `… 1440-letra24.png`). Registrarle un reporte por la API responde «No se encontró la beca indicada.» (404). El registro con origen «Universidad del Norte» lo hizo un enlace nuevo de esa universidad (Rosa Enlace Norte, creada por la API de S1): reporte de María de 2026-2, «Reporte académico registrado.» y la fila con origen «Universidad del Norte» y «A tiempo» (`… ronda2/Enlace Norte 45 …` a `Enlace Norte 49 Reporte de Maria con origen Universidad del Norte 1440.png`, `… 360.png` y `… 1440-letra24.png`).
- [x] 4.6 Revisión contra Figma («ASCENSO — Diseño mejorado»):
  - paleta azul → turquesa → verde, con ámbar solo en la entrega tardía y en las alertas;
  - una superficie por idea y un primario por vista;
  - confirmar que la página `16:2` no tiene una pantalla propia para estas vistas (design, Context). Si la tiene, ajustar a ella. **Hecho (20-dic-2026):** se diseñaron la 22 (`78:1584`) y la 23 (`78:1585`); el código se ajustó a ellas (design D11) y se comparó con su contexto de diseño. Faltan las capturas y el visto bueno.
  - Comparación hecha el 20-dic-2026 de las capturas con datos contra la 22 (`78:1584`) y la 23 (`78:1585`): misma estructura (franja, aviso ámbar de matrícula no reconocida, tabla con «Abrir» y «Asignar código» o «Corregir código», filtros, columna «Fecha límite de reportes» con aviso informativo y el primario «Registrar fecha límite»), paleta azul → turquesa, ámbar solo en avisos y entrega tardía, un primario por vista. Diferencias: la barra del enlace no muestra «Periodo 2026-2» como la 23, y la barra de la coordinadora usa el ítem «Más» (decisión del 20-dic-2026). El visto bueno de Sebas va en el PR.

  Verificación: capturas adjuntas al PR y visto bueno del usuario.

## 5. `INTEGRACION_EQUIPO.md`

- [x] 5.1 En `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md`, una sección `mostrar-reportes-academicos` con:
  - el campo y el filtro nuevos de la alerta de matrícula;
  - que el acuerdo de Daniel sobre `PostulanteId == UsuarioId` ya se cumple en S3 (`ADR-30`);
  - el hueco H2 (nombres) en la fila de Daniel;
  - el conflicto de `HU-24.2` E2, que sigue abierto con Jesús;
  - el aviso al bloque de RF-25 de que importe `lib/contratos/s5-reportes-academicos.ts`;
  - la fila «Frontend pendiente» de `HU-24.3`, marcada como resuelta.

  Verificación: revisión del diff.

## 6. Recorrido manual y verificación

- [x] 6.1 Con `deploy/docker-compose.yml`, S2, S4, S5 y el frontend en marcha, recorrer:
  - como becario: entregar a tiempo, entregar incompleto y abrir una beca ajena;
  - como coordinador: registrar la fecha límite, ver la alerta tardía, ver la matrícula no reconocida filtrada por programa y abrir la pestaña en solo lectura;
  - como enlace: lista, asignar código, código en uso, registrar reporte, registro incompleto y beca de otra universidad.

  Verificación: capturas a 360 px y a 1440 px, y con letra de 24 px, sin desplazamiento horizontal.
  - Hecho el 20-dic-2026, todas las capturas sin desplazamiento horizontal (carpeta `Evidencias/mostrar-reportes-academicos/`):
    - becaria: Ana entrega incompleto («Completa promedio, …») y a tiempo (2026-1, «A tiempo») y abre la beca de María (404);
    - coordinadora: alerta tardía, matrícula no reconocida filtrada por programa y periodo, y la pestaña en solo lectura;
    - enlace: lista, asignar código, código en uso, registro incompleto y registro del reporte de Luis.
  - Segunda ronda, 20-dic-2026: la coordinadora registró la fecha límite de 2026-1 de «Becas Ingeniería» (31-jul-2026); S5 respondió 201 y la sección muestra «31 jul 2026, 23:59 (UTC-4)» (`Evidencias/mostrar-reportes-academicos/ronda2/Coordinadora 42 …` a `Coordinadora 44 Fecha limite 2026-1 registrada 1440.png` y `… 360.png`); la beca de otra universidad, en 4.5.
- [x] 6.2 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test` de S5 y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo y después de `preparar-base-frontend-becas`.


## Estado al archivar (actualizado el 20-dic-2026, segunda ronda)

- Archivado a pedido de Sebas, en el mismo PR. Los recorridos interactivos se hicieron el 20-dic-2026 contra el stack local; las capturas están en `Evidencias/mostrar-reportes-academicos/` y las de la segunda ronda en `Evidencias/mostrar-reportes-academicos/ronda2/`.
- Todas las tareas quedaron verificadas.
