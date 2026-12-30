# Design: Mostrar convocatorias y postulaciones en la plataforma web

## Context

Ver `proposal.md` para la motivación, las HU/RF y el alcance funcional. Este diseño cubre exclusivamente la capa web en `frontend/` (Next.js App Router operando como BFF ligero según `ADR-28` y `openspec/specs/frontend-base-bff/spec.md`) sobre los servicios ya implementados en `main`.

### Modelo de dominio (DDD v3.3) y ADRs aplicables

- **Agregados de S3 (`Ascenso.S3.PostulacionEvaluacion`)**:
  - `CicloPostulacion` (raíz, `Version: int`): periodo, ventana `VentanaFechas` en UTC-4, `cupoNuevos`, estado `publicado`, `CriterioElegibilidad*` y `DocumentoRequerido*`.
  - `Postulante` (raíz, `Version: int`): `cedula` única (`R1`), contacto, `universidadId`, `CondicionMatricula` (`Matriculado | Admitido`), `PerfilAcademico` y `DatosSocioeconomicos` (creado idempotentemente desde `UsuarioRegistrado`, `ADR-30`).
  - `Postulacion` (raíz, `Version: int`): `EstadoPostulacion` (`Recibida | EnVerificacion | NoElegible | EnEvaluacion | Otorgada | Rechazada | Retirada`), `CopiaPerfil` inmutable (`R22`), `DocumentoCargado*` (`Faltante | Cargado | Validado | Rechazado`), `MotivoNoElegibilidad`, `ExcepcionAutorizada` y `MotivoRetiro` (`Voluntario | OfertaRechazada | OfertaExpirada`).
- **Servicios de dominio en S3**: `PoliticaVentanaPostulacion` (ventana UTC-4 hasta 23:59 `R20` y corte por inicio de inscripciones `C4`/`C15`/`C16`) y `VerificadorElegibilidad` (criterios del ciclo + restricciones + promedio `C5`/`R35`).
- **ADRs respetados sin excepciones**:
  - `ADR-02`: no se introduce ninguna llamada síncrona nueva entre microservicios; el frontend solo consume rutas públicas `/api/v1/*` vía BFF y YARP (nunca `/internal/*`).
  - `ADR-06`: binarios almacenados exclusivamente en Firebase Storage mediante S3; la interfaz nunca persiste URLs públicas y descarga mediante enlace temporal de corta vigencia.
  - `ADR-09`: acceso del coordinador protegido con 2FA desde `/login` y `/verificacion`; postulante exento (`R3`).
  - `ADR-12`: toda decisión (rechazo de documento, verificación, anulación de `NoElegible`, retiro) genera `RegistroDecision` inmutable en S3 en la misma transacción.
  - `ADR-16` / `ADR-25`: concurrencia optimista (`Version: int`) preservada en S3; el frontend refresca estado tras mutaciones y muestra errores `409` devueltos por el servidor.
  - `ADR-28`: sesión únicamente en cookie `HttpOnly` cifrada en el BFF; prohibido JWT en `localStorage`/`sessionStorage`; todas las llamadas desde cliente pasan por `llamarApiBff` y desde servidor por `obtenerDelServicio` / `llamarBackendDesdeBff`.
  - `ADR-30`: tolerancia a consistencia eventual en `GET /api/v1/postulantes/mi-perfil` (`HTTP 202 COMPLETANDO_REGISTRO`).

### Eventos de integración

Este cambio **no crea ni modifica** contratos de eventos en `Ascenso.Contracts`. S3 mantiene sin cambios la publicación de `CicloPublicado`, `PostulacionRecibida`, `DocumentosCompletados` y `PostulacionVerificada`, así como el consumo de `UsuarioRegistrado`.

## Goals / Non-Goals

