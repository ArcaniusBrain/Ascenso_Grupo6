# Design

## Context

En la rama `main` ya se encuentran implementados en `Ascenso.S4.Becas` el esqueleto compartido de `Beca` (`RF-18`, PR #15) y la máquina de estados `TransicionesBeca` junto con `UnidadTrabajoBecasEfCore` y `ActorActual` (`RF-21`/`RF-22`, PR #16). Sin embargo, la capacidad `ofertas` aún no existe en `S4`: no están modelados ni `Oferta` ni `BeneficiosPersona`, no existe `BecaFactory.DesdeOferta` ni `Beca.Activar`, y los consumidores en `S2`/`S3`/`S6` todavía no procesan eventos de RabbitMQ.

El diseño debe materializar `RF-16` (`HU-16.1` y `HU-16.2`) respetando estrictamente Clean Architecture + DDD v3.3 y la arquitectura v1.3, sin tocar otros servicios (`S1`, `S2`, `S3`, `S5`, `S6`) ni `Ascenso.Contracts` / `Ascenso.SharedKernel`, y dejando documentados los puntos de conexión e interfaces simuladas en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.

## Goals / Non-Goals

**Goals:**
- Implementar en `Ascenso.S4.Becas.Domain` los agregados `Oferta` (con todos sus atributos de `DDD_v3.3 §11a` listos para `RF-15`) y `BeneficiosPersona` (`BeneficioVigente`, regla `C2` completa), además del servicio de dominio `ServicioAceptacionOferta` (excepción `D-3`).
- Incorporar `BecaFactory.DesdeOferta` y `Beca.Activar` (`Otorgada -> Activa`, `S10`) reutilizando `TransicionesBeca` ya construida en `RF-21`.
- Garantizar atomicidad `RF-35` (cambio de estado + `RegistroDecision` + `OutboxMessage`) e idempotencia por `operationId` al aceptar y evitar duplicados al rechazar.
- Exponer `POST /api/v1/ofertas/{ofertaId}/aceptar` y `POST /api/v1/ofertas/{ofertaId}/rechazar` exactamente según `contracts/openapi.yaml`, con soporte de autenticación `ClaimsPrincipal` + cabeceras `X-Actor-*`.
- Persistir el modelo en el schema `s4_becas` con migración oficial de EF Core (`DesignTimeMigrations=true`) y control de concurrencia optimista (`Version` explícita) para serializar aceptaciones simultáneas.

**Non-Goals:**
- Emisión de ofertas desde `PostulacionSeleccionada.v1`, reserva previa de presupuesto en `S2` y tarea programada de expiración (`RF-15` / `HU-15.1` y `HU-15.2`): corresponden a un cambio posterior sobre el agregado `Oferta` ya creado aquí.
- Firma de compromiso del becario (`RF-17` / `HU-17.2`): queda en `Otorgada` cuando `Oferta.ExigeCompromiso == true`.
- Modificación de `S2`, `S3`, `S6`, `Ascenso.Contracts` o `contracts/openapi.yaml`.

## Decisions

### 1. Agregados, entidades, fábrica y servicio de dominio (`DDD_v3.3 §11a, §15.3, §16.4b-c, §17`)

- **`Oferta` (`RaizDeAgregado<Guid>`, `Ascenso.S4.Becas.Domain.Ofertas`):**
  - Propiedades: `PostulacionId`, `PostulanteId`, `ProgramaId`, `UniversidadId`, `CicloId`, `ReservaId`, `Periodo` (`CodigoPeriodo`), `Monto` (`Dinero` por periodo), `DuracionPeriodos` (`int`), `ExigeCompromiso` (`bool`), `Condiciones` (`CondicionesPermanencia`), `FechaLimite` (`DateOnly`), `Carta` (`ReferenciaArchivo?` opcional mientras `RF-15` no emita ofertas), `Estado` (`EstadoOferta`: `Pendiente`, `Aceptada`, `Rechazada`, `Expirada`), `Version` explícita (`ADR-16`, `ADR-25`).
  - Vencimiento por regla `R20`: una `Oferta` vence a las **`23:59` (fin del día `FechaLimite`) en zona horaria `America/Caracas` (`UTC-4`)**. Al comparar contra `ahoraUtc` convertido a `UTC-4`, si la fecha local de `ahoraUtc` es posterior a `FechaLimite` (por ejemplo `16/10/2026` tras vencer el `15/10/2026`), la oferta está vencida y devuelve los mensajes literales de `HU-16.1 FA-1` (`"Esta oferta expiró el {FechaLimite:dd/MM/yyyy}. No se puede aceptar."`) o `HU-16.2 FA-2` (`"Esta oferta expiró el {FechaLimite:dd/MM/yyyy}."`).
  - Métodos: `Aceptar(DateTimeOffset ahoraUtc)` (valida `Estado == Pendiente`, no expirada en `UTC-4`, pasa a `Aceptada`, incrementa `Version`, registra `OfertaAceptada`), `Rechazar(DateTimeOffset ahoraUtc)` (valida no `Aceptada` —`"Esta oferta ya fue aceptada."`—, no `Rechazada`, no expirada en `UTC-4`, pasa a `Rechazada`, incrementa `Version`, registra `OfertaRechazada`) y `Expirar(DateTimeOffset ahoraUtc)` (preparado para `RF-15`).
  - Se deja el esqueleto completo de `Oferta` (incluidos `ReservaId`, `CicloId`, `DuracionPeriodos`, `CondicionesPermanencia` y `Expirar`) para que `RF-15` solo añada `OfertaFactory.Emitir`, la llamada `S4 -> S2` y el job de expiración.

- **`BeneficiosPersona` y `BeneficioVigente` (`Ascenso.S4.Becas.Domain.Ofertas`):**
  - Un agregado raíz por `PostulanteId` (índice único en `postulante_id`, con `Version` explícita).
  - `BeneficioVigente`: `Id`, `BecaId`, `OfertaId`, `ProgramaId`, `Alcance` (`Completo`/`Parcial`), `Periodo` (`CodigoPeriodo`), `MontoPeriodo` (`Dinero`), `CuentaComoActiva` (`bool`).
  - Método `RegistrarAceptacion(BeneficioVigente nuevo, Dinero topeMatricula)`:
    1. Filtra únicamente los registros con `CuentaComoActiva == true` (excluye *Inactiva*, *Revocada* y *Concluida*, alineado con `PoliticaEstadoBeca.CuentaComoActiva` y supuesto `S6`).
    2. Regla 1 (`C2`): si `nuevo.Alcance == Alcance.Completo` y existe algún beneficio activo con `Alcance == Alcance.Completo` y `ProgramaId != nuevo.ProgramaId`, lanza `ExcepcionDeDominio` con motivo de doble beneficio por programa completo.
    3. Regla 2 (`C2`): suma `MontoPeriodo.Cantidad` de todos los beneficios activos en el mismo `nuevo.Periodo` (validando misma moneda) + `nuevo.MontoPeriodo.Cantidad`. Si supera `topeMatricula.Cantidad`, lanza `ExcepcionDeDominio` por superación del tope de matrícula del periodo.
    4. Si cumple ambas, agrega el `BeneficioVigente` e incrementa `Version`.
  - Método `ActualizarEstado(Guid becaId, bool cuentaComoActiva)`: queda expuesto para que las transiciones de ciclo de vida en `S4` (`Revocar`, futuras `Inactivar` y `Concluir`) actualicen el estado activo de la persona.

- **`ServicioAceptacionOferta` (excepción `D-3`):**
  - Servicio de dominio puro que recibe `(Oferta oferta, BeneficiosPersona persona, Alcance alcancePrograma, Dinero topeMatricula, DateTimeOffset ahoraUtc, Guid nuevaBecaId)`:
    1. Verifica que `oferta.Estado == EstadoOferta.Pendiente` y vigencia en `UTC-4` (antes de mutar `BeneficiosPersona`).
    2. Invoca `persona.RegistrarAceptacion(...)` con el nuevo `BeneficioVigente` asociado a `nuevaBecaId` y `oferta.Id`.
    3. Invoca `oferta.Aceptar(ahoraUtc)`.
  - Se persisten **ambos agregados en la misma transacción** junto con `RegistroDecision` y `OutboxMessages` (única excepción `D-3` de `DDD_v3.3`). Con `Version` explícita en `BeneficiosPersona` y un índice único en `postulante_id`, dos peticiones concurrentes (Escenario 10) compiten por la fila de `BeneficiosPersona`: la primera hace commit con su nuevo beneficio y la segunda recibe `DbUpdateConcurrencyException` / relectura controlada (en la aplicación se reintenta la lectura una vez o se traduce a rechazo de doble beneficio/conflicto, evitando que queden dos becas otorgadas).

- **`BecaFactory.DesdeOferta` y `Beca.Activar` (`Ascenso.S4.Becas.Domain.Becas`):**
  - `Beca.Activar(DateTimeOffset ahoraUtc)`: valida mediante `TransicionesBeca.Permite(Estado, EstadoBeca.Activa)` que `Estado == EstadoBeca.Otorgada` (ya contemplado en la línea 13 de `TransicionesBeca.cs`), cambia a `EstadoBeca.Activa`, incrementa `Version` y registra el evento de dominio `BecaActivada`.
  - `BecaFactory.DesdeOferta(Guid becaId, Oferta oferta, Alcance alcance, ModalidadPago modalidad, DateTimeOffset ahoraUtc)`: crea `Beca` en `EstadoBeca.Otorgada` con su primer `TramoBeca(oferta.Periodo, oferta.Monto, OrigenTramo.Oferta)`; si `!oferta.ExigeCompromiso`, invoca inmediatamente `beca.Activar(ahoraUtc)` (`S10`, `DDD_v3.3 §17`).

### 2. Creación de `Beca` tras la aceptación (`DDD_v3.3 §16.4c`)

Para respetar que la `Beca` nace al reaccionar a `OfertaAceptada` en su propia transacción (separada de `D-3`), y al mismo tiempo garantizar que al responder `200 OK` en `POST /api/v1/ofertas/{ofertaId}/aceptar` la beca ya exista en `Otorgada` o `Activa`:
1. `AceptarOfertaHandler` confirma primero en una transacción atómica `D-3`: `Oferta` + `BeneficiosPersona` + `RegistroDecision` (`OTORGAMIENTO` / `OFERTA` o `BECA` con `CorrelationId = operationId`) + `OutboxMessages` (`OfertaAceptadaV1` y `DecisionRegistradaV1`).
2. Inmediatamente después, ejecuta el manejador local `CrearBecaAlAceptar` en una **segunda transacción** (idempotente verificando si ya existe una `Beca` con `OfertaId == oferta.Id`), creando la `Beca` con `BecaFactory.DesdeOferta` y publicando `BecaActivadaV1` vía Outbox cuando `!oferta.ExigeCompromiso` (más su `RegistroDecision` `ACTIVACION` en el mismo camino único `Otorgada -> Activa`).
- *Alternativa descartada:* delegar la creación únicamente a un consumidor asíncrono de RabbitMQ retrasaría la existencia de la beca en `s4_becas` tras el `200 OK` y fallaría cuando S4 corre sin broker externo en pruebas/desarrollo. Dejar `CrearBecaAlAceptar` invocable tanto tras el commit como por evento futuro mantiene idempotencia por `OfertaId`.

### 3. Reglas de acceso, idempotencia y flujos alternos (`HU-16.1`, `HU-16.2`, `RF-35`)

- **Titularidad (`RF-37`):** en `AceptarOferta` y `RechazarOferta` se exige `actor.UsuarioId == oferta.PostulanteId` y que el actor actúe como titular (`POSTULANTE` o `BECARIO`, o titular propietario; un `COORDINADOR` o `ADMIN` intentando actuar en nombre del postulante recibe `403 Forbidden`, `FA-3` / `FA-4`). No se exige OTP ni 2FA.
- **Cancelación antes de confirmar el rechazo (`HU-16.2` Escenario 3 / FA-1):** la confirmación ocurre en la interfaz de usuario; mientras el cliente no envíe `POST /api/v1/ofertas/{ofertaId}/rechazar`, ningún estado cambia en el servidor (`Pendiente`). Al enviar el `POST`, se exige `JustificarCommand` (`justificacion` mínima de 3 caracteres según `contracts/openapi.yaml`).
- **Idempotencia:**
  - En `AceptarOferta`: `operationId` (`AceptarOfertaCommand`) se compara contra `RegistroDecision.CorrelationId` / estado de `Oferta`; si la misma operación (`operationId`) se repite sobre una oferta ya aceptada, responde `200 OK` con `OperacionConfirmada` sin duplicar beca ni decisión; si llega con otro `operationId` cuando la oferta ya está `Aceptada`, responde `409 Conflict` con el mensaje de oferta ya aceptada (`FA-5` / Escenario 7).
  - En `RechazarOferta`: si `oferta.Estado == Aceptada`, responde `409 Conflict` con `"Esta oferta ya fue aceptada."` (`FA-4`); si ya está `Rechazada`, responde `409 Conflict` informando que ya fue rechazada sin emitir segunda decisión ni segundo evento (`FA-5` / Escenario 8).

### 4. Mapa de integración actual (`main`) vs piezas simuladas / esqueleto

| Contraparte | Qué ya conecta directo | Qué queda simulado / esqueleto | Qué debe conectar el compañero |
|---|---|---|---|
| **Sebas (`S4`)** | `TransicionesBeca` (`(Otorgada, Activa)`), `UnidadTrabajoBecasEfCore`, `ActorActual`, `Beca.cs`. | `BeneficiosPersona.ActualizarEstado(becaId, false)` queda listo sin modificar `RevocarBecaHandler` en este PR. | Conectar `Revocar` (y futuros `Inactivar`/`Concluir`) con `IBeneficiosPersonaRepository` para marcar `CuentaComoActiva = false`. |
| **Leonel (`S4` `RF-18`)** | `PoliticaEstadoBeca.CuentaComoActiva`, `BecaDbContext` (`s4_becas`). | Proyección local `ReferenciaPrograma` ampliada con `Modalidad` (default `Transferencia` si no se informa). | `RF-17` implementará la firma del compromiso para `Otorgada -> Activa`; `RF-15` usará `Oferta` y `OfertaFactory.Emitir`. |
| **Diego / Daniel (`S3`)** | Ninguna pieza de `Postulacion` existe todavía en `S3` (`main` solo tiene `CicloPostulacion`). | Puerto `IConsultaEstadoPostulacion` (por defecto considera la postulación *En evaluación*; en pruebas se simula *Retirada* para `FA-6` / Escenario 9). | 1) Conectar consulta/proyección de estado de postulación hacia S4 cuando exista `Postulacion`. 2) Consumir `OfertaAceptadaV1` (`Otorgada`) y `OfertaRechazadaV1` (`Retirada` + `SugerenciaListaEspera.v1`). |
| **Jesús (`S2`)** | `PresupuestoPrograma` y `ComandosPresupuesto` existen en `S2`, sin consumidor RabbitMQ aún. | Tabla local `s4_becas.costos_matricula_vigentes` + puerto `IConsultaCostoMatricula` (sembrada en pruebas); fallback configurable si falta dato en dev. | 1) Consumir `OfertaAceptadaV1` (`ConfirmarOtorgamiento`) y `OfertaRechazadaV1` (`LiberarReserva`). 2) Publicar `CostoMatriculaVigente.v1` y eventos de `Programa` hacia `s4_becas`. |
| **Daniel (`S6`)** | Sobre común `IntegrationEventEnvelope` en `Ascenso.Contracts`. | Eventos publicados vía `OutboxMessages`: `OfertaAceptadaV1`, `OfertaRechazadaV1`, `BecaActivadaV1`, `DecisionRegistradaV1`. | Consumir los eventos para avisos (`RF-29`), línea de tiempo (`HU-28.1`) y auditoría (`HU-35.2`). |

