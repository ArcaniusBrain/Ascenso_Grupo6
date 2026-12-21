# Design

## Context

Ver `proposal.md`. Hechos que condicionan el diseño:

- **Frontend:** Next.js App Router con Tailwind 4 y BFF (`ADR-28`). Las páginas de servidor usan `llamarBackendDesdeBff` y los componentes de cliente usan `lib/bff/client.ts` contra `api/bff/[...path]`. Las pruebas son Vitest en `node`, sin `jsdom`: la lógica vive en `lib/` y se prueba ahí (molde: `mostrar-reporte-institucional`, D7).
- **Figma «ASCENSO — Diseño mejorado»** (archivo `O6cSuVpUirhAEekNpwsH72`):
  - **09 · Becario — Mi beca** (nodo `26:642`): franja verde con el estado y la escalera de desembolsos, aviso de renovación con la única acción primaria, condiciones de permanencia y línea de tiempo. Pestañas: Mi beca, Desembolsos, Reporte académico, Renovación, Datos de pago y Consultas.
  - **10 · Finanzas — Confirmar desembolso con código** (nodo `29:629`): tabla de desembolsos y panel lateral con resumen, seis casillas de código, «Reenviar código», Cancelar y Confirmar, y la nota del registro de decisiones.
  - **Tokens:** espaciado de 4, 8, 12, 16, 20, 24, 32, 40, 48 y 64; radios de 6, 10 y 999. Tipografía: Portada 64/64, Display 44/48, H1 30/36, H2 20/26, H3 16/22, Cuerpo 14/22, Fuerte 14/22, Etiqueta 13/18, Pequeño 12/18 y Botón 14/20.
- **Backend:**
  - S4 identifica al becario por cédula (`X-Actor-Cedula`). S5 identifica al enlace por universidad (`X-Actor-Universidad-Id`). Todos los servicios autorizan al coordinador con `X-Actor-Programas`.
  - El BFF hoy solo envía usuario, rol y programas, y los programas nunca llegan porque S1 no los devuelve.

## Goals / Non-Goals

**Goals:**
- Que los 9 bloques construyan sus pantallas sobre una base común, sin chocar entre ramas.
- Que todo sea relativo (`rem` y `em`) y usable desde 20 rem de ancho.

**Non-Goals:**
- Las pantallas de cada RF: van en sus bloques.
- Verificar la firma del token en el gateway (acuerdo 17 de S5).

## Decisions

1. **Escala en `rem` como tokens de Tailwind 4.** En `@theme` de `globals.css` se definen:
   - espaciado `--spacing: 0.25rem` (la escala por defecto de Tailwind, que ya es relativa);
   - tipografía `--text-portada`, `--text-display`, `--text-h1`, `--text-h2`, `--text-h3`, `--text-cuerpo`, `--text-etiqueta`, `--text-pequeno` y `--text-boton`, cada una con su `--line-height`, en `rem`;
   - radios `--radius-sm`, `--radius-md` y `--radius-full` en `rem`;
   - anchos de contenedor `--container-contenido: 82rem` (1312 px) y `--container-pagina: 90rem` (1440 px).

   Así se escribe `text-h1`, `p-4`, `rounded-md` o `max-w-contenido` en lugar de valores arbitrarios.
   - *Alternativa descartada:* `font-size: 62.5%` en `html`. Rompe el tamaño de letra que elige la persona.
2. **Conversión 1:1 de lo existente.** Un script convierte `[Npx]` en la clase de la escala, o en `[N/16 rem]` si no hay clase equivalente. Excepciones: los bordes de 1 y 2 px, que deben seguir siendo una línea nítida y no escalar. Las sombras y el anillo de foco pasan a `rem`.
   - Una prueba Vitest (`unidades.test.ts`) recorre `src/` y falla si encuentra `[Npx]` con N > 2.
3. **Responsive mobile-first.**
   - `BarraNavegacion` muestra las secciones en línea desde `lg` y, por debajo, un botón «Menú» con un panel desplegable accesible (`aria-expanded`, Escape para cerrar).
   - `FranjaEstado` usa `px-6 lg:px-16` y título `text-display lg:text-portada`.
   - `TablaResponsive` recibe columnas y filas: desde `md` es una tabla y por debajo una tarjeta por fila, con la etiqueta de cada dato y las mismas acciones.
4. **Sesión con alcance.**
   - S1 agrega `Cedula`, `UniversidadId` y `ProgramasAsignados` a `SesionAutenticadaDto`.
   - `Usuario` guarda `ProgramasAsignados` (tabla hija `usuarios_programas`, migración `AgregarProgramasAsignados`). Dirección los fija en el alta y en un `PUT /api/v1/usuarios/{id}/programas` nuevo; S1 no valida contra S2 (ADR-02 no permite S1 → S2).
   - El BFF los guarda en la cookie sellada y `llamarBackendDesdeBff` envía las tres cabeceras.
   - La pantalla `/usuarios` (RF-37, Jesús) agrega el selector de programas para el rol coordinador.