**Goals:**
- Alinear 1-a-1 los contratos TypeScript de `frontend/src/lib/contratos/s3.ts` con los DTOs reales de S3 y `contracts/openapi.yaml`.
- Implementar las rutas `/convocatorias` y `/postulaciones` (con subrutas `/postulaciones/perfil` y `/postulaciones/[id]`) reutilizando exclusivamente los componentes compartidos de `frontend/src/components/ui/` y tokens en `rem`/`em` (usable desde `20 rem` / `320 px` sin desplazamiento horizontal).
- Mantener la lógica pura de presentación, mapeo de estados, validaciones previas, formateo UTC-4 y manejo de archivos Base64 en `frontend/src/lib/postulaciones/` con pruebas unitarias en Vitest (`node`).
- Respetar el aislamiento de datos socioeconómicos, permisos por rol y programas asignados validados en servidor.

**Non-Goals:**
- Modificar código backend en `services/` (`S1–S6`), `gateway/`, `Ascenso.Contracts`, `Ascenso.SharedKernel`, `contracts/openapi.yaml`, `Directory.Packages.props` o `package.json`.
- Implementar flujos de comité, evaluación por rúbrica, ranking o lista de espera (RF-06 a RF-10).
- Sustituir el proxy BFF JSON actual por carga `multipart/form-data` (S3 ya recibe JSON con `contenidoBase64`).

## Inventario de rutas y contratos

### Endpoints consumidos vía BFF (`llamarApiBff` / `obtenerDelServicio`)

| Servicio | Método y ruta | Uso en frontend | Notas de contrato real |
|---|---|---|---|
| S3 | `GET /api/v1/ciclos` | Listar ciclos (coordinador: `soloPublicados=false`; resto: `soloPublicados=true`) | Devuelve `ListaCiclosDto { ciclos, mensaje }` |
| S3 | `GET /api/v1/ciclos/{cicloId}` | Detalle de ciclo / convocatoria | Borradores solo para coordinador asignado (`404` otros) |
| S3 | `POST /api/v1/ciclos` | Crear ciclo en borrador (coordinador) | `CrearCicloRequest` (`DateOnly` `AAAA-MM-DD`) |
| S3 | `PUT /api/v1/ciclos/{cicloId}` | Editar ciclo en borrador (coordinador) | `ActualizarCicloRequest` |
| S3 | `POST /api/v1/ciclos/{cicloId}/publicar` | Publicar ciclo (coordinador) | Sin cuerpo obligatorio; devuelve `CicloPostulacionDto` |
| S3 | `GET /api/v1/ciclos/{cicloId}/ventana?universidadId=...` | Consultar ventana efectiva UTC-4 y corte por universidad | Devuelve `VentanaCicloDto` |
| S3 | `GET /api/v1/ciclos/{cicloId}/retiros` | Historial de retiros del ciclo (coordinador) | Devuelve `ListaRetirosCicloDto { cicloId, retiros, mensaje }` |
| S3 | `GET /api/v1/postulantes/mi-perfil` | Consultar perfil del postulante | `200 ACTIVO` o **`202 COMPLETANDO_REGISTRO`** (`ADR-30`) |
| S3 | `PUT /api/v1/postulantes/mi-perfil` | Guardar sección personal/académica o socioeconómica | `ActualizarMiPerfilRequest` (guardado parcial) |
| S3 | `POST /api/v1/postulaciones` | Enviar postulación a ciclo abierto (postulante) | `CrearPostulacionRequest { cicloId }`; errores de doble beneficio / perfil incompleto en `ProblemDetails.detail` |
| S3 | `GET /api/v1/postulaciones?cicloId=...` | Listar postulaciones propias (postulante) o de programas asignados (coordinador) | Devuelve `PostulacionDto[]` (solo `POSTULANTE`, `COORDINADOR`, `EVALUADOR`, `ADMIN_FINANCIERO`) |
| S3 | `GET /api/v1/postulaciones/{postulacionId}` | Detalle de postulación | Devuelve `PostulacionDto` |
| S3 | `GET /api/v1/postulaciones/{postulacionId}/documentos` | Estado de completitud y lista de documentos | `ListaDocumentosPostulacionDto` |
| S3 | `POST /api/v1/postulaciones/{postulacionId}/documentos/{documentoId}/cargar` | Cargar o resubir documento (postulante) | JSON `CargarDocumentoRequest { nombreArchivoOriginal, tipoMime, contenidoBase64 }` |
| S3 | `GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoId}/descarga` | Obtener enlace temporal autorizado | JSON `EnlaceDescargaDocumentoDto { urlTemporal, expiraEnUtc, ... }` |
| S3 | `POST /api/v1/postulaciones/{postulacionId}/documentos/{documentoId}/rechazar` | Rechazar documento (coordinador) | `RechazarDocumentoRequest { motivo, fechaLimiteResubida }` |
| S3 | `POST /api/v1/postulaciones/{postulacionId}/verificar` | Ejecutar verificación de elegibilidad | Sin cuerpo; devuelve `VerificacionElegibilidadResultadoDto` |
| S3 | `POST /api/v1/postulaciones/{postulacionId}/anular-no-elegible` | Anular `NoElegible` con justificación (coordinador) | `AnularNoElegibleRequest { justificacion }` |
| S3 | `POST /api/v1/postulaciones/{postulacionId}/retirar` | Retirar voluntariamente (postulante) | `RetirarPostulacionRequest { confirmado: true, justificacion? }` |
| S2 | `GET /api/v1/programas` | Resolver nombres de programa y seleccionar programa asignado | Lectura habilitada para cualquier autenticado (`ProgramaResumenDto[]`) |
| S2 | `GET /api/v1/universidades` | Resolver nombres de universidad y poblar selector de perfil/ventana | Lectura habilitada para cualquier autenticado (`UniversidadResumenDto[]`) |
| S2 | `GET /api/v1/periodos` | Poblar selector de periodo al crear ciclo (solo coordinador) | Restringido a personal interno (`ListaPeriodosDto`); no se invoca para `POSTULANTE` |

