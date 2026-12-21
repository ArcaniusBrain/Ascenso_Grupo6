# Tasks — `mostrar-permanencia` (RF-25 · HU-25.1 y HU-25.2 · frontend)

> **Requisito previo:** `preparar-base-frontend-becas` implementado. Aporta los tokens `rem`, la sesión con `X-Actor-Programas`, `GET /api/v1/becas/{becaId}`, `/becas/[id]` con `lib/becas/secciones.ts`, `TablaResponsive`, `ConfirmacionConCodigo`, `CampoArea` y `CampoFecha`. Esta rama sale de `feat/preparar-base-frontend-becas` (`cacef34`) y se rebasa sobre `main` cuando ese PR se fusione.
>
> En todo el frontend se usan unidades `rem` (tokens `text-h1`, `text-cuerpo`, `p-4`, `rounded-md`, `max-w-contenido`…). La prueba `unidades.test.ts` de la base debe seguir en verde.

## 1. Contratos y navegación

- [x] 1.1 Crear `frontend/src/lib/contratos/s2-permanencia.ts`, `s4-permanencia.ts` y `s5-permanencia.ts` con los DTO del inventario (design §1, rutas 1, 2 y 4 a 11). Se copian de los records de `services/` y de `contracts/openapi.yaml`, incluido `resultados` en la evaluación del becario (design §7). Verificación: `npm run typecheck` en verde.
- [x] 1.2 Agregar la entrada `permanencia` («Permanencia», `/permanencia`, `rolesPermitidos: ["COORDINADOR"]`, `rf: "RF-25"`) en `lib/navegacion.ts`. Verificación: una prueba de navegación comprueba que un `COORDINADOR` ve la entrada y que un `BECARIO` y `FINANZAS` no la ven. Los casos de `router.test.ts` comprueban que `/api/v1/seguimiento/evaluaciones-cumplimiento/pendientes`, `/api/v1/reportes-academicos/{id}/evaluacion-cumplimiento` y `/api/v1/becas/consecuencias/pendientes` resuelven a S5, S5 y S4.
- [x] 1.3 Agregar la sección `permanencia` («Condiciones de permanencia», `roles: ["BECARIO"]`) en `lib/becas/secciones.ts`. Verificación: la prueba de secciones por rol de la base incluye que solo el becario la recibe.

## 2. Lógica en `lib/permanencia/` con pruebas Vitest

Cada prueba nombra su escenario.

- [x] 2.1 `etiquetas.ts`: códigos de consecuencia a texto en orden de gravedad (`R41`), vía de entrega, resultado y estado de beca. Verificación: `etiquetas.test.ts`.
- [x] 2.2 `politica.ts`: modelo de la sección (sin condiciones, sin política o con política), cuerpo del `PUT`, interpretación del 403 (no pintar) y del 422 (`detail` tal cual). Verificación: `politica.test.ts` con `HU-25.1` E1 (dos consecuencias y descripción), E2 («Marca al menos una consecuencia de la política del programa.»), E7 (403 no pinta) y E9 (mensaje literal y ancla `#condiciones-permanencia`).
- [x] 2.3 `bandeja.ts`: filas de «Reportes por evaluar» y «Consecuencias por aplicar» para `TablaResponsive`, nombres de programa desde S2, filtro limitado a `sesion.programas` y mensajes de lista vacía. Verificación: `bandeja.test.ts` con `HU-25.1` E6 (literal de S5), E11 (vía «API de la universidad» en la lista), E10 (403 → acceso denegado sin filas) y `HU-25.2` pasos 1 y 2.
- [x] 2.4 `evaluacion.ts`: marcas sin valor inicial; el cuerpo envía `cumple: null` para las no marcadas, para que S5 responda el literal. También el resultado tras registrar, el 409 (recargar) y el 422 `CONDICIONES_DESACTUALIZADAS`. Verificación: `evaluacion.test.ts` con `HU-25.1` E3 («Cumple», sin consecuencia pendiente), E4 («No cumple» y «Queda pendiente aplicar la consecuencia.»), E5 («Indica si se cumple cada condición de permanencia.») y E8 (409 → recargar y mostrar la evaluación válida).
- [x] 2.5 `consecuencia.ts`:
  - Opciones disponibles en orden de gravedad.
  - Validación local (siguiente paso; fecha o indefinida en la suspensión).
  - `operationId` estable por intento.
  - Flujo de revocación: validar → código → aplicar, y los errores de código.

  Verificación: `consecuencia.test.ts` con `HU-25.2` E1, E2, E3 («Indica el siguiente paso para el becario.»), E8 (sin «Revocación» si no viene en las disponibles), E10 (409 o 422 → `detail` y recargar), E11 (revocación directa desde *Activa* sin pasar por la suspensión), E7 y E12 («El código no es válido. Solicita uno nuevo.» sin cambiar el estado mostrado) y `HU-22.1` FA-2 (sin motivo, no se pide el código).
