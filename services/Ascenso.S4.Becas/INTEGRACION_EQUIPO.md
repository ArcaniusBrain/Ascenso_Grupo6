# Integración del Equipo — S4 · Gestión de Becas (`Ascenso.S4.Becas`)

Este documento registra cómo se conectan los RF implementados en `S4` por **Leonel** (`RF-18`, `RF-16`, `RF-15`, `RF-17`, `RF-19`, `RF-20`) y **Sebas** (`RF-21`, `RF-22`) con el trabajo de los demás integrantes del equipo, indicando los puntos exactos en el código y qué piezas están simuladas hasta la integración.

---

## `RF-18` · Consultar historial de becas (`consultar-historial-becas` / `corregir-integracion-historial-becas`)

- **Estado:** Implementado en S4 (consulta de solo lectura, `HU-18.1`).
- **Schema PostgreSQL:** `s4_becas` (`BecaDbContext.Schema`, alineado con `deploy/postgres/init-schemas.sql`), con migración EF Core (`Persistencia/Migrations`) y soporte `--migrar` en `Program.cs` (integrado en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`).
- **Endpoint público:** `GET /api/v1/becas/historial` (`cedula` | `programaId` | `periodo`) en `services/Ascenso.S4.Becas/Ascenso.S4.Becas.Api/Controllers/HistorialBecasController.cs` (documentado en `contracts/openapi.yaml`), habilitado para `COORDINADOR`, `DIRECCION` y `BECARIO` (solo propia cédula), con autenticación por `ClaimsPrincipal` y fallback a cabeceras `X-Actor-Usuario-Id` / `X-Actor-Rol` / `X-Actor-Cedula` detrás del Gateway YARP (puerto `5104`).

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué quedó pendiente / simulado |
|---|---|---|---|
| **Sebas** (S4 — ciclo de vida de `Beca`) | Esqueleto compartido del agregado `Beca`, `TramoBeca`, `EstadoBeca` y `BecaDbContext` (schema `s4_becas`, Outbox/Inbox y `RegistroDecision` listos). | `services/Ascenso.S4.Becas/Ascenso.S4.Becas.Domain/Becas/Beca.cs`, `EnumsBeca.cs`, `TramoBeca.cs`, `PoliticaEstadoBeca.cs` y `services/Ascenso.S4.Becas/Ascenso.S4.Becas.Infrastructure/Persistencia/BecaDbContext.cs` | Cuando acordemos las transiciones de `Beca` (`DDD_v3.3 §15.2`), Sebas agrega sus métodos de ciclo de vida (`Suspender`, `Pausar`, `Renovar`, `Revocar`, `Concluir`) sobre `Beca.cs` sin duplicar `EstadoBeca` ni `BecaDbContext`. |
| **Jesús** (S2 — programas y catálogos) | Proyección local de programas en S4 para mostrar nombre y marca `Completo`/`Parcial` sin leer el schema `s2_catalogo_fondos`. | `ReferenciaPrograma` en `services/Ascenso.S4.Becas/Ascenso.S4.Becas.Infrastructure/Persistencia/ReferenciasLocales.cs` | En pruebas se siembra directamente. Al integrar S2 → S4, un consumidor Inbox actualizará `s4_becas.referencia_programas` desde los eventos de `Programa` de S2. |
| **Daniel y Diego** (S3 — postulantes y personas) | Proyección local mínima de persona (`PersonaId`, `Cedula`, `NombreCompleto`, **sin datos socioeconómicos**) para búsqueda por cédula. | `ReferenciaPersona` en `services/Ascenso.S4.Becas/Ascenso.S4.Becas.Infrastructure/Persistencia/ReferenciasLocales.cs` | En pruebas se siembra directamente. Al integrar S3/S1 → S4, un consumidor Inbox alimentará `s4_becas.referencia_personas`. Para `HU-01.2` (consulta síncrona `S3 -> S4`), se reutilizará `PoliticaEstadoBeca.CuentaComoActiva` en RF-16. |

---

## `RF-21` · Suspender y reanudar una beca (`suspender-beca`)

- **Estado:** Implementado en S4 (`HU-21.1`, `HU-21.2`, `HU-21.3`).
- **Dominio:** entidad `Suspension` dentro del agregado `Beca` (tabla `s4_becas.suspensiones_beca`, migración `AgregarSuspensionesBeca`), métodos `Beca.Suspender`, `Beca.Reanudar`, `Beca.AccionesDisponibles`, `Beca.MarcarAvisoRevisionEnviado` y máquina de estados `TransicionesBeca` (`DDD_v3.3 §15.2`, ADR-08). El constructor de `Beca` solo ganó un parámetro opcional final `suspensiones`, compatible con RF-18.
- **Endpoints públicos (coordinador del programa):** `POST /api/v1/becas/{becaId}/suspender`, `POST /api/v1/becas/{becaId}/reanudar` y `GET /api/v1/becas/{becaId}/acciones`. **Becario dueño o coordinador:** `GET /api/v1/becas/{becaId}/suspension`. Todos en `GestionBecaController.cs` y documentados en `contracts/openapi.yaml`.
- **Trazabilidad:** cada suspensión y reanudación deja un `RegistroDecision` (`SUSPENSION` / `REANUDACION`) y su `DecisionRegistradaV1` en la misma transacción que la beca (`UnidadTrabajoBecasEfCore` → `UnidadAtomicaDecisiones`).
- **Tarea programada:** `VigilarRevisionesSuspensionJob` corre cada hora con Hangfire (`Hangfire:CronRevisionSuspensiones`). Las tablas de Hangfire viven en `s4_becas` y las crea `--migrar`.

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué quedó pendiente / simulado |
|---|---|---|---|
| **Leonel** (S4 — desembolsos y pagos, RF-19/RF-20) | Regla de pausa de desembolsos mientras la beca está *Suspendida* (HU-21.1 E3/E7, R12). | `Beca.DesembolsosEnPausa` y `Beca.ExigirDesembolsosNoPausados()` en `Ascenso.S4.Becas.Domain/Becas/Beca.cs` (mensaje literal `MensajesBeca.DesembolsosEnPausa`). | Al crear `Desembolso` dentro de `Beca`: llamar a `ExigirDesembolsosNoPausados()` al registrar y al confirmar un pago; en `Suspender` pasar a *Aplazado* los desembolsos con fecha dentro de la suspensión y en `Reanudar` devolverlos a *Programado* (`DDD_v3.3 §15.4`). Como el desembolso vive en el mismo agregado, la `Version` ya protege la confirmación simultánea. |
| **Daniel** (S6 — notificaciones, RF-29) | Correo al becario con el motivo (HU-21.1) y aviso al coordinador al llegar la fecha de revisión (HU-21.3). | `BecaSuspendida.v1` (ahora con `Motivo` y `AccionRequerida` opcionales; `FechaRevision` nula = indefinida) y el evento nuevo `RevisionSuspensionAlcanzada.v1` en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`. | S6 todavía no los consume. El correo de suspensión indefinida debe decir que no hay fecha de revisión y que se resolverá de forma manual (HU-21.1 E5). El aviso de revisión va solo al coordinador del programa (`ProgramaId` del evento, HU-21.3 E6). |
| **Daniel y Diego** (S3 — proyección de estado) | Estado informativo de la beca. | Al reanudar se publica `BecaActivada.v1` (mismo contrato que la activación). | Sin cambios en S3; la regla de doble beneficio sigue consultando S3 → S4. |

---

## `RF-22` · Revocar una beca (`revocar-beca`)

- **Estado:** Implementado en S4 (`HU-22.1` completa; `HU-22.2` del lado de S4: cálculo y publicación del monto no desembolsado).
- **Dominio:** `Beca.ValidarRevocacion`, `Beca.Revocar` (desde *Activa* solo por incumplimiento grave, *Suspendida* e *Inactiva*; no desde *Otorgada*, *Renovada*, *Revocada* ni *Concluida*), `Beca.MontoNoDesembolsado()` (suma de tramos aprobados − `TotalDesembolsado`) y `Beca.ExigirDesembolsosPermitidos()`.
- **Endpoints públicos (coordinador del programa):** `POST /api/v1/becas/{becaId}/revocacion/validar` (sin código; la interfaz pide el desafío a S1 solo si responde `204`) y `POST /api/v1/becas/{becaId}/revocar` (motivo, `incumplimientoGrave`, `operationId` y `otp`). Idempotente por `operationId`.
- **Llamada privada S4 → S1:** `ValidadorOtpS1Http` (`Infrastructure/Integracion/`) contra `POST /internal/v1/otp/validar-y-consumir`, timeout 3 s, sin reintentos, fail closed (`503`). Token `client_credentials` del cliente `ascenso-s4-becas` (scope `otp.consumir`) vía `ProveedorTokenServicioKeycloak`; en desarrollo acepta `ServiciosInternos:S1TokenServicio`.
- **Trazabilidad:** `RegistroDecision` `REVOCACION` (CorrelationId = `operationId`) + `DecisionRegistradaV1` + `BecaRevocada.v1` en la misma transacción.

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué quedó pendiente / simulado |
|---|---|---|---|
| **Jesús** (S2 — presupuesto y cupos) | Liberación del presupuesto y del cupo de una beca revocada (HU-22.2, `DDD_v3.3 §16.4d`). | S4 publica `BecaRevocadaV1(BecaId, PostulanteId, ProgramaId, MontoNoDesembolsado, Moneda)`; S2 ya tiene `LiberarBecaRevocadaCommand` y `PresupuestoPrograma.LiberarBecaRevocada`. | Falta el **consumidor de RabbitMQ con Inbox** en S2 que llame a `LiberarBecaRevocadaCommand` con `CicloId = null` (el cupo vuelve al programa, no a la convocatoria) y `ReferenciaId = BecaId`. Confirmar que la suma de tramos aprobados coincide con lo que S2 sumó a `Otorgado` al confirmar la oferta (reserva por toda la duración, R32). |
| **Jesús** (S1 — OTP) | Validación y consumo del código de revocación. | `contracts/openapi-interno.yaml` documenta `operacion` como texto (`REVOCAR_BECA`), pero `OtpInternoCommandRequest` de S1 lo deserializa como número (sin `JsonStringEnumConverter`). `ValidadorOtpS1Http` envía el valor numérico que S1 acepta hoy. | Alinear el contrato o S1 (agregar el convertidor de enums) y, si cambia, ajustar `ValidadorOtpS1Http`. Crear en Keycloak el cliente `ascenso-s4-becas` con `client_credentials` y scope `otp.consumir`. |
| **Leonel** (S4 — desembolsos y pagos, RF-19/RF-20) | Lo desembolsado y el fin de los desembolsos de una beca revocada (HU-22.1 E6, HU-22.2 E2/E3). | `Beca.TotalDesembolsado` (hoy `0`) y `Beca.ExigirDesembolsosPermitidos()` en `Ascenso.S4.Becas.Domain/Becas/Beca.cs`. | Implementar `TotalDesembolsado` desde los pagos confirmados; llamar a `ExigirDesembolsosPermitidos()` (no solo a `ExigirDesembolsosNoPausados()`) al registrar o confirmar un pago; al revocar, pasar a *Cancelado* los desembolsos pendientes (`DDD_v3.3 §15.4`). Pago y revocación ya chocan por `Version` de `Beca`. |
| **Daniel** (S6 — notificaciones) | Aviso de revocación, si se decide notificarla. | `BecaRevocada.v1` y `DecisionRegistradaV1` (`REVOCACION`). | La HU-22.1 no exige aviso al becario; queda a criterio de RF-29. |

---

## `RF-22` / `HU-16.1` · Excluir la beca revocada del doble beneficio (`excluir-beca-revocada-del-doble-beneficio`)

- **Estado:** Implementado en S4 (Sebas). Una beca *Revocada* deja de contar en `BeneficiosPersona`: ya no bloquea la aceptación de otro programa «completo» ni suma para el tope de matrícula del periodo (HU-16.1, S6).
- **Dominio:** `BeneficiosPersona.ReflejarEstadoBeca(becaId, nuevoEstado)` decide con `PoliticaEstadoBeca.CuentaComoActiva` (única fuente de verdad de S6). Si la beca no figura o el valor no cambia, no hace nada.
- **Aplicación:** `CasosDeUso/DobleBeneficio/ExcluirBecaDelDobleBeneficio.cs` (handler delgado; sin `RegistroDecision`, porque la decisión es la `REVOCACION` ya registrada).
- **Mensajería (`Infrastructure/Mensajeria/`):** `ConsumidorEventosBecaRabbitMqWorker` escucha la cola `s4.beneficios-persona` (enlazada a `BecaRevocada.v1` en `ascenso.eventos`) y `ProcesadorEventosBeneficios` registra el `InboxMessage` en la misma transacción que el agregado. Se aplica una transacción por agregado (lámina 34); la única excepción sigue siendo D-3.
- **Condición de broker:** si `RabbitMq:Host` está vacío (desarrollo y pruebas), el consumidor queda inactivo y la revocación **no** apaga el beneficio. Con broker funciona solo. Las pruebas invocan `ProcesadorEventosBeneficios` directamente.
- **Datos anteriores:** la migración `ExcluirBecasRevocadasDelDobleBeneficio` (solo datos) apaga los beneficios de las becas que ya estaban *Revocada* y sube la `version` de su `BeneficiosPersona`.

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué queda pendiente / cómo actuar |
|---|---|---|---|
| **Leonel** (S4 — `AceptarOferta`, RF-16) | `BeneficiosPersona` ahora también lo escribe el consumidor `s4.beneficios-persona`, además de `ServicioAceptacionOferta` (D-3). | `Domain/Agregados/BeneficiosPersona.cs`, `Infrastructure/Mensajeria/ProcesadorEventosBeneficios.cs` | Nada que cambiar: la `Version` explícita serializa ambos caminos. Si una aceptación y el consumidor chocan, la aceptación responde con el conflicto habitual y el consumidor reencola y reintenta. |
| **Daniel** (S3 — doble beneficio en la postulación, HU-01.2) | La consulta `S3 → S4` de beneficios vigentes. | `contracts/openapi-interno.yaml` (`GET /internal/v1/beneficios-persona/{personaId}/vigentes`, scope `beneficios.consultar`) | **Pendiente:** S4 aún no expone esa ruta interna. Al implementarla, debe responder con los beneficios cuyo `cuenta_como_activa` sea verdadero, de modo que una beca revocada ya no figure. |
| **Equipo** (contratos) | S4 pasa a ser consumidor de su propio `BecaRevocada.v1`. | `contracts/EVENTOS_E_INTERFACES.md`, `CATALOGO_EVENTOS_INTEGRACION.csv` | El esquema del evento no cambia. |

---

## `RF-16` · Aceptar y rechazar oferta de beca (`aceptar-y-rechazar-oferta`)

- **Estado:** Implementado en S4 (`HU-16.1` y `HU-16.2`, sin OTP ni 2FA).
- **Dominio:** agregados `Oferta` (con esqueleto completo para `RF-15`: `ReservaId`, `CicloId`, `DuracionPeriodos`, `CondicionesPermanencia`, `Expirar`) y `BeneficiosPersona` (`BeneficioVigente`, regla simultánea `C2`), servicio `ServicioAceptacionOferta` (excepción `D-3` con control de concurrencia por `Version` explícita), `Beca.Activar` (reutilizando `(Otorgada, Activa)` de `TransicionesBeca.cs`) y `BecaFactory.DesdeOferta` (`S10`).
- **Persistencia:** nuevas tablas `s4_becas.ofertas`, `s4_becas.beneficios_persona`, `s4_becas.beneficios_vigentes`, `s4_becas.costos_matricula_vigentes` y columna `modalidad` en `s4_becas.referencia_programas` (migración `AgregarOfertasYBeneficiosPersona`).
- **Endpoints públicos (`contracts/openapi.yaml`):** `POST /api/v1/ofertas/{ofertaId}/aceptar` (idempotente por `operationId`) y `POST /api/v1/ofertas/{ofertaId}/rechazar` en `services/Ascenso.S4.Becas/Ascenso.S4.Becas.Api/Controllers/OfertasController.cs`, restringidos al postulante titular (`ClaimsPrincipal` + `X-Actor-*`).
- **Trazabilidad y Outbox:** `OFERTA_ACEPTADA` (`D-3` + `OfertaAceptada.v1`), `ACTIVACION` automática si no exige compromiso (`BecaActivada.v1` + `RegistroDecision.CrearAutomatica`) y `OFERTA_RECHAZADA` (`OfertaRechazada.v1`) en `UnidadTrabajoOfertasEfCore`.

### Conexiones por compañero

| Compañero | Qué conecta directo vs qué queda simulado / esqueleto | Punto exacto en código | Qué debe conectar el compañero |
|---|---|---|---|
| **Sebas** (`S4` — `Beca`, `TransicionesBeca`) | **Conectado directo:** `Beca.Activar` usa `TransicionesBeca.Permite(Otorgada, Activa)` y reutiliza `UnidadTrabajoBecasEfCore` + `ActorActual`. ~~**Pendiente en `Revocar`:** aún no actualiza `BeneficiosPersona`.~~ **Resuelto** en `excluir-beca-revocada-del-doble-beneficio` (ver la sección siguiente a RF-22): no se hace dentro de `RevocarBecaHandler`, sino con un consumidor de `BecaRevocada.v1` en transacción aparte. | `Ascenso.S4.Becas.Domain/Agregados/Beca.cs`, `BecaFactory.cs`, `Ascenso.S4.Becas.Domain/Agregados/BeneficiosPersona.cs` (`ReflejarEstadoBeca`) | Futuros `Inactivar`/`Concluir` (RF-26, RF-27): publicar `BecaInactivada.v1` / `BecaConcluida.v1` y sumarlos al consumidor `s4.beneficios-persona`. |
| **Diego y Daniel** (`S3` — `Postulacion` y lista de espera) | **Simulado / puerto desacoplado:** `S3` todavía solo tiene `CicloPostulacion` (`RF-02`) sin `Postulacion`. | `IConsultaEstadoPostulacion` en `Ascenso.S4.Becas.Application/Ofertas/PuertosOfertas.cs` (`ConsultaEstadoPostulacionPorDefecto` devuelve `true`) y `OfertaAceptadaV1` / `OfertaRechazadaV1` | 1) Reemplazar `ConsultaEstadoPostulacionPorDefecto` cuando S3 sincronice el estado de `Postulacion` (para bloquear ofertas cuya postulación pasó a *Retirada*, `FA-6`). 2) Consumir `OfertaAceptadaV1` (`Otorgada`) y `OfertaRechazadaV1` (`Retirada` + `SugerenciaListaEspera.v1`). |
| **Jesús** (`S2` — `PresupuestoPrograma`, `CostoMatricula`, `Programa`) | **Proyección local + Outbox:** S4 consulta `s4_becas.costos_matricula_vigentes` (alimentada automáticamente por `CostoMatriculaVigente.v1` vía `ProcesadorCostoMatricula`) y `s4_becas.referencia_programas` (ampliada con `Modalidad`). | `ProcesadorCostoMatricula.cs`, `IConsultaCostoMatricula` (`ConsultaCostoMatriculaEfCore`), `IReferenciaProgramaOferta` (`ReferenciaProgramaOfertaEfCore`), `ReferenciaCostoMatricula` en `ReferenciasLocales.cs` | 1) Consumir `OfertaAceptadaV1` (`ConfirmarOtorgamiento`) y `OfertaRechazadaV1` (liberar reserva/cupo en `PresupuestoPrograma`). 2) Sincronizar eventos de `Programa` hacia consumidores Inbox en `s4_becas`. (El consumo de `CostoMatriculaVigente.v1` ya está conectado.) |
| **Daniel** (`S6` — notificaciones y auditoría) | **Outbox listo (`Ascenso.Contracts`):** `OfertaAceptadaV1`, `OfertaRechazadaV1`, `BecaActivadaV1` y `DecisionRegistradaV1`. | `AceptarOferta.cs`, `RechazarOferta.cs`, `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs` | Consumir los eventos para notificar otorgamiento/activación/rechazo (`RF-29`) y alimentar la línea de tiempo / auditoría (`HU-35.2`). |
| **Leonel** (`S4` — futuros `RF-15` y `RF-17`) | **Esqueleto listo:** `Oferta` ya contiene todos los campos de emisión/expiración (`ReservaId`, `CicloId`, `DuracionPeriodos`, `Condiciones`, `Expirar`). | `Ascenso.S4.Becas.Domain/Ofertas/Oferta.cs` y `Ascenso.S4.Becas.Domain/Becas/Beca.cs` (`Activar`) | `RF-15` ya conectado abajo (`OfertaFactory.Emitir`, llamada `S4 -> S2`, `ADR-26` y job Hangfire de expiración); `RF-17` invocará `Beca.Activar` tras la firma del compromiso (`Otorgada -> Activa`). |

