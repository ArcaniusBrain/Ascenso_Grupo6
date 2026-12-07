# Design

## Context

Este cambio implementa `RF-17` (`HU-17.2`: firma electrónica del compromiso del becario) en `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/`) sobre la arquitectura reorganizada al molde de servicios de `ADR-04` (`PR #18`) y respetando `Beca.UniversidadId` / `BecaActivadaV1(..., Guid? UniversidadId)` añadidos en `PR #19`.

### Reparto acordado (`HU-17.1` en `S2` vs `HU-17.2` en `S4`)
- Según `ASCENSO — División de requerimientos por integrante.md` (punto de contacto #8) y `MATRIZ_73_HU_ARQUITECTURA.csv`:
  - **`HU-17.1`** (*Configurar el compromiso que exige un programa*) vive en `Programa` dentro de **`S2` (`Jesús`)**, quien agrega la configuración `CompromisoRequerido(ExigeCompromiso, Condiciones)` separada de `CondicionesPermanencia`.
  - **`HU-17.2`** (*Firmar mi compromiso de becario*) vive en `Beca` dentro de **`S4` (`Leonel`)** y proyecta localmente las condiciones del compromiso desde `S2` en `s4_becas.referencia_programas`.

### Activos existentes que se reutilizan
- `Beca.Activar(DateTimeOffset ahoraUtc)` en `Domain/Agregados/Beca.cs`: ya ejecuta `TransicionesBeca.Permite(EstadoBeca.Otorgada, EstadoBeca.Activa)` y registra `BecaActivada(Id, PostulanteId, ProgramaId, codigoPeriodo, ahoraUtc)`.
- `BecaFactory.DesdeOferta(...)`: ya copia `oferta.UniversidadId` y auto-activa únicamente cuando `!oferta.ExigeCompromiso` (`S10`).
- `TipoDecision.COMPROMISO_FIRMADO` (en `Ascenso.SharedKernel`) y `BecaActivadaV1(..., Guid? UniversidadId)` (en `Ascenso.Contracts`).
- `UnidadTrabajoBecasEfCore` → `UnidadAtomicaDecisiones` y `AppendOnlyRegistroDecisionInterceptor`.
- `PoliticaAutorizacionGestionBeca` y `ArquitecturaS4Tests` (que exige interfaces `I*Repository` en `Domain.Repositorios` e interfaces públicas de `Application` en `Application.Puertos`).

## Goals / Non-Goals

**Goals:**
- Incorporar el objeto de valor inmutable `Compromiso` y el comportamiento `FirmarCompromiso` al agregado `Beca` (`DDD_v3.3 §11b, §15.2`) enlazado con el camino único `Beca.Activar` (`S10`).
- Proteger `ExigirDesembolsosPermitidos()` cuando `CompromisoPendiente` sea verdadero (base directa para `RF-19`/`RF-20`, `HU-17.2` Escenarios 2 y 3).
- Exponer `GET /api/v1/becas/{becaId}/compromiso` y `POST /api/v1/becas/{becaId}/compromiso/firmar` en un controlador dedicado `CompromisoBecaController.cs` sin OTP ni 2FA (`S7`), cumpliendo titularidad estricta (`RF-37`).
- Persistir `ExigeCompromiso` y `Compromiso` en `s4_becas.becas`, más `condiciones_compromiso` en `s4_becas.referencia_programas` (migración EF Core `AgregarCompromisoBeca`).
- Registrar `RegistroDecision` (`COMPROMISO_FIRMADO`, `RF-35`) y emitir `BecaActivadaV1` (con `UniversidadId`) + `DecisionRegistradaV1` en la misma transacción.
- Documentar en `INTEGRACION_EQUIPO.md` el contrato de `CompromisoRequerido` para que `S2` implemente `HU-17.1`.

**Non-Goals:**
- No implementar `HU-17.1` en `S2` (`Programa.ConfigurarCompromiso`) ni modificar servicios externos (`S1`, `S2`, `S3`, `S5`, `S6`), `Ascenso.SharedKernel` ni `Ascenso.Contracts`.
- No implementar aún la generación/confirmación de desembolsos (`RF-19`, `RF-20`), aunque sí se prepara `Beca.ExigirDesembolsosPermitidos()`.

## Decisions

### 1. Dominio y molde de `S4` (`Domain/Agregados`, `Domain/Eventos`, `Domain/Repositorios`)
- **`Compromiso` (`Domain/Agregados/Compromiso.cs`, `DDD_v3.3 §11b`):**
  - Objeto de valor inmutable con `Condiciones` (`string`, obligatorio, normalizado con `.Trim()`, máximo `4000` caracteres) y `FirmadoEnUtc` (`DateTimeOffset`).
  - Lanza `ExcepcionDeDominio(..., "COMPROMISO_CONDICIONES_NO_DEFINIDAS")` si las condiciones llegan vacías y `"COMPROMISO_CONDICIONES_EXCEDIDAS"` si superan 4000 caracteres.
- **`Beca` (`Domain/Agregados/Beca.cs`):**
  - Nuevas propiedades:
    - `public bool ExigeCompromiso { get; private set; }`
    - `public Compromiso? Compromiso { get; private set; }`
    - `public bool CompromisoPendiente => ExigeCompromiso && Compromiso is null && Estado == EstadoBeca.Otorgada;`
  - Compatibilidad del constructor (`INTEGRACION_EQUIPO.md §RF-24`): se añaden al **final**, después de `Guid? universidadId = null`, dos parámetros opcionales: `bool exigeCompromiso = false, Compromiso? compromiso = null`.
  - Si `compromiso is not null && !exigeCompromiso`, lanza `ExcepcionDeDominio(MensajesBeca.ProgramaNoExigeCompromiso, "PROGRAMA_NO_EXIGE_COMPROMISO")`.
  - **Orden de validación en `FirmarCompromiso(string condiciones, DateTimeOffset ahoraUtc)`**:
    1. Si `!ExigeCompromiso` → `ExcepcionDeDominio(MensajesBeca.ProgramaNoExigeCompromiso, "PROGRAMA_NO_EXIGE_COMPROMISO")`.
    2. Si `Compromiso is not null` → `ExcepcionDeDominio(MensajesBeca.CompromisoYaFirmado, "COMPROMISO_YA_FIRMADO")` (va antes de validar `Estado == Otorgada` porque tras firmar la beca queda *Activa*; así el escenario E5 de doble firma siempre informa que el compromiso ya está firmado).
    3. Si `Estado != EstadoBeca.Otorgada` → `ExcepcionDeDominio(MensajesBeca.CompromisoBecaNoOtorgada(Estado), "COMPROMISO_BECA_NO_OTORGADA")` (E6: p. ej. beca *Revocada*, mostrando el estado actual).
    4. Construye `Compromiso = new Compromiso(condiciones, ahoraUtc)` (validado antes de mutar versión/estado).
    5. Registra `new CompromisoFirmado(Id, ahoraUtc)` y llama `Activar(ahoraUtc)` (transiciona `Otorgada -> Activa`, incrementa `Version` y registra `BecaActivada`) — ambos eventos de dominio se producen juntos al completar la firma.
  - **`ExigirDesembolsosPermitidos()`**: además de pausas y revocación, si `CompromisoPendiente` lanza `ExcepcionDeDominio(MensajesBeca.CompromisoPendienteDesembolso, "COMPROMISO_PENDIENTE")`.
- **`BecaFactory.DesdeOferta` (`Domain/Agregados/BecaFactory.cs`)**: pasa `exigeCompromiso: oferta.ExigeCompromiso` al construir la `Beca`. Así, toda beca nacida de una oferta con compromiso exigido queda `Otorgada` con `ExigeCompromiso == true` y `CompromisoPendiente == true`.
- **Evento de dominio (`Domain/Eventos/EventosDominioBeca.cs`)**: `CompromisoFirmado(Guid BecaId, DateTimeOffset Fecha) : IEventoDeDominio` (`DDD_v3.3 §11b`).
- **Repositorio (`Domain/Repositorios/IBecaRepository.cs`)**: se reutiliza `IBecaRepository` ya existente en `Domain.Repositorios` sin declarar ningún `I*Repository` en `Application`.

### 2. Casos de uso y puertos (`Application/Puertos` y `Application/CasosDeUso/Compromiso`)
- **Puertos en `Application/Puertos/PuertosCompromiso.cs`** (cumpliendo `Application_InterfacesPublicasVivenEnPuertos`):
  - `IConsultaCompromisoPrograma`: `Task<CompromisoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default)` donde `CompromisoProgramaDto(Guid ProgramaId, bool ExigeCompromiso, string? CondicionesCompromiso)`.
- **Contratos en `Application/CasosDeUso/Compromiso/ContratosCompromiso.cs`**:
  - `EstadoCompromisoBecaDto(Guid BecaId, Guid PostulanteId, Guid ProgramaId, string EstadoBeca, string EstadoCompromiso, bool ExigeCompromiso, bool Pendiente, bool Firmado, string? Condiciones, DateTimeOffset? FirmadoEnUtc, bool PuedeFirmar, int Version)` donde `EstadoCompromiso` es `"NoExigido" | "Pendiente" | "Firmado"`.
  - `CompromisoFirmadoDto(Guid BecaId, string EstadoBeca, string Condiciones, DateTimeOffset FirmadoEnUtc, Guid CorrelationId, int Version)`.
- **Consulta (`ConsultarCompromisoBecaQuery` / `Handler`)**:
  - Autoriza al becario titular (`Rol` `BECARIO` o `POSTULANTE` con `UsuarioId == beca.PostulanteId`) o al coordinador asignado a `beca.ProgramaId` (`PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma`). Terceros reciben `403` (`ACCESO_DENEGADO_BECA`).
  - Lee `IConsultaCompromisoPrograma.ObtenerAsync(beca.ProgramaId)`; si ya fue firmado usa `beca.Compromiso.Condiciones` como fuente histórica inmutable (`Anexo B` pregunta #1), y si está pendiente muestra las condiciones vigentes de la proyección del programa.
  - `PuedeFirmar = beca.CompromisoPendiente && EsTitular(actor, beca.PostulanteId)`.
- **Firma (`FirmarCompromisoBecaCommand(ActorActual? Actor, Guid BecaId, Guid? CorrelationId = null)` / `Handler`)**:
  - Autorización estricta (`RF-37`, `HU-17.2` E4 y E7): solo el actor con rol `BECARIO` o `POSTULANTE` cuyo `UsuarioId == beca.PostulanteId`; si es coordinador u otro becario, lanza `ExcepcionDeDominio(MensajesBeca.SoloTitularFirmaCompromiso, "SOLO_TITULAR_FIRMA_COMPROMISO")` (`403`).
  - Sin OTP ni verificación en dos pasos (`HU-17.2`, S7).
  - Obtiene condiciones desde `IConsultaCompromisoPrograma` (si el programa no tiene condiciones definidas y aún está pendiente → `422` `COMPROMISO_CONDICIONES_NO_DEFINIDAS`; primero evalúa `beca.ExigeCompromiso`, `beca.Compromiso is not null` y `beca.Estado == EstadoBeca.Otorgada` para devolver mensajes exactos de doble firma o estado revocado sin bloquearse por falta de texto).
  - Invoca `beca.FirmarCompromiso(condiciones, ahoraUtc)`.
  - Registra `RegistroDecision.Crear(TipoDecision.COMPROMISO_FIRMADO, SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id), ActorDecision.Usuario(actor.UsuarioId, actor.Rol), ahoraUtc, "Firma electrónica del compromiso de becario.", "S4", correlationId, programaId: beca.ProgramaId, propietarioUsuarioId: beca.PostulanteId, estadoAnterior: EstadoBeca.Otorgada.ToString(), estadoNuevo: beca.Estado.ToString(), datosJson: ...)`.
  - Publica en Outbox `BecaActivadaV1(beca.Id, beca.PostulanteId, beca.ProgramaId, codigoPeriodo, beca.UniversidadId)` y llama `IUnidadTrabajoBecas.ConfirmarDecisionAsync(registro, [evento], ct)` (`Version` explícita protege carreras, `ADR-16`).

### 3. Persistencia EF Core y proyección local (`Infrastructure/Persistencia`)
- **`ReferenciasLocales.cs`**: `ReferenciaPrograma` agrega `string? CondicionesCompromiso = null` al final de su constructor, manteniéndose separado de `CondicionesPermanencia` (`PromedioMinimo`, `HorasServicio`, `ReportesExigidos`) según `HU-17.1`.
- **`BecaDbContext.cs`**:
  - En `Beca`:
    - `builder.Property(x => x.ExigeCompromiso).HasColumnName("exige_compromiso").IsRequired();` (sin `HasDefaultValue` en el modelo para evitar warning `20601`).
    - `builder.OwnsOne(x => x.Compromiso, c => { c.Property(p => p.Condiciones).HasColumnName("compromiso_condiciones").HasMaxLength(4000); c.Property(p => p.FirmadoEnUtc).HasColumnName("compromiso_firmado_en_utc"); });` (navegación opcional/nullable).
    - `builder.Ignore(x => x.CompromisoPendiente);`
  - En `ReferenciaPrograma`:
    - `builder.Property(x => x.CondicionesCompromiso).HasColumnName("condiciones_compromiso").HasMaxLength(4000);`
- **Migración oficial**: `AgregarCompromisoBeca` generada con `dotnet ef migrations add` (`DesignTimeMigrations=true`, `--project` y `--startup-project` en `Ascenso.S4.Becas.Infrastructure`).
- **Adaptador**: `ConsultaCompromisoProgramaEfCore` en `Persistencia/CompromisoProgramaEfCore.cs` registrado en `DependencyInjection.cs`.

### 4. API y Contratos (`Api/Controllers/CompromisoBecaController.cs`, `Program.cs`, `contracts/openapi.yaml`)
- Controlador dedicado `[Route("api/v1/becas/{becaId:guid}/compromiso")]`:
  - `[HttpGet]` (`GET /api/v1/becas/{becaId}/compromiso`)
  - `[HttpPost("firmar")]` (`POST /api/v1/becas/{becaId}/compromiso/firmar`)
  - Lee actor desde `ClaimsPrincipal` (`sub`, `role`/`ClaimTypes.Role`, `cedula`, `programas`) con fallback a cabeceras `X-Actor-*` (Gateway YARP).
- Códigos HTTP en `Program.cs`:
  - `403`: `SOLO_TITULAR_FIRMA_COMPROMISO` (y `ACCESO_DENEGADO_BECA` en consulta de terceros)
  - `409`: `COMPROMISO_YA_FIRMADO`, `COMPROMISO_BECA_NO_OTORGADA`, `COMPROMISO_PENDIENTE`
  - `422`: `PROGRAMA_NO_EXIGE_COMPROMISO`, `COMPROMISO_CONDICIONES_NO_DEFINIDAS`, `COMPROMISO_CONDICIONES_EXCEDIDAS`
- Documentado en `contracts/openapi.yaml` con ambas rutas y sus esquemas (`EstadoCompromisoBecaResponse`, `CompromisoFirmadoResponse`).

### 5. Eventos de integración
| Evento | Versión | Productor | Consumidores | Cuándo se emite |
|---|---|---|---|---|
| `BecaActivada.v1` (`BecaActivadaV1`) | `1` | `S4` | `S5` (`ProyectorReferenciasSeguimiento`), `S3`, `S6` | En la misma transacción en que `FirmarCompromiso` pasa la beca de *Otorgada* a *Activa* (incluye `UniversidadId`) |
| `DecisionRegistrada.v1` | `1` | `S4` | `S6` | Con el `RegistroDecision` (`COMPROMISO_FIRMADO`, `RF-35`) |

## Risks / Trade-offs

- **Propiedad de `HU-17.1` en `S2`:** como `Jesús` aún no expone `HU-17.1` ni su evento de sincronización hacia `S4`, `referencia_programas.condiciones_compromiso` se siembra en pruebas y el contrato esperado (`CompromisoRequerido`) queda documentado en `INTEGRACION_EQUIPO.md`.
- **Preguntas abiertas del Anexo B (`HU-17.2`):**
  - *Pregunta #1 (evidencia adicional de condiciones vigentes al firmar):* resuelta conservando `Compromiso.Condiciones` (copia inmutable de las condiciones firmadas) y `Compromiso.FirmadoEnUtc` dentro de `Beca` y en `RegistroDecision.DatosJson`.
  - *Pregunta #2 (edición posterior de condiciones en `HU-17.1`):* al conservar una copia inmutable en la beca ya firmada, los becarios que ya firmaron mantienen sus condiciones firmadas intactas; los cambios de política en `S2` corresponden a `HU-17.1`.
  - *Pregunta #3 (¿firma exige OTP?):* `HU-17.2` fija explícitamente en reglas de negocio que **no** exige OTP ni 2FA porque la acción no mueve dinero (`S7`).
- **Gateway YARP (`gateway/`):** no se modifica este proyecto en este cambio porque el enrutamiento existente de `S4` ya cubre `/api/v1/becas/{**catch-all}` hacia `cluster-s4`; verificar en el despliegue si se requiere ruta adicional.
