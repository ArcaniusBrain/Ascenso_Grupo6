# Design

## Context

Este cambio implementa `RF-20` (`HU-20.1`, `HU-20.2`, `HU-20.3`: registro y confirmación de desembolsos con `OTP`, resolución de desembolsos fallidos o devueltos y gestión cifrada y auditada de datos de pago del becario) dentro de `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/`, ver `proposal.md` - Why).

### Activos existentes que se reutilizan
- Agregado raíz `Beca` (`Domain/Agregados/Beca.cs`) con `Version` explícita (`ADR-16`, `ADR-25`), `TramoBeca`, `Desembolso` (`RF-19`), `Suspension` (`RF-21`), `Revocar` (`RF-22`), `Compromiso` (`RF-17`) y `ExigirDesembolsosPermitidos()`.
- `IValidadorOtp` y `ValidadorOtpS1Http` (`POST /internal/v1/otp/validar-y-consumir`, llamada privada `S4 -> S1`, timeout 3 s, fail closed, idempotente por `operationId`, `ADR-02`, `ADR-10`, `DDD-10`).
- `UnidadTrabajoBecasEfCore` y `UnidadAtomicaDecisiones` (`RegistroDecision` + `OutboxMessage` en la misma transacción, `ADR-12`, `ADR-13`).
- `PoliticaAutorizacionCalendarioDesembolsos` (`FINANZAS` global o acotado a `ProgramasAsignados`, `BECARIO` titular, `COORDINADOR` asignado).
- `RelojSistemaCaracas` (`IRelojNegocio`, zona fija `UTC-4`, `ADR-17`, `R20`).
- Contratos de eventos ya definidos en `Ascenso.Contracts`: `PagoConfirmadoV1`, `PagoFallidoV1`, `PagoDevueltoV1`, y catálogo `TipoDecision` / `TipoSujeto` / `TipoOperacionSensible` en `Ascenso.SharedKernel`.

## Goals / Non-Goals

**Goals:**
- Incorporar la entidad interna `Pago` dentro de `Desembolso` / `Beca` (`DDD_v3.3 §11b, §15.4, §15.5`) con separación estricta de dos pasos en `HU-20.1` (`Registrado` -> `Confirmado`), marca inmutable de incidencias (`Fallido` | `Devuelto`) y resolución mediante nuevo `Pago` en `HU-20.2`.
- Reemplazar el stub `Beca.TotalDesembolsado => 0m` por la suma real de pagos en estado `Confirmado` vigentes (excluyendo `Fallido` y `Devuelto`), conectando directamente con `Beca.MontoNoDesembolsado()` de `RF-22`.
- Proteger consistencia bajo concurrencia mediante `Beca.Version` (`ADR-25`) frente a doble confirmación simultánea (`HU-20.1` E7) y revocación concurrente (`HU-20.1` E6), validando en una misma transacción estado de beca, compromiso, coincidencia de destinatario con el calendario (`R9`), tope del `TramoBeca` y presupuesto aprobado del programa (proyección local en `s4_becas`).
- Incorporar el agregado raíz `DatosPago` (`DDD_v3.3 §11a`, `DDD-12`, `DDD-13`) con `CuentaBancaria`, `NumeroCuentaCifrado` detrás del puerto `ICifradorDatosPago` (`D5`, `ADR-18`), presentación siempre enmascarada (`****1234`) y bitácora de lectura dedicada `s4_becas.bitacora_consultas_datos_pago`.
- Actualizar rutas y esquemas en `contracts/openapi.yaml` y documentar la integración en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.

**Non-Goals:**
- No ejecutar transferencias bancarias reales (la plataforma solo registra pagos realizados externamente).
- No modificar `S1`, `S2`, `S3`, `S5`, `S6`, `Ascenso.SharedKernel` ni `Ascenso.Contracts`.
- No añadir nuevas llamadas síncronas interservicios fuera de la lista cerrada del `ADR-02` (se reutiliza exclusivamente `S4 -> S1` para `OTP`).
- No implementar formas alternativas de resolución de fallidos (ej. anulación sin nuevo pago) ni validación de fechas por periodo universitario mientras permanezcan abiertas en Anexo B.

