# Design

## Context

`frontend/` opera como un BFF ligero en Next.js 15.5 App Router (`ADR-28`) con sesión sellada en cookies `HttpOnly` (`ascenso_session`), proxy hacia YARP o microservicios en `src/app/api/bff/[...path]/route.ts`, clientes `llamarApiBff` (navegador) y `obtenerDelServicio` (Server Components), navegación centralizada en `src/lib/navegacion.ts` + `BarraNavegacion.tsx`, y librería visual compartida exclusivamente en `src/components/ui/` (tokens Figma, `rem`/`em`, responsive desde `20 rem` / `320 px`).

Estado real verificado en `main`:
- **S6 — Notificaciones y recordatorios (`RF-29`, `RF-30`):** ya implementado y fusionado en `services/Ascenso.S6.ComunicacionesReporteria` (`NotificacionesEndpoints.cs`, `ConfiguracionNotificaciones.cs`, `DespachoNotificaciones.cs`, `ModelosNotificaciones.cs`).
- **S6 — Consultas (`RF-32`) y Hub en tiempo real:** `contracts/openapi.yaml` define `/api/v1/consultas` y `gateway/Ascenso.Gateway/appsettings.json` ya enruta `/api/v1/notificaciones/{**catch-all}`, `/api/v1/consultas/{**catch-all}` y `/hubs/{**catch-all}` hacia `cluster-s6`. Sin embargo, en `main` actual `ConsultasEndpoints.cs` y `NotificacionesHub` (`/hubs/comunicaciones`) aún no están fusionados, ni existe `openspec/specs/consultas/spec.md`.
- **BFF actual (`frontend/src/app/api/` y `src/lib/bff/router.ts`):** `PREFIJOS_SERVICIOS` ya mapea `/api/v1/notificaciones` y `/api/v1/consultas` a `S6`, pero `resolverDestinoBackend` bloquea cualquier ruta fuera de `/api/v1/*` con `403 RUTA_BACKEND_NO_PERMITIDA` y no existe ninguna ruta para negociar/emitir el token de corta vida para WebSocket hacia `/hubs/comunicaciones` descrito en `ADR-28 §4`.
- **Pruebas existentes sensibles a navegación:** `frontend/src/lib/bff/router.test.ts` (línea 82) valida el listado exacto de `filtrarNavegacionPorRoles(["BECARIO"])` y `frontend/src/lib/navegacion.test.ts` valida la distribución y activación de la barra.

## Goals / Non-Goals

**Goals:**
- Entregar contratos tipados, lógica pura testeada en Vitest, navegación y vistas web completas dentro de `frontend/` para `RF-29`, `RF-30` (`/notificaciones`) y `RF-32` (`/consultas`, `/consultas/[id]`).
- Cumplir estrictamente `ADR-28` (sin `localStorage`/`sessionStorage`, cookies `HttpOnly`, sin exponer JWT principal al navegador), `ADR-16`/`ADR-25` (concurrencia optimista `409`), `R20` (UTC-4 hasta 23:59), `R30` (becas `Inactiva` habilitadas para consulta) y `R44` (consulta sin sujeto obligatorio según excepción v1.3).
- Reutilizar exclusivamente componentes de `frontend/src/components/ui/` con unidades `rem`/`em` y soporte desde `20 rem` (`320 px`) sin scroll horizontal.
- Implementar el cliente de tiempo real para `/hubs/comunicaciones` sobre el protocolo SignalR JSON con `WebSocket` nativo sin añadir dependencias a `frontend/package.json`, con reconsulta autoritativa vía API al reconectar y degradación limpia.

**Non-Goals:**
- Modificar `services/`, `gateway/`, `building-blocks/`, `contracts/`, `Directory.Packages.props` o `frontend/package.json`.
- Implementar el backend de `ConsultasEndpoints.cs` o `NotificacionesHub` en S6 (pertenece a su propio cambio en S6).
- Implementar `RF-31` (avisos al comité evaluador) o `RF-40` (panel de indicadores en tiempo real).

## Modelo de dominio y ADR aplicables

