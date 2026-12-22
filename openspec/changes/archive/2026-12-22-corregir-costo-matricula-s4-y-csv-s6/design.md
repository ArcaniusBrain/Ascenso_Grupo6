# Design

## Context

Ver `proposal.md` para la motivación. El estado actual verificado en `main` (`892886a`) es:

- **S4 (`Ascenso.S4.Becas`):**
  - `S2` ya publica `CostoMatriculaVigente.v1` (`CostoMatriculaVigenteV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs`) con `(UniversidadId, CodigoPeriodo, Monto, Moneda, VersionRegistro, VigenteDesdeUtc)` desde `RegistrarCostoMatriculaHandler` (`ComandosCostosEInscripciones.cs`), usando `OutboxMessage` (JSON directo sin sobre).
  - En `S4`, ya existen la tabla `s4_becas.costos_matricula_vigentes` (`ReferenciaCostoMatricula` en `ReferenciasLocales.cs`) y la lectura `ConsultaCostoMatriculaEfCore`, pero no hay ningún consumidor suscrito a `CostoMatriculaVigente.v1`.
  - `ConsumidorEventosBecaRabbitMqWorker` ya escucha `ascenso.eventos` en la cola `s4.beneficios-persona` y despacha a los procesadores (`ProcesadorInicioPeriodo`, `ProcesadorCondicionesPrograma`, `ProcesadorReferenciasConsecuencias`, etc.), reutilizando `ProcesadorEventosBeneficios.Deserializar<T>` (que soporta tanto JSON directo como el sobre `IntegrationEventEnvelope`).
- **S6 (`Ascenso.S6.ComunicacionesReporteria`):**
  - `FormateadorExportacionFinanciera` (`Domain/EstadoFinanciero/`) y `FormateadorExportacionAuditoria` (`Domain/Auditoria/`) generan CSV con BOM UTF-8 (`EF BB BF`), separador `,` y decimal `.` (`CultureInfo.InvariantCulture`).
  - El frontend no parsea los CSV: `respuestaProxy.ts` solo reenvía los bytes tal cual con `Content-Type` y `Content-Disposition`.
  - En la evidencia del recorrido (`Evidencias/mostrar-estado-financiero-auditoria/recorrido/descargas/Lectura en Excel de los CSV.txt`), Excel con configuración regional en español (`separador de lista: ;`, `decimal: ,`) abre ambos CSV en una sola columna.

## Goals / Non-Goals

**Goals:**
- Proyectar automáticamente `CostoMatriculaVigente.v1` en `S4` con idempotencia Inbox y ordenación por `(VersionRegistro, VigenteDesdeUtc)` equivalente a `UniversidadAliada.CostoVigente` en `S2` (`ADR-05`, `ADR-13`).
- Emitir los CSV de `RF-23` y `RF-36` con BOM UTF-8, delimitador `;` y decimal `,` (sin separador de miles) para apertura directa en Excel regional en español.

**Non-Goals:**
- No modificar `S2`, `Ascenso.Contracts`, `Ascenso.SharedKernel`, `gateway/` ni `frontend/`.
- No cambiar el formato ni la serialización `JSON` de las exportaciones de `S6`.
- No agregar línea `sep=,` ni `sep=;` al CSV.
- No implementar reproyección histórica automática de costos de matrícula ya publicados antes del enlace de la cola.

## Decisions

### Bloque 1 · S4 (`CostoMatriculaVigente.v1`)

