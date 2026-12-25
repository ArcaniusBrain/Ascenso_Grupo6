# Proposal

## Why

1. **Sincronización del costo de matrícula en S4 (`RF-16`, `HU-16.1`, `HU-14.2`, `C2`, `ADR-05`, `ADR-13`):** `S2` publica `CostoMatriculaVigente.v1` al registrar el costo de matrícula de una universidad y periodo, pero `S4` no lo consume. Como consecuencia, la proyección local `costos_matricula_vigentes` permanece vacía y aceptar una oferta falla con `COSTO_MATRICULA_NO_DISPONIBLE` si no se carga el registro manualmente.
2. **Compatibilidad regional de los CSV exportados por S6 (`RF-23`, `HU-23.1`, `RF-36`, `HU-36.1`):** las exportaciones CSV de estado financiero y de auditoría se emiten hoy con separador `,` y decimal `.`. Al abrirlas con doble clic en Excel con configuración regional en español (separador de lista `;` y decimal `,`), todas las filas caen en una sola columna y los montos no se interpretan directamente como números.

## What Changes

- **Bloque 1 · S4 (`ofertas`):**
  - Incorporar un consumidor idempotente con Inbox para `CostoMatriculaVigente.v1` dentro del consumidor RabbitMQ existente de `S4`.
  - Añadir `version_registro` (migración EF Core en `s4_becas`) y lógica de actualización ordenada en la proyección local de costos de matrícula para mantener paridad exacta con la regla de vigencia de `S2` y descartar mensajes duplicados o desordenados.
- **Bloque 2 · S6 (`reportes` y `registro-decisiones`):**
  - Ajustar los formateadores CSV de estado financiero (`RF-23`) y auditoría (`RF-36`) para usar delimitador de columnas `;` y separador decimal `,`, manteniendo la marca UTF-8 (BOM) y sin agregar líneas auxiliares como `sep=`.
  - Mantener intacta la serialización `JSON`.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `ofertas`: sincronización automática, idempotente y ordenada del costo de matrícula vigente publicado por Catálogo para validar el tope de no doble beneficio (`C2`) al aceptar ofertas (`HU-16.1`, `HU-14.2`).
- `reportes`: emisión del CSV de estado financiero con BOM UTF-8, delimitador `;` y decimal `,` para apertura directa en Excel regional en español (`HU-23.1`).
- `registro-decisiones`: emisión de los CSV de uso de fondos y registro de decisiones con BOM UTF-8, delimitador `;` y decimal `,` para apertura directa en Excel regional en español (`HU-36.1`).

## Impact

- **Servicios afectados:** `services/Ascenso.S4.Becas/` (incluye migración EF Core en el schema `s4_becas`) y `services/Ascenso.S6.ComunicacionesReporteria/`.
- **Sin cambios en:** `S1`, `S2`, `S3`, `S5`, `building-blocks/` (`Ascenso.Contracts`, `Ascenso.SharedKernel`), `Directory.Packages.props`, `gateway/` ni `frontend/`.
- **Entrega:** un solo pull request con dos commits independientes (Bloque 1 `S4` y Bloque 2 `S6`) para facilitar revisión, prueba aislada y trazabilidad.