- **Agregados y modelos del DDD (`docs/dominio/DDD_v3.3.md`):**
  - `ConfiguracionNotificacionPrograma` (S6): canales activos (`Correo` obligatorio e irremovible, `Sms` opcional) y `DiasAnticipacionRecordatorio` (`int > 0`).
  - `RegistroEnvio` (S6): trazabilidad por destinatario, `EstadoEnvio` (`PENDIENTE`, `ENTREGADO`, `FALLIDO`), `LoteId`, `Intentos`, `DetalleError`, clave de idempotencia.
  - `Consulta` (S6): raíz de agregado con `Version` explícita (`ADR-25`), `EstadoConsulta` (`ABIERTA`, `RESPONDIDA`, `CERRADA`), colección de `Mensaje` (autor, rol, contenido en texto plano, fecha UTC) y `SujetoRef` opcional (`POSTULACION` | `BECA`, `R44`).
- **Eventos de integración:** este cambio no crea ni modifica eventos de integración en `Ascenso.Contracts` ni rutas de `openapi.yaml`/`openapi-interno.yaml`; únicamente consume las APIs públicas documentadas vía BFF.
- **ADR aplicables:**
  - `ADR-02`: S6 es dueño de notificaciones y consultas; `frontend/` consume solo rutas públicas `/api/v1/*` vía BFF (S2, S3, S4, S6) sin añadir llamadas síncronas interservicios.
  - `ADR-11`: bloqueo estricto de `/internal/*` en el BFF.
  - `ADR-16` y `ADR-25`: control de concurrencia optimista mediante `versionEsperada` en responder/cerrar consulta (`409 Conflict`).
  - `ADR-20`: correo electrónico como canal mínimo irremovible y canales adicionales configurables por programa.
  - `ADR-28`: Next.js App Router como BFF con cookies `HttpOnly`, prohibición de tokens en `localStorage`/`sessionStorage`, y §4 sobre conexión WebSocket SignalR por YARP (`/hubs/comunicaciones`) con token de corta vida y reconsulta autoritativa vía API al reconectar.

## Brecha detectada en el BFF para WebSocket (`ADR-28 §4`)

Al inspeccionar `frontend/src/app/api/` y `frontend/src/lib/bff/router.ts`, se identificaron tres hechos técnicos relevantes:
1. **Ausencia de emisión de token de corta vida en el BFF:** `frontend/src/app/api/auth/` solo implementa `login`, `logout`, `session`, `2fa/verificar` y `2fa/reenviar`. Ninguna ruta emite un token de corta vida para autenticar el handshake WebSocket hacia YARP (`/hubs/comunicaciones`).
2. **Restricción de Next.js App Router y `router.ts`:** los Route Handlers de Next.js (`src/app/api/bff/[...path]/route.ts`) no soportan proxy de upgrade WebSocket, y `resolverDestinoBackend` rechaza cualquier ruta que no comience por `/api/v1/` con `403 RUTA_BACKEND_NO_PERMITIDA`.
3. **Resguardo de seguridad de `ADR-28 §2`:** exponer el `accessToken` principal de `ascenso_session` al JavaScript del navegador para pasarlo en `?access_token=` debilitaría la protección contra XSS de `ADR-28 §2`. Por tanto, el BFF **no** debe filtrar el JWT principal de sesión al cliente.

**Resolución dentro de `frontend/`:**
- Incorporar una ruta de servidor en el BFF `GET /api/auth/tiempo-real` (`Cache-Control: no-store`) que verifique la sesión `HttpOnly` en servidor y resuelva la configuración del canal en tiempo real:
  - Si el entorno configura un emisor de token efímero dedicado (p. ej. `ASCENSO_WS_TOKEN_URL` o endpoint futuro de S1/S6) y una URL pública del hub (`ASCENSO_WS_HUB_URL`, p. ej. `wss://<gateway>/hubs/comunicaciones`), el BFF solicita/entrega `{ disponible: true, urlHub, tokenCorto, expiraEnUtc }` únicamente en memoria del cliente (nunca en `localStorage` ni `sessionStorage`).
  - Mientras ese emisor de token efímero no esté configurado en el entorno o YARP/S6 no exponga `/hubs/comunicaciones`, el BFF responde `200 { disponible: false, motivo: "CANAL_TIEMPO_REAL_NO_CONFIGURADO" }` sin exponer el `accessToken` principal.
- El cliente SignalR del navegador (`signalrCliente.ts`) acepta el estado `disponible: false` y degrada limpiamente: mantiene un indicador discreto de estado de conexión y ofrece actualización automática moderada/manual vía `GET /api/bff/api/v1/consultas/{id}` sin errores bloqueantes ni llamadas fallidas en bucle.

## Decisions