- **Evento consumido (sin cambios de contrato):** `CostoMatriculaVigente.v1` (`CostoMatriculaVigenteV1`), productor `S2`, consumidor `S4` (ya documentado en `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`).
- **Paridad de vigencia con `S2` (Opción 1A):** añadir `VersionRegistro` (`int`, default `0` para filas previas) a `ReferenciaCostoMatricula` y una migración EF Core `AgregarVersionRegistroCostoMatricula` en `s4_becas.costos_matricula_vigentes` (`version_registro integer NOT NULL DEFAULT 0`).
  - *Método `Actualizar(decimal monto, string moneda, int versionRegistro, DateTimeOffset vigenteDesdeUtc)`:* devuelve `false` si `versionRegistro < VersionRegistro || (versionRegistro == VersionRegistro && vigenteDesdeUtc <= ActualizadoUtc)`. En caso contrario actualiza `MontoCantidad`, `Moneda`, `VersionRegistro` y `ActualizadoUtc`, y devuelve `true`.
  - *Alternativa descartada (Opción 1B):* comparar solo `VigenteDesdeUtc <= ActualizadoUtc`. Se descarta porque si dos registros se crean en el mismo instante (por ejemplo con reloj fijo en pruebas), la segunda versión se ignoraría.
- **Consumidor Inbox (`ProcesadorCostoMatricula`):** sigue exactamente el patrón de `ProcesadorCondicionesPrograma`:
  - `NombreConsumidor = "s4.costos-matricula"`.
  - `EventoCostoMatriculaVigente = "CostoMatriculaVigente.v1"`.
  - Verifica duplicado en `db.InboxMessages` por `(NombreConsumidor, eventId)`.
  - Deserializa con `ProcesadorEventosBeneficios.Deserializar<CostoMatriculaVigenteV1>(payloadJson)`.
  - Ejecuta upsert en `db.CostosMatriculaVigentes` y guarda el `InboxMessage` en el mismo `SaveChangesAsync`.
  - Se registra en `DependencyInjection.cs` (`AddScoped<ProcesadorCostoMatricula>()`) y en `ConsumidorEventosBecaRabbitMqWorker.cs` (`RoutingKeys` + despacho).
- **Alcance de agregados y trazabilidad:** `ReferenciaCostoMatricula` es una proyección local (ACL), no un agregado de negocio; no genera `RegistroDecision` ni eventos salientes. No se lee el schema `s2_catalogo_fondos` (`ADR-05`).

### Bloque 2 · S6 (CSV compatible con Excel regional)

- **Delimitador `;` + BOM UTF-8 + decimal `,` (Opción 2A):** en `FormateadorExportacionFinanciera.cs` y `FormateadorExportacionAuditoria.cs`:
  - Mantener `UTF8Encoding(encoderShouldEmitUTF8Identifier: true)` (`EF BB BF`) y `ContentType = "text/csv; charset=utf-8"`.
  - Cambiar los encabezados constantes y `string.Join` de `,` a `;`.
  - Cambiar `FormatearMonto(decimal valor)` a `valor.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')` (dos decimales con `,`, sin separador de miles, p. ej. `40000,00`).
  - Actualizar `EscaparCsv(string valor)` para citar con `"` (duplicando comillas internas) cuando contenga `;`, `"`, `\r` o `\n`.
  - *Alternativa descartada (Opción 2B):* anteponer `sep=,`. En Excel Windows, la presencia simultánea de BOM UTF-8 y `sep=,` rompe la detección y pega la directiva en la celda `A1`.
  - *Alternativa descartada (mantener `.` decimal):* aunque separaría las columnas con `;`, Excel en español no reconocería `40000.00` como número para sumas y gráficos.

## Risks / Trade-offs

- **[Costos previos al despliegue]** → Los eventos `CostoMatriculaVigente.v1` publicados por `S2` antes de enlazar la cola de `S4` no llegan solos; en entornos existentes se deben volver a registrar en `S2` o sembrar manualmente. Se documentará en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.
- **[Consumidores externos de CSV con locale inglés]** → El formato CSV prioriza la apertura directa en el Excel regional en español del equipo y del cliente (Fundación Ascenso); para consumo programático estable sigue disponible `JSON`.

## Migration Plan

1. **Bloque 1 (`S4`):** aplicar migración `AgregarVersionRegistroCostoMatricula` (via `--migrar` / `deploy/migrar-bd.*`). Columna aditiva con `DEFAULT 0`, reversible con `Down()`.
2. **Bloque 2 (`S6`):** sin migraciones ni cambios de persistencia; solo cambian los formateadores CSV en dominio.
