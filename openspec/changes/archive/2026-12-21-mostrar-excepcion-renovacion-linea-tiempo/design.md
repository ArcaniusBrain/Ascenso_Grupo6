# Design

## Context

- **Origen del evento (S4):** `Beca.RegistrarExcepcionRenovacion` (entidad `ExcepcionRenovacion`, DDD-22) se ejecuta en `RegistrarExcepcionRenovacionHandler`. El handler crea un `RegistroDecision` de tipo `EXCEPCION_RENOVACION` con sujeto `BECA`, justificación obligatoria, estado anterior y nuevo *Activa* y `datosJson = { codigoPeriodo, excepcionId }`. Lo publica `DecisionRegistrada.v1` por el Outbox (ADR-12, D-6). No hay evento de integración propio.
- **Proyección (S6):** `ProyectorLineaTiempoBeca` consume `DecisionRegistrada.v1` y llama a `CatalogoEventosLineaTiempo.Clasificar`. Guarda en MongoDB (`LineaTiempoMongo`, ADR-07, D-14) la `categoria` y su `rangoCategoria`, que desempata los eventos de la misma fecha. Como `EXCEPCION_RENOVACION` no está en `Categorias`, se guarda como `OTRO`.
- **Lectura (S6):** `PoliticaDetalleEventoLineaTiempo.Construir` calcula la etiqueta al leer, con `CatalogoEventosLineaTiempo.Etiqueta`. Como el tipo no está en `Etiquetas`, devuelve el nombre crudo. Sin lista blanca, el detalle no trae ningún campo de `datosJson`.
- **Frontend:** usa la etiqueta que manda S6 y solo mira la categoría para `DESEMBOLSO`. `codigoPeriodo` ya tiene la etiqueta «Periodo» en `lib/linea-tiempo/campos.ts`, del PR #45. No hace falta cambiarlo.

## Goals / Non-Goals

**Goals:**
- Que `EXCEPCION_RENOVACION` tenga categoría `RENOVACION`, la etiqueta «Excepción de renovación» y el periodo en su detalle.
- Que los documentos que ya están en MongoDB con categoría `OTRO` se lean con la categoría correcta.

**Non-Goals:**
- Cambiar S4, `TipoDecision`, `DecisionRegistrada.v1` o `Ascenso.Contracts`.
- Revisar el resto de los tipos del Shared Kernel. Los demás tipos con sujeto `BECA` que hoy emite S4 ya están en el catálogo; se comprobó el 21-dic-2026 contra los 39 valores de `TipoDecision`.

## Decisions

1. **Etiqueta «Excepción de renovación» y categoría `RENOVACION`.** HU-26.2 la llama «excepción del programa». En la línea de tiempo se añade «de renovación» para que se entienda fuera de la pantalla de cierre de ventana, junto a «Renovación solicitada / aprobada / rechazada». Es un texto de interfaz, no un valor fijado por el cliente; si el cliente prefiere otro, solo cambia el diccionario.
2. **Detalle: `codigoPeriodo` para el personal interno y para el becario.** Se agrega a la lista blanca de `PoliticaDetalleEventoLineaTiempo`. `excepcionId` es un identificador interno y no se muestra. La justificación sigue la regla actual: solo la ve el personal interno, porque `JustificacionVisibleParaBecario` solo incluye `SUSPENSION`. Así el becario ve que su beca no se inactivará en ese periodo, pero no el razonamiento interno del coordinador. Con esto se cumple «fecha, tipo y detalle» de HU-28.1.
3. **Corrección al leer, sin volver a proyectar.** Al leer un documento, si su `tipoDecision` está ahora en el catálogo, `LineaTiempoMongo` usa la categoría del catálogo en lugar de la guardada. Así los eventos antiguos se corrigen sin migración ni reproyección, y la proyección sigue siendo idempotente. Alternativa descartada: una migración de MongoDB que reescriba `categoria` y `rangoCategoria`. Es más código para un caso con pocos documentos, y habría que repetirla cada vez que se agregue un tipo.
4. **ADR y reglas que se respetan:** ADR-07 y D-14 (S6 lee solo su proyección en MongoDB), ADR-12 (`RegistroDecision` inmutable: no se toca el registro, solo su presentación) y HU-35.1 (eventos de solo lectura). No se agrega ninguna llamada síncrona ni ningún evento de integración.

## Risks / Trade-offs

- **Orden de desempate en documentos antiguos:** el `rangoCategoria` guardado sigue siendo el de `OTRO`. Por eso, si una excepción antigua cae en la misma fecha y hora que otro evento, el desempate puede no coincidir con el de una excepción nueva. El orden por fecha no cambia. Se acepta porque es un caso de pocos documentos y el orden sigue siendo determinista.
- **Texto provisional:** «Excepción de renovación» no viene del cliente. Cambiarlo cuesta una línea y una prueba.

## Preguntas abiertas

Ninguna del Anexo B afecta este cambio.
