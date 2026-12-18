# Design

## Context

La motivación y el lugar de este cambio dentro de `RF-25` están en `proposal.md`. Estado actual de S2 (rama `feat/evaluar-cumplimiento-permanencia`, sobre `c65bc80`):

- `Programa` (`Domain/Agregados/Programa.cs`) es la raíz, con `Version` explícita. Ya tiene `Condiciones: CondicionesPermanencia?` (`HU-11.2`) y la configuración de compromiso (`ExigeCompromiso`, `CondicionesCompromiso`, `RF-17`), que registra el evento de dominio `CompromisoProgramaConfiguradoEvento`.
- `ConfigurarCompromisoProgramaHandler` es el molde a seguir: autoriza con `PoliticaAutorizacionProgramas.ExigirGestionCompromiso` (Dirección global; coordinador solo de `ProgramasAsignados`), invoca el dominio, escribe el evento de integración con `IEscritorOutboxCatalogo` y guarda con `IUnidadTrabajoCatalogo`.
- La API de S2 son *minimal APIs* en `Api/Program.cs` (`MapPut("/api/v1/programas/{programaId:guid}/compromiso", ...)`), con `ACCESO_DENEGADO_PROGRAMAS` → `403`.
- `GET /api/v1/programas/{programaId}` devuelve el detalle a cualquier usuario autenticado (`ExigirLectura`).
- El DDD ya modela `PoliticaConsecuencias { Contempladas: Set<Consecuencia>, Descripcion: string }` como value object de `Programa` (§8, "configuración que se reemplaza completa"), con la enumeración `Consecuencia` (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`). Esa enumeración ya aparece en `contracts/openapi.yaml` (`AplicarConsecuenciaCommand`).
- **Restricciones:** una transacción, un agregado; ningún servicio lee el schema de otro; S4 no puede consultar a S2 la política por HTTP (no está en la lista cerrada del `ADR-02`).

## Goals / Non-Goals

**Goals:**
- Guardar en `Programa` la política vigente, con sus reglas en el dominio.
- Exponerla solo al coordinador del programa (y a Dirección).
- Publicarla para que S4 la proyecte y ofrezca solo las consecuencias vigentes (`HU-25.2` E8).

**Non-Goals:**
- **Aplicar consecuencias** (`HU-25.2`): es el cambio `aplicar-consecuencia-incumplimiento`, en S4.
- **Orden progresivo de las consecuencias** (`R41`, "en ese orden"): afecta a su aplicación, no a qué contempla la política. Se resuelve en el cambio 3.
- **Estructura por condición, gravedad o reincidencia** (Anexo B `HU-25.1` #3): la HU solo registra qué consecuencias contempla el programa y la descripción.
- **Bloquear cambios de la política con evaluaciones en curso** (Anexo B `HU-25.1` #1): no se especifica (pregunta abierta 1).
- **Frontend.**

## Decisions

### 1. Value object `PoliticaConsecuencias` y enumeración `Consecuencia` (DDD §8)

En `Domain/Agregados`:

- `enum Consecuencia { LLAMADO_ATENCION = 1, SUSPENSION = 2, REVOCACION = 3 }`, con los mismos nombres que `openapi.yaml`.
- `sealed record PoliticaConsecuencias`:
  - `Contempladas: IReadOnlyList<Consecuencia>`, sin duplicados y en el orden de la enumeración. Lista y no `Set` para conservar un orden estable al serializar.
  - `Descripcion: string`.
  - Fábrica `Crear(IEnumerable<Consecuencia>? contempladas, string? descripcion)`:
    - Lista vacía o nula → `ExcepcionDeDominio("Marca al menos una consecuencia de la política del programa.", "POLITICA_SIN_CONSECUENCIAS")` (`HU-25.1` FA-1).
    - Descripción mayor a 4000 caracteres → error técnico `DESCRIPCION_POLITICA_EXCEDIDA`, el mismo límite que `CondicionesCompromiso`.
  - `Contempla(Consecuencia c): bool`, que S4 replicará en su proyección.

**La descripción no es obligatoria.** La HU dice que el coordinador "escribe la descripción", pero no define ningún flujo alterno ni mensaje para una descripción vacía. Por la regla de no invención no se rechaza, y queda como pregunta abierta 2.

### 2. Método de la raíz `Programa.ConfigurarPoliticaConsecuencias(politica, ahoraUtc)`

- Si `Condiciones is null` → `ExcepcionDeDominio("Este programa no tiene condiciones de permanencia definidas.", "PROGRAMA_SIN_CONDICIONES")` (`HU-25.1` FA-2). La regla vive en la raíz porque cruza dos partes del mismo agregado.
- Reemplaza `PoliticaConsecuencias` completa, llama a `IncrementarVersion()` y registra el evento de dominio `PoliticaConsecuenciasConfiguradaEvento(ProgramaId, Contempladas, Descripcion, Fecha)`.
- Propiedad `PoliticaConsecuencias? PoliticaConsecuencias` con *setter* privado.

**Si después se quitan las condiciones** del programa, la política guardada se conserva. `HU-11.2` no permite hoy quitar las condiciones, solo reemplazarlas; si algún día lo permite, se revisa.

### 3. Autorización (`HU-25.1` FA-4, E7; C17)

Nuevo `PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias(actor, programaId)`, igual que `ExigirGestionCompromiso`:
- **Dirección:** acceso global (C17).
- **Coordinador:** solo si `programaId ∈ ProgramasAsignados`.
- **Cualquier otro rol o programa:** `403` `ACCESO_DENEGADO_PROGRAMAS` con "No tienes permiso para gestionar este programa.", el mismo mensaje técnico que ya usa `HU-17.1`.

**Se aplica a la lectura y a la escritura**, porque el Escenario 7 pide "no le permite verla". Por eso la política **no** se agrega a `ProgramaDetalleDto`, que cualquier usuario autenticado puede leer. Se expone en un recurso propio.

*Alternativa descartada:* incluirla en el detalle del programa y filtrarla por rol. Mezcla dos niveles de autorización en el mismo DTO, y una política nueva podría filtrarse por error.

### 4. Casos de uso (`Application/CasosDeUso/Programas/`)

- **`ConsultarPoliticaConsecuenciasQuery(Actor, ProgramaId)`** → `PoliticaConsecuenciasDto`:
  - `ProgramaId` y `TieneCondicionesPermanencia`.
  - `MensajeSinCondiciones?`: el literal de FA-2 cuando no hay condiciones.
  - `RutaConfiguracionPrograma`: `"/api/v1/programas/{id}/condiciones"`, para que el frontend "remita a la configuración del programa" (E9).
  - `Contempladas`: vacía si no hay política.
  - `Descripcion?`.
  - `404` `PROGRAMA_NO_ENCONTRADO` si el programa no existe.
- **`ConfigurarPoliticaConsecuenciasCommand(Actor, ProgramaId, Contempladas, Descripcion, CorrelationId?)`**: handler delgado. Autoriza, carga, crea el value object, invoca la raíz, escribe `PoliticaConsecuenciasConfigurada.v1` en el Outbox y guarda con `IUnidadTrabajoCatalogo` en una transacción. Devuelve el mismo DTO.

**Valores de la enumeración desconocidos** (por ejemplo `"MULTA"`): el `Request` recibe `string[]` y el handler los traduce. Un valor desconocido → `422` `CONSECUENCIA_DESCONOCIDA`, con un mensaje técnico.

### 5. Evento de integración `PoliticaConsecuenciasConfigurada.v1` (nuevo)

En `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs`:

```csharp
public sealed record PoliticaConsecuenciasConfiguradaV1(
    Guid ProgramaId,
    IReadOnlyList<string> Contempladas,   // "LLAMADO_ATENCION" | "SUSPENSION" | "REVOCACION"
    string Descripcion,
    DateTimeOffset ActualizadoEnUtc);
```

| Evento | Productor | Consumidores | Versión | Cambio |
|---|---|---|---|---|
| `PoliticaConsecuenciasConfigurada.v1` | S2 | S4 (`aplicar-consecuencia-incumplimiento`) | 1 | **Nuevo** |

- **Foto completa**, porque el value object "se reemplaza completo". El consumidor descarta una foto con `ActualizadoEnUtc` anterior a la proyectada, igual que `CondicionesPermanenciaConfiguradas.v1`.
- **Strings en lugar de un enum compartido**, para no introducir un tipo de dominio en `Ascenso.Contracts` (regla de `EVENTOS_E_INTERFACES.md`: no serializar tipos de dominio).
- **Sin `RegistroDecision`**, por el mismo criterio que `HU-11.2` y `HU-17.1` (ver `proposal.md`).

Se actualizan `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`.

### 6. Persistencia (migración `AgregarPoliticaConsecuencias` en `s2_catalogo_fondos`)

`OwnsOne(x => x.PoliticaConsecuencias)` en la tabla `programas`, igual que `Condiciones`:
- `politica_consecuencias_contempladas`: `varchar(100)`, códigos separados por `||`, el mismo separador que `ReportesExigidosTexto`. Nulo si no hay política.
- `politica_consecuencias_descripcion`: `varchar(4000)`.

Es una migración aditiva con columnas *nullable*, así que los programas existentes quedan sin política.

*Alternativa descartada:* una tabla hija `politica_consecuencias_contempladas`. Agrega un *join* para un conjunto de como mucho tres valores que se reemplaza completo.

### 7. API pública (`contracts/openapi.yaml`, tag S2)

| Ruta | Actor | Respuestas |
|---|---|---|
| `GET /api/v1/programas/{programaId}/politica-consecuencias` | Coordinador del programa o Dirección | 200 `PoliticaConsecuenciasResponse` (con `mensajeSinCondiciones` si aplica), 401, 403, 404 |
| `PUT /api/v1/programas/{programaId}/politica-consecuencias` `{contempladas: string[], descripcion}` | Coordinador del programa o Dirección | 200, 401, 403, 404, 422 sin consecuencias, sin condiciones o consecuencia desconocida |

YARP ya enruta `/api/v1/programas/**` a S2. Los nombres de los esquemas son `PoliticaConsecuenciasResponse` y `ConfigurarPoliticaConsecuenciasCommand`, y la enumeración reutiliza la de `AplicarConsecuenciaCommand`.

### 8. DDD y acuerdos del equipo

- **DDD (`docs/dominio/DDD_v3.3.md`):**
  - Se amplía la fila **Becas ↔ Fondos** del Context Map: Fondos publica además la política de consecuencias vigente (`HU-25.2`).
  - Se agrega la entrada **DDD-17** al registro de cambios.
  - No cambia agregados ni invariantes: `PoliticaConsecuencias` ya existía.
- **Acuerdos:** se agregan filas a la tabla "Acuerdos pendientes con el equipo" de `INTEGRACION_EQUIPO.md` de S2 (y la referencia en S5):
  - Contrato `PoliticaConsecuenciasConfiguradaV1` (todo el equipo).
  - Cambio de dominio y migración en `Programa` (Jesús).
  - DDD-17 (todo el equipo).

## Risks / Trade-offs

- **[Cambio de dominio en el servicio de otro integrante (S2, Jesús)]** → El cambio es aditivo: un value object nuevo, un método y columnas *nullable*. Las pruebas existentes de `HU-11.1`, `HU-11.2` y `HU-17.1` deben seguir en verde. Queda en la tabla de acuerdos antes de fusionar.
- **[Programas existentes sin política]** → S4 no ofrecerá ninguna consecuencia hasta que el coordinador guarde la política. Es coherente con `HU-25.2` ("solo ofrece las consecuencias que la política vigente contempla"). Se documenta en `INTEGRACION_EQUIPO.md`.
- **[`R41` (consecuencias en orden) frente a una política que no contempla las tres]** → La política puede contemplar, por ejemplo, solo "Suspensión" (el Escenario 1 contempla dos). Cómo encaja "en ese orden" con una política parcial se decide en el cambio 3.
- **[Eventos desordenados]** → Foto completa con `ActualizadoEnUtc`. El consumidor de S4 descarta las fotos más viejas.

## Migration Plan

1. Desplegar `Ascenso.Contracts` con el record nuevo. Los consumidores actuales lo ignoran.
2. Aplicar `AgregarPoliticaConsecuencias` en S2 (`deploy/migrar-bd.*`). Es aditiva.
3. Desplegar S2. El evento sale en cada `PUT /api/v1/programas/{id}/politica-consecuencias`.
4. **Rollback:** revertir el código de S2. Las columnas *nullable* pueden quedarse, porque nadie más las lee. Los mensajes ya emitidos no tienen consumidor hasta el cambio 3.

## Open Questions

Se registran sin especificarlas, según la regla de no invención:

1. **Anexo B `HU-25.1` #1 y #2.** ¿Puede modificarse la política con evaluaciones "No cumple" sin resolver, y qué pasa con esos casos? `HU-25.2` E8 indica que el cambio **sí** se permite y que la consecuencia retirada deja de ofrecerse. Este cambio no bloquea la modificación. Lo que ocurre con los casos pendientes se resuelve en S4 (cambio 3).
2. **Nueva, para el cliente.** ¿La descripción de la política es obligatoria? La HU no define mensaje. Provisional: opcional.
3. **Anexo B `HU-25.1` #3.** Estructura de la política por condición, gravedad o reincidencia. Fuera de alcance.
4. **Anexo B general #2 (permisos por rol).** Este cambio da acceso a Dirección por C17, aunque la HU solo nombra al coordinador.
