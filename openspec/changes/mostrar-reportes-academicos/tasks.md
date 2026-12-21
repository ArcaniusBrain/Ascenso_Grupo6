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
- [ ] 4.2 `components/becas/secciones/ReporteAcademico.tsx` (design D3): carga los reportes y los periodos; el becario tiene el único primario «Entregar reporte académico» y el coordinador ve la tabla sin botón; estados cargando, vacío, `404` y éxito. Verificación: capturas de la pestaña como becario y como coordinador, comparadas con Figma 09 (`26:642`).
- [ ] 4.3 `app/(app)/seguimiento-academico/page.tsx` y `components/reportes-academicos/SeguimientoCoordinadorVista.tsx` (design D4):
  - fecha límite con el único primario «Registrar fecha límite»;
  - alertas de entrega tardía y de matrícula no reconocida, con filtros y «Ver beca»;
  - aviso si el coordinador no tiene programas.

  Verificación: capturas comparadas con Figma 07 y 08 (`16:268`, `26:507`) como referencia de la bandeja.
- [ ] 4.4 `app/(app)/mi-universidad/page.tsx` y `components/reportes-academicos/BecariosUniversidadVista.tsx` (design D5):
  - encabezado con el nombre de la universidad;
  - tabla de becarios con «Abrir» y «Asignar código» o «Corregir código»;
  - panel de código con «Guardar código», que vuelve a cargar la lista;
  - aviso de matrícula no reconocida;
  - aviso de nombres faltantes (H2).

  Verificación: capturas que muestran el `409` del código en uso con el código anterior intacto.
- [ ] 4.5 `app/(app)/mi-universidad/[becaId]/page.tsx`: `notFound()` si la beca no está en la lista del enlace; datos de la beca; tabla de reportes; único primario «Registrar reporte académico» con el panel de 4.1. Verificación: capturas del registro (origen «Universidad del Norte») y del acceso a una beca de otra universidad.
- [ ] 4.6 Revisión contra Figma («ASCENSO — Diseño mejorado»):
  - paleta azul → turquesa → verde, con ámbar solo en la entrega tardía y en las alertas;
  - una superficie por idea y un primario por vista;
  - confirmar que la página `16:2` no tiene una pantalla propia para estas vistas (design, Context). Si la tiene, ajustar a ella. **Hecho (20-dic-2026):** se diseñaron la 22 (`78:1584`) y la 23 (`78:1585`); el código se ajustó a ellas (design D11) y se comparó con su contexto de diseño. Faltan las capturas y el visto bueno.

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

- [ ] 6.1 Con `deploy/docker-compose.yml`, S2, S4, S5 y el frontend en marcha, recorrer:
  - como becario: entregar a tiempo, entregar incompleto y abrir una beca ajena;
  - como coordinador: registrar la fecha límite, ver la alerta tardía, ver la matrícula no reconocida filtrada por programa y abrir la pestaña en solo lectura;
  - como enlace: lista, asignar código, código en uso, registrar reporte, registro incompleto y beca de otra universidad.

  Verificación: capturas a 360 px y a 1440 px, y con letra de 24 px, sin desplazamiento horizontal.
- [x] 6.2 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test` de S5 y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo y después de `preparar-base-frontend-becas`.

## Estado al archivar (20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR, con tareas sin marcar. Las que quedan abiertas arriba siguen abiertas; ninguna se marcó sin su verificación.
- Las verificaciones que piden captura de la pantalla tienen evidencia con datos de prueba sembrados en S2, S4, S5 y S6, a 360 y 1440 px, en `Evidencias/mostrar-reportes-academicos/`. Esas pantallas se compararon con su marco de Figma.
- Los recorridos interactivos (abrir paneles, enviar formularios, confirmar con código) no se ejecutaron: quedan para la revisión del PR.
- La integración local de la base con los 9 bloques pasó `dotnet test Ascenso.sln` (1549 pruebas), el frontend (385 pruebas, lint, tipos y compilación) y `openspec validate --all --strict`.