### D1 · Contratos tipados en `frontend/src/lib/contratos/s6-comunicaciones.ts`
- Se crea un archivo dedicado `frontend/src/lib/contratos/s6-comunicaciones.ts` (sin alterar ni romper `s6.ts`, siguiendo la convención de `s6-fondos-auditoria.ts` y `s6-linea-tiempo.ts`).
- **Notificaciones y recordatorios (`RF-29`, `RF-30`, alineado con `NotificacionesEndpoints.cs` y `ConfiguracionNotificaciones.cs`/`DespachoNotificaciones.cs`):**
  - `CanalNotificacionTipo = "Correo" | "Sms"` (soportando serialización string/enum de S6).
  - `EstadoEnvioNotificacion = "PENDIENTE" | "ENTREGADO" | "FALLIDO"`.
  - `ConfiguracionNotificacionProgramaDto`: `programaId`, `correoActivo`, `canalesAdicionales`, `canalesActivos`, `diasAnticipacionRecordatorio`, `version`, `actualizadoEnUtc`.
  - `ActualizarCanalesNotificacionRequest`: `{ incluirCorreo: boolean; canalesAdicionales: CanalNotificacionTipo[] }`.
  - `ActualizarRecordatoriosProgramaRequest`: `{ diasAnticipacion: number[] }`.
  - `IniciarEnvioMasivoCicloRequest`: `{ programaId: string; cicloId: string; nombreCiclo: string; hito: string; destinatarios?: DestinatarioEnvioMasivoDto[] | null; loteId?: string | null }` (admite `destinatarios: null` para que S6 resuelva los destinatarios desde su correlación del ciclo elegido en `GET /api/v1/ciclos`).
  - `ResultadoEnvioMasivoDto`: `loteId`, `totalDestinatarios`, `enviosEncolados`, `omitidosPorIdempotencia`.
  - `ReintentarEnviosFallidosRequest` / `ResultadoReintentoLoteDto` (`loteId`, `enviosReencolados`).
  - `GET /api/v1/notificaciones/registros` devuelve directamente `RegistroEnvioDto[]` (`id`, `programaId`, `destinatarioId`, `destinatarioDireccion`, `hito`, `anticipacionDias`, `sujetoId`, `canal`, `loteId`, `estado`, `intentos`, `detalleError`, `creadoEnUtc`, `entregadoEnUtc`).
- **Consultas (`RF-32`, alineado 1-a-1 con el contrato `3b25e3a` de `ConsultasEndpoints.cs` / `NotificadorTiempoRealSignalR`):**
  - `EstadoConsulta = "ABIERTA" | "RESPONDIDA" | "CERRADA"`.
  - `TipoSujetoConsulta = "POSTULACION" | "BECA"`.
  - `SujetoConsultaDto`: `{ tipo: TipoSujetoConsulta; referenciaId: string }`.
  - `MensajeConsultaDto`: `{ mensajeId: string; autorUsuarioId: string; autorRol: string; texto: string; enviadoEnUtc: string }`.
  - `ResumenConsultaDto`: `{ consultaId: string; autorUsuarioId: string; programaId: string | null; asunto: string; estado: EstadoConsulta | string; sujeto: SujetoConsultaDto | null; version: number; creadaEnUtc: string; actualizadaEnUtc: string; cerradaEnUtc: string | null }` (el nombre legible del programa se resuelve en `frontend/` vía S2 `GET /api/v1/programas`).
  - `DetalleConsultaDto`: extiende `ResumenConsultaDto` añadiendo `mensajes: MensajeConsultaDto[]`.
  - `BandejaConsultasPaginadaDto`: `{ items: ResumenConsultaDto[]; pagina: number; tamanoPagina: number; total: number }`.
  - `RegistrarConsultaRequest`: `{ asunto: string; mensaje: string; sujeto: SujetoConsultaDto | null; programaId?: string | null }`.
  - `ResponderConsultaRequest`: `{ texto: string; versionEsperada?: number }`.
  - `CerrarConsultaRequest`: `{ versionEsperada?: number }`.
  - `AvisoConsultaTiempoRealDto`: payload de tiempo real emitido por `NotificadorTiempoRealSignalR` en los eventos `ConsultaCreada`, `RespuestaRegistrada` y `ConsultaCerrada`.