---

## `RF-15` · Emitir, consultar y expirar ofertas de beca (`emitir-y-expirar-oferta`)

- **Estado:** Implementado en S4 (`HU-15.1` completa; `HU-15.2` completa del lado de S4 y delimitada en su frontera hacia `S3` para la lista de espera).
- **Dominio:** `OfertaFactory.Emitir` (`Ascenso.S4.Becas.Domain/Ofertas/OfertaFactory.cs`), `Oferta.Expirar` (`Oferta.cs`), literales exactos en `MensajesOferta.cs` y `OfertaEmitida` / `OfertaExpirada`.
- **Casos de uso y job:** `EmitirOfertaHandler` (validación por programa `RF-37` sin OTP, reserva autoritativa `S2` por toda la duración `R32`, guardado de carta con compensación automática `COMPENSACION`, registro inmutable `OFERTA_EMITIDA`), `ConsultarOfertaHandler` (vigente vs mensaje literal tras `23:59 UTC-4`), `ExpirarOfertasVencidasHandler` + `ExpirarOfertasVencidasJob` (Hangfire en `s4_becas`, cron `Hangfire:CronExpiracionOfertas`, concurrencia optimista por `Version`, actor `Sistema`, motivo `"oferta expirada"`, liberación en `S2` con motivo `EXPIRACION`) y `ConsultarVinculoReservaHandler` (`ADR-26`).
- **Persistencia:** migración `AgregarEmisionYProyeccionOfertas` (`s4_becas.postulaciones_seleccionadas`, columnas `exige_compromiso` / `tiene_condiciones_permanencia` / `promedio_minimo` / `horas_servicio` / `reportes_exigidos` en `referencia_programas`, índice `ix_ofertas_reserva` e índice único parcial `ux_ofertas_postulacion_ciclo_pendiente` donde `estado = 'Pendiente'`).
- **Endpoints (`contracts/openapi.yaml` y `contracts/openapi-interno.yaml`):**
  - Públicos: `POST /api/v1/ofertas` (`201 Created`, sin OTP, coordinador asignado) y `GET /api/v1/ofertas/{ofertaId}` (`200 OK`, titular o coordinador del programa) en `OfertasController.cs`.
  - Privado (no exponer por YARP): `GET /internal/v1/reservas/{reservaId}/vinculo` (scope `ofertas.consultar-vinculo`, validado por `ValidadorScopeInternoS4`) en `ReservasInternasController.cs`.

### Conexiones directas vs módulos simulados / proyecciones

| Compañero / Sistema | Qué conecta directo vs qué queda simulado / pendiente | Punto exacto en código | Qué debe conectar el compañero |
|---|---|---|---|
| **Jesús** (`S2` — `PresupuestoPrograma` y conciliación `ADR-26`) | **Conectado directo (HTTP `client_credentials`):** `S4 -> S2` ya llama a `POST /internal/v1/fondos/reservas` (`fondos.reservar`) y `POST /internal/v1/fondos/reservas/{reservaId}/liberar` (`fondos.liberar`, motivos `COMPENSACION` y `EXPIRACION`), y expone `GET /internal/v1/reservas/{reservaId}/vinculo` (`ofertas.consultar-vinculo`) que `ConsultorVinculoReservaS4Http` de S2 ya invoca. | `ClienteReservasS2Http.cs`, `ProveedorTokenServicio.cs`, `ValidadorScopeInternoS4.cs` y `ReservasInternasController.cs` | 1) Configurar en entorno real `ServiciosInternos:S2CatalogoBaseUrl`, Keycloak (`fondos.reservar`, `fondos.liberar`, `ofertas.consultar-vinculo`) o `ServiciosInternos:S2TokenServicio` en dev.<br>2) **Pendiente S2 -> S4:** sincronizar en `s4_becas.referencia_programas` los campos `ExigeCompromiso` y condiciones de permanencia al crear/editar programas en S2 (`RF-11`). |
| **Infraestructura externa** (`Firebase Storage`) | **Simulado (ACL detrás de puerto):** no hay cliente Firebase Storage en el repo todavía. | `IAlmacenamientoArchivos` en `PuertosOfertas.cs` y `AlmacenamientoArchivosSimulado.cs` (devuelve `ReferenciaArchivo` privada) | Reemplazar `AlmacenamientoArchivosSimulado` por `AdaptadorFirebaseStorage` oficial usando la cuenta de Firebase de la Fundación Ascenso (`ADR-06`, nunca URLs públicas). |
| **Diego y Daniel** (`S3` — `Postulacion` y **Lista de Espera `HU-15.2`**) | **Proyección local + frontera por evento:** `S3` solo tiene `CicloPostulacion` (`RF-02`). S4 lee `s4_becas.postulaciones_seleccionadas` para validar estado *En evaluación* y datos del seleccionado, y publica `OfertaExpiradaV1` al vencer la oferta. | `ReferenciaPostulacionSeleccionada`, `ConsultaPostulacionSeleccionadaEfCore` (`IConsultaPostulacionSeleccionada` e `IConsultaEstadoPostulacion`) y `ExpirarOfertasVencidas.cs` | 1) Alimentar `s4_becas.postulaciones_seleccionadas` vía Inbox al emitir `PostulacionSeleccionada.v1` y cambios de estado (*Retirada*).<br>2) **Lista de espera (`HU-15.2` Escenarios 2, 3 y 7):** evaluar y mostrar al siguiente candidato elegible, mostrar *"No hay postulantes en lista de espera para este ciclo."* o bloquear por universidad que ya inició inscripciones (`HU-14.3` / `HU-10.2`) es **responsabilidad de `S3`** al consumir `OfertaExpiradaV1` / `CupoLiberadoV1`. |
| **Daniel** (`S6` — notificaciones y auditoría) | **Outbox listo (`Ascenso.Contracts`):** S4 ya escribe `OfertaEmitidaV1`, `OfertaExpiradaV1` y `DecisionRegistradaV1` (`OFERTA_EMITIDA` y `OFERTA_EXPIRADA` con actor `Sistema`). | `EmitirOferta.cs`, `ExpirarOfertasVencidas.cs` y `EventosBecasV1.cs` | Consumir `OfertaEmitidaV1` para notificar por correo al postulante con fecha límite (`HU-15.1` E5 / `RF-29`) y consumir `OfertaExpiradaV1` / `DecisionRegistradaV1` para la línea de tiempo (`HU-15.2` E6). |

---

## `RF-24` (S5) · `UniversidadId` en `Beca` y `BecaActivada.v1` (`registrar-reporte-academico`)