### Rutas de aplicación en `frontend/src/app/(app)/`

- `/convocatorias` (`convocatorias/page.tsx`): entrada ya declarada en `SECCIONES_PLATAFORMA` (`rolesPermitidos: ["POSTULANTE", "COORDINADOR", "DIRECCION", "COMITE"]`). Server Component que carga sesión, ciclos según rol y catálogos S2 (`programas`, `universidades` y, solo para `COORDINADOR`, `periodos`), delegando a vistas cliente por rol (`VistaConvocatoriasCoordinador`, `VistaConvocatoriasPostulante`, lectura simple para `DIRECCION`/`COMITE`).
- `/postulaciones` (`postulaciones/page.tsx`): nueva entrada en `SECCIONES_PLATAFORMA` (`id: "postulaciones"`, `etiqueta: "Postulaciones"`, `href: "/postulaciones"`, `rolesPermitidos: ["POSTULANTE", "COORDINADOR"]`, `rf: "RF-01 / RF-03 / RF-04 / RF-05"`).
  - Para `POSTULANTE`: resumen de estado del perfil (enlace a `/postulaciones/perfil`) y tabla/tarjetas de sus postulaciones con acceso al detalle `/postulaciones/[id]`.
  - Para `COORDINADOR`: bandeja de postulaciones filtrable por ciclo y estado, más pestaña o sección de retiros del ciclo (`GET /api/v1/ciclos/{cicloId}/retiros`), con acceso al detalle `/postulaciones/[id]`.
- `/postulaciones/perfil` (`postulaciones/perfil/page.tsx`): edición en dos secciones independientes (`Personales y académicas` y `Socioeconómicas`) del perfil del postulante (`HU-01.1`), con manejo de `202 COMPLETANDO_REGISTRO`.
- `/postulaciones/[id]` (`postulaciones/[id]/page.tsx`): detalle completo de una postulación con `FranjaEstado`, datos de `CopiaPerfil` (mostrando socioeconómicos solo si el backend los devolvió), tabla responsive de documentos (carga/resubida para postulante, rechazo con motivo y fecha límite UTC-4 para coordinador, descarga temporal autorizada para ambos), sección de elegibilidad (`MotivoNoElegibilidad`, verificación y anulación justificada para coordinador) y retiro voluntario con `Modal` de confirmación para postulante (`HU-05.1`).

