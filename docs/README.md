# Documentación

| Carpeta | Contenido |
|---|---|
| **[`guias-integracion/`](guias-integracion/README.md)** | **Guías prácticas de lo ya implementado en `main`:** `building-blocks/`, Docker, `RegistroDecision` (`RF-35`), `S1` Keycloak/2FA/OTP (`RF-37`) y `S2` Calendario (`RF-38`) |
| [`requisitos/`](requisitos/) | [PRD](requisitos/prd.md), [respuestas del cliente](requisitos/respuestas_cliente.md) e [historias de usuario Plan B](requisitos/historias-de-usuario/README.md) (más el [PDF entregado](requisitos/ASCENSO_Historias_de_Usuario_PlanB_final.pdf)) |
| [`dominio/`](dominio/) | [Modelo de dominio DDD v3.3](dominio/DDD_v3.3.md) *(vigente)*, [DDD v3.2](dominio/DDD_v3.2.md) *(histórico)*, [adenda S2/S4](dominio/DDD_v3.3_adenda_S2_S4.md), [diagramas](dominio/diagramas/README.md) y [enlaces a mermaid.live](dominio/enlaces-mermaid-live-DDD_v3.3.html) |
| [`arquitectura/`](arquitectura/README.md) | **Arquitectura v1.3** (vigente): documento rector con ADR-01 a ADR-24, diagramas, contratos, matrices y calidad; [pendientes](arquitectura/pendientes-v1.3.md); la v0.1 en [`historico/`](arquitectura/historico/README.md) |
| [`guia-openspec.md`](guia-openspec.md) | Cómo trabaja el equipo con OpenSpec: instalación, flujo de un cambio, catálogo de capacidades |
| [`testing/`](testing/PLAN_DE_PRUEBAS.md) | [Plan Maestro de Pruebas](testing/PLAN_DE_PRUEBAS.md) (pirámide de 6 capas, comandos, cobertura, E2E) y [Matriz de Trazabilidad de los 40 RFs](testing/MATRIZ_TRAZABILIDAD_RF.md) |
| [`cambios/`](cambios/) | [Lista de cambios al DDD y a la v0.1](cambios/cambios_DDD_v3.3_y_ADR_v0.2.md): la parte del DDD sigue vigente en el cambio `corregir-ddd-v3-3` |

**Precedencia:** historias de usuario (con C1–C5 y R1–R44; en R39, R40 y R44 manda la v1.3) → DDD → lámina «Decisiones Arquitectónicas» del profesor → arquitectura.
