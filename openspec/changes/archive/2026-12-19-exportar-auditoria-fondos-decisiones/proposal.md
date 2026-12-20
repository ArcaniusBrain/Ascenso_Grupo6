# Proposal

## Why

La Fundación Ascenso, como organización sin fines de lucro, necesita entregar a entes reguladores y auditorías externas información confiable sobre el uso de los fondos (cifras financieras y desembolsos) y el registro de decisiones que respalda cada acción relevante, sin alterar los registros históricos ni exponer datos socioeconómicos sensibles ni degradar la operación diaria. Este cambio implementa **RF-36** (**HU-36.1**, Escenarios 1–9 y FA-1–FA-6), apoyándose en **HU-20.1** (desembolsos), **HU-23.1** (estado financiero), **HU-33.1** (capa de anonimización/confidencialidad), **HU-35.1** y **HU-35.2** (registro inmutable de decisiones) y **HU-37.1** (control de acceso por función), respetando las decisiones del cliente **C1** (monto fijo por periodo), **C3** (beca *Inactiva*), **R27** (*Inactiva* no libera cupo ni presupuesto), **R31/A1** (renovación con monto fijado al solicitar) y **R32/A2** (oferta reserva toda la duración de la beca), el modelo de dominio `DDD_v3.3.md` (§14, §18.2 `registro_decisiones` / `IConsultaRegistroDecisiones` y `estado_financiero`, D-6 y D-14) y los ADR-02, ADR-05, ADR-07, ADR-09, ADR-12, ADR-13 y ADR-27.

## What Changes

- Se agrega en **S6 (`Ascenso.S6.ComunicacionesReporteria`)** un proyector append-only idempotente con cola RabbitMQ dedicada `s6.auditoria-exportacion` (Inbox `aud_inbox`) que consume `DecisionRegistradaV1` (y acepta `DecisionRegistrada.v1`) publicado por `S1`–`S5` desde su Outbox, almacenando todas las decisiones en la colección MongoDB `aud_decisiones` en modo de solo lectura para la exportación y reutilizando `LecturaMongo` (`ascenso_lectura`, con degradación `503 LECTURA_NO_DISPONIBLE` si MongoDB no está configurado).
- Se amplía aditivamente `ef_pagos` en el proyector de `RF-23` dentro de S6 con `desembolsoId`, `fechaPago`, `destinatario` y `codigoPeriodo` (campos que ya viajan en `PagoConfirmadoV1`) y se reutiliza `CalculadoraEstadoFinanciero` como fuente única de verdad contable para `comprometido`, `desembolsado` y `disponible`, correlacionando el `metodo` de cada pago desde las decisiones `PAGO_REGISTRADO` y `PAGO_CONFIRMADO` proyectadas en `aud_decisiones` (respaldo `"No especificado"`), sin tocar `Ascenso.Contracts` ni otros servicios.
- Se agrega en `Domain/Auditoria/` la capa centralizada `SanitizadorAuditoria` (alineada con `ServicioAnonimizacionImpacto` del Anexo A) con lista blanca estricta de identificadores opacos y campos permitidos —sin volcar `DatosResumenJson` crudo y garantizando ausencia de datos socioeconómicos, cédulas y cuentas bancarias sin máscara— y `FormateadorExportacionAuditoria` para generar archivos `CSV` (UTF-8 con BOM y escape RFC 4180, por defecto) o `JSON` (opcional).
- Se agrega el flujo de exportación asíncrona en segundo plano bajo `/api/v1/reportes/auditoria/exportaciones` (`POST /exportaciones` → `202 Accepted`, `GET /exportaciones/{exportacionId}`, `GET /exportaciones/{exportacionId}/archivo`) para `USO_FONDOS` (un programa o todos los programas, incluyendo estado financiero y desembolsos con `fecha`, `monto`, `moneda`, `metodo`, `destinatario` y `estado`, o la leyenda `"Sin desembolsos registrados"`) y `REGISTRO_DECISIONES` (un programa o todos, en orden cronológico y sin modificar el registro), detrás del puerto `IAlmacenamientoExportacionAuditoria` (almacenamiento temporal en MongoDB `aud_archivos_exportacion` hasta cerrar Firebase Storage `D3`).
- Se restringe el acceso exclusivamente a `DIRECCION` (`403 ACCESO_DENEGADO_AUDITORIA` para cualquier otro rol, incluyendo `COORDINADOR`, `FINANZAS`, `BECARIO`, `EVALUADOR` y `ENLACE_UNIVERSIDAD`; `401 NO_AUTENTICADO` sin actor), sin OTP adicional (2FA de sesión).
- Se actualizan `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md`, `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv` y `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` con las zonas exactas de código, decisiones provisionales y acuerdos pendientes atribuidos por compañero.

## Capabilities

### New Capabilities
<!-- Ninguna: se reutiliza la capacidad `registro-decisiones` del catálogo. -->

### Modified Capabilities
- `registro-decisiones`: agrega los requisitos de exportación asíncrona para auditoría externa del uso de los fondos y del registro de decisiones (`HU-36.1`, `RF-36`).

## Impact

- **Servicios afectados:** únicamente **S6** (`services/Ascenso.S6.ComunicacionesReporteria`).
- **Sin cambios en:** `S1`, `S2`, `S3`, `S4`, `S5`, `Ascenso.SharedKernel`, `Ascenso.Contracts`, `Directory.Packages.props` ni `gateway/` (YARP ya enruta `/api/v1/reportes/{**catch-all}` hacia `cluster-s6`).
- **Sin migración EF Core:** las colecciones `aud_*` y la ampliación aditiva de `ef_pagos` viven en MongoDB (`ascenso_lectura`).
- **Contratos y documentación afectados:** `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md`, `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv` y `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`.
- **Coordinación pendiente documentada:** ausencia de `ProgramaCreado.v1` en S2 (**Jesús**), convivencia con el futuro consumidor de `HU-35.2` sobre `DecisionRegistradaV1` (**Jesús**), nuevas rutas/worker/cola en S6 (**Daniel y Diego**), ampliación aditiva de `ef_pagos` y reproyección histórica compartida (**Sebas** y todo el equipo), y preguntas abiertas del Anexo B de `HU-36.1` (formato regulatorio, acceso de `FINANZAS`, persistencia en Firebase Storage `D3` y nivel de detalle individual).