## Sistema visual y accesibilidad

- **Componentes exclusivos de `frontend/src/components/ui/`**: `Boton` (un botón primario por vista), `Campo`, `CampoSelect`, `CampoFecha`, `CampoArea`, `Estado`, `Aviso`, `AvisoFranja` / `FranjaEstado`, `Modal`, `PanelLateral`, `SeccionPanel`, `FilaDato`, `TablaResponsive`.
- **Tokens y unidades**: solo `rem` y `em`, respetando la escala tipográfica `Bricolage Grotesque` (títulos y cifras) + `Inter` (cuerpo y tablas), y la paleta progresiva `azul → turquesa → verde` de Figma, reservando ámbar/rojo para alertas (`NoElegible`, documento `Rechazado`) y acciones irreversibles (`Retirar postulación`, `Rechazar documento`).
- **Responsive**: sin desplazamiento horizontal desde `20 rem` (`320 px`); `TablaResponsive` colapsa automáticamente a tarjetas con sus acciones.

## Decisions

1. **D1 — Consumo estricto vía BFF (`ADR-28`)**: todas las lecturas iniciales en Server Components usan `obtenerDelServicio` (`llamarBackendDesdeBff`) y todas las acciones interactivas en Client Components usan `llamarApiBff`. Nunca se construyen URLs directas a microservicios ni se accede a `/internal/*`.
   - *Alternativa descartada*: `fetch` directo desde cliente a YARP; violaría `ADR-28` y expondría tokens.
2. **D2 — Convocatorias sobre `/api/v1/ciclos?soloPublicados=true`**: dado que `/api/v1/convocatorias` no existe en S3 ni en `contracts/openapi.yaml`, el contrato `s3.ts` apunta a `/api/v1/ciclos` y `/api/v1/ciclos/{cicloId}/ventana`, enriqueciendo nombres de programa y universidad mediante `GET /api/v1/programas` y `GET /api/v1/universidades` de S2.
   - *Alternativa descartada*: crear un endpoint alias `/api/v1/convocatorias` en S3; innecesario y fuera del alcance exclusivo de `frontend/`.
3. **D3 — Documentos en Base64 y descarga por enlace temporal (`ADR-06`)**: el navegador convierte el archivo seleccionado con `FileReader` / `ArrayBuffer` a `contenidoBase64` para `POST .../cargar`, compatible con el proxy BFF JSON vigente sin modificar `route.ts` ni `proxy.ts`. Para descargar, `GET .../descarga` devuelve `EnlaceDescargaDocumentoDto` y se abre `urlTemporal` en una nueva pestaña segura (`noopener,noreferrer`).
   - *Alternativa descartada*: extender el proxy BFF a `multipart/form-data`; no aporta valor porque el controlador real de S3 espera JSON `CargarDocumentoRequest`.
4. **D4 — Tolerancia a `202 COMPLETANDO_REGISTRO` en `mi-perfil` (`ADR-30`)**: `PerfilPostulanteDto.estadoRegistro === "COMPLETANDO_REGISTRO"` se renderiza con `Aviso` informativo y botón «Reintentar» antes de habilitar los formularios de edición.
5. **D5 — Módulos puros en `frontend/src/lib/postulaciones/` probados en Vitest (`node`)**: toda la lógica de presentación (etiquetas y tonos de `EstadoPostulacion`, `EstadoDocumentoCargado`, `TipoCriterioElegibilidad`, `OperadorCriterio`), validaciones de formulario (cierre > apertura, cupo > 0, motivo de rechazo, justificación de anulación), formato de fechas límite UTC-4 hasta `23:59` (`R20`) y normalización de errores se aísla en funciones puras bajo `frontend/src/lib/postulaciones/` con pruebas unitarias en Vitest que nombran los escenarios de la spec.
6. **D6 — Modo solo lectura para `DIRECCION` y `COMITE` en `/convocatorias`**: estos roles están habilitados en `SECCIONES_PLATAFORMA` para `/convocatorias`, pero S3 les responde `403` en `GET /api/v1/postulaciones` y `POST/PUT /api/v1/ciclos`. La página `/convocatorias` solo invoca `GET /api/v1/ciclos?soloPublicados=true` para esos roles y omite botones de mutación o postulación.
7. **D7 — Visualización del postulante en bandeja del coordinador sin cambios en backend**: mientras `PostulacionDto` no incluya `nombrePostulante` ni `cedula`, la bandeja muestra un identificador corto legible del `postulanteId` junto con carrera, universidad (resuelta vía S2), condición (`Matriculado`/`Admitido`) y periodo de `copiaPerfil`.

