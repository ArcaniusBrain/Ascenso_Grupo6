# Tasks

## 1. Unidades relativas y responsive (frontend)

- [x] 1.1 Tokens en `rem` en `@theme` de `globals.css` (tipografía, radios y contenedores de Figma; design §1). Verificación: `npm run build` en verde y una captura de cada pantalla existente antes y después, iguales con la letra por defecto. (verificado el 20-dic-2026: 11 pantallas existentes comparadas antes, `main` en :3100, y después, a 1440 px con la letra por defecto, en `Evidencias/preparar-base-frontend-becas/antes-despues/` con `comparacion.json`. `/login` es idéntica. Las diferencias son intencionales y están explicadas en `design.md`, «Comparación antes y después»: la barra cabe en una línea con «Más», cuando antes se partía en dos; los interlineados de Figma «Cuerpo» 14/22 y «Etiqueta» 13/18; y los botones pequeños a 13 px, como pide su `className`. La pérdida de aire bajo las cifras de la franja se corrigió.)
  - *Sin marcar (20-dic-2026):* se capturaron las 11 pantallas existentes a 1440 px con la letra por defecto, antes (`main` en `b7f368f`, puerto 3100) y después (puerto 3000), con su diferencia de píxeles y la comparación de geometría de cada elemento fuera de la barra en `Evidencias/preparar-base-frontend-becas/antes-despues/` (`comparacion.json`, `<rol> <pantalla> antes|despues|diferencia 1440.png`). `/login` queda idéntica. En todas, la letra raíz sigue en 16 px. Diferencias esperadas: la barra con «Más», que pasa de 96 a 36 px de alto, y el contenido nuevo de `/inicio` y `/usuarios`. El radio `999px` → `15984px` se ve igual. Diferencias que **no** son 1:1 y rompen la verificación:
    1. El texto con `text-[14px]` sin interlineado propio heredaba 21 px y ahora toma 22 px de `text-cuerpo`: 1 px más por línea en `/inicio`, `/programas`, `/programas/[id]`, `/donantes`, `/universidades`, `/calendario`, `/reportes-impacto`, `/reporte-institucional` y `/consentimientos`.
    2. `text-[13px]` → `text-etiqueta`: el interlineado pasa de 19,5 px a 18 px (`/donantes` y `/usuarios`).
    3. Los botones con `text-[13px]` sobre `Boton` se veían a 14 px y ahora a 13 px: «Ver aportes» en `/donantes`; «Detalle», «Marcar actual» y «Cerrar» en `/calendario`; botones de `/usuarios`.
    4. `FranjaEstado` cambió `pb-12` por `pb-12 md:pb-0` en las cifras: 48 px menos bajo las cifras en `/donantes` y `/programas/[id]` (`Evidencias/preparar-base-frontend-becas/antes-despues/Direccion Donantes antes 1440.png` frente a `… despues 1440.png`).
- [x] 1.2 Convertir de `px` a `rem` todos los componentes y vistas existentes (design §2) y agregar `unidades.test.ts`. Verificación: la prueba pasa y falla si se agrega un `text-[14px]`.
- [x] 1.3 `BarraNavegacion` con menú plegable por debajo de `lg` y `FranjaEstado` adaptable (design §3). Verificación: prueba de la lógica del menú (abrir, cerrar con Escape y foco) y capturas a 360 px y a 1440 px.
- [x] 1.4 Componentes `TablaResponsive`, `CampoArea`, `CampoFecha`, `EscaleraDesembolsos` y `ConfirmacionConCodigo` (design §3, §7 y §8), con su lógica en `lib/`. Verificación: pruebas Vitest del armado de columnas y tarjetas, de los peldaños y del flujo del código (pedir, reenviar, error tal cual y confirmar).

- [x] 1.5 `formatearFechaCorta` sin desfase de zona horaria (design §11). Verificación: pruebas con `TZ` en UTC, en `America/Caracas` y en `Asia/Tokyo`.

## 2. Sesión con alcance

- [x] 2.1 S1: `ProgramasAsignados` en `Usuario` con su migración `AgregarProgramasAsignados`, ruta `PUT /api/v1/usuarios/{id}/programas` solo para Dirección, y `Cedula`, `UniversidadId` y `ProgramasAsignados` en `SesionAutenticadaDto`. Verificación: pruebas unitarias y de integración de S1, incluido que un coordinador no puede asignarse programas.
- [x] 2.2 BFF: guardar los tres datos en la cookie sellada con versión, enviar `X-Actor-Cedula`, `X-Actor-Universidad-Id` y `X-Actor-Programas`, y obligar a iniciar sesión de nuevo con una cookie de versión vieja. Verificación: pruebas de `session.test.ts` y del armado de cabeceras.
- [x] 2.3 Selector de programas para el rol coordinador en `/usuarios`. Verificación: prueba de la lógica del formulario y captura.

- [x] 2.4 S1 acepta `operacion` y `canal` como texto en `POST /api/v1/otp/challenges` (`JsonStringEnumConverter`), y `ConfirmacionConCodigo` permite elegir el canal y confirmar en variante de peligro (design §12). Verificación: prueba de integración de S1 con texto y con número, y prueba de la lógica del componente.
- [x] 2.5 El BFF envía `X-Actor-Nombre` codificado y `ActorHttpHelper` de S4 lo decodifica (design §13). Verificación: pruebas del armado de cabeceras y prueba unitaria de S4 con un nombre con tildes.

## 3. Becas

- [x] 3.1 S4: `GET /api/v1/becas/{becaId}` con su consulta, autorización y prueba de cada rol. Verificación: pruebas de integración de S4 (titular, coordinador del programa, Dirección, Finanzas y persona ajena con `404`).
- [x] 3.2 Router del BFF: `/api/v1/lineas-tiempo` → S6. Verificación: caso nuevo en `router.test.ts`.
- [x] 3.4 Pestañas, aviso único y acciones de la franja en `secciones.ts` y `DetalleBeca` (design §10), y el resumen de beca aceptado para el titular con rol `POSTULANTE` (design §14). Verificación: pruebas de la selección del aviso, de la pestaña por rol y de la autorización del resumen.
- [x] 3.3 `/becas` (lista por rol con `TablaResponsive`) y `/becas/[id]` (`DetalleBeca` con franja de estado, escalera y secciones declaradas en `lib/becas/secciones.ts`; design §5 y §6). Verificación: pruebas de la lógica de la lista y de las secciones por rol; capturas a 360 px y 1440 px contra Figma 09.

## 4. Contratos, acuerdos y cierre

- [x] 4.1 `contracts/openapi.yaml`: resumen de beca, sesión y programas del usuario. Verificación: el lint de Redocly mantiene los 7 errores que ya tenía `main` (3 `nullable` y 4 `security-defined` en auth).
- [x] 4.2 `INTEGRACION_EQUIPO.md` de S1 (Jesús: programas asignados, sesión y `/usuarios`), S4 (consulta nueva) y un aviso al equipo sobre `rem` y los componentes nuevos. Verificación: revisión del diff.
- [x] 4.3 Recorrido manual como becario, enlace, coordinador, Dirección y Finanzas, con letra de 16 px y 24 px y a 360 px de ancho. Verificación: capturas para el PR.
- [x] 4.4 Verificar todo. Verificación: `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, `dotnet test Ascenso.sln` y `openspec validate --all --strict` en verde.

## Workflow follow-up

- Archivar el cambio en el mismo PR, antes de fusionarlo. Los 9 bloques se rebasan después sobre `main`.
