## 1. Plantilla de rúbrica por programa en S2 y adaptador S3 -> S2 (RF-07, HU-07.1, HU-07.2)

- [x] 1.1 Modelar `RubricaPrograma` y `CriterioRubricaPrograma` en `Ascenso.S2.CatalogoFondos.Domain` con todas las invariantes y mensajes literales de `HU-07.1` y persistirla con migración `20270101201000_AgregarRubricaPrograma`.
- [x] 1.2 Implementar autorización de gestión de rúbrica, casos de uso y endpoints `GET`/`PUT /api/v1/programas/{programaId}/rubrica` en `S2`.
- [x] 1.3 Implementar el adaptador resiliente `FuenteRubricaS2Http : IFuenteRubrica` en `S3` con política *fail-closed* compatible con `EvaluacionesApiTests`.

## 2. Frontera privada beneficios-persona y consumidores RabbitMQ/Inbox en S4

- [x] 2.1 Implementar `ConsultarBeneficiosVigentesPersona` y `GET /internal/v1/beneficios-persona/{personaId}/vigentes` en `S4` protegido con scope `beneficios.consultar` y regla `PoliticaEstadoBeca.CuentaComoActiva`.
- [x] 2.2 Implementar `ProcesadorReferenciasExternasS4` con idempotencia Inbox y enlazarlo en `ConsumidorEventosBecaRabbitMqWorker` para `PostulacionSeleccionada.v1`, `UsuarioRegistrado.v1` y `ConvenioUniversidadActualizado.v1`.

## 3. Verificación y pruebas de integración

- [x] 3.1 Añadir pruebas de integración en `S2` (`RubricaProgramaApiTests`), `S3` (`FuenteRubricaS2HttpTests`) y `S4` (`IntegracionBeneficiosYReferenciasTests`) y validar solución completa y OpenSpec.
