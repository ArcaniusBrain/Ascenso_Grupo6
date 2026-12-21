# Design — `mostrar-desembolsos-pagos` (RF-19 · RF-20 · frontend)

## Context

- **Requisito previo:** `preparar-base-frontend-becas`. Este cambio usa sus decisiones sin redefinirlas:
  - unidades `rem` como tokens de Tailwind 4 (`text-h1`, `text-cuerpo`, `p-4`, `rounded-md`, `max-w-contenido`), sin `[Npx]` mayores de 2 px; mobile-first y usable desde 20 rem;
  - sesión con `X-Actor-Cedula`, `X-Actor-Universidad-Id` y `X-Actor-Programas`;
  - `/becas/[id]` con secciones declaradas en `lib/becas/secciones.ts` y el resumen `GET /api/v1/becas/{becaId}`;
  - componentes `TablaResponsive`, `ConfirmacionConCodigo`, `EscaleraDesembolsos`, `CampoArea` y `CampoFecha`, además de `Boton`, `Estado`, `SeccionPanel`/`FilaDato`, `Aviso`, `Modal`, `Campo`, `CampoSelect` y `CasillasCodigo`.
- **Molde:** `mostrar-reporte-institucional` (archivado el 17-dic-2026). Página de servidor más componente de cliente, BFF con `llamarBackendDesdeBff`, mensajes literales del backend (`ProblemDetails.detail`) y `403` sin datos. La lógica se prueba en `lib/`, porque Vitest corre en `node` sin `jsdom` (D7 del molde).
- **Dominio (DDD v3.3, S4):**
  - agregado `Beca`, con sus entidades `TramoBeca`, `Desembolso` y `Pago`, y versión explícita (ADR-16, ADR-25);
  - agregado `DatosPago`, con la cuenta cifrada (ADR-18, DDD-13) y la bitácora de consultas (DDD-12);
  - `RegistroDecision` por cada registro, confirmación, marca, resolución y cambio de datos de pago (ADR-12): `PAGO_REGISTRADO`, `PAGO_CONFIRMADO`, `PAGO_FALLIDO`, `PAGO_DEVUELTO` y `DATOS_PAGO_MODIFICADOS`;
  - eventos existentes, sin cambios: `PagoConfirmado.v1`, `PagoFallido.v1` y `PagoDevuelto.v1`;
  - OTP en S1 por operación, recurso y desafío (ADR-10, DDD-10, R4, R42). Llamada síncrona S4 → S1 de la lista cerrada (ADR-02).
- **Figma «ASCENSO — Diseño mejorado»** (`O6cSuVpUirhAEekNpwsH72`):
  - **10 · Finanzas — Confirmar desembolso con código** (`29:629`):
    - navegación de Finanzas «Desembolsos · Estado financiero · Datos de pago»;
    - franja «Desembolsos» con «Diciembre 2026, 2 programados por registrar»;
    - tabla Becario / Programa / Fecha prevista / Monto / Destinatario / Estado (*Programado*, *Con incidencia*, *Pagado*) con las acciones Registrar pago, Resolver y Ver detalle;
    - panel lateral «Confirmar desembolso»: Becaria, Monto, Fecha y método, Destinatario; «Ingresa el código de 6 dígitos que enviamos a tu correo. Vale 15 minutos.»; seis casillas; «Reenviar código»; Cancelar y «Confirmar desembolso»; «La confirmación queda en el registro de decisiones con tu usuario, la fecha y la hora.».
  - **09 · Becario — Mi beca** (`26:642`): pestañas Mi beca, Desembolsos, Reporte académico, Renovación, Datos de pago y Consultas, y la escalera de desembolsos.
    - Figma no dibuja el contenido de las pestañas «Desembolsos» y «Datos de pago». Se componen con `EscaleraDesembolsos`, `TablaResponsive`, `SeccionPanel`/`FilaDato`, `Aviso` y `ConfirmacionConCodigo`, con una superficie por idea y un botón primario por vista.

## Inventario de rutas (verificado en el código de `services/`)

Todas pasan por el BFF (`api/bff/[...path]`), que ya enruta `/api/v1/becas` y `/api/v1/desembolsos` a S4 y `/api/v1/otp` a S1. YARP tiene `s4-becas`, `s4-desembolsos` y `s1-otp`.