## Decisions

### 1. Dominio (`Ascenso.S4.Becas.Domain`)
- **`EnumsBeca.cs`**: agregar `EstadoPago { Registrado, Confirmado, Fallido, Devuelto }` y `TipoIncidenciaPago { Fallido, Devuelto }` (`DDD_v3.3 §11b, §15.5`).
- **`Pago.cs`**: entidad interna (`Entidad<Guid>`) dentro de `Desembolso` / agregado `Beca`:
  - Propiedades: `Id`, `Fecha (DateOnly)`, `Monto (Dinero)`, `Metodo (string)`, `Destinatario (DestinatarioDesembolso)`, `Estado (EstadoPago)`, `RegistradoPorUsuarioId`, `RegistradoPorNombre`, `RegistradoEnUtc`, `ConfirmadoPorUsuarioId?`, `ConfirmadoPorNombre?`, `ConfirmadoEnUtc?`, `TipoIncidencia (TipoIncidenciaPago?)`, `IncidenciaRegistradaPorUsuarioId?`, `IncidenciaRegistradaPorNombre?`, `IncidenciaRegistradaEnUtc?`, `DescripcionResolucion (string?)`, `PagoAnteriorId (Guid?)`.
  - Métodos internos `Confirmar(...)`, `MarcarIncidencia(...)`: un pago `Fallido` o `Devuelto` nunca se reescribe (`DDD_v3.3 §15.5`); resolver crea un nuevo `Pago` enlazado por `PagoAnteriorId`.
