# Integración del Equipo — S4 · Gestión de Becas (`Ascenso.S4.Becas`)

Este documento registra cómo se conectan los RF implementados en `S4` por **Leonel** (`RF-18`, `RF-16`) y **Sebas** (`RF-21`, `RF-22`) con el trabajo de los demás integrantes del equipo, indicando los puntos exactos en el código y qué piezas están simuladas hasta la integración.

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

## `RF-16` · Aceptar y rechazar oferta de beca (`aceptar-y-rechazar-oferta`)

- **Estado:** Implementado en S4 (`HU-16.1` y `HU-16.2`, sin OTP ni 2FA).
- **Dominio:** agregados `Oferta` (con esqueleto completo para `RF-15`: `ReservaId`, `CicloId`, `DuracionPeriodos`, `CondicionesPermanencia`, `Expirar`) y `BeneficiosPersona` (`BeneficioVigente`, regla simultánea `C2`), servicio `ServicioAceptacionOferta` (excepción `D-3` con control de concurrencia por `Version` explícita), `Beca.Activar` (reutilizando `(Otorgada, Activa)` de `TransicionesBeca.cs`) y `BecaFactory.DesdeOferta` (`S10`).
- **Persistencia:** nuevas tablas `s4_becas.ofertas`, `s4_becas.beneficios_persona`, `s4_becas.beneficios_vigentes`, `s4_becas.costos_matricula_vigentes` y columna `modalidad` en `s4_becas.referencia_programas` (migración `AgregarOfertasYBeneficiosPersona`).
- **Endpoints públicos (`contracts/openapi.yaml`):** `POST /api/v1/ofertas/{ofertaId}/aceptar` (idempotente por `operationId`) y `POST /api/v1/ofertas/{ofertaId}/rechazar` en `services/Ascenso.S4.Becas/Ascenso.S4.Becas.Api/Controllers/OfertasController.cs`, restringidos al postulante titular (`ClaimsPrincipal` + `X-Actor-*`).
- **Trazabilidad y Outbox:** `OFERTA_ACEPTADA` (`D-3` + `OfertaAceptada.v1`), `ACTIVACION` automática si no exige compromiso (`BecaActivada.v1` + `RegistroDecision.CrearAutomatica`) y `OFERTA_RECHAZADA` (`OfertaRechazada.v1`) en `UnidadTrabajoOfertasEfCore`.

### Conexiones por compañero

| Compañero | Qué conecta directo vs qué queda simulado / esqueleto | Punto exacto en código | Qué debe conectar el compañero |
|---|---|---|---|
| **Sebas** (`S4` — `Beca`, `TransicionesBeca`) | **Conectado directo:** `Beca.Activar` usa `TransicionesBeca.Permite(Otorgada, Activa)` y reutiliza `UnidadTrabajoBecasEfCore` + `ActorActual`. **Pendiente en `Revocar`:** aún no actualiza `BeneficiosPersona`. | `Ascenso.S4.Becas.Domain/Becas/Beca.cs`, `BecaFactory.cs`, `Ascenso.S4.Becas.Domain/Ofertas/BeneficiosPersona.cs` (`ActualizarEstado`) | En `RevocarBecaHandler` (y futuros `Inactivar`/`Concluir`), cargar `IBeneficiosPersonaRepository` y llamar `beneficios.ActualizarEstado(beca.Id, false)` para excluir esa beca del doble beneficio. |
| **Diego y Daniel** (`S3` — `Postulacion` y lista de espera) | **Simulado / puerto desacoplado:** `S3` todavía solo tiene `CicloPostulacion` (`RF-02`) sin `Postulacion`. | `IConsultaEstadoPostulacion` en `Ascenso.S4.Becas.Application/Ofertas/PuertosOfertas.cs` (`ConsultaEstadoPostulacionPorDefecto` devuelve `true`) y `OfertaAceptadaV1` / `OfertaRechazadaV1` | 1) Reemplazar `ConsultaEstadoPostulacionPorDefecto` cuando S3 sincronice el estado de `Postulacion` (para bloquear ofertas cuya postulación pasó a *Retirada*, `FA-6`). 2) Consumir `OfertaAceptadaV1` (`Otorgada`) y `OfertaRechazadaV1` (`Retirada` + `SugerenciaListaEspera.v1`). |
| **Jesús** (`S2` — `PresupuestoPrograma`, `CostoMatricula`, `Programa`) | **Proyección local + Outbox:** S4 consulta `s4_becas.costos_matricula_vigentes` y `s4_becas.referencia_programas` (ampliada con `Modalidad`). | `IConsultaCostoMatricula` (`ConsultaCostoMatriculaEfCore`), `IReferenciaProgramaOferta` (`ReferenciaProgramaOfertaEfCore`), `ReferenciaCostoMatricula` en `ReferenciasLocales.cs` | 1) Consumir `OfertaAceptadaV1` (`ConfirmarOtorgamiento`) y `OfertaRechazadaV1` (liberar reserva/cupo en `PresupuestoPrograma`). 2) Publicar `CostoMatriculaVigente.v1` y eventos de `Programa` hacia consumidores Inbox en `s4_becas`. |
| **Daniel** (`S6` — notificaciones y auditoría) | **Outbox listo (`Ascenso.Contracts`):** `OfertaAceptadaV1`, `OfertaRechazadaV1`, `BecaActivadaV1` y `DecisionRegistradaV1`. | `AceptarOferta.cs`, `RechazarOferta.cs`, `building-blocks/Ascenso.Contracts/Eventos/EventosBecasV1.cs` | Consumir los eventos para notificar otorgamiento/activación/rechazo (`RF-29`) y alimentar la línea de tiempo / auditoría (`HU-35.2`). |
| **Leonel** (`S4` — futuros `RF-15` y `RF-17`) | **Esqueleto listo:** `Oferta` ya contiene todos los campos de emisión/expiración (`ReservaId`, `CicloId`, `DuracionPeriodos`, `Condiciones`, `Expirar`). | `Ascenso.S4.Becas.Domain/Ofertas/Oferta.cs` y `Ascenso.S4.Becas.Domain/Becas/Beca.cs` (`Activar`) | `RF-15` agregará `OfertaFactory.Emitir`, llamada `S4 -> S2` y job Hangfire de expiración; `RF-17` invocará `Beca.Activar` tras la firma del compromiso (`Otorgada -> Activa`). |