5. **Resumen de beca en S4.** `GET /api/v1/becas/{becaId}` (`ConsultarResumenBecaQuery`) devuelve id, programa, universidad, periodo vigente, estado, monto aprobado, monto recibido y el nombre del titular. Acceso: titular por cédula, coordinador del programa, `DIRECCION` y `FINANZAS`; cualquier otro recibe `404`. Para `/becas` se usa el historial de HU-18.1: por cédula para el becario y por programa para el coordinador y Dirección.
6. **Estructura que comparten los bloques**, para que cada rama toque archivos propios:
   - `app/(app)/becas/[id]/page.tsx` carga el resumen y pinta `DetalleBeca`, con las secciones que declara `lib/becas/secciones.ts` (una entrada por bloque: id, etiqueta, roles y componente).
   - Cada bloque agrega `components/becas/secciones/<Seccion>.tsx`, sus tipos en `lib/contratos/<servicio>-<bloque>.ts` y su lógica en `lib/<bloque>/`.
   - Las bandejas del coordinador o de Finanzas son páginas propias, por ejemplo `/permanencia`, `/renovaciones`, `/pausas` o `/desembolsos`, con una entrada en `navegacion.ts`.
7. **`ConfirmacionConCodigo`** (Figma 10): panel lateral en `md` y pantalla completa por debajo, con el resumen en `FilaDato`, `CasillasCodigo` y los botones Reenviar, Cancelar y Confirmar.
   - Pide el desafío a S1 (`POST /api/v1/otp/challenges`) con la operación y el recurso.
   - Ejecuta la acción con `challengeId` y el código, y muestra el `detail` del error tal cual.
   - La usan RF-20 (pago, resolución y datos de pago), RF-22 (revocar) y RF-25 (consecuencia revocatoria).
8. **`EscaleraDesembolsos`** (Figma 09): un peldaño por desembolso, de altura creciente. Los pagados van en superficie y el programado en verde. En pantallas angostas se muestra como lista.
9. **Router del BFF:** `/api/v1/lineas-tiempo` → S6, con su prueba en `router.test.ts`.
10. **Pestañas, aviso y acciones de la franja** (Figma 09). Cada entrada de `secciones.ts` declara:
    - `pestana`: `mi-beca`, `desembolsos`, `reporte-academico`, `renovacion`, `datos-pago` o `consultas`;
    - `orden`, `roles` y `componente`;
    - opcionalmente `accionFranja`, un botón **secundario** sobre color en la franja (por ejemplo «Solicitar pausa»);
    - opcionalmente `aviso`, la franja a todo el ancho con la **única** acción primaria de «Mi beca».

    `DetalleBeca` muestra un solo aviso: el primero que devuelva contenido según el orden de la entrada. La pestaña activa va en `?pestana=`. Así ningún bloque agrega un segundo botón primario ni toca `DetalleBeca`.

    Ajuste tras el recorrido con Figma 09: el titular ve las pestañas **en la barra superior**, en lugar de las secciones de su rol (`FranjaEstado` y `BarraNavegacion` aceptan `navegacion`). La coordinación, Dirección y Finanzas ven las pestañas bajo la franja, porque Figma no tiene esa vista.
11. **Fechas sin hora.** `formatearFechaCorta` hoy hace `new Date("2026-12-15")`, y en un navegador en UTC-4 muestra el día 14. Se corrige para que una fecha `AAAA-MM-DD` se formatee sin pasar por la zona horaria, y una fecha con hora se muestre en `America/Caracas` (R20). Lleva pruebas en tres zonas horarias. Arregla también las pantallas existentes que la usan.
12. **Código de un solo uso en S1.**
    - `POST /api/v1/otp/challenges` hoy solo acepta `operacion` y `canal` como número, aunque `openapi.yaml` los declara como texto.
    - S1 registra `JsonStringEnumConverter`, que acepta texto y sigue aceptando números (acuerdo con Jesús).
    - `ConfirmacionConCodigo` envía texto, deja elegir el canal (correo o SMS, R4a) y admite `varianteConfirmar: "peligro"` para las acciones irreversibles.
13. **Más identidad hacia S4.**
    - El BFF envía también `X-Actor-Nombre` codificado con `encodeURIComponent`, y `ActorHttpHelper` de S4 lo decodifica. HU-20.2 y HU-20.3 piden el nombre del autor.
    - `X-Actor-Rol` sigue llevando un solo rol, el principal de la sesión. Una persona con varios roles queda como pregunta para el equipo.
