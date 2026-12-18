# Integración del Equipo — S6 · Comunicaciones y Reportería (`Ascenso.S6.ComunicacionesReporteria`)

Este documento registra los cambios que otros integrantes hacen en S6 para conectar su trabajo, con los puntos exactos en el código y los acuerdos pendientes antes de fusionar.

---

## Corrección de una prueba intermitente de `RF-33` (`corregir-prueba-intermitente-impacto`, Sebas)

- **Problema:** `ReportesImpactoDominioTests.HU33_1_CapaAnonimizacion_Oculta_Sensibles_Filtra_Desembolsos_Y_Aplica_Consentimiento` (`tests/Ascenso.S6.ComunicacionesReporteria.UnitTests`) fallaba a veces. Buscaba `"450"` y `"210"` (ingresos declarados) en el JSON completo del reporte, y los `Guid.NewGuid()` del JSON a veces contienen esos dígitos. Como la CI corre todas las pruebas de la solución, ponía en rojo PR sin relación con S6.
- **Corrección:** los ingresos de los datos de prueba pasan a `450.37m` y `210.91m`, y las aserciones buscan `"450.37"` y `"210.91"`. Un `Guid` nunca contiene un punto. La prueba verifica lo mismo que antes y no cambia código de producción.
- **Verificación:** la prueba pasó 20 de 20 ejecuciones seguidas.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Cambio en la prueba `HU33_1_CapaAnonimizacion_Oculta_Sensibles_Filtra_Desembolsos_Y_Aplica_Consentimiento` (solo datos y aserciones) | Jesús (dueño de `RF-33`) | Es una prueba de otro integrante; el cambio evita fallos aleatorios en la CI de todos los PR. | **Pendiente** |

Al cerrar el acuerdo, cambiar su estado a **Acordado (fecha, quién)**.
