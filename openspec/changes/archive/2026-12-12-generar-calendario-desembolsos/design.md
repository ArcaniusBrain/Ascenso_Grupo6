# Design

## Context

Este cambio implementa `RF-19` (`HU-19.1`: generar, editar y consultar el calendario de desembolsos de un becario sin superar lo aprobado) dentro de `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/`, ver `proposal.md` - Why).

### Activos existentes que se reutilizan
- Agregado raíz `Beca` (`Domain/Agregados/Beca.cs`) con `Version` explícita (`ADR-16`, `ADR-25`), `TramoBeca`, `ModalidadPago`, `UniversidadId`, `Suspension` (`RF-21`) y `Revocar` (`RF-22`).
- `Beca.ExigirDesembolsosPermitidos()` (`RF-17`, `RF-21`, `RF-22`) y `UnidadTrabajoBecasEfCore` (`Infrastructure/Persistencia/BecaRepositoryEfCore.cs`).
- `BecaDbContext` (`s4_becas`) con proyecciones locales `ReferenciaPersona` y `ReferenciaPrograma`.
- `RelojSistemaCaracas` (`IRelojNegocio`, zona fija `UTC-4`, `ADR-17`, `R20`).
- Reglas arquitectónicas verificadas por `ArquitecturaS4Tests` (`ADR-04`): `Domain` puro, interfaces `I*Repository` en `Domain.Repositorios` e interfaces públicas de aplicación en `Application.Puertos`.

## Goals / Non-Goals

**Goals:**
- Modelar `Desembolso` como entidad interna del agregado `Beca` (`DDD_v3.3 §11b, §15.4`), garantizando en una sola transacción la validación de estado, modalidad/destinatario y límite contra `TramoBeca.MontoAprobado`.
- Conectar las transiciones de `Desembolso` en `Beca.Suspender`, `Beca.Reanudar` (`DDD-09`, `R12`) y `Beca.Revocar` (`§15.4`), y proteger desde ya los desembolsos en estados no editables (`Pagado`, `ConIncidencia`, `Cancelado`, `Aplazado`) para el futuro `RF-20`.
- Exponer `GET` y `PUT /api/v1/becas/{becaId}/calendario-desembolsos` con control de acceso por rol (`FINANZAS` global o acotado si se informan `ProgramasAsignados`, `BECARIO` titular y `COORDINADOR` asignado en lectura) y concurrencia optimista (`Beca.Version` / `ETag` / `If-Match`).
- Persistir `s4_becas.desembolsos_beca`, ampliar `s4_becas.referencia_programas` (`monto_por_periodo` y `modalidad` nullable) y crear `s4_becas.referencia_universidades`.
- Documentar los endpoints en `contracts/openapi.yaml` y la guía completa de integración en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.

**Non-Goals:**
- No implementar el registro ni confirmación de pagos con OTP ni datos de pago (`RF-20`: `HU-20.1`, `HU-20.2`, `HU-20.3`).
- No modificar otros servicios (`S1`, `S2`, `S3`, `S5`, `S6`), `Ascenso.SharedKernel` (`TipoDecision` permanece sin cambios) ni `Ascenso.Contracts`.
- No añadir llamadas síncronas entre servicios (lista cerrada `ADR-02`).
- No validar rangos de fechas contra periodos académicos por universidad mientras permanezca abierta la pregunta `#1` del Anexo B.

## Decisions

