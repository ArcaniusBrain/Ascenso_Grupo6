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

- [x] 3.1 `components/programas/PoliticaConsecuenciasSeccion.tsx`: `SeccionPanel` «Política de consecuencias», con chips `Estado`, el terciario «Configurar política» y el `Modal` con tres casillas, `CampoArea` y el primario «Guardar política» (design §2 y §4). Verificación: `npm run build` y capturas del modal a 360 px y 1440 px.
  - Verificado el 20-dic-2026: `npm run build` en verde en esta rama (con `ASCENSO_SESSION_SECRET` de relleno, como en el CI); panel abierto (`Evidencias/mostrar-permanencia/Coordinadora Politica panel abierto 1440.png` y `… 360.png`); E2 «Marca al menos una consecuencia de la política del programa.» (`… Politica sin consecuencias E2 1440.png`); E1 guardada con las tres consecuencias y la descripción (`… Politica guardada E1 1440.png`). El formulario va en panel lateral por la decisión del 20-dic-2026.
- [x] 3.2 Conexión en la vista de Jesús, con el acuerdo de la tarea 5.1: `programas/[id]/page.tsx` carga la política en paralelo, y `ProgramaDetalleVista` recibe `seccionesAdicionales` y el ancla `condiciones-permanencia` (design §4). Verificación: captura antes y después de la vista como `FINANZAS` (igual) y como coordinador (con la sección).
  - Verificado el 20-dic-2026: Finanzas ve la ficha del programa sin «Política de consecuencias» (`Evidencias/mostrar-permanencia/Finanzas Programa sin Politica de consecuencias 1440.png` y `… 360.png`); la coordinadora la ve (`… Coordinadora Programa con Politica de consecuencias 1440.png`, `… Coordinadora Programa con Politica 360.png`).
- [x] 3.3 `app/(app)/permanencia/page.tsx` y `components/permanencia/BandejaPermanenciaVista.tsx`: franja «Permanencia», filtro de programa y las dos superficies con `TablaResponsive`. Sin botón primario. Verificación: capturas a 360 px (tarjetas) y 1440 px (tablas), y con la letra a 24 px.
  - Verificado el 20-dic-2026: `Evidencias/mostrar-permanencia/Coordinadora Bandeja Permanencia 1440.png`, `… tarjetas 360.png`, `… letra 24px 1440.png`, y tras evaluar y aplicar (`… Bandeja tras evaluar 1440.png` y `… 360.png`, `… Bandeja tras aplicar consecuencias 1440.png`). Sin botón primario.