S4 no valida el token (`AddAuthentication()` sin esquema). Resuelve al actor solo por cabeceras:
- `CalendarioDesembolsosController` lee `X-Actor-Usuario-Id`, `X-Actor-Rol`, `X-Actor-Cedula` y `X-Actor-Programas`.
- `PagosDesembolsosController` y `DatosPagoController` (con `ActorHttpHelper`) leen además `X-Actor-Nombre`.

| Pantalla | Método y ruta | Rol que autoriza S4 | Entrada | Salida | Controlador y handler |
|---|---|---|---|---|---|
| Desembolsos de la beca | `GET /api/v1/becas/{becaId}/calendario-desembolsos` | `FINANZAS` (global o en `X-Actor-Programas`), becario titular por cédula, `COORDINADOR` del programa. Otro: `403 ACCESO_DENEGADO_CALENDARIO` | — | `CalendarioDesembolsosDto` (estado de la beca, modalidad, monto por periodo, `ProgramaConfigurado`, `PuedeEditar`, `MotivoNoEditable`, `Version`, `Tramos[]` con aprobado y programado, `Desembolsos[]` con `Pagos[]`) y `ETag` | `CalendarioDesembolsosController.Consultar`, `ConsultarCalendarioDesembolsosHandler` |
| Editor del calendario | `PUT /api/v1/becas/{becaId}/calendario-desembolsos` | `FINANZAS` | `{ codigoPeriodo, versionEsperada, desembolsos: [{ fechaPrevista, monto, moneda? }] }` (o `If-Match`) | `CalendarioDesembolsosDto`; `409 CONCURRENCIA_CALENDARIO`, `422 CALENDARIO_SUPERA_APROBADO`, `409 BECA_*` | `CalendarioDesembolsosController.Definir`, `DefinirCalendarioDesembolsosHandler` |
| Registrar pago | `POST /api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos` | `FINANZAS` | `{ fecha, monto, moneda?, metodo, destinatario: "becario"\|"universidad", operationId? }` | `201 PagoRegistradoRespuesta` (`pagoId`, `estado: Registrado`, `version`) | `PagosDesembolsosController.RegistrarPago`, `RegistrarPagoHandler` |
| Confirmar pago | `POST /api/v1/becas/{becaId}/pagos` | `FINANZAS` | `{ desembolsoId, pagoId, operationId, otp: { challengeId, codigo } }` | `PagoConfirmadoRespuesta`; `429 OTP_BLOQUEADO`, `503 OTP_NO_DISPONIBLE`, `409 DESEMBOLSO_YA_CONFIRMADO`, `BECA_REVOCADA`, `BECA_SUSPENDIDA` | `PagosDesembolsosController.ConfirmarPago`, `ConfirmarPagoHandler` (OTP `CONFIRMAR_PAGO`, recurso `desembolsoId`) |
| Marcar incidencia | `POST /api/v1/desembolsos/{desembolsoId}/marcar-incidencia` | `FINANZAS` | `{ tipo: "Fallido"\|"Devuelto", operationId }` | `IncidenciaRegistradaRespuesta` (autor, fecha, versión) | `MarcarIncidenciaDesembolsoHandler` (sin OTP) |
| Resolver | `POST /api/v1/desembolsos/{desembolsoId}/resolver` | `FINANZAS` | `{ descripcionResolucion, fechaNuevoPago, montoNuevoPago?, moneda?, metodoNuevoPago, destinatario, operationId, otp }` | `DesembolsoResueltoRespuesta` | `ResolverDesembolsoHandler` (OTP `RESOLVER_PAGO`, recurso `desembolsoId`) |
| Datos de pago (consulta) | `GET /api/v1/becas/{becaId}/datos-pago?motivo=` | Becario titular (sin auditoría) o `FINANZAS` (cada consulta se registra). Otro: `403` | `motivo` opcional | `DatosPagoDto` (cuenta enmascarada, última actualización, `PuedeModificar`, `Version`, `Consultas[]`); `404 DATOS_PAGO_NO_ENCONTRADOS` si no hay datos | `DatosPagoController.Consultar`, `ConsultarDatosPagoHandler` |
| Datos de pago (registro o cambio) | `PUT /api/v1/becas/{becaId}/datos-pago` | Solo el becario titular; `FINANZAS` recibe `403 SOLO_TITULAR_MODIFICA_DATOS_PAGO` | `{ titular, cedulaTitular, banco, tipoCuenta, numeroCuenta, telefonoPagoMovil?, bancoPagoMovil?, operationId, otp }` | `DatosPagoDto` | `GuardarDatosPagoHandler` (OTP `MODIFICAR_DATOS_PAGO`, recurso `becaId`) |
| Código de un solo uso | `POST /api/v1/otp/challenges` (S1) | Cualquier usuario autenticado (`X-Actor-Usuario-Id`) | `{ operacion, resourceId, canal }` | `{ challengeId, expiraEnUtc }`; reenviar invalida el desafío anterior (C14) | `Program.cs` de S1, `SolicitarDesafioOtpHandler` (lo usa `ConfirmacionConCodigo` de la base) |
| Resumen de la beca | `GET /api/v1/becas/{becaId}` | Lo define la base | — | Estado, programa, montos y titular | Base, design §5 |
| **Nueva:** bandeja de desembolsos | `GET /api/v1/desembolsos?desde=&hasta=&programaId=&estado=` | `FINANZAS` (global o en `X-Actor-Programas`). Otro: `403 ACCESO_DENEGADO_CALENDARIO` | Rango de fecha prevista obligatorio | `DesembolsoBandejaDto[]` (D2) | `BandejaDesembolsosController`, `ListarDesembolsosFinanzasHandler` |
| **Nueva:** calendarios por periodo | `GET /api/v1/becas/calendarios?periodo=&programaId=&soloIncompletos=` | `FINANZAS` (mismo alcance) | `periodo` obligatorio | `CalendarioBecaResumenDto[]` (D2) | `BandejaDesembolsosController`, `ListarCalendariosFinanzasHandler` |