### 1. Dominio (`Ascenso.S4.Becas.Domain`)
- **`EnumsBeca.cs`**: agregar `DestinatarioDesembolso { Becario, Universidad }` y `EstadoDesembolso { Programado, Aplazado, Pagado, ConIncidencia, Cancelado }` (`DDD_v3.3 §11b, §15.4`).
- **`Desembolso` (`Domain/Agregados/Desembolso.cs`)**: entidad interna (`Entidad<Guid>`) del agregado `Beca` con `Id`, `Periodo (CodigoPeriodo)`, `FechaPrevista (DateOnly)`, `Monto (Dinero)`, `Destinatario (DestinatarioDesembolso)` y `Estado (EstadoDesembolso)`.
  - Valida `Id != Guid.Empty`, `Periodo != null`, `Monto != null` y `Monto.Cantidad > 0` (`DESEMBOLSO_MONTO_INVALIDO`, decisión confirmada sobre Anexo B #2).
  - Expone métodos internos `Aplazar()`, `ReprogramarTrasReanudacion()` y `Cancelar()` para mantener todas las transiciones encapsuladas dentro del agregado `Beca`.
- **`Beca` (`Domain/Agregados/Beca.cs`)**:
  - Agrega `_desembolsos` (`IReadOnlyCollection<Desembolso> Desembolsos`) y añade `IEnumerable<Desembolso>? desembolsos = null` al **final** del constructor (después de `compromiso`), preservando compatibilidad binaria/fuente con `RF-15..18`, `RF-21`, `RF-22` y `RF-24`.
  - **`ProgramarDesembolsos(CodigoPeriodo periodo, IReadOnlyCollection<EntradaDesembolsoProgramado> entradas, bool programaTieneMontoYModalidad, DateTimeOffset ahoraUtc)`**:
    1. Si `!programaTieneMontoYModalidad` → `PROGRAMA_SIN_MONTO_NI_MODALIDAD` con el literal `"El programa no tiene monto ni modalidad de pago definidos."` (`FA-1`, Escenario 10).
    2. Valida estado `Activa`; en otro estado lanza la excepción exacta correspondiente:
       - `Otorgada` → `BECA_NO_ACTIVA` (`"La beca de este becario aún no está Activa."`, Escenario 3).
       - `Suspendida` → `BECA_SUSPENDIDA` (`MensajesBeca.DesembolsosEnPausa`, Escenario 7).
       - `Revocada` → `BECA_REVOCADA` (`MensajesBeca.DesembolsosBecaRevocada`, Escenario 8).
       - `Concluida` → `BECA_CONCLUIDA` (`"La beca está concluida. No recibe más desembolsos."`, Escenario 11).
       - `Inactiva` → `BECA_INACTIVA` (`"La beca está inactiva y no recibe dinero en ese periodo."`, Escenario 13).
    3. Localiza el `TramoBeca` del `periodo` (`TRAMO_PERIODO_NO_ENCONTRADO` si no existe); usa `tramo.MontoAprobado` como tope (cubre tanto oferta inicial como renovación, `C1`/`FA-2`).
    4. Valida `entradas` no vacía (`DESEMBOLSOS_VACIOS`), cada `Monto > 0` (`DESEMBOLSO_MONTO_INVALIDO`) y moneda igual a `tramo.MontoAprobado.Moneda` (`MONEDA_DESEMBOLSO_INCOMPATIBLE`).
    5. **Protección para `RF-20`:** conserva los desembolsos existentes de ese periodo cuyo estado sea distinto de `Programado` (`Pagado`, `ConIncidencia`, `Cancelado`, `Aplazado`). Calcula `totalPeriodo = suma(conservados != Cancelado) + suma(nuevos)`. Si `totalPeriodo > tramo.MontoAprobado.Cantidad`, lanza `CALENDARIO_SUPERA_APROBADO` con el formato literal `"El total programado para {periodo} ({total}) supera lo aprobado en la oferta ({aprobado})."` (Escenario 5, usando formato numérico sin decimales sobrantes en enteros y `.` como separador de miles, p. ej. `1.500` y `1.200`), **sin mutar `_desembolsos` ni `Version`**.
    6. Deriva el destinatario exclusivamente desde `Modalidad` de la beca/programa (`R9`): `ModalidadPago.DirectoUniversidad` → `DestinatarioDesembolso.Universidad`; `Mensual` o `PorPeriodo` → `DestinatarioDesembolso.Becario`.
    7. Reemplaza únicamente los desembolsos `Programado` del `periodo`, llama `IncrementarVersion()` (`ADR-25`) y registra el evento interno de dominio `CalendarioDesembolsosProgramado` en `EventosDominioBeca.cs` (no se publica en RabbitMQ).
  - **Conexión con `RF-21` y `RF-22` (`DDD-09 / R12`, `DDD_v3.3 §15.4`):**
    - En `Suspender(...)`: calcula `fechaInicioCaracas = DateOnly.FromDateTime(RelojSistemaCaracas.ConvertirACaracas(ahoraUtc).DateTime)` y pasa a `Aplazado` los desembolsos `Programado` con `FechaPrevista >= fechaInicioCaracas` y (`indefinida || FechaPrevista <= fechaRevision!.Value`).
    - En `Reanudar(...)`: devuelve todos los desembolsos `Aplazado` a `Programado`.
    - En `Revocar(...)`: pasa todos los desembolsos en estado `Programado`, `Aplazado` o `ConIncidencia` a `Cancelado` (sin tocar `Pagado`).
- **Alternativa descartada:** modelar `Desembolso` como agregado independiente. Descartada porque `DDD_v3.3 §11b` y `Anexo A` exigen validar la suma contra `TramoBeca`, la suspensión y la revocación dentro de una sola transacción con bloqueo optimista sobre la misma raíz `Beca` (`ADR-16`, `ADR-25`).

### 2. Application (`Ascenso.S4.Becas.Application`)
- **Puertos (`Application/Puertos/PuertosDesembolsos.cs`):** `IConsultaReferenciasCalendario` devuelve `ReferenciasCalendarioDto(decimal? MontoPorPeriodoPrograma, ModalidadPago? ModalidadPrograma, string NombreBecario, string? NombreUniversidad)` consultando las proyecciones locales de `s4_becas`. Cumple `ArquitecturaS4Tests` (`Application_InterfacesPublicasVivenEnPuertos`).
- **Autorización (`Application/Puertos/PoliticaAutorizacionCalendarioDesembolsos.cs`):**
  - **Escritura (`PUT`):** exclusivo del rol `FINANZAS`. Si `Actor.ProgramasAsignados` es `null` o vacío tiene acceso global; si informa IDs de programas, exige `Actor.ProgramasAsignados.Contains(beca.ProgramaId)`. Cualquier otro rol o programa no asignado lanza `ACCESO_DENEGADO_CALENDARIO` (`403 Forbidden`).
  - **Lectura (`GET`):** `FINANZAS` (misma regla global/acotada), `BECARIO` titular (`UsuarioId == beca.PostulanteId`, manteniendo compatibilidad con cédula cuando el claim `sub` no coincida en pruebas heredadas), o `COORDINADOR` asignado a `beca.ProgramaId`. Terceros reciben `ACCESO_DENEGADO_CALENDARIO` (`403`).
- **Casos de uso (`Application/CasosDeUso/Desembolsos/`):**
  - `ConsultarCalendarioDesembolsosQuery` / `Handler`: devuelve `CalendarioDesembolsosDto` con `BecaId`, `ProgramaId`, `EstadoBeca`, `Modalidad`, `Version`, tramos aprobados por periodo (`MontoAprobado`, `TotalProgramado`, `Moneda`) y la lista ordenada de desembolsos con `Destinatario` y `DestinatarioNombre` (nombre de universidad o del becario). Si el programa no tiene monto o modalidad configurados, lo refleja con `ProgramaConfigurado = false` y mensaje informativo (`FA-1`) o bloquea al intentar definir.
  - `DefinirCalendarioDesembolsosCommand(ActorActual? Actor, Guid BecaId, string CodigoPeriodo, int? VersionEsperada, IReadOnlyCollection<EntradaDesembolsoDto> Desembolsos)` / `Handler`:
    - Valida rol `FINANZAS` y alcance, carga `Beca`, verifica `VersionEsperada` (si se envió y difiere de `beca.Version` → `CONCURRENCIA_CALENDARIO` `409 Conflict` con aviso de recarga, Escenario 12).
    - Consulta `IConsultaReferenciasCalendario` para comprobar que el programa tiene `MontoPorPeriodo` (> 0) y `Modalidad` definidos (`programaTieneMontoYModalidad`).
    - Invoca `beca.ProgramarDesembolsos(...)` y confirma cambios con `IUnidadTrabajoBecas.ConfirmarAsync([], cancellationToken)` (capturando `ExcepcionConflictoConcurrencia` como `409 Conflict` `CONCURRENCIA_CALENDARIO`).
- **Trazabilidad `RF-35`:** no se agrega un nuevo valor a `TipoDecision` porque `SharedKernel` tiene un catálogo cerrado de 38 valores y `HU-19.1` no depende de `HU-35.1` (los movimientos monetarios auditables con `RegistroDecision` se registran en `RF-20`: `PAGO_REGISTRADO`, `PAGO_CONFIRMADO`, etc.).

### 3. Infrastructure (`Ascenso.S4.Becas.Infrastructure`)
- **`ReferenciasLocales.cs`:**
  - `ReferenciaPrograma`: amplía con `decimal? MontoPorPeriodo = null` y vuelve `ModalidadPago? Modalidad` nullable en el mapeo para representar programas sin configuración completa (`Escenario 10 / FA-1`), manteniendo firma compatible con constructores existentes en pruebas.
  - `ReferenciaUniversidad(Guid UniversidadId, string Nombre)`: nueva proyección local mínima en `s4_becas.referencia_universidades` para mostrar el nombre de la universidad (ej. `"UCAB"`) en pagos directos (`Escenario 2`).
- **`BecaDbContext.cs` y `BecaRepositoryEfCore.cs`:**
  - Nueva tabla `s4_becas.desembolsos_beca` (`id`, `beca_id`, `periodo`, `fecha_prevista`, `monto_cantidad`, `monto_moneda`, `destinatario`, `estado`) con índice por `(beca_id, periodo)` y `UsePropertyAccessMode(PropertyAccessMode.Field)`.
  - `BecaRepositoryEfCore.ObtenerPorIdAsync` añade `.Include(b => b.Desembolsos)` en su `AsSplitQuery()`.
  - `ConsultaReferenciasCalendarioEfCore` registrado en `DependencyInjection.cs`.
- **Migración oficial:** `AgregarCalendarioDesembolsos` generada con `dotnet ef migrations add` (`DesignTimeMigrations=true`).

### 4. API y Contratos (`Ascenso.S4.Becas.Api`, `contracts/openapi.yaml`)
- **`CalendarioDesembolsosController.cs`** (`[Route("api/v1/becas/{becaId:guid}/calendario-desembolsos")]`):
  - `GET`: devuelve `200 OK` con `CalendarioDesembolsosDto` y cabecera `ETag: "\"{Version}\""`.
  - `PUT`: recibe `{ codigoPeriodo, versionEsperada?, desembolsos: [{ fechaPrevista, monto, moneda? }] }`, aceptando también `If-Match` como alternativa a `versionEsperada`, sin OTP (`HU-19.1` exige únicamente 2FA de inicio de sesión del rol financiero).
  - Resuelve `ActorActual` desde `ClaimsPrincipal` con fallback `X-Actor-*` (Gateway YARP).
- **Mapeo en `Program.cs`:**
  - `403`: `ACCESO_DENEGADO_CALENDARIO`
  - `409`: `CONCURRENCIA_CALENDARIO`, `BECA_CONCLUIDA`, `BECA_INACTIVA` (más los ya existentes `BECA_NO_ACTIVA`, `BECA_SUSPENDIDA`, `BECA_REVOCADA`)
  - `422`: `PROGRAMA_SIN_MONTO_NI_MODALIDAD`, `CALENDARIO_SUPERA_APROBADO`, `DESEMBOLSO_MONTO_INVALIDO`, `TRAMO_PERIODO_NO_ENCONTRADO`, `DESEMBOLSOS_VACIOS`, `MONEDA_DESEMBOLSO_INCOMPATIBLE`
- **Contrato público:** documentar `GET` y `PUT /api/v1/becas/{becaId}/calendario-desembolsos` y sus esquemas en `contracts/openapi.yaml`.

### 5. Eventos de integración
| Evento | Versión | Productor | Consumidores | Notas |
|---|---|---|---|---|
| Ningún evento externo nuevo o modificado | — | — | — | `RF-19` no publica eventos de integración en RabbitMQ (`Ascenso.Contracts` permanece intacto). `CalendarioDesembolsosProgramado` es un evento interno de dominio en `S4`. |

## Risks / Trade-offs

- **Proyección local de programas y universidades desde `S2` → Mitigación:** hasta que `S2` publique eventos de sincronización hacia `s4_becas.referencia_programas` (`monto_por_periodo`, `modalidad` nullable) y `s4_becas.referencia_universidades`, los datos se siembran en pruebas y el contrato esperado queda documentado en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.
- **Cambio en comportamiento de `Beca.Suspender`, `Reanudar` y `Revocar` → Mitigación:** solo mutan desembolsos si existen en la colección `_desembolsos`, por lo que las pruebas previas sin desembolsos mantienen compatibilidad total y se agregan pruebas explícitas de las transiciones `DDD-09 / §15.4`.

## Migration Plan

1. Aplicar la migración EF Core `AgregarCalendarioDesembolsos` sobre el schema `s4_becas` mediante `--migrar` / `deploy/migrar-bd.*` (crea `desembolsos_beca`, `referencia_universidades` y añade `monto_por_periodo` / ajusta nullabilidad de `modalidad` en `referencia_programas`).
2. Como las columnas añadidas a tablas existentes son nullables y no eliminan datos, el despliegue es retrocompatible y reversible con `dotnet ef database update` hacia `AgregarCompromisoBeca`.

## Open Questions

- **Anexo B (`HU-19.1` #1 — Validación de fechas dentro del periodo académico de cada universidad):** queda abierta y diferida sin restricción artificial de fechas mientras `S4` no reciba desde `S2` (`RF-38` / `C4`) las fechas de inicio y cierre de cada periodo por universidad.
- **Anexo B (`HU-19.1` #2 — Monto mínimo por desembolso):** se adopta la validación `monto > 0` (`Desembolso`) y queda documentado en caso de que el cliente defina un umbral mínimo superior en el futuro.
