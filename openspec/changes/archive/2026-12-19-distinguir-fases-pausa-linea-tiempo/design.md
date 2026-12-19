# Design

## Context

Ver `proposal.md` para la motivación. S4 publica `DecisionRegistradaV1` (versión 1) desde el Outbox, y S6 lo proyecta en MongoDB con `DatosResumenJson` completo (D-14, ADR-07). Ese dato ya trae `fase` (`SOLICITADA`, `APROBADA`, `RECHAZADA`) en `PAUSA` y `resultado` (`FAVORABLE`, `NO_FAVORABLE`) en `REACTIVACION`. La etiqueta no se guarda: la calcula `CatalogoEventosLineaTiempo.Etiqueta` al consultar, solo a partir del tipo de decisión.

## Goals / Non-Goals

**Goals:**
- Etiquetas correctas también para los eventos ya proyectados.

**Non-Goals:**
- Tipos nuevos en `TipoDecision` (Shared Kernel) o cambios en S4.
- Mostrar más campos en `detalle`. El motivo de la pausa puede ser una licencia médica, y qué campos ve cada rol sigue abierto (Anexo B HU-28.1 #1).
- Frontend.

## Decisions

1. **La etiqueta se calcula al leer, con el tipo y `DatosResumenJson`.** `Etiqueta` recibe también los datos del evento, y `PoliticaDetalleEventoLineaTiempo.Construir` se los pasa. La regla queda en `Domain`.
   - *Alternativa descartada:* guardar la etiqueta al proyectar. Obligaría a reproyectar los eventos existentes.
2. **`fase` y `resultado` no se agregan al `detalle`.** La etiqueta ya los comunica, y la lista blanca por audiencia no cambia.
3. **Un dato ausente, desconocido o un JSON inválido conserva la etiqueta actual.** No se lanza un error: la línea de tiempo debe abrir aunque un registro venga incompleto.
4. **`categoria` no cambia:** `PAUSA` sigue en `SUSPENSION` y `REACTIVACION` en `CAMBIO_ESTADO`. La categoría se guarda al proyectar, y cambiarla exigiría reproyectar. El texto que ve el usuario es la etiqueta.
5. **`fase` y `resultado` pasan a ser parte documentada del contrato** en `EVENTOS_E_INTERFACES.md` y en el catálogo CSV, igual que `becaId` en `OFERTA_ACEPTADA`. La versión del evento sigue en 1.

No contradice ningún ADR ni el DDD. No hay agregados modificados, transacciones nuevas ni llamadas síncronas.

## Risks / Trade-offs

- [S4 renombra `fase` o `resultado` sin avisar] → quedan documentados en el contrato; la etiqueta vuelve a la genérica y la línea de tiempo no falla.
- [El frontend futuro agrupa por `categoria` y pinta una pausa rechazada como suspensión] → se documenta en `openapi.yaml` que el texto visible es `etiqueta`.

## Open Questions

- Anexo B HU-28.1 #1: qué campos del detalle ve cada rol. Este cambio no la resuelve ni depende de ella.
