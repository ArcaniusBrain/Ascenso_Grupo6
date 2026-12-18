# Integración del Equipo — S2 · Catálogo y Fondos (`Ascenso.S2.CatalogoFondos`)

Este documento registra los cambios que otros integrantes hicieron en S2 para conectar sus servicios, con los puntos exactos en el código. **S2 es de Jesús**: cualquier cambio aquí se le avisa antes de fusionar.

---

## `RF-25` · Publicar las condiciones de permanencia para S5 (`evaluar-cumplimiento-permanencia`, Sebas)

- **Qué cambia:** `ConfigurarCondicionesProgramaHandler` (`Application/CasosDeUso/Programas/ComandosPrograma.cs`, `HU-11.2`) escribe el evento `CondicionesPermanenciaConfiguradas.v1` en el Outbox **en la misma transacción** que el `Programa`. Es el mismo patrón que ya usa `ConfigurarCompromisoProgramaHandler` con `CompromisoRequerido.v1`.
- **Qué no cambia:** el dominio de `Programa` y `CondicionesPermanencia`, las validaciones de `HU-11.2`, la ruta `PUT /api/v1/programas/{programaId}/condiciones` y su respuesta. No hay migración.
- **Contrato:** `CondicionesPermanenciaConfiguradasV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs`. Es una foto completa del value object: promedio mínimo, si exige horas de servicio, horas, reportes exigidos, duración máxima de pausa, descripción de renovación y `ActualizadoEnUtc`.
- **Consumidores:** S5, que proyecta las condiciones en `s5_seguimiento.referencia_condiciones_programa` para evaluar el cumplimiento (`HU-25.1`). S4 podrá usar la pausa máxima y la renovación en `RF-27` y `RF-26` sin una versión nueva del evento.
- **Constructor:** el handler ahora recibe también `IEscritorOutboxCatalogo` e `IRelojNegocio`, que ya estaban registrados en la inyección de dependencias de S2.
- **Prueba:** `HU11_2_RF25_ConfigurarCondiciones_PublicaCondicionesPermanenciaConfiguradas_EnOutbox` en `tests/Ascenso.S2.CatalogoFondos.IntegrationTests/ProgramasBecasApiTests.cs`.
- **Pendiente:** los programas que configuraron sus condiciones antes de este cambio no publicaron el evento. S5 los ve "sin condiciones" hasta que el coordinador vuelva a guardar las condiciones del programa.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Contrato nuevo `CondicionesPermanenciaConfiguradasV1` en `building-blocks/Ascenso.Contracts/Eventos/EventosCatalogoFondosV1.cs` | Todo el equipo | `Ascenso.Contracts` es compartido y cualquier cambio exige acuerdo de todos (`openspec/config.yaml`). | **Pendiente** |
| 2 | Publicación del evento en S2 desde `ConfigurarCondicionesProgramaHandler` (`HU-11.2`), sin cambios de dominio, ruta ni migración | Jesús (dueño de S2) | El cambio vive en un servicio de otro integrante. | **Pendiente** |
| 3 | Relación **Fondos → Seguimiento** (*Customer / Supplier*) en el Context Map y entrada **DDD-16** en `docs/dominio/DDD_v3.3.md` | Todo el equipo | El DDD es un documento compartido; el cambio es aditivo y no toca agregados ni invariantes. | **Pendiente** |
| 4 | Campos `DuracionMaxPausaMeses` y `DescripcionRenovacion` dentro del evento, aunque S5 no los usa | Leonel y Sebas (S4, `RF-26` y `RF-27`) | Evitan una `v2` del evento cuando S4 los necesite. Si el equipo prefiere un evento mínimo, se quitan antes de fusionar. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.
