# Spec Delta

## ADDED Requirements

### Requirement: Compatibilidad del archivo CSV del estado financiero con Excel regional en español (HU-23.1)

El archivo CSV exportado del estado financiero SHALL emitirse en UTF-8 con marca de codificación, separador de columnas punto y coma (`;`) y separador decimal coma (`,`), sin líneas auxiliares de encabezado, de modo que al abrirse directamente en Excel con configuración regional en español separe las columnas y reconozca los montos como valores numéricos conservando tildes y eñes.

#### Scenario: CSV del estado financiero abre en columnas y con montos numéricos en Excel regional
- **GIVEN** que un programa tiene cifras calculadas de presupuesto, comprometido, desembolsado y disponible
- **WHEN** se exporta el estado financiero en formato `CSV`
- **THEN** el archivo comienza con la marca UTF-8, usa `;` como separador de columnas, formatea los montos con coma decimal (por ejemplo `40000,00`) y no incluye ninguna línea auxiliar antes de los encabezados
