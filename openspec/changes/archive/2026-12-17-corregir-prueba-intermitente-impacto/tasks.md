# Tasks

## 1. Corregir la prueba intermitente

- [x] 1.1 Cambiar en `ReportesImpactoDominioTests.HU33_1_CapaAnonimizacion_Oculta_Sensibles_Filtra_Desembolsos_Y_Aplica_Consentimiento` los ingresos declarados a `450.37m` y `210.91m`, y las aserciones a `"450.37"` y `"210.91"`. Verificación: la prueba pasa en 20 ejecuciones seguidas (`dotnet test --filter`) y el resto de las pruebas unitarias de S6 siguen en verde.
- [x] 1.2 Anotar en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` el acuerdo pendiente con Jesús (dueño de `RF-33`). Verificación: revisión del diff.

## 2. Verificación

- [x] 2.1 Ejecutar `openspec validate --all --strict`. Verificación: sin errores.