- **`Desembolso.cs`**: añade colección privada `_pagos` (`IReadOnlyCollection<Pago> Pagos`) y parámetro opcional final `IEnumerable<Pago>? pagos = null` en el constructor para mantener compatibilidad con `RF-19` y todas las pruebas existentes. Expone métodos internos `RegistrarPago(...)`, `ConfirmarPago(...)`, `MarcarIncidencia(...)` y `ResolverIncidencia(...)`.
- **`Beca.cs`**:
  - **`TotalDesembolsado`:** suma de `p.Monto.Cantidad` para todo `Pago` con `p.Estado == EstadoPago.Confirmado` en `_desembolsos` (los `Registrado`, `Fallido` y `Devuelto` no cuentan como pagados; `MontoNoDesembolsado()` en `RF-22` queda conectado automáticamente).
  - **`ExigirDesembolsosPermitidos()`:** amplía la guarda para cubrir también `Concluida` e `Inactiva` (además de `Suspendida`, `Revocada`, `CompromisoPendiente` y `Otorgada`).
  - **`RegistrarPago(desembolsoId, fecha, monto, metodo, destinatario, actorUsuarioId, actorNombre, ahoraUtc)` (`HU-20.1`):**
    1. Exige estado `Activa` y compromiso firmado si aplica (`CompromisoPendiente` → `COMPROMISO_PENDIENTE` `"El becario no ha firmado el compromiso que exige el programa."`).
    2. Valida `metodo` no vacío (`METODO_DESEMBOLSO_OBLIGATORIO` `"Indica el método del desembolso."`), `monto.Cantidad > 0` (`DESEMBOLSO_MONTO_INVALIDO`), moneda igual al tramo y `destinatario == desembolso.Destinatario` (`DESTINATARIO_NO_COINCIDE_MODALIDAD`, decisión confirmada sobre Anexo B `HU-20.1 #2`, `R9`).
    3. Exige `desembolso.Estado == EstadoDesembolso.Programado` y sin pago previo `Registrado` ni `Confirmado` (`PAGO_PENDIENTE_EXISTENTE` / `DESEMBOLSO_YA_CONFIRMADO`).
    4. Verifica que `(suma Confirmado + Registrado en el periodo) + monto.Cantidad <= tramo.MontoAprobado.Cantidad`; si supera → `PAGO_SUPERA_APROBADO` `"Este desembolso supera lo aprobado en la oferta para {periodo} ({aprobado})."`.
    5. Agrega `Pago` en `EstadoPago.Registrado`, llama `IncrementarVersion()` y registra evento interno `PagoRegistrado`.
  - **`ValidarConfirmacionPago(desembolsoId, pagoId?)` / `ConfirmarPago(...)` (`HU-20.1`):**
    1. Valida estado de beca antes y después de `OTP`:
       - `Revocada` → `BECA_REVOCADA` `"La beca fue revocada. No se puede confirmar el desembolso."`
       - `Suspendida` → `BECA_SUSPENDIDA` (`MensajesBeca.DesembolsosEnPausa`)
       - `Inactiva` → `BECA_INACTIVA` (`MensajesBeca.DesembolsosBecaInactiva`)
       - `Concluida` → `BECA_CONCLUIDA` (`MensajesBeca.DesembolsosBecaConcluida`)
       - `Otorgada` / compromiso pendiente → `COMPROMISO_PENDIENTE` o `BECA_NO_ACTIVA`.
    2. Si el desembolso ya está `Pagado` o el pago ya está `Confirmado` → `DESEMBOLSO_YA_CONFIRMADO` `"Este desembolso ya fue confirmado."`.
    3. Localiza el pago en `EstadoPago.Registrado` (por `pagoId` si se indica, o el pendiente del desembolso) y valida `(suma Confirmado del periodo) + pago.Monto.Cantidad <= tramo.MontoAprobado.Cantidad`.
    4. Pasa el pago a `Confirmado`, el desembolso a `EstadoDesembolso.Pagado`, llama `IncrementarVersion()` y registra `PagoConfirmado`.
  - **`MarcarIncidenciaDesembolso(desembolsoId, tipoIncidencia, actorUsuarioId, actorNombre, ahoraUtc)` (`HU-20.2`):**
    1. Si `tipoIncidencia` es nulo/inválido → `TIPO_INCIDENCIA_OBLIGATORIO` `"Indica si el desembolso fue fallido o devuelto."`.
    2. Si el desembolso ya está en `EstadoDesembolso.ConIncidencia` → `DESEMBOLSO_YA_MARCADO_INCIDENCIA` `"Este desembolso ya está marcado como fallido o devuelto."` sin alterar autor ni fecha previos.
    3. Exige que exista un `Pago` en `EstadoPago.Confirmado` asociado al desembolso.
    4. Marca ese pago como `Fallido` o `Devuelto` con autor/nombre/fecha, pasa el desembolso a `EstadoDesembolso.ConIncidencia`, llama `IncrementarVersion()` y registra `PagoFallido` o `PagoDevuelto`.
  - **`ValidarResolucionDesembolso(...)` / `ResolverDesembolso(...)` (`HU-20.2`):**
    1. Exige `descripcionResolucion` no vacía (`DESCRIPCION_RESOLUCION_OBLIGATORIA` `"Describe cómo se resolvió el desembolso."`), `metodo` no vacío (`METODO_DESEMBOLSO_OBLIGATORIO`), `monto.Cantidad > 0` y `destinatario == desembolso.Destinatario`.
    2. Valida estado de beca (bloqueando `Revocada` con `"La beca fue revocada. No se puede confirmar el desembolso."`, `Concluida` con `MensajesBeca.DesembolsosBecaConcluida`, `Suspendida` con `MensajesBeca.DesembolsosEnPausa`, `Inactiva` con `MensajesBeca.DesembolsosBecaInactiva`, `Otorgada`).
    3. Exige `desembolso.Estado == EstadoDesembolso.ConIncidencia`.
    4. Suma únicamente pagos en estado `EstadoPago.Confirmado` del periodo (excluyendo `Fallido` y `Devuelto`) + nuevo monto `<= tramo.MontoAprobado.Cantidad`; si supera → `PAGO_SUPERA_APROBADO` `"Este desembolso supera lo aprobado en la oferta para {periodo} ({aprobado})."`.
    5. Crea nuevo `Pago` en `EstadoPago.Confirmado` con `DescripcionResolucion` y `PagoAnteriorId`, pasa el desembolso a `EstadoDesembolso.Pagado`, llama `IncrementarVersion()` y registra `PagoConfirmado`.
