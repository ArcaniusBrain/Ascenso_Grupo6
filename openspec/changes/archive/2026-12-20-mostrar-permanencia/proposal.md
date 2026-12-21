# Proposal — `mostrar-permanencia` (RF-25 · HU-25.1 y HU-25.2 · frontend)

## Why

El backend de `RF-25` ya está en `main` (cambios archivados `definir-politica-consecuencias`, `evaluar-cumplimiento-permanencia` y `aplicar-consecuencia-incumplimiento`), pero nadie puede usarlo desde la plataforma:

- **HU-25.1:** el coordinador no puede registrar la política de consecuencias de su programa (flujo, pasos 1 a 3), ni ver los reportes académicos pendientes de evaluar (paso 4), ni marcar cada condición de permanencia (pasos 5 a 8).
- **HU-25.2:** el coordinador no puede abrir un caso «No cumple» y aplicar la consecuencia que contempla la política vigente (pasos 1 a 5). La revocación exige un código de un solo uso (`HU-22.1`, `R4`–`R6`, `ADR-10`).
- **HU-25.2 (pasos 6 y 7):** el becario no ve en su beca la condición incumplida, el periodo, la consecuencia aplicada y el siguiente paso, ni que cumple las condiciones del periodo.

Decisiones que se respetan:
- **`R41`** es un orden de gravedad, no una secuencia obligatoria. El coordinador puede elegir cualquier consecuencia que contemple la política, incluida la revocación directa de una beca *Activa* (`R19`, `HU-25.2` E11; `DDD-19`).
- **`C17`:** Dirección también puede ver y definir la política del programa.
- **`ADR-28`:** BFF con cookie sellada.
- **`ADR-12`:** cada decisión queda en el registro de decisiones, y la pantalla lo recuerda.

Figma «ASCENSO — Diseño mejorado» define la sección «Condiciones de permanencia» de **09 · Becario — Mi beca** y el panel de código de **10 · Finanzas — Confirmar desembolso con código**.

## What Changes

- **Política de consecuencias** en `/programas/[id]`:
  - Una sección propia, «Política de consecuencias», que no reescribe la vista de Jesús. Solo se agregan un hueco para secciones adicionales y un ancla a «Condiciones de permanencia» (acuerdo con Jesús).
  - Solo la ven el coordinador del programa y Dirección.
  - Muestra las consecuencias contempladas y la descripción. Permite marcarlas en un modal con un único botón primario, «Guardar política».
  - Si el programa no tiene condiciones de permanencia, muestra el mensaje literal y remite a esas condiciones.
- **Bandeja del coordinador «Permanencia»** (`/permanencia`, entrada nueva en la navegación). Tiene dos superficies, «Reportes por evaluar» y «Consecuencias por aplicar», con el filtro de programa y tablas que se convierten en tarjetas en pantallas angostas.
- **Evaluar un reporte** (`/permanencia/reportes/[reporteId]`):
  - Muestra los datos del reporte y las condiciones vigentes del programa.
  - Cada condición se marca «Cumple» o «No cumple», sin valor por defecto.
  - Botón primario «Registrar evaluación», con los mensajes literales de la HU y del backend.
- **Aplicar la consecuencia** (`/permanencia/consecuencias/[becaId]?evaluacion=…`):
  - Muestra la condición incumplida y el periodo.
  - Ofrece solo las consecuencias disponibles, en orden de gravedad.
  - Pide el siguiente paso y el motivo. En la suspensión, además, la fecha de revisión o la marca de indefinida.
  - La revocación se valida sin código y después se confirma con `ConfirmacionConCodigo` (Figma 10).
- **Sección «Condiciones de permanencia» en «Mi beca»** (`/becas/[id]`, solo para el becario titular):
  - El resultado de la última evaluación, con una fila por condición (Figma 09).
  - La condición incumplida, el periodo, la consecuencia y el siguiente paso, o el mensaje de que cumple.
  - El aviso de que una beca revocada no puede reactivarse.
  - Las evaluaciones anteriores.
- **Backend mínimo en S5 (Sebas):** la consulta del becario devuelve además el resultado de cada condición evaluada. Es un campo aditivo, sin cambio de dominio ni migración, con sus pruebas y con `openapi.yaml` actualizado.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `programas`: el coordinador del programa y Dirección ven y definen la política de consecuencias desde la configuración del programa (`HU-25.1`).
- `seguimiento-academico`: la bandeja de reportes por evaluar, la evaluación de cada condición desde la plataforma (`HU-25.1`) y la vista del becario con el resultado de cada condición (`HU-25.2`).
- `becas`: el coordinador aplica la consecuencia desde la plataforma y confirma la revocación con un código de un solo uso (`HU-25.2`).

## Impact

- **Requisito previo:** `preparar-base-frontend-becas`, que aporta los tokens `rem`, la sesión con `X-Actor-Programas`, el resumen de beca de S4, `/becas/[id]` con `lib/becas/secciones.ts`, `TablaResponsive`, `ConfirmacionConCodigo`, `CampoArea` y `CampoFecha`. Esta rama sale de `feat/preparar-base-frontend-becas` (`cacef34`) y se rebasa sobre `main` cuando ese PR se fusione.
- **Frontend:**
  - Páginas `app/(app)/permanencia/**`.
  - Componentes en `components/permanencia/`, `components/programas/PoliticaConsecuenciasSeccion.tsx` y `components/becas/secciones/CondicionesPermanencia.tsx`.
  - Tipos `lib/contratos/s2-permanencia.ts`, `s4-permanencia.ts` y `s5-permanencia.ts`.
  - Lógica y pruebas en `lib/permanencia/`.
  - Una entrada en `lib/navegacion.ts` y otra en `lib/becas/secciones.ts`.
- **Pantalla de Jesús (S2, `/programas/[id]`):**
  - `page.tsx` carga la política.
  - `ProgramaDetalleVista` recibe un hueco `seccionesAdicionales` y pone un ancla `condiciones-permanencia`.
  - Es un acuerdo pendiente en `INTEGRACION_EQUIPO.md` de S2. No se toca el backend de S2.
- **S5 (Sebas):** campo `resultados` en `EvaluacionPermanenciaBecarioDto`. Sin migración, sin eventos y sin cambios en el Shared Kernel ni en `Ascenso.Contracts`.
- **S4 y S1:** sin cambios. Se usan las rutas existentes de consecuencias y de desafío de código.
- **Contratos:** `contracts/openapi.yaml`, con el campo aditivo `resultados` del esquema `EvaluacionPermanenciaBecario`.
