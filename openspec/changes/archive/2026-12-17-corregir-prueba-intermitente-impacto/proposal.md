# Proposal

## Why

La prueba unitaria `HU33_1_CapaAnonimizacion_Oculta_Sensibles_Filtra_Desembolsos_Y_Aplica_Consentimiento` (S6, `RF-33`, `HU-33.1`) falla de forma intermitente. Comprueba que el ingreso familiar declarado de los becarios (450 y 210) no aparezca en el reporte de impacto, pero lo busca como texto (`"450"`, `"210"`) en el JSON completo. Ese JSON incluye identificadores `Guid.NewGuid()`, y de vez en cuando uno contiene esa secuencia de dígitos. Se observó fallar en 2 de 7 ejecuciones.

Como la CI corre `dotnet test Ascenso.sln` en cada PR, la prueba puede poner en rojo cualquier PR sin relación con S6. Es código de Jesús (`RF-33`, DDD §2.2): la corrección se anota como acuerdo con él en `INTEGRACION_EQUIPO.md` de S6.

## What Changes

- En los datos de la prueba, los ingresos declarados pasan de `450m` y `210m` a `450.37m` y `210.91m`, y las aserciones buscan `"450.37"` y `"210.91"`. Un `Guid` serializado solo tiene dígitos hexadecimales y guiones, nunca un punto, así que estos valores no pueden aparecer por azar. La prueba sigue verificando lo mismo: el ingreso declarado no se publica (`HU-33.1`, RNF de confidencialidad).
- No cambia código de producción ni el comportamiento del reporte.
- Se anota el acuerdo con Jesús en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` (se crea el archivo si no existe en `main`).

## Capabilities

### New Capabilities

<!-- Ninguna: solo se corrige una prueba (skip_specs). -->

### Modified Capabilities

<!-- Ninguna. -->

## Impact

- **S6:** solo `tests/Ascenso.S6.ComunicacionesReporteria.UnitTests/ReportesImpactoDominioTests.cs` y `INTEGRACION_EQUIPO.md`.
- Sin cambios en contratos, Shared Kernel, migraciones ni rutas.