- **Agregado raíz `DatosPago` (`Domain/Agregados/DatosPago.cs`, `CuentaBancaria.cs`, `NumeroCuentaCifrado.cs`, `ConsultaDatosPago.cs`, `Domain/Repositorios/IDatosPagoRepository.cs`, `DDD_v3.3 §11a`):**
  - `DatosPago : RaizDeAgregado<Guid>` con `BecarioId (Guid)`, `Cuenta (CuentaBancaria)`, `UltimaActualizacionPorUsuarioId`, `UltimaActualizacionPorNombre`, `UltimaActualizacionEnUtc` y `_consultas` (`IReadOnlyCollection<ConsultaDatosPago>`).
  - `CuentaBancaria` (`Value Object`): `Titular`, `CedulaTitular (Cedula)`, `Banco`, `TipoCuenta`, `Numero (NumeroCuentaCifrado)`, `TelefonoPagoMovil?`, `BancoPagoMovil?`.
  - `NumeroCuentaCifrado` (`Value Object`, `DDD-13`): almacena `ValorCifrado` + `UltimosDigitos` (4 caracteres) y expone `Enmascarado()` (`****1234`). Valida que `ValorCifrado` no sea vacío ni igual a un número de cuenta sin cifrar observable.
  - `DatosPago.Registrar(...)` y `DatosPago.Cambiar(...)` actualizan `Cuenta`, registran autor/fecha, incrementan `Version` (`ADR-25`) y emiten evento interno `DatosPagoRegistrados` / `DatosPagoModificados`.
  - `DatosPago.RegistrarConsulta(usuarioId, usuarioNombre, rol, motivo, ahoraUtc)` (`DDD-12`) crea una entrada append-only `ConsultaDatosPago`.
- **Alternativa descartada:** modelar `Pago` como agregado independiente de `Beca` o registrar auditoría de lectura en `RegistroDecision`. Descartadas porque `Beca.Version` debe resolver de forma atómica pagos vs. revocaciones/suspensiones (`DDD-07`, `§16.4d`), y `DDD-12` prescribe explícitamente una bitácora de lectura propia en `S4` distinta de `RegistroDecision`.

### 2. Application (`Ascenso.S4.Becas.Application`)
- **Puertos (`Application/Puertos/`):**
  - `IConsultaPresupuestoProgramaDesembolso`: consulta en la proyección local de `s4_becas` (`PresupuestoAprobado` de `referencia_programas` + suma real de `pagos_beca` en estado `Confirmado` del programa + `DesembolsadoBase`). Si `PresupuestoAprobado.HasValue && TotalDesembolsadoPrograma + monto > PresupuestoAprobado.Value` → `EXCEDE_PRESUPUESTO_PROGRAMA` `"El desembolso excede el presupuesto aprobado del programa."`. Se valida antes de consumir `OTP` y se revalida justo antes de confirmar la transacción.
  - `ICifradorDatosPago` (`D5`, `ADR-18`): `NumeroCuentaCifrado Cifrar(string numeroCuentaPlano)` y `string Descifrar(NumeroCuentaCifrado cifrado)`.
  - Ampliar `IBecaRepository`: agregar `ObtenerPorDesembolsoIdAsync(Guid desembolsoId, CancellationToken ct)` y `ExisteDecisionConOperacionAsync(TipoDecision tipo, TipoSujeto tipoSujeto, Guid sujetoId, Guid operationId, CancellationToken ct)`.
  - Ampliar `IDatosPagoRepository` (en `Domain.Repositorios`): `ObtenerPorBecarioAsync(Guid becarioId, CancellationToken ct)`, `AgregarAsync(DatosPago datosPago, CancellationToken ct)`, `AgregarConsultaAsync(ConsultaDatosPago consulta, CancellationToken ct)` (para persistencia append-only de lecturas sin necesidad de incrementar `Version` de escritura).
  - Ampliar `ActorActual`: añadir `string? Nombre = null` opcional al final (compatibilidad con todas las llamadas existentes) para asentar el nombre legible del actor en marcas, resoluciones y bitácora.
  - `IValidadorOtp` (`ValidadorOtpS1Http`): reutilizar para `CONFIRMAR_PAGO` (`recursoId = desembolsoId`), `RESOLVER_PAGO` (`recursoId = desembolsoId`) y `MODIFICAR_DATOS_PAGO` (`recursoId = becaId`), traduciendo `OTP_INVALIDO` en cada handler al literal de su HU (`"El código no es válido. No se confirmó el desembolso."` en `HU-20.1`/`20.2` y `"El código no es válido. No se modificaron los datos de pago."` en `HU-20.3`).