- [x] 2.6 `becario.ts`: modelo de la sección del becario (última evaluación con sus filas, consecuencia, siguiente paso, aviso de revocación, «Pendiente de definir por el coordinador» y anteriores). Verificación: `becario.test.ts` con `HU-25.2` E4 (filas y textos de Lucía), E5 (todas «Cumple» y el `mensaje`), E6 (404 → la sección no muestra datos ajenos) y E9 (aviso de que no se reactiva).

## 3. Componentes y páginas

- [ ] 3.1 `components/programas/PoliticaConsecuenciasSeccion.tsx`: `SeccionPanel` «Política de consecuencias», con chips `Estado`, el terciario «Configurar política» y el `Modal` con tres casillas, `CampoArea` y el primario «Guardar política» (design §2 y §4). Verificación: `npm run build` y capturas del modal a 360 px y 1440 px.
- [ ] 3.2 Conexión en la vista de Jesús, con el acuerdo de la tarea 5.1: `programas/[id]/page.tsx` carga la política en paralelo, y `ProgramaDetalleVista` recibe `seccionesAdicionales` y el ancla `condiciones-permanencia` (design §4). Verificación: captura antes y después de la vista como `FINANZAS` (igual) y como coordinador (con la sección).
- [ ] 3.3 `app/(app)/permanencia/page.tsx` y `components/permanencia/BandejaPermanenciaVista.tsx`: franja «Permanencia», filtro de programa y las dos superficies con `TablaResponsive`. Sin botón primario. Verificación: capturas a 360 px (tarjetas) y 1440 px (tablas), y con la letra a 24 px.
- [ ] 3.4 `app/(app)/permanencia/reportes/[reporteId]/page.tsx` y `EvaluarReporteVista.tsx`: encabezado con el resumen de beca, datos del reporte con `FilaDato`, condiciones con radios «Cumple» y «No cumple», y el primario «Registrar evaluación». Si ya está evaluado, solo lectura. 404 → `notFound()`. Verificación: capturas en los estados sin evaluar, evaluado «No cumple» y programa sin condiciones.
- [ ] 3.5 `app/(app)/permanencia/consecuencias/[becaId]/page.tsx` y `AplicarConsecuenciaVista.tsx`:
  - Radios de las consecuencias disponibles, `CampoArea` «Siguiente paso para el becario» y «Motivo», y `CampoFecha` con la casilla «Suspensión indefinida».
  - Primario «Aplicar consecuencia».
  - `ConfirmacionConCodigo` (`APLICAR_CONSECUENCIA_REVOCATORIA`, `resourceId` = `becaId`) solo para la revocación.
  - 403 sin datos.

  Verificación: capturas del formulario y del panel de código (Figma 10) a 360 px y 1440 px.
- [ ] 3.6 `components/becas/secciones/CondicionesPermanencia.tsx`: filas con chip por condición (Figma 09), las filas de consecuencia y siguiente paso, `Aviso` de revocación y «Evaluaciones anteriores». Solo lectura. Verificación: captura en «Mi beca» como becario en los estados cumple, suspensión y revocada.

## 4. Backend mínimo (S5, Sebas): resultado de cada condición para el becario

