# Integración del Equipo — S4 · Gestión de Becas (`Ascenso.S4.Becas`)

Este documento registra cómo se conectan los RF implementados en `S4` por **Leonel** (RF-18) y **Sebas** (RF-21, RF-22) con el trabajo de los demás integrantes del equipo, indicando los puntos exactos en el código y qué piezas están simuladas hasta la integración.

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