- **Autorización (`PoliticaAutorizacionCalendarioDesembolsos` y nueva `PoliticaAutorizacionDatosPago`):**
  - Pagos (`Registrar`, `Confirmar`, `MarcarIncidencia`, `Resolver`): exclusivo de `FINANZAS` (global o acotado a `ProgramasAsignados`).
  - Consulta calendario/pagos: `FINANZAS`, `BECARIO` titular (solo su beca) y `COORDINADOR` asignado.
  - Datos de pago: escritura (`GuardarDatosPagoCommand`) **exclusiva del becario titular** (`ACCESO_DENEGADO_DATOS_PAGO`, bloquea explícitamente a `FINANZAS`, coordinadores y terceros becarios); lectura (`ConsultarDatosPagoQuery`) permitida al becario titular y a `FINANZAS` autorizado sobre el programa de la beca.
- **Casos de uso:**
  - `RegistrarPagoCommand` / `Handler`: sin `OTP`, llama `beca.RegistrarPago(...)`, persiste `RegistroDecision` (`PAGO_REGISTRADO`, `TipoSujeto.BECA`) vía `IUnidadTrabajoBecas`.
  - `ConfirmarPagoCommand` / `Handler`: idempotente por `operationId` (`PAGO_CONFIRMADO`), prevalida dominio + presupuesto antes del `OTP`, consume `OTP` `CONFIRMAR_PAGO`, revalida presupuesto, ejecuta `beca.ConfirmarPago(...)`, persiste `RegistroDecision` (`PAGO_CONFIRMADO`) + Outbox `PagoConfirmado.v1` en una transacción. Si `UnidadTrabajo` lanza `ExcepcionConflictoConcurrencia`, recarga la beca desde `IBecaRepository` para devolver `"La beca fue revocada. No se puede confirmar el desembolso."` (`HU-20.1` E6) o `"Este desembolso ya fue confirmado."` (`HU-20.1` E7) cuando corresponda, o el conflicto de concurrencia exigiendo nuevo código (`R42`).
  - `MarcarIncidenciaDesembolsoCommand` / `Handler`: idempotente por `operationId`, sin `OTP`, ejecuta `beca.MarcarIncidenciaDesembolso(...)`, persiste `RegistroDecision` (`PAGO_FALLIDO` o `PAGO_DEVUELTO`) + Outbox `PagoFallido.v1` o `PagoDevuelto.v1`.
  - `ResolverDesembolsoCommand` / `Handler`: idempotente por `operationId`, prevalida dominio + presupuesto antes del `OTP`, consume `OTP` `RESOLVER_PAGO`, ejecuta `beca.ResolverDesembolso(...)`, persiste `RegistroDecision` (`PAGO_CONFIRMADO` con `descripcionResolucion` y `pagoAnteriorId`) + Outbox `PagoConfirmado.v1`.
  - `ConsultarCalendarioDesembolsosHandler`: enriquece cada `DesembolsoCalendarioDto` con lista de `Pagos` (incluyendo estado del pago, incidencia con autor/fecha y resolución con descripción/autor/fecha) para que tanto `FINANZAS` como el `BECARIO` titular puedan inspeccionarlos (`HU-20.1` E1/E9, `HU-20.2` E1/E2).
  - `ConsultarDatosPagoQuery` / `Handler`: carga `Beca` para validar pertenencia/acceso del titular o `FINANZAS`, carga `DatosPago` por `beca.PostulanteId`, registra `ConsultaDatosPago` mediante `IDatosPagoRepository.AgregarConsultaAsync` cuando consulta `FINANZAS` (y conserva orden cronológico del historial de consultas) y devuelve `DatosPagoDto` con número enmascarado (`****1234`), nunca el número completo.
  - `GuardarDatosPagoCommand` / `Handler`: verifica autorización exclusiva del becario titular, idempotencia por `operationId` (`DATOS_PAGO_MODIFICADOS`), valida que la beca no esté `Revocada` ni `Concluida` y valida campos obligatorios antes del `OTP`, consume `OTP` `MODIFICAR_DATOS_PAGO`, cifra el número mediante `ICifradorDatosPago`, crea o actualiza `DatosPago` y persiste junto con `RegistroDecision` (`DATOS_PAGO_MODIFICADOS`, `TipoSujeto.DATOS_PAGO`, con `datosJson` enmascarado).

