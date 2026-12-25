# Integración del Equipo — S2 · Catálogo y Fondos (`Ascenso.S2.CatalogoFondos`)

Este documento registra los cambios que otros integrantes hicieron en S2 para conectar sus servicios, con los puntos exactos en el código. **S2 es de Jesús**: cualquier cambio aquí se le avisa antes de fusionar.

---

## `RF-25` · Publicar las condiciones de permanencia para S5 (`evaluar-cumplimiento-permanencia`, Sebas)

- **Qué cambia:** `ConfigurarCondicionesProgramaHandler` (`Application/CasosDeUso/Programas/ComandosPrograma.cs`, `HU-11.2`) escribe el evento `CondicionesPermanenciaConfiguradas.v1` en el Outbox **en la misma transacción** que el `Programa`. Es el mismo patrón que ya usa `ConfigurarCompromisoProgramaHandler` con `CompromisoRequerido.v1`.
- **Qué no cambia:** el dominio de `Programa` y `CondicionesPermanencia`, las validaciones de `HU-11.2`, la ruta `PUT /api/v1/programas/{programaId}/condiciones` y su respuesta. No hay migración.
- **Contrato:** `CondicionesPermanenciaConfiguradasV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs`. Es una foto completa del value object: promedio mínimo, si exige horas de servicio, horas, reportes exigidos, duración máxima de pausa, descripción de renovación y `ActualizadoEnUtc`.
- **Consumidores:** S5, que proyecta las condiciones en `s5_seguimiento.referencia_condiciones_programa` para evaluar el cumplimiento (`HU-25.1`). S4 podrá usar la pausa máxima y la renovación en `RF-27` y `RF-26` sin una versión nueva del evento.
- **Constructor:** el handler ahora recibe también `IEscritorOutboxCatalogo` e `IRelojNegocio`, que ya estaban registrados en la inyección de dependencias de S2.
- **Prueba:** `HU11_2_RF25_ConfigurarCondiciones_PublicaCondicionesPermanenciaConfiguradas_EnOutbox` en `tests/Ascenso.S2.CatalogoFondos.IntegrationTests/ProgramasBecasApiTests.cs`.
- **Pendiente:** los programas que configuraron sus condiciones antes de este cambio no publicaron el evento. S5 los ve "sin condiciones" hasta que el coordinador vuelva a guardar las condiciones del programa.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Contrato nuevo `CondicionesPermanenciaConfiguradasV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs` | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige acuerdo de todos (`openspec/config.yaml`). | **Pendiente** |
| 2 | Publicación del evento en S2 desde `ConfigurarCondicionesProgramaHandler` (`HU-11.2`), sin cambios de dominio, ruta ni migración | Jesús (dueño de S2) | El cambio vive en un servicio de otro integrante. | **Pendiente** |
| 3 | Relación **Fondos → Seguimiento** (*Customer / Supplier*) en el Context Map y entrada **DDD-16** en `docs/dominio/DDD_v3.3.md` | Todo el equipo | El DDD es un documento compartido; el cambio es aditivo y no toca agregados ni invariantes. | **Pendiente** |
| 4 | Campos `DuracionMaxPausaMeses` y `DescripcionRenovacion` dentro del evento, aunque S5 no los usa | Leonel y Sebas (S4, `RF-26` y `RF-27`) | Evitan una `v2` del evento cuando S4 los necesite. Si el equipo prefiere un evento mínimo, se quitan antes de fusionar. S4 ya consume `DuracionMaxPausaMeses` en `pausar-y-reactivar-beca` (`ProcesadorCondicionesPrograma`, RF-27; ver el acuerdo #3 de RF-27 en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`). | **Pendiente** |
| 5 | Contrato nuevo `PoliticaConsecuenciasConfiguradaV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs` | Todo el equipo | `Ascenso.Contracts` es compartido (`openspec/config.yaml`). | **Pendiente** |
| 6 | Cambio de dominio en `Programa`: value object `PoliticaConsecuencias`, enumeración `Consecuencia`, método `ConfigurarPoliticaConsecuencias`, migración `AgregarPoliticaConsecuencias` (2 columnas *nullable*) y rutas `GET`/`PUT /api/v1/programas/{programaId}/politica-consecuencias` | Jesús (dueño de S2) | Cambio de dominio en un servicio de otro integrante; la configuración de `HU-25.1` en `Programa` se acuerda entre el dueño del RF y Jesús (DDD §2.2). | **Pendiente** |
| 7 | Entrada **DDD-17** y ampliación de la relación **Becas ↔ Fondos** en `docs/dominio/DDD_v3.3.md` | Todo el equipo | El DDD es compartido; el cambio es aditivo. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## `RF-25` · Política de consecuencias del programa (`definir-politica-consecuencias`, Sebas)

- **Qué cambia:** `Programa` guarda la `PoliticaConsecuencias` (`Domain/Agregados/PoliticaConsecuencias.cs`): consecuencias contempladas (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`) y descripción. `Programa.ConfigurarPoliticaConsecuencias` exige condiciones de permanencia (`HU-25.1` FA-2), reemplaza la política completa, incrementa `Version` y registra `PoliticaConsecuenciasConfiguradaEvento`.
- **Casos de uso:** `ConsultarPoliticaConsecuenciasQuery` y `ConfigurarPoliticaConsecuenciasCommand` en `Application/CasosDeUso/Programas/ComandosPrograma.cs`. La configuración escribe `PoliticaConsecuenciasConfigurada.v1` en el Outbox en la misma transacción. No deja `RegistroDecision`, igual que `HU-11.2` y `HU-17.1`.
- **Autorización:** `PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias`. Dirección tiene alcance global; el coordinador accede solo a sus `ProgramasAsignados` (*fail closed*: sin lista no accede). Aplica a la lectura y a la escritura (`HU-25.1` E7), por eso la política **no** se agrega a `ProgramaDetalleDto`.
- **Rutas:** `GET` y `PUT /api/v1/programas/{programaId}/politica-consecuencias` en `Api/Program.cs`.
- **Migración:** `AgregarPoliticaConsecuencias`, con las columnas `politica_consecuencias_contempladas` (códigos separados por `||`) y `politica_consecuencias_descripcion` en `programas`.
- **Pruebas:** `PoliticaConsecuenciasDominioTests` (unitarias) y `PoliticaConsecuenciasApiTests` (integración). `ProgramasApiFactory` pasó de `private` a `internal` para reutilizarla, sin otro cambio.
- **Consumidor:** S4 (`aplicar-consecuencia-incumplimiento`). Los programas sin política no ofrecen ninguna consecuencia hasta que el coordinador la guarde.

---

## `RF-34` · Reporte consolidado institucional (S6, Sebas)

S2 publica `PeriodoAbierto.v1` al abrir un periodo, para que el reporte de S6 conozca **todos** los periodos del calendario y no solo el actual (`HU-34.1` FA-4). El cambio no toca el dominio, las rutas ni las migraciones. Ver `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Evento nuevo `PeriodoAbiertoV1` en `building-blocks/Ascenso.Contracts` (fila 1 de S6) | Todo el equipo | `Ascenso.Contracts` es compartido. | **Acordado (18-dic-2026, Jesús)** |
| 2 | Publicar `PeriodoAbierto.v1` por Outbox desde `AbrirPeriodoHandler`, en la misma transacción (fila 2 de S6) | Jesús | El cambio vive en S2. | **Acordado (18-dic-2026, Jesús)** |
| 3 | Migrar más adelante las proyecciones de `RF-33` a MongoDB y descontar `PagoFallido.v1`/`PagoDevuelto.v1` en su proyector (fila 7 de S6) | Jesús | Defecto y desviación de `ADR-07` detectados al planificar `RF-34`; fuera de este PR. | **Acordado (18-dic-2026, Jesús)** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## `RF-24` · Convenio vigente para el envío de reportes por API (`recibir-reportes-academicos-por-api`, `HU-24.3`, Sebas)

- **Qué cambia:** `RegistrarUniversidadAliadaHandler` y `ActualizarConvenioUniversidadHandler` (`Application/CasosDeUso/Universidades/ComandosUniversidad.cs`) publican `ConvenioUniversidadActualizado.v1` por Outbox, en la misma transacción. Reciben también `IEscritorOutboxCatalogo` e `IRelojNegocio`, ya registrados.
- **Qué no cambia:** el dominio, las rutas, sus respuestas ni las migraciones. El evento no lleva los términos del convenio ni el contacto designado.
- **Consumidor:** S5, que solo acepta reportes por API de universidades con la vía `API`.
- **Pendiente:** las universidades registradas antes de este cambio no publicaron el evento. S5 rechaza sus envíos hasta que se vuelva a guardar su convenio.
- **Prueba:** `HU14_1_RF24_RegistrarYActualizarConvenio_PublicaLaViaAcademicaSinElContacto`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Contrato `ConvenioUniversidadActualizadoV1` (fila 11 de S5) | Todo el equipo | `Ascenso.Contracts` es compartido. | **Pendiente** |
| 2 | Publicación del evento desde los dos handlers de universidades (fila 12 de S5) | Jesús | El cambio vive en S2. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de S5.

---

## `RF-38` · S4 consume `PeriodoMarcadoActual.v1` para activar las becas Renovada (`activar-becas-renovadas-al-iniciar-periodo`, Sebas)

- **Qué cambia en S2:** nada. `MarcarPeriodoActualCommand` ya publica `PeriodoMarcadoActual.v1` por el Outbox.
- **Qué hace S4:** al recibir el evento, una tarea en segundo plano pasa a *Activa* las becas *Renovada* para ese periodo (`HU-38.2`, regla «Al marcarse como actual el nuevo periodo, las becas *Renovada* para ese periodo vuelven a *Activa* (S4)»). Si dos periodos se marcan casi a la vez, S4 aplica solo el último según `occurredAtUtc` del sobre (`HU-38.2` E6).

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | S4 implementa la parte de S4 de `HU-38.2` y depende de que `occurredAtUtc` del sobre refleje el orden en que S2 marcó los periodos | Jesús (dueño de S2 y de `RF-38`) | La historia es de su RF; el orden entre dos marcas casi simultáneas se decide con ese dato. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## Periodo actual para el becario (`preparar-base-frontend-becas`, Sebas)

- **Qué se vio en el recorrido:** `GET /api/v1/periodos` responde `403` «Solo el personal interno autorizado puede consultar el calendario académico.» al becario y al postulante. La barra de la plataforma no puede mostrar «Periodo 2026-2», que Figma 09 sí muestra, y «Mi beca» muestra el rango de periodos de la beca en lugar del periodo en curso.
- **Qué no cambia:** este PR no toca S2. El frontend ya maneja el `403`: no muestra el periodo en la barra y usa el rango de la beca.

### Acuerdos pendientes con el equipo

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Si S2 deja leer solo el periodo actual (por ejemplo `GET /api/v1/periodos/actual`) a cualquier persona autenticada | Jesús | Figma 09 muestra el periodo actual al becario; hoy solo el personal interno puede consultar el calendario. | **Acordado y resuelto (25-dic-2026, Jesús)** — `GET /api/v1/periodos/actual` habilitado para cualquier usuario autenticado y fallback agregado en `frontend/src/lib/bff/periodo.ts`. |

---

## `RF-25` · Política de consecuencias en la vista del programa (`mostrar-permanencia`, `HU-25.1`, Sebas)

- **Sin cambios en el backend de S2.** El frontend consume `GET` y `PUT /api/v1/programas/{programaId}/politica-consecuencias` (`definir-politica-consecuencias`).
- **Sección propia:** `frontend/src/components/programas/PoliticaConsecuenciasSeccion.tsx` («Política de consecuencias», con su modal y el primario «Guardar política»). Solo la reciben el coordinador del programa y Dirección: con `403` o `404` la página no la pinta (E7).
- **Cambios mínimos en la vista de Jesús** (`frontend/src/components/programas/ProgramaDetalleVista.tsx` y `frontend/src/app/(app)/programas/[id]/page.tsx`): una prop y un `id`, sin cambios de estado ni de estilos.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Prop `seccionesAdicionales?: ReactNode` en `ProgramaDetalleVista`, pintada en la columna principal después de «Compromiso del becario». Es genérica: cualquier bloque (por ejemplo la ventana de renovación de `RF-26`) pasa su sección en un fragmento | Jesús (frontend de S2) | La vista es de Jesús; la política vive en la configuración del programa (`HU-25.1` paso 1) sin reescribir su vista. | **Pendiente** |
| 2 | `id="condiciones-permanencia"` en un `div` que envuelve su panel «Condiciones de permanencia» | Jesús | Con un programa sin condiciones, la sección remite a ellas con el ancla (`HU-25.1` E9). | **Pendiente** |
| 3 | `programas/[id]/page.tsx` carga en paralelo `GET …/politica-consecuencias` y pasa la sección por `seccionesAdicionales` | Jesús | Una sexta llamada en el `Promise.all` de su página. Con `403` o `404` no se pasa nada. | **Pendiente** |
| 4 | `rutaConfiguracionPrograma` del DTO es una ruta de la API y no de la interfaz: el frontend no la usa y remite con el ancla del punto 2 | Jesús | Si Jesús prefiere que S2 devuelva una ruta de la interfaz, se cambia el enlace. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo.