- **Estado:** cambio acotado en S4 para que S5 autorice al enlace de universidad sobre los becarios de su universidad (`HU-24.2`). Sin reglas nuevas en `Beca`.
- **Dominio:** `Beca.UniversidadId (Guid?)` guarda solo el ID de la universidad. `BecaFactory.DesdeOferta` lo copia de `Oferta.UniversidadId`. El constructor de `Beca` lo recibe como último parámetro opcional, compatible con las pruebas existentes.
- **Contrato:** `BecaActivadaV1(..., Guid? UniversidadId = null)` en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`. Es compatible con v1: los mensajes anteriores se deserializan con `null`. Lo publican `AceptarOferta` y `ReanudarBeca`.
- **Persistencia:** migración `AgregarUniversidadBeca` con la columna `s4_becas.becas.universidad_id uuid NULL`. Completa las becas existentes desde `s4_becas.ofertas` (mismo schema).

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Leonel** (S4 — `Beca` compartido) | Nueva propiedad `UniversidadId` en el agregado y parámetro opcional final `universidadId` del constructor. | `Ascenso.S4.Becas.Domain/Agregados/Beca.cs`, `BecaFactory.cs` | Al crear becas por otras vías (por ejemplo, renovación o compromiso), conservar el `UniversidadId` de la beca. Si se agrega otro parámetro opcional al constructor, ponerlo después de `universidadId` o usar argumentos con nombre. |
| **Sebas** (S5 — seguimiento académico) | S5 consume `BecaActivada.v1` para su referencia local `referencia_becas`. | `services/Ascenso.S5.SeguimientoAcademico/` | Ver `services/Ascenso.S5.SeguimientoAcademico/INTEGRACION_EQUIPO.md`. |
| **Daniel y Diego** (S3, S6) | Siguen consumiendo `BecaActivada.v1` sin cambios: el campo nuevo es opcional. | `EventosBecasV1.cs` | Ninguno. |

## RF-17 — Compromiso del becario (HU-17.2 en S4 y coordinación HU-17.1 con S2)

- **Qué queda implementado en S4:**
  - `Beca.FirmarCompromiso(condiciones, ahoraUtc)` valida que el programa exija compromiso (`PROGRAMA_NO_EXIGE_COMPROMISO`), no haya firma previa (`COMPROMISO_YA_FIRMADO`), la beca siga en estado `Otorgada` (`COMPROMISO_BECA_NO_OTORGADA`) y existan condiciones configuradas (`COMPROMISO_CONDICIONES_NO_DEFINIDAS`), pasando la beca a `Activa` (`S10`), incrementando `Version` y emitiendo `CompromisoFirmado` + `BecaActivada`.
  - `GET /api/v1/becas/{becaId}/compromiso` (accesible para el becario titular o coordinador del programa; devuelve el texto inmutable firmado cuando existe) y `POST /api/v1/becas/{becaId}/compromiso/firmar` (exclusivo del becario titular sin OTP/2FA, registra `RegistroDecision` `COMPROMISO_FIRMADO` y publica `BecaActivada.v1` incluyendo `UniversidadId`).
- **Contrato esperado de S2 (`HU-17.1` — dueño: Jesús):**
  - Al configurar el compromiso en S2 (`Programa.ConfigurarCompromiso`), mantener las **condiciones de compromiso** separadas de las **condiciones de permanencia académica** (`promedioMinimo`, `horasServicio`, `reportesExigidos`).
  - Se espera el evento de integración `CompromisoRequerido.v1` (o proyección equivalente de programa desde S2) con al menos `{ ProgramaId, ExigeCompromiso, CondicionesCompromiso }` para alimentar `s4_becas.referencia_programas` (`exige_compromiso` y `condiciones_compromiso`).
- **S5 (Seguimiento Académico) y S6 (Comunicaciones y Reportería):**
  - La firma emite `BecaActivadaV1(BecaId, PostulanteId, ProgramaId, CodigoPeriodo, UniversidadId)` (compatible con el contrato `PR #19` consumido por S5) y registra `TipoDecision.COMPROMISO_FIRMADO` con `PropietarioUsuarioId` para auditoría y notificaciones en S6.
- **RF-19 / RF-20 (Desembolsos):**
  - `Beca.ExigirDesembolsosPermitidos()` ahora bloquea con `COMPROMISO_PENDIENTE` cualquier intento de desembolso mientras `CompromisoPendiente` sea `true` (`ExigeCompromiso && Compromiso == null && Estado == Otorgada`). Los desembolsos de `RF-19`/`RF-20` deben invocar este método antes de ejecutar pagos.

---

## `RF-19` · Calendario de desembolsos por becario (`generar-calendario-desembolsos`, `HU-19.1`)

- **Estado:** Implementado en S4 (`HU-19.1` completa con los 13 escenarios, sin OTP; requiere únicamente sesión autenticada con rol `FINANZAS` para editar).
- **Dominio (`DDD_v3.3 §11b, §15.4`, `DDD-09`):**
  - Nueva entidad interna `Desembolso` (`Ascenso.S4.Becas.Domain/Agregados/Desembolso.cs`) y enumeraciones `DestinatarioDesembolso` (`Becario`, `Universidad`) y `EstadoDesembolso` (`Programado`, `Aplazado`, `Pagado`, `ConIncidencia`, `Cancelado`) en `EnumsBeca.cs`.
  - Cada `Desembolso` exige `Monto > 0` (`DESEMBOLSO_MONTO_INVALIDO`, decisión confirmada sobre Anexo B #2).
  - `Beca.ProgramarDesembolsos(...)` valida que el programa tenga monto y modalidad definidos (`PROGRAMA_SIN_MONTO_NI_MODALIDAD`), que la beca esté `Activa` (rechazando con literales exactos en `Otorgada`, `Suspendida`, `Revocada`, `Concluida` e `Inactiva`), deriva el destinatario desde `ModalidadPago` del programa (`R9`), conserva intactos los desembolsos del periodo que no están en `Programado` (`Pagado`, `ConIncidencia`, `Cancelado`, `Aplazado`), verifica que la suma no cancelada del periodo no supere `TramoBeca.MontoAprobado` (`CALENDARIO_SUPERA_APROBADO`), incrementa `Version` (`ADR-25`) y emite el evento interno de dominio `CalendarioDesembolsosProgramado` (no sale por RabbitMQ).
  - El constructor de `Beca` añade el parámetro opcional final `IEnumerable<Desembolso>? desembolsos = null` tras `compromiso`, manteniendo compatibilidad con todos los RF previos.
- **Persistencia (`s4_becas`, migración `AgregarCalendarioDesembolsos`):**
  - Nueva tabla `s4_becas.desembolsos_beca` (con índice `ix_desembolsos_beca_beca_periodo`) cargada por `BecaRepositoryEfCore.ObtenerPorIdAsync` vía `.Include(b => b.Desembolsos)`.
  - `s4_becas.referencia_programas` añade `monto_por_periodo` (`numeric(18,2)`) y vuelve `modalidad` nullable (`ReferenciaPrograma` en `ReferenciasLocales.cs`) para poder representar programas sin configuración completa (`FA-1` / Escenario 10).
  - Nueva proyección local mínima `s4_becas.referencia_universidades` (`ReferenciaUniversidad`) para devolver el nombre legible de la universidad destinataria (`"UCAB"`, Escenario 2).
- **Endpoints públicos (`contracts/openapi.yaml`):**
  - `GET /api/v1/becas/{becaId}/calendario-desembolsos` (`CalendarioDesembolsosController.cs`, devuelve `ETag`): accesible a `FINANZAS` (global o acotado si `X-Actor-Programas` / claim `programas` viene poblado), `BECARIO` titular (exclusivamente su propio calendario) y `COORDINADOR` asignado al programa.
  - `PUT /api/v1/becas/{becaId}/calendario-desembolsos` (`CalendarioDesembolsosController.cs`, acepta `versionEsperada` o cabecera `If-Match`): exclusivo de `FINANZAS` (alcance global por defecto; si informa `ProgramasAsignados`, restringe a esos programas).

### Conexiones con el equipo y guía de acción para agentes

| Compañero / RF | Qué conecta / qué debe saber el agente | Punto exacto en código | Qué queda pendiente / cómo actuar |
|---|---|---|---|
| **Sebas** (`S4` — `RF-21` Suspender/Reanudar y `RF-22` Revocar) | **Ya conectado en `Beca.cs` (`DDD-09 / R12`, `§15.4`):** `Suspender(...)` pasa a `Aplazado` los desembolsos `Programado` cuya `FechaPrevista` cae en el rango de la suspensión (desde `HoyCaracas` hasta `FechaRevision`, o todos los `>= HoyCaracas` si es indefinida); `Reanudar(...)` devuelve los `Aplazado` a `Programado`; `Revocar(...)` pasa a `Cancelado` los `Programado`, `Aplazado` y `ConIncidencia` sin tocar los `Pagado`. | `Ascenso.S4.Becas.Domain/Agregados/Beca.cs` (`Suspender`, `Reanudar`, `Revocar`), `Desembolso.cs` (`Aplazar`, `ReprogramarTrasReanudacion`, `Cancelar`) y `BecaRepositoryEfCore.cs` | Para **futuros RF de Sebas (`RF-26` Renovación, `RF-27` Pausa, `Concluir`)**: al concluir una beca, invocar `desembolso.Cancelar()` sobre los desembolsos pendientes (`§15.4`), y confirmar en `RF-27` si la pausa aplica la misma regla `R12` de `Aplazado` (`Anexo B #12`). |
| **Jesús** (`S2` — `Programa`, `UniversidadAliada`, `CalendarioAcademico`) | **Proyecciones locales pendientes de consumidor Inbox (`ADR-05`):** S4 lee `s4_becas.referencia_programas` (`monto_por_periodo`, `modalidad`) y `s4_becas.referencia_universidades` (`universidad_id`, `nombre`). | `ReferenciasLocales.cs` (`ReferenciaPrograma`, `ReferenciaUniversidad`) y `ConsultaReferenciasCalendarioEfCore.cs` | 1) Cuando S2 publique eventos de creación/edición de `Programa` y `UniversidadAliada`, el consumidor Inbox en S4 debe poblar/actualizar `monto_por_periodo`, `modalidad` y `referencia_universidades`.<br>2) **Anexo B `HU-19.1` #1 (abierta):** S4 no valida aún que `fechaPrevista` caiga dentro del rango del periodo de cada universidad (`C4`/`RF-38`) hasta recibir dichas fechas desde S2. |
| **Leonel** (`S4` — futuro `RF-20`: `HU-20.1`, `HU-20.2`, `HU-20.3`) | **Base lista sobre el mismo agregado `Beca`:** `Desembolso` ya persiste en `s4_becas.desembolsos_beca` y `ProgramarDesembolsos` ya protege los desembolsos `Pagado`, `ConIncidencia`, `Cancelado` y `Aplazado`. | `Beca.cs` (`Desembolsos`, `TotalDesembolsado`, `ExigirDesembolsosPermitidos`), `Desembolso.cs`, `BecaDbContext.cs` | Implementado abajo en `RF-20`. |

---

## `RF-20` · Registro, confirmación de desembolsos y datos de pago (`registrar-desembolsos-y-datos-pago`, `HU-20.1`, `HU-20.2`, `HU-20.3`)

- **Estado:** Implementado en S4 (`HU-20.1`, `HU-20.2` y `HU-20.3` completas, 33 escenarios cubiertos).
- **Dominio (`DDD_v3.3 §11a, §11b, §15.4, §15.5`, `DDD-07`, `DDD-10`, `DDD-12`, `DDD-13`):**
  - Nueva entidad interna `Pago` (`Ascenso.S4.Becas.Domain/Agregados/Pago.cs`) y enums `EstadoPago` (`Registrado`, `Confirmado`, `Fallido`, `Devuelto`) y `TipoIncidenciaPago` (`Fallido`, `Devuelto`) dentro de `Desembolso` / agregado `Beca`.
  - **`Beca.TotalDesembolsado` real:** calcula la suma de pagos en estado `EstadoPago.Confirmado` vigentes (excluyendo `Registrado`, `Fallido` y `Devuelto`), conectando directamente con `Beca.MontoNoDesembolsado()` en `RF-22`.
  - Flujo en dos pasos (`RegistrarPago` sin OTP + `ConfirmarPago` con OTP `CONFIRMAR_PAGO`), coincidencia obligatoria de destinatario con el calendario (`desembolso.Destinatario`, `R9`), marcación inmutable `MarcarIncidenciaDesembolso` (`Fallido`/`Devuelto`) y resolución mediante nuevo `Pago` enlazado por `PagoAnteriorId` (`ResolverDesembolso` con OTP `RESOLVER_PAGO`).
  - Nuevo agregado raíz `DatosPago` (`DatosPago.cs`, `CuentaBancaria`, `NumeroCuentaCifrado`, `ConsultaDatosPago`), escritura exclusiva del becario titular con OTP `MODIFICAR_DATOS_PAGO` (bloqueada en `Revocada` y `Concluida`), presentación siempre enmascarada (`****1234`) y bitácora de lectura dedicada (`DDD-12`, distinta de `RegistroDecision`).
- **Seguridad y cifrado (`D5`, `ADR-18`):**
  - `CifradorDatosPagoAesGcm` implementa `ICifradorDatosPago` con `System.Security.Cryptography.AesGcm` (AES-256-GCM) leyendo `Seguridad:DatosPagoClaveBase64` de `IConfiguration` (o clave efímera aleatoria en memoria en desarrollo/pruebas, sin secretos hardcodeados).
- **Persistencia (`s4_becas`, migración `AgregarPagosYDatosPago`):**
  - Nuevas tablas `s4_becas.pagos_beca`, `s4_becas.datos_pago` y `s4_becas.bitacora_consultas_datos_pago`, más columnas `presupuesto_aprobado` (`numeric(18,2)`) y `desembolsado_base` (`numeric(18,2)`) en `s4_becas.referencia_programas`.