- [ ] 3.4 `app/(app)/permanencia/reportes/[reporteId]/page.tsx` y `EvaluarReporteVista.tsx`: encabezado con el resumen de beca, datos del reporte con `FilaDato`, condiciones con radios «Cumple» y «No cumple», y el primario «Registrar evaluación». Si ya está evaluado, solo lectura. 404 → `notFound()`. Verificación: capturas en los estados sin evaluar, evaluado «No cumple» y programa sin condiciones.
  - Hecho el 20-dic-2026: sin evaluar (`Evidencias/mostrar-permanencia/Coordinadora Evaluar Carla sin evaluar 1440.png`), E5 sin marcar (`… Evaluar sin marcar E5 1440.png`), «No cumple» de Carla con «Queda pendiente aplicar la consecuencia.» (`… Evaluacion Carla No cumple E4 1440.png` y `… 360.png`), «Cumple» de Luis (`… Evaluacion Luis Cumple E3 1440.png`) y E8 con dos pestañas: la segunda recibe «El reporte académico ya fue evaluado.» y muestra la evaluación válida (`… Evaluacion Luis pestana 2 conflicto E8 1440.png`).
  - **Sigue abierta (segunda ronda, 20-dic-2026):** el estado «programa sin condiciones» de esta pantalla no se puede producir con las reglas del sistema. Se creó «Becas Salud» sin condiciones, pero S4 no genera ofertas en un programa así: «El programa no tiene condiciones de permanencia definidas.» (HU-15.1 FA-1; `Evidencias/mostrar-ofertas-compromiso-historial/ronda2/Coordinadora Salud 21a Programa sin condiciones no genera la oferta 1440.png` en el PR #37). Sin oferta no hay beca ni reporte que evaluar, y S2 no permite quitar las condiciones una vez definidas (`Programa.ConfigurarCondiciones` solo reemplaza). El texto «Este programa no tiene condiciones de permanencia definidas.» de esta vista solo aparecería si S5 no hubiera recibido `CondicionesPermanenciaConfiguradas.v1` del programa de una beca, lo que no ocurre en un flujo normal. Queda cubierto por la prueba del frontend; hay que decidir con el equipo si se da por verificado así.
- [x] 3.5 `app/(app)/permanencia/consecuencias/[becaId]/page.tsx` y `AplicarConsecuenciaVista.tsx`:
  - Radios de las consecuencias disponibles, `CampoArea` «Siguiente paso para el becario» y «Motivo», y `CampoFecha` con la casilla «Suspensión indefinida».
  - Primario «Aplicar consecuencia».
  - `ConfirmacionConCodigo` (`APLICAR_CONSECUENCIA_REVOCATORIA`, `resourceId` = `becaId`) solo para la revocación.
  - 403 sin datos.

  Verificación: capturas del formulario y del panel de código (Figma 10) a 360 px y 1440 px.
  - Verificado el 20-dic-2026:
    - formulario a 1440 y 360 (`Evidencias/mostrar-permanencia/Coordinadora Aplicar consecuencia Luis Activa formulario 1440.png`, `… Aplicar consecuencia Ana formulario 360.png`);
    - panel de código a 1440 y 360 (`… Confirmar revocacion panel de codigo 1440.png` y `… 360.png`);
    - sin siguiente paso, «Indica el siguiente paso para el becario.» (`… Consecuencia sin siguiente paso E3 1440.png`);
    - revocación sin motivo: S4 responde «Debes documentar el motivo de la revocación.» y no se pide el código (`… Revocacion sin motivo no pide codigo 360.png`).
- [x] 3.6 `components/becas/secciones/CondicionesPermanencia.tsx`: filas con chip por condición (Figma 09), las filas de consecuencia y siguiente paso, `Aviso` de revocación y «Evaluaciones anteriores». Solo lectura. Verificación: captura en «Mi beca» como becario en los estados cumple, suspensión y revocada.
  - Verificado el 20-dic-2026, a 1440, 360 y 24 px: cumple con María (`Evidencias/mostrar-permanencia/Becaria Maria Condiciones cumple E5 …`), suspensión con Ana (`… Becaria Ana Condiciones con suspension …`) y revocada con Luis, con «Tu beca no puede reactivarse. Para continuar, debes postular de nuevo.» y «Evaluaciones anteriores» (`… Becario Luis Condiciones con revocacion E9 …`).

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

- [x] 6.1 Con `deploy/docker-compose.yml`, S1, S2, S4, S5 y el frontend en marcha, recorrer:
  1. Como coordinador: política (E1, E2 y E9) → bandeja (E6 y E11) → evaluar (E3, E4, E5 y E8 con dos pestañas) → aplicar un llamado de atención (E1), una suspensión (E2) y una revocación con un código incorrecto y después correcto (E7 y E11).
  2. Como coordinadora de otro programa: E7 y E10.
  3. Como becario: «Mi beca» en los estados cumple, suspensión y revocada (E4, E5 y E9). Como otro becario: E6.

  Capturas a **360 px** y **1440 px** de ancho y con la **letra del navegador a 24 px**. Verificación: las capturas se adjuntan al PR.
  - Hecho el 20-dic-2026, todas las capturas sin desplazamiento horizontal (carpeta `Evidencias/mostrar-permanencia/`):
    1. Coordinadora:
       - política E1 y E2; bandeja E11 (vía «API de la universidad» en la fila de Pedro);
       - evaluar E3, E4, E5 y E8 (dos pestañas);
       - llamado de atención a Gabriela (E1): `Coordinadora Llamado de atencion aplicado a Gabriela E1 …`;
       - suspensión de Ana (E2): `Coordinadora Suspension aplicada a Ana E2 1440.png`;
       - revocación de Luis desde *Activa*: primero con código incorrecto, «El código no es válido. Solicita uno nuevo.», y después con el correcto (E7 y E11): `Coordinadora Revocacion codigo incorrecto E7 1440.png`, `… Revocacion aplicada a Luis desde Activa E11 1440.png`;
       - código incorrecto y «Cancelar» con Ana, que sigue *Activa* (`… Revocacion codigo incorrecto E12 360.png`, `… Tras cancelar la revocacion Ana sigue Activa 360.png`).
    2. Becarios: E4, E5 y E9 (ver 3.6); otro becario, Luis, abre la beca de María y recibe 404 (E6, `Otro becario Luis abre la beca de Maria E6 …`).
  - Segunda ronda, 20-dic-2026, con «Becas Salud» (creado por la API de S2 sin condiciones) y su coordinadora Sofía (creada por la API de S1 con ese programa asignado), en `Evidencias/mostrar-permanencia/ronda2/`, a 1440 y 360 px y con letra de 24 px:
    - política E9: en la ficha de «Becas Salud», «Política de consecuencias» muestra «Este programa no tiene condiciones de permanencia definidas.» con «Ir a las condiciones de permanencia» y sin «Guardar política» (`Coordinadora Salud 04 Politica de programa sin condiciones E9 …`). Las condiciones se definieron después para poder generar ofertas (ver 3.4);
    - bandeja E6: «No hay reportes académicos pendientes de evaluar.» y «No hay consecuencias pendientes de aplicar.» (`Coordinadora Salud 01 Bandeja vacia E6 …`);
    - coordinadora de otro programa, E7: en la ficha de «Becas Ingeniería» no aparece la sección «Política de consecuencias» y S2 responde 403 «No tienes permiso para gestionar este programa.» a la consulta y al cambio de la política (`Coordinadora Salud 05 Programa Becas Ingenieria sin politica E7 …`);
    - coordinadora de otro programa, E10: `/permanencia?programa=<Becas Ingeniería>` no muestra reportes de ese programa (la vista ignora un programa no asignado), S5 responde 403 «Solo el coordinador del programa puede gestionar sus reportes académicos.» a la lista de ese programa, S4 responde 403 a sus consecuencias, y el reporte pendiente de Pedro abierto por dirección directa da la página 404 (`Coordinadora Salud 02 Bandeja pidiendo Becas Ingenieria E10 …`, `Coordinadora Salud 03 Reporte de Becas Ingenieria E10 …`).
- [x] 6.2 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test` y `npm run build` en `frontend/`, `dotnet test` de S5, y `openspec validate mostrar-permanencia --strict` y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar este cambio en el mismo PR, antes de fusionarlo, después de archivar `preparar-base-frontend-becas`.

## Estado al archivar (actualizado el 20-dic-2026, segunda ronda)

- Archivado a pedido de Sebas, en el mismo PR. Los recorridos interactivos se hicieron el 20-dic-2026 contra el stack local; las capturas están en `Evidencias/mostrar-permanencia/` y las de la segunda ronda en `Evidencias/mostrar-permanencia/ronda2/`.
- Queda abierta solo la 3.4: el estado «programa sin condiciones» de «Evaluar reporte» no se puede producir, porque S4 no genera ofertas en un programa sin condiciones (HU-15.1 FA-1) y S2 no deja quitarlas. Hay que decidir con el equipo si se da por cubierto con la prueba automática.
