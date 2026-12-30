# Tasks: Mostrar convocatorias y postulaciones en la plataforma web

> Alcance exclusivo en `frontend/`. No modificar `services/`, `gateway/`, `building-blocks/`, `contracts/`, `Directory.Packages.props` ni `package.json`.

## 1. Contratos tipados S3 y navegación

- [x] 1.1 Crear `frontend/src/lib/contratos/s3.ts` alineado 1-a-1 con los DTOs reales de S3 y `contracts/openapi.yaml` (ciclos, ventana UTC-4, perfil de postulante con `estadoRegistro`, postulaciones, documentos, carga Base64, descarga temporal, rechazo, verificación, anulación de `NoElegible` y retiros), exponiendo funciones cliente que consuman exclusivamente vía `llamarApiBff` (`ADR-28`). Verificación: `npm --prefix frontend run typecheck`.
- [x] 1.2 Agregar la entrada `postulaciones` (`/postulaciones`, `rolesPermitidos: ["POSTULANTE", "COORDINADOR"]`, `rf: "RF-01 / RF-03 / RF-04 / RF-05"`) a `SECCIONES_PLATAFORMA` en `frontend/src/lib/navegacion.ts`, preservando `/convocatorias`, y actualizar `frontend/src/lib/navegacion.test.ts` (cubriendo `esSeccionActiva` para `/convocatorias`, `/postulaciones`, `/postulaciones/perfil` y `/postulaciones/[id]`, visibilidad por rol y `distribuirNavegacion`). Verificación: `npm --prefix frontend run test -- src/lib/navegacion.test.ts`.

## 2. Reglas de presentación, fechas UTC-4 y pruebas unitarias (`src/lib/postulaciones/`)

- [x] 2.1 Crear `frontend/src/lib/postulaciones/presentacion.ts` con helpers puros para: mapeo de `EstadoPostulacion`, `EstadoDocumentoCargado`, `TipoCriterioElegibilidad`, `OperadorCriterio` y `MotivoRetiro` a etiquetas y tonos de `Estado`; formateo de fechas límite UTC-4 con referencia explícita hasta las `23:59 UTC-4` (`R20`); validación previa de ciclo (cierre > apertura, cupo > 0, valor de criterio, nombre de documento), rechazo de documento (motivo obligatorio y fecha límite) y anulación de `NoElegible` (justificación obligatoria); detección de `COMPLETANDO_REGISTRO` (`202`, `ADR-30`); permisos de acciones por rol y estado (retirar solo en `Recibida`/`EnVerificacion`, rechazar solo en `Recibida`, editar/publicar solo borrador); y conversión de archivo a `CargarDocumentoRequest` en Base64. Verificación: `npm --prefix frontend run typecheck`.
- [x] 2.2 Crear `frontend/src/lib/postulaciones/presentacion.test.ts` y `frontend/src/lib/contratos/s3.test.ts` con pruebas unitarias en Vitest que nombren explícitamente los escenarios de `specs/ciclos-postulacion/spec.md` y `specs/postulaciones/spec.md` (creación/validación de ciclo, lista vacía y ventana UTC-4 cerrada/por universidad, modo solo lectura Dirección/Comité, perfil parcial y `COMPLETANDO_REGISTRO`, bloqueo por doble beneficio, completitud/rechazo/resubida de documentos, motivo de `NoElegible` y anulación justificada, retiro voluntario permitido vs `EnEvaluacion`, y serialización de rutas BFF sin `/internal/*`). Verificación: `npm --prefix frontend run test`.

## 3. Pantallas de Convocatorias (RF-02 · `/convocatorias`)

- [x] 3.1 Implementar los componentes cliente en `frontend/src/components/convocatorias/` (`VistaConvocatoriasCoordinador.tsx`, `FormularioCiclo.tsx`, `VistaConvocatoriasPostulante.tsx`, `ListaConvocatoriasLectura.tsx`) usando exclusivamente `src/components/ui/` (`Boton`, `Campo`, `CampoSelect`, `CampoFecha`, `Estado`, `Aviso`, `PanelLateral`, `SeccionPanel`, `TablaResponsive`), en `rem`/`em`:
  - Coordinador: crear, editar (borrador) y publicar ciclos de sus programas asignados (periodo, apertura/cierre UTC-4, cupo de becarios nuevos, criterios dinámicos y documentos requeridos con marca de obligatoriedad) y consultar ventana UTC-4 por universidad.
  - Postulante: listar convocatorias publicadas (`"No hay convocatorias publicadas en este momento."` si está vacía), ver criterios, documentos, cupo y estado de ventana para su universidad, y postular con manejo literal de perfil incompleto o bloqueo por doble beneficio (`HU-01.2`, `R39`).
  - Dirección y Comité: vista de solo lectura de convocatorias publicadas sin disparar consultas restringidas.
  Verificación: `npm --prefix frontend run typecheck` y `npm --prefix frontend run lint`.