- **Endpoints públicos (`contracts/openapi.yaml`):**
  - `POST /api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos` (`201 Created`, registro sin OTP para `FINANZAS`).
  - `POST /api/v1/becas/{becaId}/pagos` (`200 OK`, confirmación con OTP `CONFIRMAR_PAGO`).
  - `POST /api/v1/desembolsos/{desembolsoId}/marcar-incidencia` (`200 OK`, marca `FALLIDO`/`DEVUELTO`).
  - `POST /api/v1/desembolsos/{desembolsoId}/resolver` (`200 OK`, nuevo pago con OTP `RESOLVER_PAGO`).
  - `GET` y `PUT /api/v1/becas/{becaId}/datos-pago` (`DatosPagoController.cs`, lectura enmascarada con bitácora financiera y escritura exclusiva del titular con OTP `MODIFICAR_DATOS_PAGO`).

### Conexiones con el equipo y guía de acción para agentes

| Compañero / Servicio | Qué conecta / qué debe saber el agente | Punto exacto en código | Qué queda pendiente / cómo actuar |
|---|---|---|---|
| **Sebas** (`S4` — `RF-22` Revocar beca y `RF-21` Suspender) | **Ya conectado en `Beca.cs`:** `TotalDesembolsado` ahora devuelve el monto real confirmado (`!= 0`), haciendo que `Beca.MontoNoDesembolsado()` reste lo pagado antes de revocar (`HU-22.2`). `Beca.Version` resuelve automáticamente carreras entre `ConfirmarPago` y `Revocar` (`HU-20.1` E6). | `Beca.cs` (`TotalDesembolsado`, `ValidarConfirmacionPago`, `ConfirmarPago`), `ConfirmarPago.cs` | Ninguno en S4; al concluir becas (`RF-26`/`Concluir`), seguir llamando `desembolso.Cancelar()` y usar `ExigirDesembolsosPermitidos()`. |
| **Jesús** (`S1` — `IServicioOtp`) | **Conectado vía `ValidadorOtpS1Http` (`S4 -> S1`):** consume OTP para `CONFIRMAR_PAGO` (`recursoId = desembolsoId`), `RESOLVER_PAGO` (`recursoId = desembolsoId`) y `MODIFICAR_DATOS_PAGO` (`recursoId = becaId`), traduciendo `OTP_INVALIDO` al mensaje literal de cada HU. | `ValidadorOtpS1Http.cs`, `ConfirmarPago.cs`, `ResolverDesembolso.cs`, `GuardarDatosPago.cs` | Confirmar en integración con S1 los nombres/valores de `TipoOperacionSensible` y el límite/espera de reenvío de OTP (`Anexo B HU-20.1 #1`). |
| **Jesús** (`S2` — `PresupuestoPrograma`) | **Proyección local + Outbox:** S4 valida el tope de presupuesto del programa (`HU-20.1` E5) sumando `pagos_beca` confirmados + `desembolsado_base` contra `s4_becas.referencia_programas.presupuesto_aprobado`, y publica `PagoConfirmado.v1` por Outbox. | `ConsultaPresupuestoProgramaDesembolsoEfCore.cs`, `ReferenciasLocales.cs`, `ConfirmarPago.cs`, `ResolverDesembolso.cs` | 1) Consumidor Inbox en `S4` debe acumular `presupuesto_aprobado` al recibir `AporteRegistrado.v1` desde `S2`.<br>2) Consumidor Inbox en `S2` debe invocar `PresupuestoPrograma.RegistrarDesembolso(...)` al recibir `PagoConfirmado.v1`. |
| **Daniel** (`S6` — notificaciones, línea de tiempo y reporte financiero) | **Outbox listo (`Ascenso.Contracts`):** S4 ya emite `PagoConfirmado.v1`, `PagoFallido.v1`, `PagoDevuelto.v1` y `DecisionRegistrada.v1` (`PAGO_REGISTRADO`, `PAGO_CONFIRMADO`, `PAGO_FALLIDO`, `PAGO_DEVUELTO`, `DATOS_PAGO_MODIFICADOS` con cuenta siempre enmascarada). | `ConfirmarPago.cs`, `MarcarIncidenciaDesembolso.cs`, `ResolverDesembolso.cs`, `GuardarDatosPago.cs`, `EventosBecasV1.cs` | Consumir `PagoConfirmado.v1` para notificar al becario (`HU-29.1`), proyectar trazabilidad financiera (`RF-35`/`RF-36`) y alimentar el futuro reporte financiero (`RF-23`). |
| **Infraestructura** (`D5`, `ADR-18`) | Cifrado AES-256-GCM encapsulado detrás de `ICifradorDatosPago`. | `ICifradorDatosPago` (`PuertosPagosYDatosPago.cs`), `CifradorDatosPagoAesGcm.cs` | Configurar `Seguridad:DatosPagoClaveBase64` vía gestor de secretos/KMS en producción. |

---

## `RF-25` · Aplicar la consecuencia por incumplimiento de permanencia (`aplicar-consecuencia-incumplimiento`, `HU-25.2`, Sebas)

