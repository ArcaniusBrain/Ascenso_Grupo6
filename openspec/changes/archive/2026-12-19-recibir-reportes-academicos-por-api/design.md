# Design

## Context

Ver `proposal.md` para la motivación. Estado actual en `main`:

- `ReporteAcademico.Registrar` ya valida los datos, calcula la entrega tardía y es append-only. `OrigenReporte` ya incluye `API_UNIVERSIDAD`.
- `contracts/openapi.yaml` ya documenta `POST /api/v1/universidades/{universidadId}/reportes-academicos` y `GET …/lotes/{loteId}`, sin implementar. La secuencia está en `24_secuencia_universidad.mmd`.
- `referencia_universidades` solo se llena con la siembra de desarrollo: S2 no publica los convenios. `PeriodoAbierto.v1` sí existe (RF-34), pero S5 no lo consume.
- **Ni el gateway ni los servicios verifican la firma de los tokens.** Los servicios toman el actor de las cabeceras `X-Actor-*`, que el BFF escribe y el gateway reenvía tal como llegan.

## Goals / Non-Goals

**Goals:**
- Cumplir HU-24.3 de punta a punta, reutilizando el registro de reportes de HU-24.1 y HU-24.2.
- Que ningún sistema externo pueda enviar datos en nombre de una universidad.

