## Context

La integración entre `S2` (Catálogo y Fondos), `S3` (Postulación y Evaluación) y `S4` (Becas y Ofertas) requería cerrar los contratos de borde HTTP síncronos y los consumidores asíncronos RabbitMQ sin alterar `building-blocks` (donde los contratos `PostulacionSeleccionadaV1`, `UsuarioRegistradoV1` y `ConvenioUniversidadActualizadoV1` ya existen).

## Decisions

1. **Rúbrica como propiedad poseída (`OwnsOne`) del agregado `Programa` en `S2`:**
   - Se persiste en la tabla `programas` mediante columnas `rubrica_version`, `rubrica_metodo_consolidacion`, `rubrica_umbral_discrepancia`, `rubrica_actualizada_en_utc` y `rubrica_criterios_json` (migración `20270101201000_AgregarRubricaPrograma`).
   - Cada guardado exitoso sobre un programa existente incrementa `Version` (`1`, `2`, ...) manteniendo compatibilidad con la copia inmutable que `S3` congela en el ciclo (`HU-07.2`).
2. **Adaptador `FuenteRubricaS2Http` en `S3`:**
   - Reutiliza `EstadoCircuitoCatalogoS2` (timeout 3 s, hasta 2 reintentos idempotentes).
   - Devuelve `null` cuando `Integracion:S2:BaseUrl` no está configurado, ante `404` o ante indisponibilidad transitoria, para que el dominio de `S3` siga respondiendo `503 RUBRICA_NO_DISPONIBLE` (*fail-closed*).
3. **Frontera interna `GET /internal/v1/beneficios-persona/{personaId}/vigentes` en `S4`:**
   - Autenticada por `ValidadorScopeInternoS4` con scope `beneficios.consultar`.
   - Devuelve el contrato `{ tieneBecaActiva, consultadoEnUtc, beneficios[] }` esperado por `ConsultaBeneficiosPersonaHttp` en `S3`.
   - Filtra estados de beca usando la regla canónica `PoliticaEstadoBeca.CuentaComoActiva` (`S6`: cuenta `Otorgada`, `Activa`, `Suspendida`, `Renovada`; excluye `Inactiva`, `Revocada`, `Concluida`) e incluye ofertas en estado `Pendiente`.
4. **Proyección Inbox de referencias externas en `S4`:**
   - `ProcesadorReferenciasExternasS4` usa consumidor Inbox `"s4.referencias-externas"` en transacción atómica sobre `BecaDbContext` reutilizando las tablas existentes `postulaciones_seleccionadas`, `referencias_personas` y `referencias_universidades` sin requerir nuevas migraciones en `S4`.