### 5. Contratos de API y eventos de integración

- **HTTP (`contracts/openapi.yaml` — sin cambios requeridos):**
  - `POST /api/v1/ofertas/{ofertaId}/aceptar` (`AceptarOfertaCommand`: `{ operationId }`) -> `200 OperacionConfirmada` (`id` de la oferta/beca creada, `estado`, `correlationId`, `version`).
  - `POST /api/v1/ofertas/{ofertaId}/rechazar` (`JustificarCommand`: `{ justificacion }`) -> `200 OperacionConfirmada`.
  - Errores RFC 9457 `ProblemDetails`: `401`/`403` (sin autenticar o actor no titular), `404` (oferta no encontrada), `409` (ya aceptada, ya rechazada, doble beneficio `C2`, postulación no en evaluación, concurrencia), `422` (oferta expirada o justificación inválida).
- **Eventos en Outbox (`Ascenso.Contracts.Eventos.EventosBecasV1`, ya existentes, versión `v1`, productor `S4`):**
  - `OfertaAceptadaV1` -> consumidores `S2`, `S3`, `S6`.
  - `OfertaRechazadaV1` -> consumidores `S2`, `S3`, `S6`.
  - `BecaActivadaV1` -> consumidores `S3`, `S6` (solo cuando `!ExigeCompromiso`).
  - `DecisionRegistradaV1` -> consumidor `S6`.