### 3. Infrastructure (`Ascenso.S4.Becas.Infrastructure`)
- **`BecaDbContext.cs` (`s4_becas`):**
  - `pagos_beca`: columnas `id`, `desembolso_id`, `fecha`, `monto_cantidad`, `monto_moneda`, `metodo`, `destinatario`, `estado`, `registrado_por_usuario_id`, `registrado_por_nombre`, `registrado_en_utc`, `confirmado_por_usuario_id`, `confirmado_por_nombre`, `confirmado_en_utc`, `tipo_incidencia`, `incidencia_registrada_por_usuario_id`, `incidencia_registrada_por_nombre`, `incidencia_registrada_en_utc`, `descripcion_resolucion`, `pago_anterior_id`. Índice por `(desembolso_id, estado)`.
  - `datos_pago`: tabla raíz con `Version` explícita, índice único por `becario_id`, `OwnsOne(Cuenta)` con `NumeroCuentaCifrado` (`numero_cuenta_cifrado`, `numero_cuenta_ultimos_digitos`) y campos de pago móvil opcionales.
  - `bitacora_consultas_datos_pago`: tabla hija append-only con `id`, `datos_pago_id`, `usuario_id`, `usuario_nombre`, `rol`, `motivo`, `consultado_en_utc` e índice por `(datos_pago_id, consultado_en_utc)`.
  - `referencia_programas`: añade `presupuesto_aprobado` (`numeric(18,2)` nullable) y `desembolsado_base` (`numeric(18,2)` default `0`).
- **Repositorios y adaptadores:**
  - `BecaRepositoryEfCore`: añade `.ThenInclude(d => d.Pagos)`, `ObtenerPorDesembolsoIdAsync` y `ExisteDecisionConOperacionAsync`.
  - `DatosPagoRepositoryEfCore`, `ConsultaPresupuestoProgramaDesembolsoEfCore`.
  - `CifradorDatosPagoAesGcm`: usa `System.Security.Cryptography.AesGcm` nativo de .NET 10 (nonce aleatorio + etiqueta de autenticación) obteniendo la clave de 32 bytes Base64 desde `IConfiguration["Seguridad:DatosPagoClaveBase64"]` o generando una clave efímera aleatoria en memoria por singleton en desarrollo/pruebas, sin hardcodear secretos (`D5`, `ADR-18`); almacena `ValorCifrado` + `UltimosDigitos`.
  - Migración EF Core `AgregarPagosYDatosPago` generada con `dotnet ef migrations add` (`DesignTimeMigrations=true`).

### 4. API y Contratos (`Ascenso.S4.Becas.Api`, `contracts/openapi.yaml`)
- **`PagosDesembolsosController.cs`:**
  - `POST /api/v1/becas/{becaId:guid}/desembolsos/{desembolsoId:guid}/pagos` (`201 Created`, registro sin `OTP` -> `PagoRegistradoRespuesta`).
  - `POST /api/v1/becas/{becaId:guid}/pagos` (`200 OK`, confirmación con `OTP` -> `PagoConfirmadoRespuesta`).
  - `POST /api/v1/desembolsos/{desembolsoId:guid}/marcar-incidencia` (`200 OK` -> `IncidenciaRegistradaRespuesta`).
  - `POST /api/v1/desembolsos/{desembolsoId:guid}/resolver` (`200 OK`, nuevo pago con `OTP` -> `DesembolsoResueltoRespuesta`).