### D2 · Poblamiento de referencias propias para crear consulta (`HU-32.1`, `R30`, `R44`)
- Al cargar `/consultas` en el servidor, el cargador consulta en paralelo únicamente las fuentes públicas compatibles con el rol:
  - Si el usuario tiene rol `POSTULANTE` (o ambos): `obtenerDelServicio("/api/v1/postulaciones", ...)`.
  - Si el usuario tiene rol `BECARIO` (o ambos) y `sesion.cedula` está presente en la sesión sellada del BFF (`leerSesionServidor()`, sin exponer `cedula` al navegador): `obtenerDelServicio(\`/api/v1/becas/historial?cedula=${encodeURIComponent(sesion.cedula)}\`, ...)` usando `HistorialBecasResponse` de `s4-becas.ts` — incluyendo becas en estado `Inactiva` (`R30`, `HU-32.1 Esc. 8`).
- Si cualquiera de las dos fuentes responde `403`, `404` o lista vacía (o si `sesion.cedula` no está informada), se trata como colección vacía sin bloquear ni romper la vista (`HU-32.1 Esc. 4`).
- El formulario ofrece:
  1. Todas las postulaciones y becas propias disponibles (`HU-32.1 Esc. 7 y 8`), construyendo `sujeto: { tipo, referenciaId }` y `programaId`.
  2. La opción explícita **"Consulta general (sin postulación ni beca)"** enviando `sujeto: null`, conforme a la excepción acordada de `R44` (v1.3).
  3. Si el usuario no tiene ninguna postulación ni beca y selecciona el modo vinculado (o si el backend responde el rechazo de `HU-32.1 Esc. 3`), la vista muestra el aviso literal `"Para enviar una consulta necesitas tener una postulación o una beca."`. Si elige vincular pero no selecciona un elemento, muestra `"Elige la postulación o beca a la que se refiere tu consulta."`.

### D3 · Navegación global y botón de campana en `BarraNavegacion.tsx`
- En `frontend/src/lib/navegacion.ts` (`SECCIONES_PLATAFORMA`), respetando el orden global (uso diario primero, configuración al final):
  - `consultas` (`etiqueta: "Consultas"`, `href: "/consultas"`, `rolesPermitidos: ["POSTULANTE", "BECARIO", "COORDINADOR"]`, `rf: "RF-32"`): ubicado inmediatamente después de `ofertas` (visible en el flujo diario del postulante, becario y coordinador).
  - `notificaciones` (`etiqueta: "Notificaciones"`, `href: "/notificaciones"`, `rolesPermitidos: ["COORDINADOR"]`, `rf: "RF-29 / RF-30"`): ubicado junto a las herramientas operativas del coordinador (después de `historial-becas` y antes de la configuración de catálogo `programas`).
- En `BarraNavegacion.tsx`, el botón de campana (`aria-label="Notificaciones"`):
  - Para `COORDINADOR`: navega a `/notificaciones` (`Link` o `router.push("/notificaciones")`).
  - Para `POSTULANTE` o `BECARIO`: navega a `/consultas` con `title="Consultas y comunicaciones"`.
  - Para otros roles sin pantalla propia de comunicaciones: mantiene el botón no disruptivo sin navegar a una ruta prohibida.
- Se actualizan `frontend/src/lib/navegacion.test.ts` y la aserción de `BECARIO` en `frontend/src/lib/bff/router.test.ts` para reflejar `consultas` y `notificaciones` sin romper ninguna prueba existente.

### D4 · Texto plano anti-XSS en consultas (`HU-32.1 Esc. 5`)
- Todos los campos de texto libre (`asunto`, `mensaje`, `texto` de respuestas) se validan y normalizan en un módulo puro (`frontend/src/lib/comunicaciones/textoPlano.ts`) que conserva el contenido literal (sin ejecutar ni interpretar HTML) y se renderizan exclusivamente como nodos de texto de React (`whitespace-pre-wrap break-words`), prohibiendo `dangerouslySetInnerHTML`, `innerHTML` o librerías de Markdown sin sanitizar.

### D5 · Concurrencia optimista `409 Conflict` al responder o cerrar (`HU-32.2 Esc. 7`, `ADR-25`)
- Cada solicitud `POST /api/v1/consultas/{id}/responder` y `POST /api/v1/consultas/{id}/cerrar` envía `versionEsperada` tomada del `DetalleConsultaDto` vigente.
- Si S6 devuelve HTTP `409` (`ErrorApiAscenso.status === 409`), la vista:
  1. Muestra un `Aviso` claro informando que otro coordinador actualizó la consulta.
  2. Reconsulta automáticamente `GET /api/v1/consultas/{id}` para refrescar el hilo y la `version` vigente.
  3. Mantiene intacto el borrador escrito por el coordinador para que pueda revisar las respuestas nuevas y reenviar sin perder su texto.