- **Estado:** `HU-25.2` implementada del lado de S4 (Escenarios 1, 2, 3, 7, 8, 10, 11 y 12). Los Escenarios 4, 5, 6 y 9 (lo que ve el becario) viven en S5.
- **Depende de:** `definir-politica-consecuencias` (S2). Sin una política guardada para el programa, S4 no ofrece ninguna consecuencia. Los programas que la configuraron antes de este cambio tienen que volver a guardarla para que llegue `PoliticaConsecuenciasConfigurada.v1`.
- **Decisión sobre `R41` (17-dic-2026):** el orden es de **gravedad**, no una secuencia obligatoria. El coordinador elige cualquier consecuencia de la política vigente; la revocación directa de una beca *Activa* está permitida porque incumplir la permanencia es incumplimiento grave (`R19`, E11). DDD-19.
- **Dominio (`DDD-18`):**
  - Entidad interna `ConsecuenciaPermanencia` en `Beca` (`Domain/Agregados/ConsecuenciaPermanencia.cs`), enumeración local `Consecuencia` (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`) y registro de entrada `CasoIncumplimiento`.
  - `Beca.ValidarConsecuenciaPermanencia` (sin cambios, antes del código) y `Beca.AplicarConsecuenciaPermanencia`. Validan en orden: caso de la beca, siguiente paso ("Indica el siguiente paso para el becario."), consecuencia contemplada por la política vigente y una sola consecuencia por evaluación.
  - El llamado de atención no cambia el estado. La suspensión reutiliza `Suspender` (motivo = justificación, acción requerida = siguiente paso). La revocación reutiliza `Revocar` como incumplimiento grave.
  - `Suspender` y `Revocar` se partieron en `EjecutarSuspension`/`EjecutarRevocacion` (privados, sin subir `Version`) para que la consecuencia suba `Version` **una sola vez**. Su comportamiento público no cambia: las pruebas de `HU-21.x` y `HU-22.x` siguen en verde.
- **Persistencia (migración `AgregarConsecuenciasPermanencia`):** tabla `consecuencias_permanencia` (hija de `becas`, índice único `(beca_id, evaluacion_cumplimiento_id)`) y dos proyecciones locales (ACL, no son agregados): `referencia_politicas_consecuencias` y `casos_incumplimiento`.
- **Consumidor:** `ConsumidorEventosBecaRabbitMqWorker` suma las *routing keys* `PoliticaConsecuenciasConfigurada.v1` (S2) e `IncumplimientoDetectado.v1` (S5) en la misma cola `s4.beneficios-persona`. Las procesa `ProcesadorReferenciasConsecuencias` con Inbox (consumidor `s4.referencias-consecuencias`): upsert de la política con descarte de fotos más viejas e inserción idempotente del caso.
- **Endpoints públicos** (coordinador del programa, `PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma`; en `contracts/openapi.yaml`):
  - `GET /api/v1/becas/consecuencias/pendientes?programaId=`: casos "No cumple" sin consecuencia (*anti join* en SQL).
  - `GET /api/v1/becas/{becaId}/consecuencias/opciones?evaluacionCumplimientoId=`: condición, periodo y consecuencias disponibles (política vigente ∩ estado de la beca).
  - `POST /api/v1/becas/{becaId}/consecuencias/validar`: validación previa **sin código** (`204`). La interfaz pide el desafío `APLICAR_CONSECUENCIA_REVOCATORIA` a S1 solo si la revocación procede.
  - `POST /api/v1/becas/{becaId}/consecuencias` (`AplicarConsecuenciaCommand`): `200 { becaId, estado, consecuencia, operationId, version }`. El código solo se exige para `REVOCACION`; idempotente por `operationId`. Si la confirmación falla después de consumir el código, responde `REVOCACION_NO_CONFIRMADA` (R42).
- **Trazabilidad y eventos:** en la misma transacción, un solo `RegistroDecision` `CONSECUENCIA_APLICADA` (justificación en el registro, `datosJson` sin ella), `BecaSuspendida.v1` o `BecaRevocada.v1` si cambia el estado, y el evento nuevo `ConsecuenciaPermanenciaAplicada.v1` (sin la justificación interna).

### Conexiones por compañero

| Compañero | Qué conecta / comparte | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Leonel** (S4 — `Beca` compartido) | Entidad nueva en `Beca` y refactor interno de `Suspender`/`Revocar` sin cambio de comportamiento. | `Domain/Agregados/Beca.cs` (`AplicarConsecuenciaPermanencia`, `EjecutarSuspension`, `EjecutarRevocacion`), `BecaDbContext` y `BecaRepositoryEfCore` (incluye `ConsecuenciasPermanencia`). | Revisar el cambio. Si otra operación de RF-26/RF-27 carga `Beca` con otro repositorio, incluir la colección `ConsecuenciasPermanencia`. |
| **Jesús** (S2 — política; S1 — código) | Política vigente y código de un solo uso de la revocación. | `PoliticaConsecuenciasConfigurada.v1` (cambio 2) y `ValidadorOtpS1Http` con `TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA`. | S1 no cambia: `POST /api/v1/otp/challenges` ya acepta esa operación. Confirmar en integración que el valor numérico de la enumeración coincide (mismo punto pendiente de `RF-22`). |
| **Sebas** (S5) | Casos "No cumple" y registro de la consecuencia. | `IncumplimientoDetectado.v1` (entra) y `ConsecuenciaPermanenciaAplicada.v1` (sale). | Ninguno: S5 consume el evento nuevo en este mismo cambio. |
| **Daniel** (S6 — notificaciones) | Aviso al becario de la consecuencia y de su motivo (`HU-29.1`). | `ConsecuenciaPermanenciaAplicada.v1` y `BecaSuspendida.v1` (`Motivo`, `AccionRequerida`). | Consumir el evento nuevo y notificar. El aviso de la fecha de revisión ya sale de `HU-21.3`. |

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Entidad nueva `ConsecuenciaPermanencia` en `Beca`, método `AplicarConsecuenciaPermanencia` y separación interna de `Suspender`/`Revocar` en `EjecutarSuspension`/`EjecutarRevocacion` (una sola subida de `Version`) | Leonel (`Beca` compartido) | El agregado `Beca` es compartido; el cambio es aditivo y no cambia el comportamiento de `HU-21.x` ni `HU-22.x`. | **Acordado (19-dic-2026, Leonel)** |
| 2 | Contrato nuevo `ConsecuenciaPermanenciaAplicadaV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs` | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige acuerdo de todos (`openspec/config.yaml`). | **Pendiente** |
| 3 | Notificación al becario de la consecuencia aplicada (`HU-29.1`) desde S6, a partir de `ConsecuenciaPermanenciaAplicada.v1` y `BecaSuspendida.v1` | Daniel (S6) | La HU pide avisar al becario y la notificación le corresponde a S6. | **Pendiente** |
| 4 | Entradas **DDD-18** (entidad en `Beca`) y **DDD-19** (`R41` = orden de gravedad) en `docs/dominio/DDD_v3.3.md` | Todo el equipo | El DDD es compartido. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

### Decisiones provisionales (`aplicar-consecuencia-incumplimiento/design.md`, preguntas abiertas)

- **Una consecuencia por evaluación** (Anexo B `HU-25.2` #1): una segunda responde `409` `CONSECUENCIA_YA_APLICADA`.
- **Justificación interna** (Anexo B `HU-25.2` #2): el becario no la ve; solo viaja en `RegistroDecision`.
- **Llamado de atención sobre una beca *Revocada* o *Concluida*:** `409` `BECA_EN_ESTADO_FINAL`, con texto técnico.
- **Casos anteriores a la cola de S4:** no llegan a la proyección. En desarrollo se republican o se siembran en `casos_incumplimiento`.

---

## `RF-28` · Línea de tiempo de la beca (`consultar-linea-tiempo-beca`, `HU-28.1`) — Sebas

- **Estado:** S4 es el dueño funcional de RF-28 y la fuente autoritativa de sus decisiones. La proyección y la consulta viven en **S6** (`/api/v1/lineas-tiempo/*`, MongoDB), porque la línea de tiempo también necesita las decisiones de S5. Detalle en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`.
- **Cambios en S4:** ninguno de código. S6 consume el `DecisionRegistradaV1` que S4 ya publica.
- **Qué usa S6 de S4:**
  - todas las decisiones con sujeto `BECA`: `ACTIVACION`, `COMPROMISO_FIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION` y `PAGO_*`;
  - `OFERTA_ACEPTADA` (sujeto `POSTULACION`), con `DatosResumenJson.becaId`, que se muestra como otorgamiento.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | `becaId` en `DatosResumenJson` de `OFERTA_ACEPTADA` (`AceptarOferta.cs`) pasa a ser campo del contrato y no debe renombrarse. Ya está documentado en `contracts/EVENTOS_E_INTERFACES.md`. | Leonel (`AceptarOferta`, RF-16) y todo el equipo | `Ascenso.Contracts` es compartido, y S6 depende de ese campo para mostrar el otorgamiento. | **Acordado (19-dic-2026, Leonel)** |
| 2 | Los productores de RF-26 y RF-27 (`INACTIVACION`, `RENOVACION_*`, `PAUSA`, `REACTIVACION`) registran con sujeto `BECA`, `programaId` y `propietarioUsuarioId`. En `INACTIVACION`, además, el motivo va en `DatosJson.motivo` («beca no renovada» o «pausa vencida sin reactivar»). | Leonel (`Beca` compartido) | La línea de tiempo y el Escenario 9 de HU-28.1 dependen de esos datos. | **Acordado (19-dic-2026, Leonel)** |
| 3 | Completar `propietarioUsuarioId` en `SUSPENSION`, `REANUDACION` y `REVOCACION`. Hoy solo llevan `programaId`. | Leonel y Jesús | La línea de tiempo no lo necesita (S6 toma el titular de la cabecera de la beca), pero la consulta del caso propio de HU-35.2 sí. Es un ajuste opcional, fuera de este cambio. | **Acordado (18-dic-2026, Jesús; 19-dic-2026, Leonel)** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## `RF-34` (S6) · Datos de beca y pago para el reporte institucional (`generar-reporte-institucional`)

S6 ubica cada hecho de beca y pago en su periodo y enlaza la beca con la copia de su postulación (`HU-34.1`). Por eso S4 llena dos propiedades opcionales, compatibles con v1:

- `PostulacionId` en `BecaActivada.v1`: `AceptarOferta` la toma de la oferta; `FirmarCompromisoBeca` y `ReanudarBeca` la buscan con un `IOfertaRepository` opcional en el constructor, así que las pruebas que construyen el handler sin él siguen igual.
- `CodigoPeriodo` (periodo del desembolso) en `PagoConfirmado.v1`, `PagoFallido.v1` y `PagoDevuelto.v1`.

`BecaSuspendida.v1`, `BecaRevocada.v1` y `BecaInactivada.v1` también tienen `CodigoPeriodo` opcional, pero `SuspenderBeca` y `RevocarBeca` no lo llenan: S4 no conoce el periodo actual y S6 lo resuelve por el instante del evento. No cambia el dominio, las rutas ni las migraciones. Ver `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Propiedades opcionales nuevas en los eventos de beca y pago de `building-blocks/Ascenso.Contracts` (fila 1 de S6) | Todo el equipo | `Ascenso.Contracts` es compartido. | **Acordado (18-dic-2026, Jesús)** |
| 2 | Llenar `PostulacionId` en `AceptarOferta` y `FirmarCompromisoBeca`, y `CodigoPeriodo` en `ConfirmarPago`, `ResolverDesembolso` y `MarcarIncidenciaDesembolso` (fila 4 de S6) | Leonel | Son handlers de otro integrante; el de Sebas (`ReanudarBeca`) se cambia en el mismo PR. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de S6.

### Pendiente para `RF-26` y `RF-27` (Sebas)

Cuando S4 publique `BecaInactivada.v1` (beca no renovada o pausa vencida), la reactivación *Inactiva → Activa* (`BecaActivada.v1`) y `BecaConcluida.v1`, debe llenar:

- `CodigoPeriodo`: el periodo para el que la beca queda inactiva o vuelve a estar activa. **Hecho en `RF-26`** para la beca no renovada (`CierreVentanasRenovacion.cs`). La pausa vencida (`RF-27`) lo deja vacío: S4 no conoce el periodo actual y S6 lo resuelve por el instante del evento, igual que en `SuspenderBeca`.
- `PostulacionId`: en la reactivación. **Hecho en `RF-27`** (`ReactivarTrasPausa.cs`).

Con eso, el reporte institucional de S6 cuenta bien los Escenarios 11 y 12 de `HU-34.1`. Hoy esos escenarios se prueban en S6 con eventos simulados.

---

## `RF-26` · Solicitar la renovación de la beca (`solicitar-renovacion-beca`, `HU-26.1`)

- **Estado:** Implementado en S4 (Sebas). Es el primero de los tres cambios de RF-26; `resolver-solicitud-renovacion` (HU-26.2, depende de RF-25 fusionado) e `inactivar-becas-no-renovadas` vienen después en la misma rama.
- **Dominio:** agregado nuevo `VentanaRenovacion` (una por programa y periodo, `VentanaFechas` en UTC-4 con el cierre hasta las 23:59) y entidad `SolicitudRenovacion` dentro de `Beca` (`Beca.ValidarSolicitudRenovacion`, `Beca.SolicitarRenovacion`, `Beca.MontoRenovacion`, `Beca.CalcularCompromisoRenovacion`). El constructor de `Beca` solo ganó el parámetro opcional final `solicitudesRenovacion`.
- **Monto y reserva (decisiones del usuario del 17-dic-2026):** el monto es el del **último tramo** de la beca y se fija al enviar la solicitud (R31). Dentro de la duración original de la oferta (`Tramos.Count < Oferta.DuracionPeriodos`) **no** se reserva nada en S2, porque la oferta ya reservó toda la duración (R32); solo la renovación que **excede** esa duración reserva con `POST /internal/v1/fondos/reservas/renovaciones` antes de registrar, con compensación `COMPENSACION` si el registro falla.
- **Endpoints públicos:** `POST` y `GET /api/v1/becas/renovaciones/ventanas` (coordinador del programa), `GET /api/v1/becas/{becaId}/renovacion` (becario dueño o coordinador) y `POST /api/v1/becas/{becaId}/renovaciones` (becario dueño, `{codigoPeriodo, operationId}`), en `RenovacionesController.cs` y documentados en `contracts/openapi.yaml`.
- **Vínculo ADR-26:** `GET /internal/v1/reservas/{reservaId}/vinculo` ahora responde `SOLICITUD_RENOVACION` para las reservas de renovación por exceso.
- **Trazabilidad:** `RegistroDecision` `RENOVACION_SOLICITADA` + `RenovacionSolicitada.v1` + `DecisionRegistrada.v1` en la misma transacción que la beca.
- **Persistencia:** migración `AgregarSolicitudesRenovacion` (tablas `ventanas_renovacion` y `solicitudes_renovacion`, índices únicos `(programa_id, codigo_periodo)`, `(beca_id, codigo_periodo)` y `reserva_id` filtrado).

### Conexiones por compañero

| Compañero | Qué comparte / conecta | Punto exacto en código | Qué quedó pendiente / simulado |
|---|---|---|---|
| **Jesús** (S2 — presupuesto y cupos) | Reserva de la renovación que excede la duración original y su vínculo. | `IClienteReservasS2.ReservarRenovacionAsync` → `ClienteReservasS2Http` (`/internal/v1/fondos/reservas/renovaciones`, scope `fondos.reservar`); `ConsultarVinculoReservaHandler`. | El esquema de la ruta no cambia; cambia su significado (solo el exceso). Consumir `RenovacionSolicitada.v1` para vincular la reserva es opcional y solo aplica si trae `ReservaId`. |
| **Leonel** (S4 — oferta y desembolsos) | Duración original de la oferta y tramos de la beca. | `Oferta.DuracionPeriodos` (leído por `SolicitarRenovacionHandler`), `Beca.CalcularCompromisoRenovacion`. | Si `BecaFactory` llegara a crear todos los tramos de la duración al otorgar, la regla debe contar solo los tramos de origen `Renovacion`. |
| **Daniel** (S6 — notificaciones, RF-29) | Aviso al coordinador de una solicitud recibida (HU-26.1 paso 8). | `RenovacionSolicitadaV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`. | S6 todavía no lo consume. |

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Contrato nuevo `RenovacionSolicitadaV1` (con `ReservaId` opcional y `ExcedeDuracionOriginal`) en `Ascenso.Contracts` | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige acuerdo de todos (`openspec/config.yaml`). | **Acordado (18-dic-2026, Jesús)** |
| 2 | Consumo opcional de `RenovacionSolicitada.v1` en S2 para vincular la reserva, y aviso de que el conciliador de reservas huérfanas ya recibe `SOLICITUD_RENOVACION` del vínculo de S4 | Jesús (S2) | El cambio toca el flujo de reservas del servicio de otro integrante (ADR-26). | **Acordado (18-dic-2026, Jesús)** |
| 3 | Cambio del contrato de reserva de renovación a "solo exceso sobre la duración original": S4 solo llama a `/internal/v1/fondos/reservas/renovaciones` cuando el periodo excede la duración reservada por la oferta, y los consumidores de S2 de `RenovacionAprobada`/`RenovacionRechazada` solo actúan si traen `ReservaId` | Jesús (S2) | Decisión del usuario del 17-dic-2026 para no contar dos veces el presupuesto (R32 + R31); cambia el significado de un contrato de S2. | **Acordado (18-dic-2026, Jesús)** |
| 3b | La duración consumida se cuenta con los tramos de la beca, que hoy `BecaFactory` crea solo para el primer periodo | Leonel (S4) | La regla de exceso depende de cómo se crean los tramos de la oferta. | **Acordado (19-dic-2026, Leonel)** |
| 4 | Colección `SolicitudesRenovacion` y parámetro opcional nuevo `solicitudesRenovacion` en el constructor de `Beca` | Leonel (S4) | `Beca` es un agregado compartido (DDD_v3.3 §2.2). | **Acordado (19-dic-2026, Leonel)** |
| 5 | Aviso al coordinador con `RenovacionSolicitada.v1` (RF-29) | Daniel (S6) | El envío lo hace S6. | **Pendiente** |
| 6 | La ruta de YARP `/api/v1/renovaciones/**` apunta a S5, aunque la renovación es de S4 (ADR-02); este cambio no la usa | Jesús (gateway) | Evitar que alguien publique rutas de renovación en el servicio equivocado. | **Acordado (18-dic-2026, Jesús)** |
| 7 | Entrada **DDD-20** en `docs/dominio/DDD_v3.3.md` (monto del último tramo, reserva solo del exceso, `SolicitudRenovacion` con `ReservaId` opcional) | Todo el equipo | El DDD es un documento compartido. RF-25 usa DDD-16 a DDD-19 en otra rama; a RF-26 le corresponden DDD-20 a DDD-24. La posición de la fila se reordena al fusionar. | **Pendiente** |

---

## `RF-26` · Aprobar o rechazar la renovación (`resolver-solicitud-renovacion`, `HU-26.2`)

- **Estado:** Implementado en S4 (Sebas): Escenarios 1, 2, 7, 8, 9 y 13 de HU-26.2. El Escenario 15 (monto asignado al aprobar) queda fuera por la decisión del usuario del 17-dic-2026 (monto del último tramo, fijado al solicitar); sigue abierto para el cliente.
- **Dominio:** `Beca.AprobarRenovacion` (beca Activa y última evaluación "Cumple"; agrega el tramo `Renovacion` con el monto fijado al solicitar y pasa a *Renovada*) y `Beca.RechazarRenovacion` (la beca no cambia de estado). `SolicitudRenovacion` guarda quién resolvió, cuándo, la justificación y el `operationId`.
- **Cumplimiento:** S5 publica `CumplimientoEvaluado.v1` en **toda** evaluación; S4 lo proyecta en `referencia_cumplimiento_becas` (`ProyectorCumplimientoBecas`, Inbox `s4.cumplimiento-becas`, se queda con la evaluación más reciente).
- **Presupuesto:** aprobar no llama a S2. Rechazar libera en S2 (`RECHAZO`, `operationId` determinista) **solo** si la solicitud tuvo reserva propia (renovación que excede la duración original).
- **Endpoints públicos (coordinador del programa):** `GET /api/v1/becas/renovaciones/solicitudes`, `GET /api/v1/becas/{becaId}/renovaciones/{solicitudId}`, `POST .../aprobar` y `POST .../rechazar`, en `RenovacionesController.cs` y documentados en `contracts/openapi.yaml`.
- **Trazabilidad:** `RegistroDecision` `RENOVACION_APROBADA` / `RENOVACION_RECHAZADA` con la justificación + `RenovacionAprobada.v1` / `RenovacionRechazada.v1` (sin la justificación) en la misma transacción.
- **Persistencia:** migración `ResolverSolicitudesRenovacion` (columnas de resolución en `solicitudes_renovacion` y tabla `referencia_cumplimiento_becas`).

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Contratos nuevos `CumplimientoEvaluadoV1`, `RenovacionAprobadaV1` y `RenovacionRechazadaV1` en `Ascenso.Contracts` | Todo el equipo | `Ascenso.Contracts` es compartido. | **Acordado (18-dic-2026, Jesús)** |
| 2 | Consumidores en S2 de `RenovacionAprobada.v1` (`ConfirmarReservaCommand`) y `RenovacionRechazada.v1` (liberación de respaldo), que solo actúan si el evento trae `ReservaId` (contrato de reserva "solo exceso sobre la duración original") | Jesús (S2) | Sin el consumidor, el monto aprobado sigue en `RenovacionesPendientes` y no en `Otorgado` (el disponible es correcto, el desglose no). | **Acordado (18-dic-2026, Jesús)** |
| 3 | Aviso al becario de la decisión de renovación (`HU-29.1`) con los dos eventos | Daniel (S6) | El envío lo hace S6. | **Pendiente** |
| 4 | Relación Seguimiento ↔ Becas ampliada con `CumplimientoEvaluado` y entrada **DDD-21** en `docs/dominio/DDD_v3.3.md` | Todo el equipo | El DDD es compartido. | **Pendiente** |
| 5 | El tramo de renovación queda disponible para el calendario de desembolsos del periodo renovado (`RF-19`), que hoy exige beca *Activa*; la transición *Renovada* → *Activa* la hace `HU-38.2` al marcar el periodo actual | Leonel (S4) y Jesús (RF-38) | Sin esa transición, una beca *Renovada* no programa desembolsos del nuevo periodo. | **Acordado (18-dic-2026, Jesús; 19-dic-2026, Leonel)** |

---

## `RF-26` · Inactivar las becas no renovadas al cerrar la ventana (`inactivar-becas-no-renovadas`, `HU-26.2`)

- **Estado:** Implementado en S4 (Sebas): Escenarios 4, 5, 6, 11, 12 y 14 de HU-26.2, con el disparador automático de R38/DDD-08 (aceptado provisionalmente por el usuario el 17-dic-2026) en lugar de la confirmación manual del coordinador de la HU.
- **Dominio:** `Beca.InactivarPorNoRenovacion(periodo)` (beca Activa sin solicitud o con la renovación rechazada; no toca la exceptuada, la de solicitud pendiente ni la que ya tiene un tramo del periodo; idempotente; no libera presupuesto ni cupo, R27) y `Beca.RegistrarExcepcionRenovacion` (entidad `ExcepcionRenovacion`, "Justifica la excepción."). `VentanaRenovacion.CierreCompletadoUtc`.
- **Proceso programado:** `ProcesarCierreVentanasRenovacionJob` (Hangfire `s4-cierre-ventanas-renovacion`, cron `Hangfire:CronCierreVentanasRenovacion`, por defecto cada 5 minutos). Páginas de 100, una transacción por beca con `RegistroDecision` `INACTIVACION` automático y `BecaInactivada.v1`. Completa la ventana solo cuando no quedan solicitudes pendientes, así inactiva en una corrida posterior la beca rechazada después del cierre.
- **Doble beneficio:** S4 consume su propio `BecaInactivada.v1` en `s4.beneficios-persona` (`ProcesadorEventosBeneficios`), igual que `BecaRevocada.v1`.
- **Endpoints públicos (coordinador del programa):** `GET /api/v1/becas/renovaciones/ventanas/{ventanaId}/becas-sin-solicitud` y `POST /api/v1/becas/{becaId}/renovaciones/excepciones`.
- **Shared Kernel:** `TipoDecision.EXCEPCION_RENOVACION = 39`.
- **Persistencia:** migración `AgregarExcepcionesYCierreRenovacion` (tabla `excepciones_renovacion` y columna `ventanas_renovacion.cierre_completado_utc`).

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Valor nuevo `EXCEPCION_RENOVACION = 39` en `TipoDecision` (Shared Kernel) y catálogo §14 del DDD (entrada **DDD-22**) | Todo el equipo | El Shared Kernel y el DDD son compartidos; el valor va al final y no cambia los existentes. | **Shared Kernel acordado por Jesús (18-dic-2026)**; falta confirmar DDD-22 con el equipo |
| 2 | Inactivación automática al cierre de la ventana (R38/DDD-08) en lugar de la confirmación manual de HU-26.2, también para la beca con la renovación rechazada (aceptado provisionalmente por el usuario el 17-dic-2026) | Todo el equipo | Cambia el flujo que describe la HU; sigue abierto para el cliente (preguntas 15 y 11). | **Pendiente** |
| 3 | Desembolsos del periodo siguiente de una beca *Inactiva*: `ExigirActivaParaCalendario` y `ExigirDesembolsosPermitidos` ya los bloquean; confirmar que los ya programados no se ejecutan | Leonel (S4, RF-19/RF-20) | La beca no renovada no recibe dinero en ese periodo (C3). | **Acordado (19-dic-2026, Leonel)** — confirmado en RF-19/RF-20 |
| 4 | Aviso al becario de la inactivación (`HU-29.1`) con `BecaInactivada.v1` | Daniel (S6) | El envío lo hace S6. | **Pendiente** |
| 5 | Proyección de `BecaInactivada.v1` en S3, sin cambios de contrato | Daniel y Diego (S3) | S3 ya lo consume; ahora se publica de verdad. | **Pendiente** |

### Frontend de RF-26 (`mostrar-renovacion`, Sebas)

- **Pantallas:** aviso de la ventana en «Mi beca» con la única acción primaria «Solicitar renovación» (Figma 09) y pestaña «Renovación» (becario titular y coordinador del programa); bandeja `/renovaciones`, detalle `/renovaciones/{becaId}/{solicitudId}` y `/renovaciones/ventanas` (solo `COORDINADOR`).
- **Rutas de S4 que usa (sin cambios en el servicio):**
  1. `GET /api/v1/becas/{becaId}/renovacion`;
  2. `POST /api/v1/becas/{becaId}/renovaciones`;
  3. `GET /api/v1/becas/renovaciones/ventanas?programaId&codigoPeriodo`;
  4. `POST /api/v1/becas/renovaciones/ventanas` (lee `ventanaExistente` del `409 VENTANA_YA_DEFINIDA`);
  5. `GET /api/v1/becas/renovaciones/ventanas/{ventanaId}/becas-sin-solicitud`;
  6. `POST /api/v1/becas/{becaId}/renovaciones/excepciones`;
  7. `GET /api/v1/becas/renovaciones/solicitudes?programaId&estado`;
  8. `GET /api/v1/becas/{becaId}/renovaciones/{solicitudId}`;
  9. `POST …/{solicitudId}/aprobar`;
  10. `POST …/{solicitudId}/rechazar`.

  Además lee el resumen `GET /api/v1/becas/{becaId}` de la base.
- **S2 (Jesús, sin cambios, solo lectura):** `GET /api/v1/periodos` (selector de periodo), `GET /api/v1/programas` (nombres de los programas asignados) y `GET /api/v1/programas/{programaId}/presupuesto` (disponible y renovaciones pendientes en el detalle; si falla, la decisión sigue disponible).
- **Prefijo `/api/v1/renovaciones`:** en el BFF y en YARP sigue apuntando a S5 (acuerdo 6 de RF-26) y el frontend no lo usa; `router.test.ts` fija que las rutas de renovación bajo `/api/v1/becas` van a S4.
- **Observaciones (no bloquean):**
  - **H1:** no hay listado de las ventanas de un programa; el coordinador elige programa y periodo (HU-26.1 FA-2). Si se pide ver todas, se agrega una consulta de solo lectura en otro cambio.
  - **H2:** el detalle de la solicitud no trae el nombre del becario; la pantalla lo toma del resumen de la beca.
  - **H3:** `RenovacionBecaDto.mensaje` sin ventana dice «tu programa» también al coordinador; se muestra tal cual.

---

## `RF-27` · Pausar y reactivar una beca (`pausar-y-reactivar-beca`, `HU-27.1`, `HU-27.2`, Sebas)

- **Estado:** Implementado en S4, sobre `main` con RF-25 (contrato `CondicionesPermanenciaConfiguradasV1`) y RF-26 ya fusionados.
- **Dominio:** `Beca` pasa a `partial` y la pausa vive en `Domain/Agregados/BecaPausa.cs`, para no chocar con otros RF en `Beca.cs`. Entidad nueva `SolicitudPausa` (motivo `LicenciaMedica`/`RetiroTemporal`, duración en meses, explicación, estado *Pendiente*/*Aprobada*/*Rechazada*). Métodos `SolicitarPausa`, `AprobarPausa`, `RechazarPausa`, `ReactivarTrasPausa`, `MarcarAvisoVencimientoPausaEnviado` y `VencerPausa`. La pausa aprobada es una `Suspension` de tipo `Pausa` con motivo "Pausa" y fecha de revisión = vencimiento (aprobación + meses, UTC-4). No se agregan transiciones a `TransicionesBeca` ni parámetros al constructor de `Beca`. Mensajes en `MensajesPausa.cs`.
- **Desembolsos (`Anexo B #12` abierto):** al aprobar, los `Programado` dentro de la pausa pasan a `Aplazado`; al reactivar, solo vuelven a `Programado` los de fecha igual o posterior a la reactivación (`Desembolso.ReprogramarSiVenceDesde`). Los que vencieron durante la pausa siguen `Aplazado` hasta que el cliente responda. Al vencer la pausa no se tocan: la beca *Inactiva* ya no puede pagarlos.
- **Endpoints públicos (`contracts/openapi.yaml`, `PausasBecaController.cs`):**
  - `POST /api/v1/becas/{becaId}/pausas` (becario titular; otro becario recibe `404`) y `GET /api/v1/becas/{becaId}/pausas` (titular o coordinador).
  - `POST /api/v1/becas/{becaId}/pausas/{solicitudId}/resolver` (`APROBAR`/`RECHAZAR`), `POST /api/v1/becas/{becaId}/reactivar-tras-pausa` (`FAVORABLE`/`NO_FAVORABLE`), `GET /api/v1/becas/pausas/pendientes` y `GET /api/v1/becas/pausas/vigentes` (coordinador del programa).
  - `GET /api/v1/becas/{becaId}/acciones` ahora incluye `ReactivarTrasPausa`.
- **Trazabilidad (sin tocar el Shared Kernel, decisión D-6):** `RegistroDecision` `PAUSA` con `datosJson.fase` = `SOLICITADA`/`APROBADA`/`RECHAZADA`; `REACTIVACION` con `datosJson.resultado` = `FAVORABLE`/`NO_FAVORABLE`; `INACTIVACION` automática (actor Sistema) al vencer. La explicación del becario no va al registro ni a los eventos.
- **Eventos:** `BecaSuspendida.v1` al aprobar (`TipoSuspension = PAUSA`, `Motivo = "Pausa"`), `BecaActivada.v1` al reactivar (con `PostulacionId`, para RF-34), `RevisionSuspensionAlcanzada.v1` con el campo opcional nuevo `TipoSuspension = PAUSA` el día del vencimiento (HU-21.3 ahora envía `SUSPENSION`) y `BecaInactivada.v1` con `Motivo = "PAUSA_VENCIDA"` al vencer. El evento de dominio `BecaInactivada` es el mismo de RF-26, con `CodigoPeriodo` vacío; el `RegistroDecision` `INACTIVACION` de la pausa no lleva `codigoPeriodo`, así que el listado de becas sin solicitud de RF-26 no la confunde con una inactivación por cierre de ventana.
- **Mensajería entrante:** `ProcesadorCondicionesPrograma` (Inbox `s4.referencia-pausa-programas`) proyecta `DuracionMaxPausaMeses` de `CondicionesPermanenciaConfiguradas.v1` en `s4_becas.referencia_pausa_programas`; llega por la cola existente de `ConsumidorEventosBecaRabbitMqWorker`. `ProcesadorEventosBeneficios` ya consume `BecaInactivada.v1` desde RF-26; la pausa vencida reutiliza ese camino para excluir la beca del doble beneficio (C3).
- **Tarea programada:** `VigilarPausasJob` (Hangfire `s4-vencimiento-pausas`, `Hangfire:CronVencimientoPausas`, cada hora): avisa el día del vencimiento y, terminado ese día (23:59 UTC-4, R20), deja la beca *Inactiva*.
- **Persistencia:** migración `AgregarPausasBeca` (tablas `solicitudes_pausa_beca` y `referencia_pausa_programas`).
- **Pendiente:** un programa sin `CondicionesPermanenciaConfiguradas.v1` proyectado responde `503` al pedir la pausa (decisión D-5). Los programas configurados antes de RF-25 deben volver a guardar sus condiciones en S2.

### Conexiones por compañero

| Compañero | Qué conecta / comparte | Punto exacto en código | Qué queda pendiente |
|---|---|---|---|
| **Leonel** (S4 — `Beca` y desembolsos) | `Beca` ahora es `partial`; pausa en `BecaPausa.cs`; reprogramación parcial de los desembolsos `Aplazado` al reactivar. | `Domain/Agregados/BecaPausa.cs`, `SolicitudPausa.cs`, `Desembolso.ReprogramarSiVenceDesde`, `BecaRepositoryEfCore` (incluye `SolicitudesPausa`). | Si otro repositorio carga `Beca`, incluir `SolicitudesPausa`. Cuando el cliente responda el Anexo B #12, ajustar `ReactivarTrasPausa` (pagar o cancelar los `Aplazado` de la pausa). |
| **Jesús** (S2 — condiciones de permanencia) | S4 usa solo `DuracionMaxPausaMeses` del evento de RF-25. | `ProcesadorCondicionesPrograma`, `ReferenciaPausaPrograma`, `ConsultaDuracionMaxPausaEfCore`. | Nada en S2. Cierra el acuerdo #4 de RF-25 en `services/Ascenso.S2.CatalogoFondos/INTEGRACION_EQUIPO.md`. |
| **Daniel** (S6 — notificaciones y línea de tiempo) | Aviso al becario de la decisión, aviso al coordinador del vencimiento y línea de tiempo. | `BecaSuspendida.v1` (`TipoSuspension = PAUSA`), `RevisionSuspensionAlcanzada.v1` (`TipoSuspension`), `BecaInactivada.v1` (`PAUSA_VENCIDA`) y `DecisionRegistrada.v1` (`PAUSA` con `fase`, `REACTIVACION` con `resultado`). | Consumirlos en `RF-29`/`RF-28`. El rechazo y la solicitud se notifican a partir de `DecisionRegistrada.v1` (`PropietarioUsuarioId` = becario). |
| **Daniel y Diego** (S3) | `BecaInactivada.v1` ya lo consumen. | `EventosBecasV1.cs` | Ninguno: el contrato no cambia. |

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Campo opcional `TipoSuspension` en `RevisionSuspensionAlcanzadaV1` (`building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs`) | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige acuerdo de todos (`openspec/config.yaml`); el cambio es compatible con v1. | **Acordado (18-dic-2026, Jesús)** |
| 2 | Vocabulario del `Motivo` de `BecaInactivada.v1`: códigos constantes `NO_RENOVADA` (RF-26) y `PAUSA_VENCIDA` (RF-27); el texto legible va en la justificación del `RegistroDecision` | Leonel y Daniel | Los consumidores de S3 y S6 distinguen el motivo con un solo formato. | **Acordado por Jesús (18-dic-2026) y Leonel (19-dic-2026)**; falta el OK de Daniel |
| 3 | S4 consume `CondicionesPermanenciaConfiguradas.v1` usando solo `DuracionMaxPausaMeses`, y esta rama depende de la de RF-25 | Jesús (S2) | Cierra el acuerdo #4 de RF-25 y fija el orden de fusión de los PR. | **Acordado (18-dic-2026, Jesús)** |
| 4 | `Beca` como `partial`, entidad `SolicitudPausa`, métodos de pausa y reprogramación parcial de desembolsos `Aplazado` (Anexo B #12 abierto) | Leonel | El agregado `Beca` y el calendario de desembolsos son compartidos. | **Acordado (19-dic-2026, Leonel)** |
| 5 | Reutilizar `TipoDecision.PAUSA` con `fase` y `REACTIVACION` con `resultado` (sin tipos nuevos en el Shared Kernel) | Daniel (S6) | S6 filtra la auditoría y nombra los eventos de la línea de tiempo por esos campos de `DecisionRegistrada.v1`; no deben renombrarse (acuerdo 6 de `RF-28` en S6). | **Pendiente** |
| 6 | Aviso al becario de la decisión sobre la pausa y aviso al coordinador del vencimiento desde S6 (`RF-29`) | Daniel (S6) | La HU pide avisar y la notificación le corresponde a S6. | **Pendiente** |

### Interfaz de la pausa (`mostrar-pausa`, frontend, Sebas)

- **Rutas que consume la plataforma:** las seis de `PausasBecaController` (`POST` y `GET /api/v1/becas/{becaId}/pausas`, `GET /api/v1/becas/pausas/pendientes`, `GET /api/v1/becas/pausas/vigentes`, `POST .../pausas/{solicitudId}/resolver` y `POST .../reactivar-tras-pausa`), además de `GET /api/v1/reportes-academicos?becaId=` de S5 (información académica antes de reactivar) y `GET /api/v1/programas` y `GET /api/v1/programas/{id}` de S2 (nombre del programa y nota informativa con la duración máxima).
- **Mensajes:** la interfaz no valida reglas de negocio y muestra el `detail` de S4 tal cual (motivo vacío como `null`, duración vacía como `0`, decisión o verificación sin elegir como `null`). **No cambiar los `detail` de estas rutas sin avisar:** son los literales de HU-27.1 y HU-27.2 que ve la persona.
- **Observación (sin cambio en esta rama):** `GET /api/v1/becas/{becaId}/pausas` con `DIRECCION` o `FINANZAS` responde `403` con «Solo el becario titular puede solicitar la pausa de su beca.», que no corresponde a una consulta. Hoy no afecta: la sección «Pausa» no se declara para esos roles. Si el Anexo B #2 la abre a ellos, corregir el mensaje en `ConsultarPausasBecaHandler`.
- **Observación (rol del titular):** las rutas de pausa exigen el rol `BECARIO` (`ExigirBecarioDueno`), mientras que el resumen de la beca admite también `POSTULANTE` porque S1 todavía no cambia el rol al aceptar la oferta (acuerdo #3 del resumen, más abajo). Hasta que S1 lo cambie, un titular con rol `POSTULANTE` no ve «Solicitar pausa» ni el panel «Pausa».

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## `RF-26` / `HU-38.2` · La beca Renovada vuelve a Activa al marcarse el periodo actual (`activar-becas-renovadas-al-iniciar-periodo`, Sebas)

- **Qué cambia:**
  - S4 consume `PeriodoMarcadoActual.v1` de S2 (`ProcesadorInicioPeriodo`, cola actual de `ConsumidorEventosBecaRabbitMqWorker`, Inbox `s4.inicio-periodo`) y guarda el inicio pendiente en `s4_becas.inicios_periodo` (migración `AgregarIniciosPeriodo`).
  - La tarea de Hangfire `s4-inicio-periodo` (`Hangfire:CronInicioPeriodo`, cada 5 minutos por defecto) ejecuta `ProcesarInicioPeriodoJob`. La tarea pasa a *Activa* cada beca *Renovada* con tramo de renovación para ese periodo (`Beca.IniciarNuevoPeriodo`), una transacción por beca. Cada transacción guarda un `RegistroDecision` `ACTIVACION` automático y publica `BecaActivada.v1`.
- **Qué no cambia:** la inactivación de las renovaciones rechazadas la sigue haciendo el cierre de ventana (R38, DDD-22). Tampoco cambian los contratos: `PeriodoMarcadoActual.v1` y `BecaActivada.v1` ya existían.
- **Pruebas:** `tests/Unit/InicioPeriodoRenovadaTests.cs`, `tests/Unit/InicioPeriodoHandlersTests.cs` y `tests/Integration/InicioPeriodoTests.cs`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | S4 implementa su parte de `HU-38.2`: activar las becas *Renovada* al recibir `PeriodoMarcadoActual.v1` | Jesús (dueño de `RF-38`) | La historia es de su RF; S2 ya publica el evento y el contrato ya declaraba a S4 como consumidor. | **Pendiente** |
| 2 | Método nuevo `Beca.IniciarNuevoPeriodo` y tabla `inicios_periodo` en S4 | Leonel | `Beca` se comparte entre Leonel y Sebas (DDD §2.2). | **Acordado (22-dic-2026, Leonel)** |
| 3 | Nuevo caso en que se publica `BecaActivada.v1` (descripción en `contracts/EVENTOS_E_INTERFACES.md`) | Daniel y Diego (S3 y S6), Sebas (S5) | Los consumidores lo tratan igual que una reanudación; no cambia el contrato. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## Resumen de la beca y nombre del autor (`preparar-base-frontend-becas`, `HU-17.2`, `HU-18.1`, `HU-21.1`, Sebas)

- **Ruta nueva:** `GET /api/v1/becas/{becaId}` (`ConsultarResumenBecaQuery`, handler delgado de solo lectura, en `GestionBecaController.cs`). Responde `becaId`, `programaId`, `nombrePrograma`, `universidadId`, `postulanteId`, `nombreTitular`, `codigoPeriodo` (periodo del último tramo, `Beca.PeriodoVigente()`), `estado` (texto de `EstadoBeca`), `montoAprobado` (suma de los tramos, `Beca.MontoAprobadoTotal()`), `montoRecibido` (`Beca.TotalDesembolsado`: pagos confirmados) y `moneda`. Documentada en `contracts/openapi.yaml` (`ResumenBecaResponse`).
- **Campo `periodos`:** lista ordenada de los periodos de los tramos (`Beca.PeriodosOrdenados()`). Se agregó tras el recorrido: la beca nace con todos sus tramos (R32), así que `codigoPeriodo` (el último tramo) no es el periodo en curso, y S4 no conoce el calendario. El frontend elige el periodo actual con el calendario de S2.
- **Lecturas nuevas en `Beca`:** `PeriodoVigente()`, `PeriodosOrdenados()` y `MontoAprobadoTotal()` en el archivo propio `Domain/Agregados/BecaResumen.cs`. No cambian estado, `Version` ni persistencia.
- **Referencias:** `IConsultaReferenciasResumenBeca` / `ConsultaReferenciasResumenBecaEfCore` leen `referencia_programas` (nombre) y `referencia_personas` (nombre y cédula) de `s4_becas`. Si la proyección aún no tiene el dato, el campo sale `null`.
- **Acceso:** `PoliticaAutorizacionGestionBeca.ExigirAccesoResumen`: titular por cédula con rol `BECARIO` **o `POSTULANTE`** (`EsTitularPorCedula`), coordinador del programa, `DIRECCION` y `FINANZAS` (global o acotado a sus programas, igual que el calendario). Cualquier otra persona recibe `404` «La beca no existe.», igual que una beca inexistente.
- **Nombre del autor:** `ActorHttpHelper` decodifica `X-Actor-Nombre` con `Uri.UnescapeDataString` (el BFF lo enviará con `encodeURIComponent`). Un valor sin codificar queda igual. Lo usan los controladores que ya resuelven el actor con `ActorHttpHelper` (pagos, datos de pago, consecuencias, pausas, renovaciones y el resumen). `CalendarioDesembolsosController` tiene su propio resolutor, pero no lee el nombre, así que no cambia. `GestionBecaController` sigue con su resolutor propio en las demás acciones.
- **Pruebas:** `tests/Unit/ResumenBecaHandlerTests.cs` y `tests/Integration/ResumenBecaApiTests.cs` (cada rol, persona ajena con `404` y «José Pérez» codificado). La API expone sus internos a `Ascenso.S4.Becas.IntegrationTests` (`InternalsVisibleTo`) para probar `ActorHttpHelper`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Ruta `GET /api/v1/becas/{becaId}` y lecturas `PeriodoVigente()`, `PeriodosOrdenados()` y `MontoAprobadoTotal()` en `Beca` (archivo `BecaResumen.cs`) | Leonel (`Beca` compartido) | El agregado y el controlador de la beca son compartidos; el cambio es aditivo y de solo lectura. | **Acordado (22-dic-2026, Leonel)** |
| 2 | `X-Actor-Nombre` viaja codificado con `encodeURIComponent` desde el BFF y S4 lo decodifica | Leonel (RF-20 usa el nombre del autor en HU-20.2 y HU-20.3) | Una cabecera HTTP no admite tildes; sin codificar, «José Pérez» no llega bien. | **Acordado (22-dic-2026, Leonel)** |
| 3 | El resumen admite al titular con rol `POSTULANTE` mientras S1 no cambie el rol a `BECARIO` al aceptar la oferta | Jesús (S1) y Leonel | Hoy la persona sigue con el rol de postulante después de aceptar (design §14). Cuando S1 lo cambie, se puede quitar `POSTULANTE`. | **Acordado por Leonel (22-dic-2026)**; falta el OK de Jesús (S1) |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte (`services/Ascenso.S1.Identidad/INTEGRACION_EQUIPO.md`).

---

## `RF-15` a `RF-18` · Pantallas de ofertas, compromiso e historial (`mostrar-ofertas-compromiso-historial`, frontend de Leonel)

- **Rutas nuevas (solo lectura, sin `RegistroDecision` ni Outbox, sin migración ni cambios de dominio):**
  - `GET /api/v1/ofertas/mias` → `ListarMisOfertasQuery` (`CasosDeUso/Ofertas/ListarOfertas.cs`): ofertas del titular (`POSTULANTE` o `BECARIO`) con `nombrePrograma`, estado visible (`Expirada` si venció a las 23:59 UTC-4 aunque Hangfire no la haya procesado) y `puedeResponder`; pendientes primero y luego por fecha límite descendente. Otro rol: `403` «No tienes permiso para consultar estas ofertas.» (texto de interfaz).
  - `GET /api/v1/ofertas/candidatas?programaId=` → `ListarPostulacionesCandidatasQuery`: postulaciones de `postulaciones_seleccionadas` del programa con su oferta (la pendiente o, si no hay, la de fecha límite más reciente), nombre y cédula de `referencia_personas` (null si no están) y `puedeGenerarOferta` (En evaluación, sin oferta `Pendiente` ni `Aceptada`, igual que `EmitirOfertaHandler`). Autorización: `OfertasComun.ExigirCoordinadorDePrograma` (`403` «No tienes permiso para gestionar este programa.»).
- **Respuestas ampliadas (aditivas):**
  - `POST /api/v1/ofertas/{id}/aceptar` devuelve `OfertaAceptadaRespuesta` (`OperacionConfirmada` + `becaId`, `estadoBeca`, `siguientePaso`), que `ResultadoOperacionOferta` ya calculaba.
  - `DetalleOfertaDto` agrega `nombrePrograma` (`ConsultarOfertaHandler` recibe `IReferenciaProgramaOferta`).
- **Puerto nuevo:** `IConsultaListadosOfertas` / `ConsultaListadosOfertasEfCore` (todo en `s4_becas`, `AsNoTracking`).
- **Contrato:** `contracts/openapi.yaml` (rutas `/api/v1/ofertas/mias` y `/api/v1/ofertas/candidatas`; esquemas `OfertaPropia`, `OfertaDePostulacion`, `PostulacionCandidata`, `OfertaAceptadaRespuesta`; `nombrePrograma` en `DetalleOfertaRespuesta`). Sin cambios en `Ascenso.Contracts` ni en eventos.
- **Pruebas:** `tests/Unit/OfertasListadosTests.cs`, `tests/Integration/ConsultaListadosOfertasEfCoreTests.cs` (SQLite, como el resto de la persistencia de S4) y casos nuevos en `tests/Integration/OfertasApiTests.cs`.
## `RF-19` / `RF-20` · Pantallas de desembolsos y datos de pago (`mostrar-desembolsos-pagos`, `HU-19.1`, `HU-20.1`, `HU-20.2`, `HU-20.3`, Sebas)

- **Consultas nuevas de solo lectura** (`BandejaDesembolsosController`, handlers delgados en `Application/CasosDeUso/Desembolsos/BandejaDesembolsos.cs`, puerto `IConsultaBandejaDesembolsos` y `Infrastructure/Persistencia/ConsultaBandejaDesembolsosEfCore.cs`, con `AsNoTracking` y las proyecciones locales de persona, programa y universidad; no cargan el agregado):
  - `GET /api/v1/desembolsos?desde&hasta&programaId&estado`: bandeja de Finanzas por rango de fecha prevista, con becario, programa, destinatario, estado, tipo de incidencia y el pago registrado pendiente de confirmar (`DesembolsoBandejaDto`).
  - `GET /api/v1/becas/calendarios?periodo&programaId&soloIncompletos`: una fila por beca con tramo en el periodo, con lo aprobado y lo programado sin cancelados (`CalendarioBecaResumenDto`). Con `soloIncompletos=true`, solo becas *Activa* por debajo de lo aprobado.
  - **Acceso:** `PoliticaAutorizacionCalendarioDesembolsos.ExigirAlcanceFinanzas`: solo `FINANZAS`, global sin `X-Actor-Programas` o acotado a esos programas. Otro rol, o pedir un programa fuera del alcance, da `403 ACCESO_DENEGADO_CALENDARIO`. Un rango o estado inválido da `400 FILTRO_DESEMBOLSOS_INVALIDO` (nuevo en `Program.cs`).
- **`MotivoNoModificable` en `DatosPagoDto`:** el texto de `MensajesBeca` cuando la beca está *Revocada* o *Concluida* (`DatosPago.MotivoNoModificable`, la misma regla de `ValidarEstadoBecaParaModificar`), `null` si se pueden modificar.
- **Corrección de dominio (D8):** `Beca.ProgramarDesembolsos` ya no borra el desembolso *Programado* que tiene un pago *Registrado* pendiente de confirmar; lo conserva y lo cuenta en el tope del periodo. Antes se perdía el pago sin ninguna decisión que lo anulara. Sin migración.
- **Pruebas:** `tests/Unit/CalendarioDesembolsosDominioTests.cs` (escenario «Edición con un pago pendiente de confirmar», escrito antes de la corrección y que fallaba), `tests/Unit/BandejaDesembolsosHandlersTests.cs`, `tests/Unit/DatosPagoHandlersTests.cs` (motivo), `tests/Integration/ConsultaBandejaDesembolsosEfCoreTests.cs`, `tests/Integration/BandejaDesembolsosApiTests.cs` y, en `PagosYDatosPagoApiTests.cs`, la marca con `X-Actor-Nombre: Ana%20P%C3%A9rez` que deja «Ana Pérez» como autor.
- **Ya resuelto en la base (`preparar-base-frontend-becas`):** la decodificación de `X-Actor-Nombre` y el formato de texto de `POST /api/v1/otp/challenges` en S1 (huecos H3 y H6 del plan).
## Gestión del estado de la beca en el frontend y bandeja de suspensiones (`mostrar-gestion-estado-beca`, `RF-21`, `RF-22`, `HU-21.1`, `HU-21.2`, `HU-21.3`, `HU-22.1`, Sebas)

- **Consulta nueva (hueco H1 del design):** `GET /api/v1/becas/suspensiones/vigentes` en `GestionBecaController` (ruta absoluta, fuera de `{becaId:guid}`). `ListarSuspensionesVigentesQuery` con handler delgado: autoriza con `PoliticaAutorizacionGestionBeca.ExigirProgramasCoordinados` (solo `COORDINADOR` con programas; otro rol, `403` «Solo el coordinador del programa de esta beca puede gestionarla.») y pasa `IRelojNegocio.HoyCaracas` al puerto `IConsultaSuspensionesBeca` (`Puertos/PuertosSuspensiones.cs`).
- **Lectura:** `ConsultasSuspensionesEfCore` une `suspensiones_beca` abiertas de tipo `Suspension` (no pausas) con las becas *Suspendida* de esos programas, más `referencia_personas` y `referencia_programas` de `s4_becas`, sin cargar el agregado. `revisionAlcanzada = fechaRevision <= hoyCaracas`, el mismo criterio que el proceso programado de HU-21.3 (R20); una indefinida nunca la alcanza. Sin migración, sin eventos, sin `RegistroDecision` (es una consulta) y sin cambios de dominio.
- **Contrato:** ruta y esquema `SuspensionVigentePrograma` en `contracts/openapi.yaml`. El lint de Redocly sigue en 7 errores (los de `main`).
- **Pruebas:** `tests/Unit/ListarSuspensionesVigentesHandlerTests.cs`, `tests/Integration/ConsultasSuspensionesEfCoreTests.cs` (SQLite, como el resto de pruebas de persistencia de S4) y tres casos nuevos en `tests/Integration/SuspensionBecaApiTests.cs`.
- **Frontend:** sección «Estado de la beca» del coordinador y «Tu suspensión» del becario en `/becas/[id]`, ventanas de suspender, reanudar y revocar (con `ConfirmacionConCodigo`, operación `REVOCAR_BECA`, botón de peligro) y la bandeja `/suspensiones`. Tipos de S4 en `frontend/src/lib/contratos/s4-gestion-estado.ts`.
## `RF-25` · Aplicar la consecuencia desde la plataforma (`mostrar-permanencia`, `HU-25.2`, Sebas)

- **Sin cambios en el backend de S4.** El frontend consume las rutas de `aplicar-consecuencia-incumplimiento`: `GET /api/v1/becas/consecuencias/pendientes`, `GET …/{becaId}/consecuencias/opciones`, `POST …/{becaId}/consecuencias/validar` y `POST …/{becaId}/consecuencias`, más el resumen `GET /api/v1/becas/{becaId}` para el nombre del becario y el programa.
- **Dónde viven las acciones:** solo en `/permanencia` (bandeja «Consecuencias por aplicar») y `/permanencia/consecuencias/{becaId}?evaluacion=…`. No se agregan botones a «Mi beca», para no duplicar las acciones de suspender y revocar de `RF-21` y `RF-22`.
- **Revocación:** se valida sin código (`…/validar`) y se confirma con `ConfirmacionConCodigo` con `operacion: "APLICAR_CONSECUENCIA_REVOCATORIA"`, `recursoId` = `becaId` y `varianteConfirmar: "peligro"`. Los errores del código (`OTP_INVALIDO`, `OTP_BLOQUEADO`, `OTP_NO_DISPONIBLE`, `REVOCACION_NO_CONFIRMADA`) se muestran tal cual dentro del panel.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Rutas `mias` y `candidatas`, `OfertaAceptadaRespuesta` y `nombrePrograma` en el detalle (cambios aditivos en `OfertasController` y `contracts/openapi.yaml`) | Leonel (RF-15 y RF-16) | El controlador y el contrato de ofertas son suyos. | **Acordado (22-dic-2026, Leonel)** |
| 2 | S3 publica `PostulacionSeleccionada.v1` y los cambios a *Retirada*, y muestra el ranking y la lista de espera (H5; `HU-15.2` Escenarios 2, 3 y 7) | Diego y Daniel (S3) | Sin esa proyección la bandeja del coordinador queda vacía en entornos reales (hoy muestra un aviso de dependencia). | **Pendiente** |
| 3 | S6 envía el correo de oferta emitida con el enlace `/ofertas/{ofertaId}` (H6; `HU-15.1` Escenario 5, `RF-29`) | Daniel (S6) | «Abre el correo y entra a la oferta». Mientras tanto, «Mis ofertas» lo mitiga. | **Pendiente** |
| 4 | S1 cambia el tipo de usuario de `POSTULANTE` a `BECARIO` al aceptar la oferta (H7) | Jesús (S1) | La entrada «Becas» de la barra es la del becario. Mitigación: la sección «Compromiso» y el resumen de beca admiten `POSTULANTE` como titular. | **Pendiente** |
| 5 | S1 y S3 alimentan `referencia_personas` (cédula y nombre) en S4 (H9) | Jesús (S1), Diego y Daniel (S3), Leonel (consumidor en S4) | El historial omite becas sin persona proyectada y la bandeja muestra «—» como nombre. | **Pendiente** |
| 6 | Enlace firmado para descargar la carta de otorgamiento con el adaptador real de Firebase (H8, `ADR-06`) | Leonel | Hoy la oferta muestra «Carta de otorgamiento: Guardada» sin enlace. | **Pendiente** |
| 7 | Mientras la beca está *Otorgada*, el bloque de renovación no declara otra acción primaria en «Mi beca», para que «Leer y firmar» del compromiso sea la única | Bloque `mostrar-renovacion` | Un primario por vista (Figma). El compromiso declara su `aviso` con orden 20 en la pestaña «Mi beca». | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte (`services/Ascenso.S1.Identidad/INTEGRACION_EQUIPO.md`, `services/Ascenso.S3.PostulacionEvaluacion/INTEGRACION_EQUIPO.md`, `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`).
| 1 | Las dos consultas nuevas de Finanzas, `ExigirAlcanceFinanzas` en la política del calendario y `MotivoNoModificable` en `DatosPagoDto` | Leonel (RF-19 y RF-20) | Son rutas y DTO de su servicio; el cambio es aditivo y de solo lectura. | **Acordado (22-dic-2026, Leonel)** |
| 2 | Corrección de `Beca.ProgramarDesembolsos`: conservar el desembolso con un pago registrado pendiente de confirmar (D8) | Leonel (`Beca` compartido) | Es una regla más estricta en su agregado; sin ella, editar el calendario borra un pago registrado (HU-20.1 paso 2). | **Acordado (22-dic-2026, Leonel)** |
| 3 | `CalendarioDesembolsosDto` entrega al becario los nombres del personal que registró, confirmó o marcó cada pago (H8) | Leonel y el equipo | La vista del becario no los muestra; si el equipo prefiere no enviarlos, se omiten en el DTO cuando consulta el titular. | **Acordado por Leonel (22-dic-2026)**; pendiente confirmación del resto del equipo |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo.
| 1 | Ruta nueva `GET /api/v1/becas/suspensiones/vigentes` en `GestionBecaController` (solo lectura, sin cambios en `Beca`) | Leonel (controlador y `BecaDbContext` compartidos) | Cambio aditivo en un archivo compartido. | **Acordado (22-dic-2026, Leonel)** |
| 2 | `POST /api/v1/otp/challenges` acepta `operacion` y `canal` como texto (H2 del design) | Jesús (S1) | La revocación pide el código desde `ConfirmacionConCodigo` con `REVOCAR_BECA` y `CORREO`/`SMS`. Ya lo resolvió la base (`preparar-base-frontend-becas`, acuerdo #4 de `services/Ascenso.S1.Identidad/INTEGRACION_EQUIPO.md`); aquí solo depende de que ese acuerdo se cierre. | **Pendiente (depende de la base)** |
| 3 | Correo de suspensión al becario (`BecaSuspendida.v1`) y aviso de revisión al coordinador (`RevisionSuspensionAlcanzada.v1`) con enlace a `/becas/{becaId}` (H3) | Daniel (S6, RF-29) | HU-21.1 E1 y E5, HU-21.3 E1 y paso 6. Mientras no exista, la bandeja `/suspensiones` muestra la revisión pendiente en la plataforma. | **Pendiente** |
| 4 | Consumidor de `BecaRevocada.v1` en S2 para liberar presupuesto y cupo (H4, recordatorio de `RF-22`) | Jesús (S2) | HU-22.2 E1 y E4; el disponible se ve en `/programas/[id]`. | **Pendiente** |
| 5 | Los bloques de pausas (RF-27) y de permanencia (RF-25) importan `AccionesBecaResponse` y `SuspensionVigenteResponse` de `frontend/src/lib/contratos/s4-gestion-estado.ts` en vez de duplicarlos | Bloques `mostrar-*` de pausas y permanencia | Las mismas rutas `acciones` y `suspension` sirven a los tres bloques. Quien se fusione después rebasa. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.
| 1 | Las acciones de `RF-25` viven en `/permanencia` y no en «Mi beca»; el bloque de `RF-21`/`RF-22` usa `ConfirmacionConCodigo` con `REVOCAR_BECA` y este con `APLICAR_CONSECUENCIA_REVOCATORIA` | Leonel | Las dos pantallas suspenden o revocan la misma beca; así no se duplican botones ni se mezclan operaciones de código. | **Acordado (22-dic-2026, Leonel)** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo.

---

## Corrección · Consumo automático de `CostoMatriculaVigente.v1` (`corregir-costo-matricula-s4-y-csv-s6`, `RF-16`, `HU-16.1`, `HU-14.2`, Leonel)

- **Problema resuelto:** `S2` ya publicaba `CostoMatriculaVigente.v1` al registrar el costo de matrícula, pero `S4` no lo escuchaba, dejando `s4_becas.costos_matricula_vigentes` vacía y bloqueando `AceptarOferta` con `COSTO_MATRICULA_NO_DISPONIBLE`.
- **Qué cambia en S4:**
  - `ProcesadorCostoMatricula` (`Infrastructure/Mensajeria/ProcesadorCostoMatricula.cs`, Inbox `s4.costos-matricula`) conectado a `ConsumidorEventosBecaRabbitMqWorker` (`RoutingKeys`: `CostoMatriculaVigente.v1`) y registrado en `DependencyInjection.cs`.
  - Soporta tanto el JSON directo que publica S2 como el sobre `IntegrationEventEnvelope` (`ProcesadorEventosBeneficios.Deserializar<T>`).
  - `ReferenciaCostoMatricula` agrega `VersionRegistro` (`version_registro integer NOT NULL DEFAULT 0`, migración `AgregarVersionRegistroCostoMatricula`) y `Actualizar(...)` para mantener paridad exacta con `UniversidadAliada.CostoVigente` de S2: descarta versiones menores o iguales con timestamp no posterior.
- **Sin cambios en:** `S2`, `Ascenso.Contracts` ni otros servicios.
- **Nota operativa:** los costos de matrícula registrados en `S2` **antes** de desplegar este cambio no se reproyectan solos porque la cola aún no estaba enlazada a `CostoMatriculaVigente.v1`; en entornos ya levantados es necesario volver a registrar el costo en `S2` o sembrarlo en `s4_becas.costos_matricula_vigentes`.
- **Pruebas:** `tests/Integration/CostoMatriculaConsumidorTests.cs` (evento directo de S2 → `AceptarOferta` exitosa, sobre `IntegrationEventEnvelope`, idempotencia Inbox, descarte de versión anterior y actualización con mismo timestamp y versión mayor).
