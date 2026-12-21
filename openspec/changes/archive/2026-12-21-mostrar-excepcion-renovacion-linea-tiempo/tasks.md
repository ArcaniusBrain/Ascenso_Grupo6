# Tasks

## 1. Domain (S6)

- [x] 1.1 En `CatalogoEventosLineaTiempo`, agregar `EXCEPCION_RENOVACION` a `Categorias` con categoría `RENOVACION` y a `Etiquetas` con «Excepción de renovación». Verificación: pruebas unitarias en `LineaTiempoBecaDominioTests`:
  - «Excepción de renovación: categoría RENOVACION»: `Clasificar("EXCEPCION_RENOVACION", "BECA", …)` devuelve `RENOVACION`.
  - «Excepción de renovación: etiqueta legible»: `Etiqueta("EXCEPCION_RENOVACION")` devuelve «Excepción de renovación».
- [x] 1.2 En `PoliticaDetalleEventoLineaTiempo`, agregar la lista blanca de `EXCEPCION_RENOVACION` con `codigoPeriodo`, igual para el personal interno y para el becario, sin `excepcionId`. No tocar `JustificacionVisibleParaBecario`. Verificación: pruebas unitarias con los nombres de los escenarios de la spec:
  - «El coordinador ve la excepción con su periodo» y «El coordinador ve la excepción con su justificación»: el detalle interno trae el periodo, la justificación y el rol de quien la registró.
  - «La becaria ve la excepción sin la justificación»: el detalle del becario trae el periodo y no trae ni la justificación ni el rol.
  - En los dos casos, el detalle no trae `excepcionId`.

## 2. Infrastructure (S6)

- [x] 2.1 En la lectura de `LineaTiempoMongo`, usar la categoría del catálogo cuando el `tipoDecision` del documento esté clasificado, y la guardada en los demás casos (design, decisión 3). Verificación: prueba de integración «Excepción registrada antes de la corrección» en `LineaTiempoMongoTests`. La prueba inserta en MongoDB un documento `EXCEPCION_RENOVACION` con `categoria = OTRO` y comprueba que la consulta lo devuelve con categoría `RENOVACION` y la etiqueta «Excepción de renovación».
- [x] 2.2 Prueba de integración del proyector: un `DecisionRegistrada.v1` de tipo `EXCEPCION_RENOVACION` con sujeto `BECA` se guarda con categoría `RENOVACION`. Verificación: la prueba nueva pasa junto a las existentes del proyector de la línea de tiempo.

## 3. Verificación

- [x] 3.1 Ejecutar `dotnet test services/Ascenso.S6.ComunicacionesReporteria` y `openspec validate --all --strict`. Verificación: todo en verde.
- [x] 3.2 Con el stack local, registrar una excepción a una beca sin solicitud en una ventana abierta y abrir su línea de tiempo como coordinador y como becario. Verificación: capturas a 360 y 1440 px que muestran «Excepción de renovación» con el periodo, y la justificación solo en la vista del coordinador. (verificado el 21-dic-2026 en `Evidencias/mostrar-excepcion-renovacion-linea-tiempo/`, a 360 y 1440 px. Con S6 de esta rama, la excepción de la beca de Pedro, que se registró antes de la corrección y se proyectó como *OTRO*, aparece como «Excepción de renovación, periodo 2027-1». Pedro ve el periodo, sin justificación ni autor (`Becario Pedro 01` y `02`). La coordinadora ve además la justificación y «Coordinación del programa» (`Coordinadora 01` y `02`). En el stack local no quedaba ninguna beca que admitiera una excepción nueva, sin tocar datos; la proyección de una excepción nueva la cubre la prueba de integración de 2.2.)