**Non-Goals:**
- Verificar el token en las demás rutas. Es un problema de todo el sistema, se acuerda con Jesús y va en otro cambio.
- Pantallas para asignar códigos o ver alertas: van en el plan de frontend.
- Alta y baja de clientes desde la plataforma (`ClienteApiUniversidad` en S1). Se hacen en Keycloak; quién las gestiona sigue abierto (Anexo B HU-24.3 #1).
- Reclasificar a mano un estado de matrícula. El reporte es inmutable y ninguna HU lo define.

## Decisions

1. **Autenticación con JWT Bearer, solo en las rutas del lote.** Un esquema propio, `UniversidadApi`, valida firma (JWKS de Keycloak), emisor, audiencia `ascenso-api` y el permiso `universidad.reportes.crear`. La universidad sale de la claim `universidad_id`, que Keycloak fija por cliente, y debe coincidir con la de la URL; si no, `403`. Estas rutas no leen `X-Actor-*`. Sin `Auth:Authority` configurado responden `401`.
   - No es el esquema por defecto: las rutas del BFF no cambian.
   - *Alternativa descartada:* leer el token sin verificar la firma, como hace `ValidadorScopeInternoOtp` en S1. Sirve en la red privada, no para un emisor externo.
2. **Recepción duradera y proceso aparte (N7).** El `POST` guarda el lote, sus filas y `LoteAcademicoRecibido.v1` en el Outbox en una transacción, y responde `202`. Un consumidor propio (`s5.lotes-academicos`, Inbox) lo procesa en páginas de 100 filas. El evento es interno de S5 y solo lleva `universidadId` y `loteId`.
   - `LoteReportes` es un registro técnico de recepción, no un agregado nuevo del DDD.
3. **Una transacción por reporte.** Cada `ReporteAcademico` se confirma con su `RegistroDecision` `REPORTE_ACADEMICO`, `ReporteAcademicoRegistrado.v1`, `DecisionRegistrada.v1` y el resultado de su fila. Si el proceso se cae, continúa con las filas pendientes sin duplicar.
   - El autor es la cuenta de servicio de la universidad (`sub` del token) con rol `API_UNIVERSIDAD`.
4. **El código identifica a la persona, no a la beca (R40, C2).** `codigos_estudiante` relaciona `(universidad, código)` con la persona becaria, y la fila registra un reporte por cada beca suya en esa universidad. La fila queda `REGISTRADO` si se registró al menos uno. Corrige el texto «→ BecaId» de los contratos; se anota como DDD-23.
   - El enlace lo asigna con `PUT /api/v1/seguimiento/universidad/becarios/{becaId}/codigo-estudiante`. Se guarda quién y cuándo. No es una decisión sobre la beca: no deja `RegistroDecision`.
   - El código se compara sin espacios en los extremos y sin distinguir mayúsculas.
5. **Fecha de recepción.** La entrega tardía se calcula con la hora del `POST`, no con la del proceso.
6. **Reenvíos.**
   - Mismo `loteId` y mismo contenido: la misma aceptación, sin reprocesar. Mismo `loteId` con otro contenido: `409`. La clave es `(universidadId, loteId)`.
   - Otro lote con un reporte ya recibido por API para esa beca y periodo: la fila se rechaza. Lo garantiza un índice único parcial sobre los reportes de origen `API_UNIVERSIDAD`.
   - Un reporte previo del becario o del enlace no impide registrar el de la API: las tres vías coexisten, como ya decidió `registrar-reporte-academico`.
7. **Convenio.** S2 publica `ConvenioUniversidadActualizado.v1` (`UniversidadId`, `Nombre`, `ViaDatosAcademicos`, `ActualizadoEnUtc`) al registrar o actualizar una universidad, y S5 lo proyecta descartando fotos viejas. Solo la vía `API` habilita el envío; `MANUAL` o una universidad desconocida responden `403` con el texto de HU-24.2 FA-1: «El convenio con esta universidad no incluye intercambio de datos académicos.»
   - El DDD solo admite `API` o `MANUAL` (cambio #9), así que el convenio «sin intercambio» de la HU equivale aquí a no tener la vía `API`.
8. **Periodos.** S5 consume además `PeriodoAbierto.v1`. Hoy solo conoce los periodos marcados como actuales y rechazaría otros que sí están registrados.
9. **Contrato del lote.** En cada fila solo `codigoEstudiante` es obligatorio. `ResultadoLote` agrega `fila` (posición en el envío) y `estadoMatriculaReconocido`. Un código desconocido y un becario de otra universidad dan el mismo motivo: «El código de estudiante no corresponde a un becario de esta universidad.»
10. **Matrícula (ADR-29).** `ClasificadorEstadoMatricula` recibe sinónimos por universidad desde la configuración, que se suman al diccionario general. La alerta se consulta en `GET /api/v1/seguimiento/alertas-matricula-no-reconocida` (coordinador: sus programas; enlace: su universidad).
11. **Gateway.** Ruta nueva `/api/v1/universidades/{universidadId}/reportes-academicos/{**catch-all}` → `cluster-s5`, con más prioridad que `s2-universidades`.

Eventos nuevos: `ConvenioUniversidadActualizado.v1` (S2 → S5, versión 1) y `LoteAcademicoRecibido.v1` (S5 → S5, versión 1, ya catalogado). No hay llamadas síncronas nuevas. No contradice ningún ADR.

## Risks / Trade-offs

- [El enlace no cargó los códigos] → todas las filas se rechazan con su motivo; las otras dos vías siguen disponibles.
- [Universidades registradas antes de este cambio] → S5 no conoce su convenio hasta que se vuelva a guardar en S2, igual que con las condiciones de permanencia. Se documenta.
- [Envíos muy grandes] → máximo configurable, 1000 filas por envío por defecto. Es un límite técnico provisional; ninguna fuente fija uno.
- [Keycloak caído] → las claves quedan en caché; sin ellas la ruta responde `401` y la universidad reintenta con el mismo `loteId`.

## Migration Plan

Migración EF Core `AgregarLotesPorApi` en `s5_seguimiento`: tablas `lotes_reportes`, `lotes_reportes_filas` y `codigos_estudiante`, fecha de actualización en `referencia_universidades` e índice único parcial en `reportes_academicos`. Es aditiva. Para revertir, se retira la ruta del gateway; los reportes registrados se conservan.

## Open Questions

Todas del Anexo B HU-24.3. Ninguna bloquea el cambio:

- #1: quién emite y revoca las credenciales. Provisional: el administrador, en Keycloak (ADR-09, ADR-19).
- #2: formato y frecuencia acordados con cada universidad. Provisional: el lote de la arquitectura v1.3.
- #3: reportes de becas *Suspendidas* o terminadas. Provisional: se registran, como en HU-24.1 y HU-24.2.
- #4: qué fuente prevalece si difieren. Provisional: coexisten y cada reporte se evalúa por separado (RF-25). R35 indica preferir la API, pero no qué hacer con el otro reporte.