### D6 · Cliente liviano SignalR JSON sobre `WebSocket` sin nuevas dependencias (`ADR-28 §4`)
- Se crea `frontend/src/lib/comunicaciones/signalrCliente.ts` con implementación mínima del protocolo SignalR JSON v1:
  - Separador de tramas: `\x1e`.
  - Handshake inicial: `{"protocol":"json","version":1}\x1e`.
  - Manejo de tramas entrantes: tipo `1` (`Invocation`) alineado a los 3 eventos reales de `NotificadorTiempoRealSignalR` (`ConsultaCreada`, `RespuestaRegistrada` y `ConsultaCerrada`, con payload `AvisoConsultaTiempoRealDto`), tipo `6` (`Ping` con respuesta `{"type":6}\x1e`) y tipo `7` (`Close`).
  - Invocación saliente tipo `1` para suscribirse/desuscribirse al grupo de la consulta (`UnirseAConsulta`, `SalirDeConsulta`).
  - Reconexión automática con backoff exponencial acotado (p. ej. 1s, 2s, 4s, 8s, 15s) y callback obligatorio `alReconectar` que dispara `GET /api/bff/api/v1/consultas/{id}` para reconsultar el estado autoritativo (`ADR-28 §4`).
  - Cero uso de `localStorage` o `sessionStorage` (verificable en pruebas unitarias).
  - Inyección de fábrica de `WebSocket` para pruebas deterministas en Vitest sin red real.

### D7 · Vistas, componentes UI y adaptabilidad (`frontend-base-bff/spec.md`)
- Rutas en App Router bajo `src/app/(app)/`:
  - `notificaciones/page.tsx`: Server Component que valida rol `COORDINADOR`, carga los programas del coordinador desde S2 (`GET /api/v1/programas`) y la configuración/registros iniciales del programa seleccionado desde S6, y monta `PanelNotificaciones.tsx`.
  - `consultas/page.tsx`: Server Component que valida rol (`POSTULANTE`, `BECARIO`, `COORDINADOR`), carga la bandeja paginada (`GET /api/v1/consultas`) y las referencias propias (`S3`/`S4`), y monta `BandejaConsultas.tsx`.
  - `consultas/[id]/page.tsx`: Server Component que carga el detalle (`GET /api/v1/consultas/{id}`) manejando `403` (`"No tienes permiso para gestionar este programa."`) y `404`, y monta `HiloConsulta.tsx`.
- Todos los controles usan exclusivamente `src/components/ui/` (`SeccionPanel`, `Boton`, `Campo`, `CampoArea`, `CampoSelect`, `Aviso`, `AvisoFranja`, `Estado`, `TablaResponsive`, `Modal`, `Avatar`), con unidades en `rem`/`em` y sin scroll horizontal desde `20 rem` (`320 px`).

### D8 · Cobertura de pruebas unitarias Vitest
- `frontend/src/lib/comunicaciones/notificaciones.test.ts`: validación de canales (correo fijo + error literal), días de anticipación (`0`, `-3`, decimales, duplicados, orden), mapeo de estados `PENDIENTE`/`ENTREGADO`/`FALLIDO`, y contratos de envío masivo/reintento selectivo.
- `frontend/src/lib/comunicaciones/consultas.test.ts`: validaciones de creación (referencias propias, beca `Inactiva` R30, sin sujeto R44, vacío, sin referencias), tolerancia a `403`/vacíos de S3/S4, texto plano anti-XSS (`<script>`), y manejo de `409 Conflict` con recarga y preservación de borrador.
- `frontend/src/lib/comunicaciones/signalrCliente.test.ts`: handshake JSON `\x1e`, recepción de eventos de consulta, ping/pong, reconexión con reconsulta autoritativa vía API, degradación limpia cuando `disponible: false`, y verificación de ausencia total de `localStorage`/`sessionStorage`.
- Actualización de `frontend/src/lib/navegacion.test.ts` y `frontend/src/lib/bff/router.test.ts`.

## Preguntas abiertas del Anexo B

Se registran aquí sin inventar comportamiento en `specs/`, conforme a `openspec/config.yaml`:

- **General #2 (`HU-37.1` y áreas 6/7):** ¿Qué puede ver y hacer cada rol? (Tabla completa de permisos de coordinador, evaluador, administrador financiero, Dirección y enlace universitario.)
- **`HU-29.1`:**
  - ¿Qué canales adicionales al correo se ofrecerán definitivamente para los hitos (SMS, push, mensajería)? *(S6 implementa hoy `Correo` y `Sms`.)*
  - Al desactivarse un canal adicional, ¿se avisa a quienes lo tenían activo o simplemente dejan de llegar?
  - ¿Quién además del coordinador del programa puede configurar los canales (p. ej. Dirección en programas sin coordinador)?
  - ¿Un envío fallido se reintenta automáticamente y con qué política, o queda para resolución manual?
  - ¿Puede el postulante o becario elegir sus canales adicionales o es decisión exclusiva del programa?
  - ¿Por qué canal recibe un usuario interno los avisos automáticos del módulo?
- **`HU-29.2`:**
  - ¿Qué tiempo de respuesta máximo se considera aceptable durante un envío masivo?
  - ¿Cuántos reintentos y con qué espaciado se aplican antes de marcar un envío como definitivamente fallido, y quién ve esa lista?
  - ¿Cuál es el volumen máximo esperado de destinatarios por ciclo?
- **`HU-30.1`:**
  - ¿La anticipación configurada es un valor único por programa para los tres tipos de plazo o puede variar por tipo?
  - ¿Existe fecha límite propia para la carga original de documentos obligatorios distinta del cierre de convocatoria por universidad?
  - ¿A qué hora del día (UTC-4) se dispara el recordatorio dentro de su día de anticipación?
  - ¿Quién además del coordinador puede configurar la anticipación de recordatorios?
  - ¿Debe recibir recordatorio una beca en estado *Suspendida* (incluida pausa)?
- **`HU-32.1`:**
  - ¿Se permite enviar una consulta asociada a una postulación en estado final (*Retirada*, *Rechazada*, *No elegible*) o beca final (*Concluida*, *Revocada*)?
  - ¿Existe límite de longitud o adjuntos para el mensaje de una consulta?
  - ¿Puede el postulante o becario editar o eliminar una consulta ya enviada?
  - ¿Las consultas generan notificación al coordinador por los canales de RF-29 o solo aparecen en su bandeja?
  - ¿Cuál es el texto exacto del aviso cuando se intenta enviar una consulta vacía? *(Actualmente FA-2 solo indica pedir escribir el mensaje; mientras se cierra, la vista muestra un aviso claro sin bloquear el contrato.)*
- **`HU-32.2`:**
  - ¿Puede el postulante o becario cerrar su propia consulta?
  - ¿Una consulta respondida o cerrada vuelve a abierta si la persona escribe de nuevo, o abre una consulta nueva?
  - ¿Qué debe ver exactamente el segundo coordinador ante un conflicto de concurrencia cuando otro acaba de responder o cerrar?
  - ¿Qué otros roles internos además del coordinador pueden responder o cerrar consultas?
  - ¿El historial de una consulta es inmutable como RF-35 o admite depuración?

## Risks / Trade-offs

- **Desfase temporal con backend RF-32 en `main`:** Mientras `ConsultasEndpoints.cs` y `NotificacionesHub` no se fusionen en `main`, las vistas `/consultas` y `/consultas/[id]` recibirán `404`/`503` si se prueban contra el S6 actual de `main`. *Mitigación:* las vistas y cargadores manejan explícitamente respuestas no disponibles con avisos claros y toda la lógica de contratos, validaciones, concurrencia `409` y cliente SignalR queda verificada mediante pruebas unitarias deterministas en Vitest.
- **Brecha de token corto WebSocket en BFF (`ADR-28 §4`):** Sin un emisor de token efímero en backend, el BFF no debe entregar el `accessToken` principal al navegador. *Mitigación:* `GET /api/auth/tiempo-real` abstrae la negociación y permite degradación limpia con reconsulta API hasta que S1/S6 expongan el intercambio de token corto, manteniendo cumplimiento estricto de `ADR-28`.
- **Sensibilidad de pruebas existentes de navegación:** Agregar `consultas` afecta la lista exacta de `BECARIO` en `router.test.ts`. *Mitigación:* se incluye su actualización explícita en `tasks.md` y se corre la suite completa `npm test`, `npm run typecheck` y `npm run build` en `frontend/`.