### 6. Persistencia y concurrencia (`s4_becas`)

- Nuevas tablas en `BecaDbContext` (schema `s4_becas`):
  - `ofertas` (con `CondicionesPermanencia` como Owned Type, índice en `postulante_id` y único `(postulacion_id, ciclo_id)` para ofertas pendientes o por oferta, y `Version` con `ConfigurarVersionExplicita`).
  - `beneficios_persona` (índice único en `postulante_id` y `Version` explícita `ADR-16`/`ADR-25`) con colección `beneficios_vigentes`.
  - `costos_matricula_vigentes` (`universidad_id`, `codigo_periodo`, `monto_cantidad`, `monto_moneda`, `actualizado_utc`).
  - Ampliación de `referencia_programas` agregando columna `modalidad` (con valor por defecto `'Transferencia'` en migración para no romper registros previos de `RF-18`).
- Migración EF Core generada con `DesignTimeMigrations=true` (`dotnet ef migrations add AgregarOfertasYBeneficiosPersona ...`).

### 7. Preguntas abiertas (`Anexo B` — `HU-16.1` y `HU-16.2`)

- **Anexo B `HU-16.1` #1 y #2 (OTP y 2FA del postulante):** cerradas como **No aplica** en las reglas de `HU-16.1`, `HU-16.2` y `contracts/openapi.yaml` (`AceptarOfertaCommand` no lleva `otp`).
- **Anexo B `HU-16.1` #3 (mismo programa que permite acumulación):** la restricción de "dos programas completos" aplica estrictamente entre programas distintos (`programaId != existente.ProgramaId`); la suma del tope de matrícula sí contempla todas las becas activas en el periodo.
- **Anexo B `HU-16.1` #4 (redacción exacta del mensaje de bloqueo por doble beneficio):** continúa delegada a `HU-01.2` (`S3`); los escenarios validan el bloqueo efectivo y la indicación explícita del motivo (doble programa completo o superación del costo de matrícula del periodo).

## Risks / Trade-offs

- **Concurrencia real en pruebas con SQLite en memoria:** SQLite maneja locks de archivo distintos a PostgreSQL en transacciones concurrentes de `BeneficiosPersona`. *Mitigación:* configurar `Version` con `[ConcurrencyCheck]` / `IsConcurrencyToken()` explícito en EF Core (igual que `Beca`) y probar tanto la colisión de versión determinista en `ServicioAceptacionOferta` / repositorio como un test paralelo con dos `DbContext` reales verificando que solo una aceptación persiste y la segunda rechaza con `409 Conflict` (no doble beneficio).
- **Ausencia de `Postulacion` en `S3` y `CostoMatriculaVigente` activo en `S2`:** si falta la proyección local de costo de matrícula o de programa al probar detrás del Gateway antes de integrar RabbitMQ, la operación fallaría en vivo. *Mitigación:* modelar puertos claros (`IConsultaEstadoPostulacion`, `IConsultaCostoMatricula`), sembrar datos completos en tests y documentar en `INTEGRACION_EQUIPO.md` cómo sembrar o conectar `S2`/`S3`.
