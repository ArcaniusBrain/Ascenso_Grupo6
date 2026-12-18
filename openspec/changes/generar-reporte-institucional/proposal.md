# Proposal — `generar-reporte-institucional` (RF-34 · HU-34.1 · S6)

## Why

Dirección necesita una vista general de todos los programas (total de postulantes, becarios activos, presupuesto gestionado y presupuesto desembolsado) desglosable por periodo, universidad y carrera, sin armar hojas de cálculo y sin degradar la operación diaria (`RF-34`, `HU-34.1`, *Debe tener*). El Anexo A de `HU-34.1` exige una ruta de lectura analítica separada de la transaccional y que «becario activo» se derive de la máquina de estados de la beca, incluido el estado *Inactiva* y su reversibilidad (`C3`). La arquitectura lo resuelve con proyecciones de lectura en MongoDB escritas solo por proyectores idempotentes de S6 (`DDD D-10`, `D-14`, `ADR-07`, modelo de lectura `consolidado_institucional` de `DDD_v3.3.md` §18.2). Hoy S6 no recibe los hechos necesarios: S3 no publica las postulaciones recibidas, S2 no publica los periodos abiertos y los eventos de beca y pago de S4 no permiten ubicar cada hecho en su periodo ni enlazar la beca con la copia de la postulación.

Este cambio es el primero de dos en la rama `feat/generar-reporte-institucional` (un pull request para `RF-34` completo). El segundo, `mostrar-reporte-institucional`, agrega la vista de Dirección en `frontend/` sobre la API que define este cambio.

## What Changes

- **Proyección `consolidado_institucional` en MongoDB (S6):** primer adaptador MongoDB de S6 (`ADR-07`). Un proyector idempotente con Inbox guarda *hechos* por clave natural (postulaciones recibidas, transiciones de estado de cada beca por periodo, pagos con su estado, aportes y periodos del calendario) a partir de eventos de integración.
- **Cálculo del consolidado en el dominio de S6:** un servicio de dominio puro calcula las cuatro cifras para la vista general y para cada desglose (periodo, universidad, carrera). «Becario activo» se deriva del estado de la beca en el periodo (una beca *Inactiva* nunca cuenta; si vuelve a *Activa*, cuenta de nuevo). El presupuesto desembolsado solo suma pagos confirmados y no marcados después como fallidos o devueltos (`HU-20.2`).
- **Generación en segundo plano:** Dirección solicita el reporte, recibe de inmediato «El reporte se está preparando.» y consulta el resultado cuando está listo; la operación diaria no espera (`HU-34.1` E3, E10, FA-2).
- **Validaciones y mensajes de la HU:** periodo inexistente en el calendario («El periodo 2028-1 no existe en el calendario académico.»), desglose sin datos («No hay datos para la carrera Arquitectura.») y totales en 0 sin programas.
- **Acceso solo para Dirección** (`RF-37`, `HU-37.1`): cualquier otro rol recibe acceso denegado; sin OTP (Anexo A `HU-34.1`).
- **Contratos de integración (aditivos, compatibles con v1):**
  - Nuevo `PostulacionRecibida.v1` (S3 → S6) con universidad y carrera tomadas de la copia del perfil al enviar.
  - Nuevo `PeriodoAbierto.v1` (S2 → S6) para conocer todos los periodos del calendario, no solo el actual.
  - Propiedades opcionales nuevas: `PostulacionId` en `BecaActivada.v1`; `CodigoPeriodo` en `BecaSuspendida.v1`, `BecaRevocada.v1`, `BecaInactivada.v1`, `PagoConfirmado.v1`, `PagoFallido.v1` y `PagoDevuelto.v1`.
- **API pública nueva en S6:** solicitar y consultar el reporte consolidado institucional (`contracts/openapi.yaml`, tag `S6`).
- **Documentación:** `EVENTOS_E_INTERFACES.md`, `CATALOGO_EVENTOS_INTEGRACION.csv`, `MAPEO_34_EVENTOS_DOMINIO.csv`, `MATRIZ_40_RF_ARQUITECTURA.csv`, guía de S6 y nuevo `INTEGRACION_EQUIPO.md` de S6 con los acuerdos pendientes.

## Capabilities

### New Capabilities

- `reportes`: reportería de S6 sobre modelos de lectura (catálogo de `openspec/config.yaml`: «reporte financiero, de impacto, institucional, panel»). Este cambio la crea con el reporte consolidado institucional (`RF-34`). El reporte de impacto (`RF-33`) quedó archivado en `reportes-impacto-donantes`, nombre fuera del catálogo; no se mueve en este cambio.

### Modified Capabilities

- Ninguna. La publicación de los eventos nuevos en S2, S3 y S4 no cambia el comportamiento observable de `calendario-academico`, `postulaciones`, `becas` ni `desembolsos-pagos`.

## Impact

- **S6** (`services/Ascenso.S6.ComunicacionesReporteria`): dominio (servicio de cálculo y política de conteo), aplicación (casos de uso y puertos de lectura), infraestructura (adaptador MongoDB, proyector, consumidor RabbitMQ, cola en segundo plano), API y pruebas. Dueño: Sebas (`DDD_v3.3.md` §2.2).
- **S2** (Jesús): publicar `PeriodoAbierto.v1` al abrir un periodo, sin cambios de dominio ni migración.
- **S3** (Daniel y Diego): publicar `PostulacionRecibida.v1` al crear la postulación, sin cambios de dominio ni migración.
- **S4** (compartido Leonel/Sebas): llenar las propiedades opcionales nuevas en los handlers que ya publican; sin cambios de dominio ni migración.
- **Contratos compartidos:** `building-blocks/Ascenso.Contracts` (todo el equipo), `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md` y matrices CSV.
- **Dependencias:** `MongoDB.Driver` (S6 Infrastructure) y `Testcontainers.MongoDb` (pruebas de S6) en `Directory.Packages.props`, archivo crítico para `pr-guardrails`; el acuerdo es de todo el equipo.
- **Sin cambios** en el Shared Kernel ni en `DDD_v3.3.md`: el modelo de lectura `consolidado_institucional` ya está previsto en §18.2.
- **Dependencia funcional:** el paso *Activa → Inactiva → Activa* real lo publicarán `RF-26`/`RF-27` (Sebas). Hasta entonces, los escenarios 11 y 12 se prueban con eventos simulados.