- [x] 3.2 Implementar la página servidor `frontend/src/app/(app)/convocatorias/page.tsx` cargando sesión (`leerSesionServidor`), ciclos según rol y catálogos de apoyo en S2 (`programas`, `universidades` y, solo para `COORDINADOR`, `periodos`) vía `obtenerDelServicio` en paralelo, envuelta en `FranjaEstado`. Verificación: `npm --prefix frontend run typecheck`.

## 4. Pantallas de Postulaciones y Perfil (RF-01, RF-03, RF-04, RF-05 · `/postulaciones`)

- [x] 4.1 Implementar la edición de perfil por secciones (`frontend/src/components/postulaciones/FormularioMiPerfil.tsx` y página servidor `frontend/src/app/(app)/postulaciones/perfil/page.tsx`) con dos secciones independientes (`Personales y académicas` y `Socioeconómicas`), guardado parcial, indicador de campos faltantes, selector de universidad aliada desde S2 y manejo de `202 COMPLETANDO_REGISTRO` con `Aviso` y botón de reintento. Verificación: `npm --prefix frontend run typecheck`.
- [x] 4.2 Implementar las vistas de listado en `frontend/src/components/postulaciones/` (`BandejaPostulacionesPostulante.tsx`, `BandejaPostulacionesCoordinador.tsx`, `ListaRetirosCiclo.tsx`) y la página servidor `frontend/src/app/(app)/postulaciones/page.tsx`:
  - Postulante: estado del perfil con acceso directo a `/postulaciones/perfil` y listado responsive de sus postulaciones con estado y enlace a `/postulaciones/[id]`.
  - Coordinador: bandeja acotada a sus programas asignados con filtros por ciclo y estado, enriquecida con nombres de programa y universidad de S2, más sección de retiros por ciclo (`"No hay postulaciones retiradas en este ciclo."` cuando no hay registros).
  Verificación: `npm --prefix frontend run typecheck`.
- [x] 4.3 Implementar el detalle interactivo de postulación (`frontend/src/components/postulaciones/DetallePostulacion.tsx` y página servidor `frontend/src/app/(app)/postulaciones/[id]/page.tsx`) con `FranjaEstado`:
  - Mostrar `CopiaPerfil` (preservando confidencialidad de socioeconómicos según lo devuelto por S3).
  - Documentos (`HU-03.1`, `HU-03.2`): indicador de postulación completa/incompleta, carga/resubida en Base64 para postulante en `Recibida`, motivo de rechazo y fecha límite `23:59 UTC-4`, descarga mediante enlace temporal autorizado (`ADR-06`), y rechazo con motivo obligatorio y fecha límite UTC-4 para coordinador en `Recibida`.
  - Elegibilidad (`HU-04.1`, `HU-04.2`): visualización de `MotivoNoElegibilidad`, acción de verificación para coordinador/postulante en `EnVerificacion`, y anulación justificada de `NoElegible` para coordinador con justificación obligatoria.
  - Retiro voluntario (`HU-05.1`): botón de retiro solo en `Recibida`/`EnVerificacion` que abre `Modal` de confirmación explícita antes de enviar `POST .../retirar`, y aviso literal cuando ya está `EnEvaluacion`.
  Verificación: `npm --prefix frontend run typecheck` y `npm --prefix frontend run lint`.

## 5. Verificación integral y cierre

- [x] 5.1 Ejecutar la batería completa de calidad del frontend: `npm --prefix frontend run lint`, `npm --prefix frontend run typecheck`, `npm --prefix frontend run test` y `npm --prefix frontend run build`, confirmando cero errores y ausencia de `localStorage`/`sessionStorage` o llamadas directas fuera del BFF (`ADR-28`). Verificación: todos los comandos terminan con código de salida `0`.
- [x] 5.2 Verificar manualmente diseño responsive desde `20 rem` (`320 px`) hasta escritorio sin desplazamiento horizontal, letra agrandada a `24 px` (escala en `rem`/`em`), un solo botón primario por vista y paleta/tipografía fiel a Figma en `/convocatorias`, `/postulaciones`, `/postulaciones/perfil` y `/postulaciones/[id]`. Verificación: checklist visual completado sin cortes ni scroll horizontal.
- [x] 5.3 Validar el cambio con `openspec validate --all --strict` antes de archivar en el mismo pull request. Verificación: salida sin errores ni advertencias.
