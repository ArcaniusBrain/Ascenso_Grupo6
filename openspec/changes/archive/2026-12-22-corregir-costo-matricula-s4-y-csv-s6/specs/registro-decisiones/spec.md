# Spec Delta

## ADDED Requirements

### Requirement: Compatibilidad del archivo CSV de auditoría con Excel regional en español (HU-36.1)

Los archivos CSV exportados de uso de fondos y de registro de decisiones SHALL emitirse en UTF-8 con marca de codificación, separador de columnas punto y coma (`;`) y separador decimal coma (`,`), escapando comillas, saltos de línea y punto y coma según RFC 4180, sin líneas auxiliares de encabezado.

#### Scenario: CSV de uso de fondos y de registro de decisiones con delimitador punto y coma y decimal coma
- **GIVEN** que Dirección exporta el uso de fondos o el registro de decisiones de un programa en formato `CSV` y una justificación contiene `;` o comillas
- **WHEN** se genera el archivo `CSV`
- **THEN** el archivo comienza con la marca UTF-8, usa `;` como separador de columnas, formatea los montos con coma decimal (por ejemplo `8000,00`), cita y escapa correctamente las justificaciones con `;` o comillas y no incluye líneas auxiliares antes de los encabezados