## Pantallas por rol

| Rol | Dónde | Qué ve | Qué puede hacer | Botón primario |
|---|---|---|---|---|
| Becario titular | `/becas/[id]`, sección «Desembolsos» | Escalera, lista por periodo con fecha, monto, destinatario y estado (Programado, Aplazado, Pagado, Fallido, Devuelto, Cancelado) y total recibido | Solo consultar | Ninguno. La vista «Mi beca» conserva el suyo (renovación) |
| Becario titular | `/becas/[id]`, sección «Datos de pago» | Titular, banco, tipo de cuenta, cuenta enmascarada, pago móvil si existe, última actualización (autor y fecha) e historial de consultas | Registrar (si no tiene datos) o Modificar, con código | «Registrar datos de pago» o «Modificar datos de pago» |
| Coordinador del programa | `/becas/[id]`, sección «Desembolsos» | Lo mismo que el becario, más los pagos de cada desembolso | Solo consultar | Ninguno |
| Finanzas | `/desembolsos`, pestaña «Desembolsos» (Figma 10) | Tabla del mes con Becario, Programa, Fecha prevista, Monto, Destinatario y Estado; resumen «N programados por registrar» | Registrar pago, Confirmar, Resolver, Ver detalle (y desde el detalle, marcar incidencia) | En la tabla, ninguno (acciones por fila, secundarias). En el panel, «Confirmar desembolso» |
| Finanzas | `/desembolsos`, pestaña «Calendarios» | Becas del periodo con Becario, Programa, Estado, Aprobado y Programado | Abrir la beca | Ninguno |
| Finanzas | `/becas/[id]`, sección «Desembolsos» | El calendario, con los motivos de no edición | Editar el calendario por periodo y las mismas acciones de la bandeja | «Guardar calendario» |
| Finanzas | `/becas/[id]`, sección «Datos de pago» | Aviso de que la consulta queda registrada | «Consultar datos de pago» (lectura enmascarada) | «Consultar datos de pago» |
| Dirección, comité, enlace y postulante | — | Las secciones no se declaran para esos roles; por URL directa ven el `403` de S4 sin datos | — | — |

**Estados de cada vista:**
- **Cargando:** esqueleto de la tabla o de la sección con `aria-busy`, sin bloquear la navegación.
- **Vacío:**
  - bandeja: «No hay desembolsos para {mes} con estos filtros.»;
  - calendario del becario: «Todavía no hay desembolsos programados.»;
  - datos de pago del becario sin registro: «Aún no registraste tus datos de pago.» y el botón «Registrar datos de pago»;
  - Finanzas sin datos de pago del becario: el `detail` del `404` tal cual («El becario aún no tiene datos de pago registrados.»).
  - Los textos de vacío son de interfaz, no reglas de negocio.