## Hallazgos y brechas del backend (no bloqueantes)

| ID | Hallazgo observado en `main` | Impacto en `frontend/` | Manejo adoptado sin tocar `services/` |
|---|---|---|---|
| H1 | No existe `/api/v1/convocatorias` en S3 ni en `contracts/openapi.yaml` | Las convocatorias abiertas se consultan por `/api/v1/ciclos?soloPublicados=true` | Resuelto en `s3.ts` (ver D2) |
| H2 | `PostulacionDto` no incluye nombre ni cédula del postulante (solo `postulanteId` GUID y `copiaPerfil`) | La bandeja del coordinador no puede mostrar nombre completo del postulante | Mostrar `postulanteId` corto + datos de `copiaPerfil` y nombres de programa/universidad desde S2 (ver D7); mejora futura opcional en S3 |
| H3 | `GET /api/v1/postulaciones` responde `403` a `DIRECCION` y `COMITE` | Evitar invocar `/api/v1/postulaciones` desde `/convocatorias` para esos roles | `/convocatorias` solo carga ciclos publicados en modo lectura para `DIRECCION`/`COMITE` (ver D6) |
| H4 | `GET /api/v1/postulaciones` solo filtra por `cicloId` (sin filtro por estado ni paginación en servidor) | El filtrado por estado en la bandeja del coordinador se aplica en cliente | Filtro en memoria sobre el resultado del ciclo seleccionado |
| H5 | Carga Base64 por proxy BFF con timeout fijo de `10000 ms` | Archivos muy grandes podrían agotar el timeout o límite de cuerpo | Validar en UI que el archivo no esté vacío y mostrar `ErrorApiAscenso` / `"No pudimos guardar el documento. Intenta de nuevo."` ante fallo de red o timeout |

## Risks / Trade-offs

- **[Payload Base64 grande en carga de documentos]** → El tamaño máximo de archivo sigue abierto en Anexo B (`HU-03.1 #1`); se informará cualquier error del servidor o timeout del BFF con el mensaje tolerante a fallos `"No pudimos guardar el documento. Intenta de nuevo."` sin inventar límites arbitrarios de negocio.
- **[Enriquecimiento de nombres desde S2 falla temporalmente]** → Si `GET /api/v1/programas` o `GET /api/v1/universidades` falla, las pantallas degradan limpiamente mostrando el identificador disponible y un `Aviso` no bloqueante, sin impedir operar sobre S3.
- **[Consistencia eventual `ADR-30` en recién registrados]** → Se captura `estadoRegistro === "COMPLETANDO_REGISTRO"` (`HTTP 202`) para evitar errores confusos al intentar guardar un perfil que aún no terminó de proyectarse.
- **[Concurrencia optimista `ADR-16`/`ADR-25`]** → Si un coordinador cambia el estado de una postulación mientras el postulante intenta retirarla, S3 responde error de negocio o `409`; el cliente muestra el mensaje exacto del servidor y recarga el detalle actualizado.

## Open Questions (Anexo B)

Las siguientes preguntas de `docs/requisitos/historias-de-usuario/anexo-b-preguntas-abiertas.md` permanecen abiertas (o con cierre provisional de equipo) y no se inventan valores en `specs/` ni en `frontend/`:

### Generales
- **#2**: Tabla completa de permisos por rol (afecta si Dirección/Comité deben tener acciones adicionales sobre convocatorias o postulaciones).
- **#13**: Quién registra a mano el promedio cuando no llega por API (`HU-04.1`).
- **#22**: Si actualizar el perfil mientras el periodo sigue abierto modifica postulaciones ya enviadas *(cerrado provisionalmente en `DDD_v3.3` y S3 como copia inmutable `R22`, sin recálculo)*.

### Por historia de usuario
- **HU-01.1**: `#1` (datos exactos de acceso), `#2` (efecto de editar perfil sobre postulación enviada, ver `#22`), `#3` (rango/formato válidos de ingreso y composición familiar), `#4` (idempotencia/duplicidad al mismo ciclo ante desconexión), `#5` (si `Retirada` o `NoElegible` bloquea ciclo futuro), `#6` (división para planeación), `#7` (alerta activa vs trazabilidad ante acceso indebido), `#8` (mensaje ante universidad no aliada vs omisión de lista).
- **HU-01.2**: `#2` (texto exacto de bloqueo en capas 2 y 3 — el frontend muestra literalmente `detail` del backend), `#3` (comportamiento sin costo de matrícula registrado en el periodo), `#5` (si el bloqueo contempla becas del mismo programa). *(Nota: `#1` y `#4` cerradas por equipo en `C17`).*
- **HU-02.1**: `#1` (si cupo lleno bloquea postulaciones o solo otorgamiento), `#2` (si el cupo se reparte por universidad), `#3` (lista completa de criterios generales y sentido del umbral de ingreso), `#4` (valores válidos de cupo), `#5` (unicidad de nombres de documentos dentro de un ciclo), `#6` (reutilización de criterios/documentos de ciclos anteriores), `#7` (división para planeación), `#8` (qué mostrar al postulante cuando una convocatoria no tiene criterios adicionales).
- **HU-02.2**: `#1` (si la ventana abre exactamente a las `00:00 UTC-4`), `#2` (texto exacto cuando la universidad ya inició inscripciones — el frontend muestra `VentanaCicloDto.mensaje`), `#4` (efecto sobre postulaciones ya recibidas al iniciar inscripciones), `#5` (si se debe mostrar la fecha de inicio de inscripciones de la universidad del postulante), `#6` (si se puede despublicar o editar un ciclo publicado con postulaciones), `#7` (si un cupo agotado cierra la ventana anticipadamente). *(Nota: `#3` cerrada en `C16`).*
- **HU-03.1**: `#1` (tipos de archivo y tamaño máximo permitidos por documento), `#2` (cargas simultáneas del mismo documento), `#3` (si el postulante puede reemplazar un documento ya cargado no rechazado), `#4` (credenciales reales de Firebase Storage de la Fundación, ver pendiente `D3`).
- **HU-03.2**: `#1` (qué roles adicionales pueden rechazar documentos), `#2` (regla de fecha límite de resubida respecto al cierre del ciclo), `#3` (transición automática o manual tras vencer fecha límite), `#4` (si se puede rechazar en `EnVerificacion` o `EnEvaluacion`), `#5` (múltiples rechazos del mismo documento).
- **HU-04.1**: `#1` (lista completa de reglas básicas de elegibilidad), `#2` (quién carga promedio manual, ver `#13`), `#3` (comportamiento si aún no existe promedio — S3 devuelve `pendientePromedio`), `#4` (sentido del umbral de ingreso), `#5` (listar todas las reglas incumplidas o solo la primera), `#6` (re-verificación tras corregir perfil, ver `#22`), `#7` (ejecución síncrona vs asíncrona perceptible).
- **HU-04.2**: `#1` (si Dirección también puede anular `NoElegible`), `#2` (plazo límite para anular).
- **HU-05.1**: `#1` (mensajes exactos al intentar retirar desde `NoElegible`, `Otorgada`, `Rechazada` o `Retirada`), `#2` (reversibilidad o nueva postulación al mismo ciclo tras retirar), `#3` (alerta activa ante intento sobre postulación ajena).