- **`DatosPagoController.cs`:**
  - `GET /api/v1/becas/{becaId:guid}/datos-pago` (`200 OK`, cuenta enmascarada + historial de consultas).
  - `PUT /api/v1/becas/{becaId:guid}/datos-pago` (`200 OK`, primer registro o modificación con `OTP`).
- **Actor y errores HTTP (`Program.cs`):**
  - `ActorHttpHelper` extiende `ActorActual` leyendo nombre desde claims (`name` / `preferred_username`) o cabecera `X-Actor-Nombre`.
  - Mapear en `Program.cs`: `403` (`ACCESO_DENEGADO_DATOS_PAGO`), `404` (`DESEMBOLSO_NO_ENCONTRADO`, `PAGO_NO_ENCONTRADO`, `DATOS_PAGO_NO_ENCONTRADOS`), `409` (`BECA_REVOCADA`, `BECA_SUSPENDIDA`, `BECA_CONCLUIDA`, `BECA_INACTIVA`, `DESEMBOLSO_YA_CONFIRMADO`, `DESEMBOLSO_YA_MARCADO_INCIDENCIA`, `PAGO_PENDIENTE_EXISTENTE`, `EXCEDE_PRESUPUESTO_PROGRAMA`, `COMPROMISO_PENDIENTE`), `422` (`METODO_DESEMBOLSO_OBLIGATORIO`, `DESTINATARIO_NO_COINCIDE_MODALIDAD`, `PAGO_SUPERA_APROBADO`, `TIPO_INCIDENCIA_OBLIGATORIO`, `DESCRIPCION_RESOLUCION_OBLIGATORIA`, `DATOS_PAGO_INVALIDOS`, `OTP_INVALIDO`), `429` (`OTP_BLOQUEADO`), `503` (`OTP_NO_DISPONIBLE`).
- **Contratos:** actualizar `contracts/openapi.yaml` con `POST /api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos`, `GET /api/v1/becas/{becaId}/datos-pago` y los esquemas completos de `PagoRequest`, `DatosPagoCommand` y respuestas (`PagoRegistradoRespuesta`, `PagoConfirmadoRespuesta`, `DatosPagoResponse`). (No requiere cambios en `openapi-interno.yaml`, `EVENTOS_E_INTERFACES.md` ni en el catálogo CSV de eventos porque los eventos ya estaban catalogados).

### 5. Eventos de integración
| Evento | Versión | Productor | Consumidores | Notas |
|---|---|---|---|---|
| `PagoConfirmado.v1` | v1 | `S4` | `S2`, `S6` | Publicado por Outbox en `ConfirmarPago` y `ResolverDesembolso`. Ya existe en `Ascenso.Contracts`. |
| `PagoFallido.v1` | v1 | `S4` | `S6` | Publicado por Outbox en `MarcarIncidenciaDesembolso` cuando `tipo = Fallido`. Ya existe en `Ascenso.Contracts`. |
| `PagoDevuelto.v1` | v1 | `S4` | `S6` | Publicado por Outbox en `MarcarIncidenciaDesembolso` cuando `tipo = Devuelto`. Ya existe en `Ascenso.Contracts`. |
| `DecisionRegistrada.v1` | v1 | `S4` | `S6` | Emitido en `PAGO_REGISTRADO`, `PAGO_CONFIRMADO`, `PAGO_FALLIDO`, `PAGO_DEVUELTO` y `DATOS_PAGO_MODIFICADOS` (nunca incluye cuenta bancaria sin máscara). |

## Risks / Trade-offs

