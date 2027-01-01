# Evaluación y selección de becarios

## Why

S3 permite consultar expedientes por asignación, pero aún no permite conformar el comité, evaluar ni confirmar la selección. RF-06 a RF-10 (HU-06.1 a HU-10.2) y RF-39 (HU-39.1) requieren que las mismas asignaciones rijan el acceso, la puntuación y los reemplazos. RF-31 (HU-31.1) y RF-40 (HU-40.1) necesitan comunicar esos cambios y mostrar su impacto sin consultar las bases transaccionales desde S6.

Aplican S12 (jefatura), R16 (bloqueo al abrir), R17 (conflicto y sustitución), R20 (UTC-4), C4 (fin de espera), ADR-02, ADR-13, ADR-15, ADR-23 y ADR-25. R15 sigue abierta.

## What Changes

- Conformar el comité inicial, registrar conflictos y asignar evaluadores con control de acceso y trazabilidad RF-35.
- Fijar la rúbrica del programa al abrir la evaluación, puntuar de forma independiente y consolidar con el método configurado.
- Generar el ranking, resolver empates y confirmar selección y espera con disponibilidad actualizada.
- Extender los avisos de S6 y ofrecer a Dirección un panel actualizado por eventos. Incorporar vistas Next.js por rol.
- Revisar el cambio conjunto por historias, empezando por HU-06.1. Los escenarios de configuración de S2 son criterios de integración con el trabajo de Jesús.

## Capabilities

### New Capabilities

- `comite-evaluacion`: comité, asignación y conflictos.
- `evaluacion-puntuacion`: rúbrica aplicada, comentarios, envío y confidencialidad.
- `seleccion-ranking`: consolidación, ranking, resolución y espera.

### Modified Capabilities

- `notificaciones`: avisos y recordatorios del comité.
- `reportes`: indicadores para Dirección en tiempo real.

## Impact

S3 comparte Postulacion con Daniel. S6 conserva su despacho de notificaciones y proyecciones existentes. S1 aporta identidad, S2 configuración, calendario y fondos, S4 ofertas y becas, S5 señales académicas. Los cambios en esos cuatro servicios corresponden a sus responsables. Se prevén migraciones aditivas, rutas públicas, BFF y gateway. La implementación requiere acuerdo del equipo para ampliar Ascenso.Contracts y sus catálogos. Ascenso.SharedKernel se reutiliza sin cambios. Esta propuesta no modifica contratos ni código.