16. **Ajustes tras diseñar en Figma las pantallas 12 a 29 (decisiones de Sebas del 20-dic-2026).**
    - Las acciones con formulario usan siempre el panel lateral de la pantalla 10 (`PanelLateral`); el modal centrado queda para confirmaciones cortas.
    - La barra muestra 4 secciones desde `lg`, 5 desde `xl` y 7 desde 90 rem (el ancho de la pantalla 17); el resto va en «Más». A 1280 px, 7 secciones más «Más» empujaban al usuario a otra línea.
    - El componente «Aviso» de Figma tiene un tono «Éxito»; `AvisoFranja` tiene los tonos `info`, `alerta` y `exito`.
    - «Mi beca» va en dos columnas (principal y lateral de 22,5 rem) y una sección vacía no deja hueco.
    - Un solo formato de fecha, el de Figma: «15 dic 2026» y «15 dic 2026, 09:40».
    - `ConfirmacionConCodigo` admite `paso` y `advertencia` (pantalla 20).
14. **Periodo de la beca (ajuste tras el recorrido).**
    - La beca nace con todos sus tramos (R32), así que el periodo del último tramo no es el periodo en curso, y S4 no conoce el calendario.
    - El resumen agrega `periodos`, la lista ordenada de los periodos de los tramos; `codigoPeriodo` se conserva.
    - El frontend muestra el periodo actual de S2 si la beca lo cubre. Si no lo conoce, muestra el rango («periodos 2026-2 a 2027-1»), porque S2 niega el calendario al becario.
    - El historial de HU-18.1 trae una fila por periodo; `/becas` muestra una por beca, la del periodo actual si la tiene.
15. **Accesos según el rol.**
    - El resumen de la beca admite al titular aunque siga con rol `POSTULANTE`, porque S1 todavía no cambia el rol al aceptar la oferta (acuerdo pendiente con Jesús).
    - Finanzas no tiene lista en `/becas`, porque el historial de HU-18.1 la excluye. Su entrada es `/desembolsos`, del bloque de desembolsos.

## Risks / Trade-offs

- [La conversión toca pantallas de otros integrantes] → es 1:1 y se ve igual con la letra por defecto. Se verifica con capturas antes y después y se avisa en `INTEGRACION_EQUIPO.md`.
- [S1 y la pantalla `/usuarios` son de Jesús] → acuerdo explícito. Si Jesús prefiere hacerlo él, este PR deja solo la parte del BFF y los bloques esperan.
- [Una sesión abierta antes del cambio no tiene los datos nuevos] → la cookie sellada lleva versión; una versión vieja obliga a iniciar sesión de nuevo.
- [`secciones.ts` y `navegacion.ts` los tocan los 9 bloques] → una línea por bloque; los conflictos son triviales y se resuelven al rebasar.

## Migration Plan

Migración `AgregarProgramasAsignados` en S1, aditiva. Al desplegar, Dirección asigna los programas de cada coordinador; mientras tanto, los coordinadores no ven programas.

## Open Questions

- ¿Un coordinador puede tener asignados programas que todavía no existen en S2? Provisional: S1 guarda los identificadores sin validarlos, porque ADR-02 no permite S1 → S2, y la pantalla de `/usuarios` solo ofrece los programas que lista S2.

## Comparación antes y después del paso a `rem` (tarea 1.1, 20-dic-2026)

La comparación de 11 pantallas existentes (`Evidencias/preparar-base-frontend-becas/antes-despues/`) encontró cuatro diferencias:

1. **Interlineado de 14 px:** `text-[14px]` sin interlineado propio pasó a `text-cuerpo`, y la línea va de 21 a 22 px. Es el estilo «Cuerpo/Regular» de Figma (14/22); se acepta como alineación con Figma.
2. **Interlineado de 13 px:** `text-[13px]` pasó a `text-etiqueta`, y el interlineado va de 19,5 a 18 px. Es el estilo «Etiqueta/Medio» de Figma (13/18); se acepta por la misma razón.
3. **Botones pequeños:** los botones con `text-[13px]` en su `className` se veían a 14 px, porque el tamaño de `Boton` ganaba al valor arbitrario. Ahora se ven a 13 px, que es lo que su autor pidió en el `className`. Se acepta y se avisa al dueño de esas pantallas.
4. **Franja con cifras (regresión corregida):** se habían quitado 48 px bajo las cifras de la franja desde `md` (`pb-12 md:pb-0`), un cambio pensado solo para la escalera de «Mi beca». Ahora las cifras dejan sus 3 rem en todas las pantallas, y solo «Mi beca» las lleva al borde con `cifrasAlBorde`.