- **Errores:**
  - se muestra el `detail` de `ProblemDetails` tal cual en un `Aviso`, para `403`, `404`, `409`, `422`, `429` y `503`;
  - el `403` no muestra ningún dato;
  - si el backend no responde, el aviso genérico del BFF.

## Decisions

### D1. Estructura de archivos (la de la base)

- `lib/contratos/s4-desembolsos.ts`: tipos copiados de los DTO de S4 y de `contracts/openapi.yaml`.
- `lib/desembolsos/`, con pruebas Vitest al lado:
  - `calendario.ts`: agrupar por periodo, desembolsos editables o fijos, total frente a aprobado, armado del `PUT`;
  - `estados.ts`: etiqueta y tono de cada estado, y acciones por estado;
  - `bandeja.ts`: filtros, rango del mes en UTC-4 y resumen «N programados por registrar»;
  - `pagos.ts`: armado de los cuerpos de registro, confirmación, marca y resolución, y `operationId`;
  - `datosPago.ts`: validación del formulario y armado del `PUT`, sin conservar el número en el estado tras enviar.
- `components/becas/secciones/SeccionDesembolsos.tsx` y `components/becas/secciones/SeccionDatosPago.tsx`, declaradas en `lib/becas/secciones.ts`:
  - `desembolsos`: roles `BECARIO`, `COORDINADOR` y `FINANZAS`;
  - `datos-pago`: roles `BECARIO` y `FINANZAS`.
- `components/desembolsos/`: `BandejaDesembolsosVista.tsx`, `CalendariosVista.tsx`, `EditorCalendario.tsx`, `FormularioRegistrarPago.tsx`, `FormularioResolver.tsx`, `ModalMarcarIncidencia.tsx` y `DetalleDesembolso.tsx`.
- `app/(app)/desembolsos/page.tsx`: página de servidor que valida la sesión y carga el primer mes. Entrada «Desembolsos» en `lib/navegacion.ts` con `rolesPermitidos: ["FINANZAS"]` y `rf: "RF-19 / RF-20"`.

### D2. Consultas mínimas nuevas en S4 (solo lectura, sin cargar agregados)

Siguen el molde de `ConsultaPausasBecaEfCore`: puerto en `Application/Puertos`, lectura EF `AsNoTracking` en `Infrastructure/Persistencia` con *joins* a las proyecciones locales `ReferenciasPersonas`, `ReferenciasProgramas` y `ReferenciasUniversidades` (ADR-05). No se lee el schema de otro servicio.

- **`GET /api/v1/desembolsos`**, `ListarDesembolsosFinanzasQuery`:
  - filtros: `desde` y `hasta` (obligatorios) sobre `FechaPrevista`, y `programaId` y `estado` opcionales;
  - salida `DesembolsoBandejaDto`: `DesembolsoId`, `BecaId`, `ProgramaId`, `ProgramaNombre`, `BecarioNombre`, `CodigoPeriodo`, `FechaPrevista`, `Monto`, `Moneda`, `Destinatario`, `DestinatarioNombre`, `Estado`, `EstadoBeca`, `TipoIncidencia?` y `PagoPendiente?` (`PagoId`, `Fecha`, `Monto`, `Metodo`);
  - orden: fecha prevista y nombre del becario.
- **`GET /api/v1/becas/calendarios`**, `ListarCalendariosFinanzasQuery`:
  - una fila por beca y tramo del `periodo` pedido: `BecaId`, `ProgramaId`, `ProgramaNombre`, `BecarioNombre`, `EstadoBeca`, `CodigoPeriodo`, `MontoAprobado`, `TotalProgramado` (sin cancelados, como `TramoCalendarioDto`) y `Moneda`;
  - con `soloIncompletos=true`, solo becas *Activa* con lo programado por debajo de lo aprobado.