- **Proyección local de presupuesto aprobado del programa (`s4_becas.referencia_programas.presupuesto_aprobado`) → Mitigación:** permite validar `EXCEDE_PRESUPUESTO_PROGRAMA` transaccionalmente dentro de `S4` sin modificar `S2` ni añadir llamadas síncronas fuera del `ADR-02`; cuando `PresupuestoAprobado` es `null` (entorno sin aportes proyectados aún), la comprobación se omite sin bloquear, y cuando está informado se suma en vivo contra los pagos `Confirmado` en `s4_becas`. Se documentará en `INTEGRACION_EQUIPO.md` el consumidor Inbox esperado desde `AporteRegistrado.v1` (`S2`).
- **Claves de cifrado con `AesGcm` nativo (`D5`, `ADR-18`) → Mitigación:** el cifrado queda desacoplado detrás de `ICifradorDatosPago` para poder enchufar KMS o keyring persistente en producción sin tocar dominio ni casos de uso.
- **Compatibilidad de ruta `POST /api/v1/becas/{becaId}/pagos` con `openapi.yaml` existente → Mitigación:** mantener esa ruta para la confirmación con `OTP` (aceptando `desembolsoId`, `pagoId?`, `otp` y `operationId`) y agregar la subruta de registro previo `POST /api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos`.

## Migration Plan

1. Aplicar la migración EF Core `AgregarPagosYDatosPago` sobre `s4_becas` mediante `--migrar` / `deploy/migrar-bd.*` (crea `pagos_beca`, `datos_pago`, `bitacora_consultas_datos_pago` y añade columnas nullables/con valor por defecto en `referencia_programas`).
2. Al ser tablas nuevas y columnas retrocompatibles en `referencia_programas`, la migración es segura sobre datos existentes de `RF-19` y reversible con `dotnet ef database update AgregarCalendarioDesembolsos`.

## Open Questions

- **Anexo B `HU-20.1` #1, `HU-20.2` #2, `HU-20.3` #4 (Reenvío de `OTP`):** el límite máximo de reenvíos y la espera mínima entre reenvíos siguen abiertos; `S1` ya invalida el código anterior al reenviar y aplica bloqueo de 1 hora tras 3 intentos fallidos.
- **Anexo B `HU-20.1` #2 (Destinatario frente a modalidad del calendario):** se adopta la coincidencia obligatoria con `desembolso.Destinatario` (`R9`); si el cliente solicitara pagos excepcionales a un destinatario distinto en el futuro, se habilitaría mediante un permiso o justificación explícita.
- **Anexo B `HU-20.1` #3 (Imputación de fecha de pago a periodo):** se imputa al periodo del `Desembolso` del calendario, sin restringir contra fechas de calendario académico de la universidad mientras siga abierta `HU-19.1` #1.
- **Anexo B `HU-20.2` #1 (Otras formas de resolución además de repagar):** no se modela anulación ni devolución al disponible por no estar definidas en el PRD.
- **Anexo B `HU-20.2` #3 (Re-marcación tras nuevo pago confirmado):** modelar `Pago` como entidad separada dentro de `Desembolso` permite conservar el historial completo si un pago de resolución volviera a fallar.
- **Anexo B `HU-20.2` #4 (Resolución de fallido cuando la beca está *Inactiva*):** se bloquea confirmar un nuevo pago en beca *Inactiva* por coherencia con `HU-20.1` Escenario 14 hasta que el cliente defina ese caso borde.
- **Anexo B `HU-20.3` #1 (Retención de auditoría de lectura):** implementada en `s4_becas.bitacora_consultas_datos_pago` según `DDD-12` y Escenario 6; política de retención a largo plazo queda abierta.
- **Anexo B `HU-20.3` #2 (Campos definitivos de `DatosPago`):** se implementa la estructura propuesta (`Titular`, `CedulaTitular`, `Banco`, `TipoCuenta`, `NumeroCuentaCifrado`, y opcionales de pago móvil `TelefonoPagoMovil` / `BancoPagoMovil`) hasta confirmación final del cliente.
- **Anexo B `HU-20.3` #3 (2FA de inicio de sesión para el becario):** corresponde a `S1` / Área 7; aquí se protege toda escritura de datos de pago con `OTP` por operación sensible.
- **Pendiente técnico `D5` (`pendientes-v1.3.md`, `ADR-18`):** elección del almacén/rotación de claves de producción (KMS / gestión externa de claves sobre `Seguridad:DatosPagoClaveBase64`) encapsulada detrás de `ICifradorDatosPago`.