Grupos por capa, de Application a Api, cada uno con sus pruebas.

- [x] 4.1 **Application:** agregar `Resultados: IReadOnlyList<ResultadoCondicionDto>` a `EvaluacionPermanenciaBecarioDto` y mapearlo en `ListarMisEvaluacionesPermanenciaHandler` (design §7). Sin cambios de dominio ni migración. Verificación: `MisEvaluacionesPermanenciaHandlerTests` agrega `HU25_2_E5_BecarioQueCumple_VeCadaCondicionCumplida` y `HU25_2_E4_CondicionIncumplida_VeResultadoPorCondicion`, y comprueba que la justificación no aparece.
- [x] 4.2 **Api:** prueba de integración en `EvaluacionCumplimientoApiTests` que comprueba que `GET /api/v1/seguimiento/mis-evaluaciones-permanencia` devuelve `resultados`, y que sigue respondiendo 404 a un becario ajeno (`HU-25.2` E6). Verificación: `dotnet test` de S5 en verde.
- [x] 4.3 **Contrato:** agregar `resultados` (arreglo de `{condicion, cumple}`) a `EvaluacionPermanenciaBecario` en `contracts/openapi.yaml`. Verificación: el lint de Redocly no agrega errores a los que ya hay en `main`.

## 5. Acuerdos (`INTEGRACION_EQUIPO.md`)

- [x] 5.1 En `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md`, agregar a «Acuerdos pendientes» las filas para **Jesús**:
  - (a) prop `seccionesAdicionales` en `ProgramaDetalleVista`, genérica para otros bloques;
  - (b) `id="condiciones-permanencia"` en su panel;
  - (c) carga de la política en `programas/[id]/page.tsx`;
  - (d) `rutaConfiguracionPrograma` es una ruta de API: la interfaz usa el ancla.

  Verificación: revisión del diff.
- [x] 5.2 En `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md`, anotar el campo aditivo `resultados` (S5) y que la sección del becario lo consume. En `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`, anotar para **Leonel** que las acciones de `RF-25` viven en `/permanencia` y que `ConfirmacionConCodigo` se usa con `APLICAR_CONSECUENCIA_REVOCATORIA`. Verificación: revisión del diff.

## 6. Recorrido manual y verificación

- [ ] 6.1 Con `deploy/docker-compose.yml`, S1, S2, S4, S5 y el frontend en marcha, recorrer:
  1. Como coordinador: política (E1, E2 y E9) → bandeja (E6 y E11) → evaluar (E3, E4, E5 y E8 con dos pestañas) → aplicar un llamado de atención (E1), una suspensión (E2) y una revocación con un código incorrecto y después correcto (E7 y E11).
  2. Como coordinadora de otro programa: E7 y E10.
  3. Como becario: «Mi beca» en los estados cumple, suspensión y revocada (E4, E5 y E9). Como otro becario: E6.

  Capturas a **360 px** y **1440 px** de ancho y con la **letra del navegador a 24 px**. Verificación: las capturas se adjuntan al PR.
- [x] 6.2 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test` y `npm run build` en `frontend/`, `dotnet test` de S5, y `openspec validate mostrar-permanencia --strict` y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar este cambio en el mismo PR, antes de fusionarlo, después de archivar `preparar-base-frontend-becas`.

## Estado al archivar (20-dic-2026)

- Archivado a pedido de Sebas, en el mismo PR, con tareas sin marcar. Las que quedan abiertas arriba siguen abiertas; ninguna se marcó sin su verificación.
- Las verificaciones que piden captura de la pantalla tienen evidencia con datos de prueba sembrados en S2, S4, S5 y S6, a 360 y 1440 px, en `Evidencias/mostrar-permanencia/`. Esas pantallas se compararon con su marco de Figma.
- Los recorridos interactivos (abrir paneles, enviar formularios, confirmar con código) no se ejecutaron: quedan para la revisión del PR.
- La integración local de la base con los 9 bloques pasó `dotnet test Ascenso.sln` (1549 pruebas), el frontend (385 pruebas, lint, tipos y compilación) y `openspec validate --all --strict`.