- **Autorización:** `PoliticaAutorizacionCalendarioDesembolsos.EsFinanzasAutorizado`, aplicada como filtro: alcance global si no hay programas asignados y, si los hay, solo esos programas. Cualquier otro rol recibe `403` con `MensajesBeca.AccesoDenegadoCalendario`.
- **Alternativa descartada:** ampliar el historial de HU-18.1 al rol financiero. Es la pregunta abierta #1 de HU-18.1 en el Anexo B, y el historial no trae lo aprobado ni lo programado.
- **Alternativa descartada:** leer la bandeja de MongoDB en S6. Es lectura operativa de Finanzas sobre el estado vigente del agregado, y S6 no proyecta desembolsos individuales.

### D3. Flujo de registro y confirmación (HU-20.1)

1. «Registrar pago» abre `FormularioRegistrarPago` en el mismo panel lateral de Figma 10 (pantalla completa por debajo de `md`):
   - **Fecha:** `CampoFecha`, con la fecha prevista por defecto.
   - **Monto:** el del desembolso por defecto, editable.
   - **Método:** texto libre; la HU no fija una lista y no se inventa; el ejemplo de la HU va como sugerencia.
   - **Destinatario:** de solo lectura, el del calendario (`Becario: Luis` o `Universidad: UCAB`), porque el backend exige que coincida (pregunta abierta #2 de HU-20.1).
2. Al guardar, `POST …/pagos`. Con `201`, el mismo panel pasa a `ConfirmacionConCodigo`:
   - operación `CONFIRMAR_PAGO`, recurso `desembolsoId`;
   - resumen con Becaria, Monto, «Fecha y método» y Destinatario, la nota del registro de decisiones y el botón primario «Confirmar desembolso».
3. Si el desembolso ya tiene un pago *Registrado* (dato `PagoPendiente`), la fila ofrece «Confirmar» y abre directamente el paso 2.
4. **`operationId`:** uno por apertura del panel (`crypto.randomUUID()`), reutilizado en los reintentos de esa apertura. Así el backend devuelve el mismo resultado si la red repite la petición.
5. **R42:** si el backend responde `CONFIRMACION_NO_COMPLETADA` o cualquier error después de aceptar el código, la vista limpia las casillas y pide un código nuevo. Los rechazos previos al consumo (estado de la beca, presupuesto o doble pago) conservan el código, porque S4 valida antes de consumirlo.
6. Al terminar, la bandeja y el calendario se recargan (la versión de `Beca` cambió).

### D4. Incidencias y resolución (HU-20.2)

- «Marcar como fallido o devuelto» solo aparece en el detalle de un desembolso *Pagado*. Abre `ModalMarcarIncidencia` con dos opciones excluyentes y un botón de tono de aviso, porque la acción es irreversible.
  - Si no se elige tipo, la vista muestra «Indica si el desembolso fue fallido o devuelto.», el literal de HU-20.2 FA-1, igual al de `MensajesBeca`, y no envía.
- «Resolver» abre `FormularioResolver`:
  - descripción (`CampoArea`), fecha, monto (por defecto el del desembolso), método y destinatario de solo lectura;
  - sin descripción, «Describe cómo se resolvió el desembolso.» (HU-20.2 FA-2) sin pedir código;
  - con el formulario completo, `ConfirmacionConCodigo` (`RESOLVER_PAGO`, recurso `desembolsoId`) y un solo `POST /resolver` con el formulario y el código.
- `DetalleDesembolso` lista los pagos del desembolso con quién y cuándo los registró y confirmó, la marca (tipo, autor y fecha) y la resolución (descripción, autor y fecha).

### D5. Editor del calendario (HU-19.1)

- Solo si `PuedeEditar`. Si no, y el actor es `FINANZAS`, se muestra `MotivoNoEditable` tal cual en un `Aviso`. Al becario y al coordinador no se les muestra el motivo de edición.
- Un periodo a la vez, elegido entre `Tramos`. Encabezado con la modalidad (`etiquetaModalidadPago`), el monto del periodo y «Programado X de Y aprobados».
- **Filas fijas** (no `Programado`, o `Programado` con un pago *Registrado*): se muestran sin edición. **Filas editables:** fecha (`CampoFecha`) y monto. Se pueden agregar y quitar filas.
- El total que calcula la vista es solo informativo. Decide el backend, y su mensaje (`CALENDARIO_SUPERA_APROBADO`) se muestra tal cual.
- **Guardar** envía solo las filas editables con `versionEsperada = Version`. Con `409 CONCURRENCIA_CALENDARIO`, muestra el `detail`, recarga el calendario vigente y conserva lo escrito para que la persona reintente (HU-19.1 Escenario 12).

### D6. Datos de pago (HU-20.3)

- **Becario:**
  - Carga con `GET`; un `404` significa «sin datos» y muestra «Registrar».
  - El formulario pide titular, cédula del titular, banco, tipo de cuenta, número de cuenta y pago móvil opcional, como en el backend. La lista sigue abierta (Anexo B #7).
  - Banco y tipo de cuenta son texto libre, porque no hay una lista fijada.
  - El número de cuenta nunca se precarga y se borra del estado al enviar o cancelar.
  - Confirmación con `ConfirmacionConCodigo` (`MODIFICAR_DATOS_PAGO`, recurso `becaId`). Cancelar no envía nada (Escenario 7).
- **Finanzas:**
  - Sin carga automática, porque cada `GET` de Finanzas deja una entrada en la bitácora (DDD-12).
  - El botón «Consultar datos de pago» hace el `GET` con `motivo=Consulta para pagar desde la beca` y muestra los datos y el historial de consultas.
  - Nunca se ofrecen «Registrar» ni «Modificar».
- **Motivo de no modificación:** S4 agrega `MotivoNoModificable` a `DatosPagoDto` (`MensajesBeca.BecaRevocadaNoModificaDatosPago` o `BecaConcluidaNoModificaDatosPago`) para que la vista muestre el texto del sistema (Escenarios 4 y 5).
  - Con `404` y una beca *Revocada* o *Concluida* según el resumen de la base, no se ofrece «Registrar».

### D7. Nombre del actor (`X-Actor-Nombre`)

- El BFF agrega `X-Actor-Nombre: encodeURIComponent(sesion.nombreCompleto)` en `llamarBackendDesdeBff`.
- `ActorHttpHelper` de S4 lo decodifica con `Uri.UnescapeDataString` y lo recorta.
- Se codifica porque los nombres llevan tildes y Kestrel solo admite cabeceras ASCII.
- **Alternativa descartada:** que S4 consulte el nombre a S1. Sería una llamada síncrona fuera de la lista cerrada (ADR-02).
- Es la misma confianza en cabeceras que ya tienen `X-Actor-*`. La verificación de la firma del token en el gateway es el acuerdo 17 de S5 y un *Non-Goal* de la base.

### D8. El pago registrado se conserva al editar el calendario

- En `Beca.ProgramarDesembolsos`, los desembolsos *Programado* con un pago *Registrado* pasan a contarse en `totalConservado` y no se eliminan.
- Es una corrección de dominio sin migración: el modelo persistido no cambia.
- Aplica la regla de HU-19.1 de conservar lo ya ejecutado: HU-20.1 paso 2 registra un desembolso «efectivamente realizado».

### D9. Formato y tiempo

- Montos con `formatearMoneda` (`$ 500`, separador de miles venezolano) y fechas con `formatearFechaCorta` (`15 dic 2026`).
- El mes de la bandeja y la fecha por defecto se calculan en UTC-4 (R20) en `lib/desembolsos/bandeja.ts`, con el reloj inyectado en las pruebas.

## Huecos del backend encontrados

| # | Hueco | Servicio y dueño | Qué hace este cambio |
|---|---|---|---|
| H1 | No existe una lista de desembolsos de varios becarios para la tabla de Figma 10 | S4 (Leonel y Sebas) | **Lo resuelve:** `GET /api/v1/desembolsos` (D2), con pruebas |
| H2 | Finanzas no puede listar becas para definir su primer calendario (HU-18.1 excluye al rol financiero) | S4 (Leonel y Sebas) | **Lo resuelve:** `GET /api/v1/becas/calendarios` (D2), con pruebas |
| H3 | El BFF no envía `X-Actor-Nombre`; S4 guarda el identificador como nombre del autor | BFF (frontend) y S4 | **Lo resuelve:** cabecera codificada y decodificación en `ActorHttpHelper` (D7) |
| H4 | Editar el calendario elimina el desembolso con un pago registrado pendiente de confirmar | S4 (Leonel y Sebas) | **Lo resuelve:** corrección de dominio con prueba unitaria (D8) |
| H5 | `DatosPagoDto` no dice por qué no se puede modificar | S4 (Leonel y Sebas) | **Lo resuelve:** `MotivoNoModificable` (D6) |
| H6 | `POST /api/v1/otp/challenges` deserializa `operacion` y `canal` como números (no tiene `JsonStringEnumConverter`), aunque el contrato los declara como texto | S1 (Jesús) | **Acuerdo pendiente** en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` y aviso a la base, dueña de `ConfirmacionConCodigo`. No se implementa aquí. Mientras no se resuelva (o la base no envíe los valores numéricos), pedir el código falla con `400`: la vista muestra el `detail` de S1 tal cual y no ofrece confirmar. Registrar el pago y marcar incidencias, que no piden código, siguen funcionando |
| H7 | Elegir el canal del código (correo o SMS): S1 lo pide en cada desafío y no guarda una preferencia | S1 (Jesús) y base | Lo decide `ConfirmacionConCodigo` en la base; este cambio solo le pasa la operación y el recurso |
| H8 | `CalendarioDesembolsosDto` entrega al becario los nombres del personal que registró cada pago | S4 | No bloquea: la vista del becario no los muestra. Se anota en `INTEGRACION_EQUIPO.md` por si el equipo prefiere omitirlos en el DTO |

## Risks / Trade-offs

- **Archivos compartidos con otros bloques:**
  - `lib/becas/secciones.ts` (dos entradas: `desembolsos` y `datos-pago`) y `lib/navegacion.ts` (una entrada: `desembolsos`): una línea por bloque; los conflictos son triviales al rebasar;
  - `DetalleBeca`: no se toca; las secciones se agregan solo por declaración;
  - `lib/bff/proxy.ts`: lo cambia también la base (cabeceras nuevas). La línea de `X-Actor-Nombre` va junto a las de la base; si la base ya se fusionó, se rebasa sin conflicto de lógica.
- **Otros bloques que usan `EscaleraDesembolsos` o el resumen de la beca** (por ejemplo, el del estado financiero de RF-23): este cambio no modifica componentes de la base. Si hace falta un ajuste, se pide en la base.
- **La pestaña «Estado financiero» de la navegación de Figma 10 es de RF-23**, de otro bloque. «Datos de pago» de esa navegación no se hace como página propia: no hay una consulta de datos de pago de varios becarios, y cada lectura queda auditada. Finanzas los consulta desde la beca (D6). Es una desviación consciente de Figma.
- **El cambio de dominio de D8 toca el agregado de Leonel.** Es una regla más estricta y no cambia el esquema. Se avisa en `INTEGRACION_EQUIPO.md` de S4.
- **`Version` de `Beca` cambia con cualquier pago:** un editor de calendario abierto mientras alguien registra un pago recibirá `409`. Es el comportamiento correcto; la vista recarga y conserva lo escrito.

## Open Questions (Anexo B)

- **#4d (reenvío del código, HU-20.1 #1, HU-20.2 #2, HU-20.3 #4).** El equipo la cerró en C14 (`pendientes-v1.3.md`): reenviar invalida el código anterior. S1 ya lo aplica. Sigue abierto si hay límite o espera entre reenvíos; la vista no impone ninguno.
- **#7 (campos de los datos de pago, HU-20.3 #2).** La vista usa los campos que implementa el backend (la propuesta del equipo) y marca como obligatorios los que exige el backend: titular, banco, tipo de cuenta y número de cuenta.
- **#29b (resolver un fallido de una beca *Inactiva*, HU-20.2 #4).** La vista ofrece «Resolver» y muestra lo que responda el backend.
- **HU-19.1 #1 y HU-20.1 #3 (fecha dentro del periodo).** La vista no valida la fecha contra el periodo.
- **HU-19.1 #4 y #2 del cliente (alcance del rol financiero).** La bandeja respeta `X-Actor-Programas` como el resto de S4: global si no vienen programas.
- **HU-20.1 #2 (destinatario distinto de la modalidad).** La vista lo muestra de solo lectura, como exige hoy el backend.
- **HU-20.2 #1 y #3 (otras formas de resolver, y volver a marcar un desembolso resuelto).** Solo se ofrece el nuevo pago. Si el backend permite marcar un desembolso resuelto, la vista lo ofrece porque vuelve a estar *Pagado*.
- **HU-20.3 #1 (auditoría de lectura).** Se mantiene; si el cliente la retira, la consulta de Finanzas podría cargarse sola.
