## ADDED Requirements

### Requirement: Frontera privada de beneficios vigentes por persona para S3 (HU-01.2, C2, S6, R39)

El servicio de Becas SHALL exponer el endpoint interno `GET /internal/v1/beneficios-persona/{personaId}/vigentes` autenticado por Bearer con el scope `beneficios.consultar`, devolviendo las becas que cuentan como activas según `PoliticaEstadoBeca.CuentaComoActiva` y las ofertas pendientes de la persona para el periodo consultado, excluyendo siempre becas en estado `Inactiva`, `Revocada` o `Concluida`.

#### Scenario: Consulta interna autorizada devuelve becas vigentes y ofertas pendientes
- **GIVEN** una persona con una beca `Activa`, una beca `Revocada` y una oferta `Pendiente` en el periodo `2026-2`
- **WHEN** `S3` consulta `GET /internal/v1/beneficios-persona/{personaId}/vigentes?codigoPeriodo=2026-2` con scope `beneficios.consultar`
- **THEN** `S4` responde `200` con `tieneBecaActiva = true`, incluyendo la beca `Activa` y la oferta `Pendiente` y excluyendo la beca `Revocada`

#### Scenario: Acceso denegado sin token o sin scope beneficios.consultar
- **GIVEN** una invocación a `GET /internal/v1/beneficios-persona/{personaId}/vigentes` sin token Bearer o con un scope distinto de `beneficios.consultar`
- **WHEN** `S4` valida las credenciales internas
- **THEN** responde `401` si falta el token o `403` si carece del scope requerido

### Requirement: Proyección Inbox de referencias externas en S4 (Postulación, Identidad y Catálogo)

El servicio de Becas SHALL consumir de manera idempotente mediante Inbox (`s4.referencias-externas`) los eventos `PostulacionSeleccionada.v1`, `UsuarioRegistrado.v1` y `ConvenioUniversidadActualizado.v1`, manteniendo sincronizadas sus tablas de referencia locales (`postulaciones_seleccionadas`, `referencias_personas` y `referencias_universidades`).

#### Scenario: Proyección idempotente de eventos externos en S4
- **GIVEN** que `S3`, `S1` y `S2` publican `PostulacionSeleccionada.v1`, `UsuarioRegistrado.v1` y `ConvenioUniversidadActualizado.v1`
- **WHEN** `S4` procesa dichos eventos y recibe un duplicado del mismo `eventId`
- **THEN** proyecta las referencias locales una sola vez, actualiza el nombre de la universidad ante versiones nuevas y omite el duplicado mediante el Inbox
