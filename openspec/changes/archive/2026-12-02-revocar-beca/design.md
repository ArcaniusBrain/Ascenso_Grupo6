# Design

## Context

Este cambio se apila sobre `suspender-beca` (RF-21), del que hereda:
- **En `Beca`:** la entidad `Suspension`, la tabla de transiciones `TransicionesBeca` (que ya admite *Activa*, *Suspendida* e *Inactiva* → *Revocada*), `MensajesBeca`, `AccionesDisponibles()` y la regla `ExigirDesembolsosNoPausados()`.
- **Infraestructura:** `IUnidadTrabajoBecas` sobre `UnidadAtomicaDecisiones`, el despachador de Outbox, la política `PoliticaAutorizacionGestionBeca` y el manejo de errores RFC 9457 en `Program.cs`.

Lo que ya existe fuera de S4 y se reutiliza sin cambios:
- **S1:** `POST /internal/v1/otp/validar-y-consumir` exige un token `client_credentials` con scope `otp.consumir` (`ValidadorScopeInternoOtp`). Responde `200 {consumido, challengeId}`, `422` (`OTP_INVALIDO`, `OTP_EXPIRADO`, `OTP_VINCULO_INVALIDO`), `409` (`OTP_REUTILIZADO`), `429` (`OTP_BLOQUEADO`, tres intentos y una hora de espera) o `503`. Su mensaje es "El código no es válido.", más corto que el literal de la HU.
- **Desafío OTP:** la interfaz lo pide directamente a S1 con `POST /api/v1/otp/challenges` (`operacion = REVOCAR_BECA`, `resourceId = becaId`). Pedir el desafío **no** forma parte de la lista cerrada de llamadas síncronas de S4.
- **`Ascenso.Contracts`:** `BecaRevocadaV1(BecaId, PostulanteId, ProgramaId, MontoNoDesembolsado, Moneda)`.
- **S2:** `PresupuestoPrograma.LiberarBecaRevocada(noDesembolsado, cicloId, referenciaId)` resta lo liberado de lo otorgado y libera un cupo del programa; `LiberarBecaRevocadaCommand` aplica reintentos ante concurrencia. Falta el consumidor de RabbitMQ (ver *Non-Goals*).
- **Shared Kernel:** `TipoOperacionSensible.REVOCAR_BECA` y `TipoDecision.REVOCACION`.

## Goals / Non-Goals

**Goals:**
- Transición a *Revocada* en el dominio, con sus mensajes y su cálculo del monto no desembolsado.
- Consumo del OTP en S1 en modo fail closed, solo después de que el dominio confirme que la revocación procede.
- Una transacción en S4 (beca, `RegistroDecision` y Outbox), según `DDD_v3.3 §16.4d` y la corrección 31.

**Non-Goals:**
- El consumidor de `BecaRevocada.v1` en S2 y la liberación efectiva del presupuesto (Jesús). La conducta ya está especificada en `presupuesto-cupos`.
- La entidad `Desembolso`, su paso a *Cancelado* (`§15.4`) y lo efectivamente desembolsado (RF-19/RF-20, Leonel).
- La consecuencia revocatoria de HU-25.2 (`APLICAR_CONSECUENCIA_REVOCATORIA`), que llega con RF-25.
- La pantalla de la interfaz.

## Decisions

### 1. Dominio: `Beca.ValidarRevocacion` y `Beca.Revocar` (DDD §11b, §15.2, ADR-08)

- `ValidarRevocacion(string? motivo, bool incumplimientoGrave)` no cambia el estado y lanza `ExcepcionDeDominio` en este orden:
  1. *Revocada* o *Concluida* → `BECA_ESTADO_FINAL` (FA-4).
  2. *Otorgada* o *Renovada* → `BECA_NO_REVOCABLE` (R33).
  3. Motivo vacío → "Debes documentar el motivo de la revocación." (literal, FA-2).
  4. *Activa* sin incumplimiento grave → "Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero." (literal, FA-3).

  *Suspendida* (incluida la pausa) e *Inactiva* no exigen incumplimiento grave (R29).
- `Revocar(motivo, incumplimientoGrave, ahoraUtc)`:
  - Vuelve a ejecutar `ValidarRevocacion`.
  - Cierra la suspensión o pausa vigente (`FinUtc`) sin tocar su motivo.
  - Pasa a *Revocada* mediante `TransicionesBeca`, incrementa `Version` y registra el evento de dominio `BecaRevocada(MontoNoDesembolsado)`.
- `MontoNoDesembolsado()` devuelve la suma de `Tramos.MontoAprobado` menos `TotalDesembolsado`.
  - **Decisión del usuario:** se usan los tramos aprobados y no solo el periodo en curso. Es coherente con R32 si la oferta crea los tramos de toda la duración.
  - `TotalDesembolsado` devuelve `0` hasta que RF-20 lo calcule a partir de los pagos confirmados. Es el punto de integración con Leonel.
  - Nunca devuelve un valor negativo.
  - Todos los tramos comparten moneda; si no hay tramos, el monto es `0` en la moneda por defecto del contrato (`USD`).
- `AccionBeca.Revocar` se agrega a `AccionesDisponibles()`, con el motivo de no disponibilidad que devuelve `ValidarRevocacion`. La validación de motivo e incumplimiento grave no aplica al listar acciones.
- **Desembolsos:** `ExigirDesembolsosPermitidos()` agrupa la pausa de RF-21 y el nuevo bloqueo de *Revocada* ("La beca está revocada. No recibe más desembolsos.", texto propuesto). RF-20 debe usar este método.

### 2. Orden del caso de uso (SEGURIDAD_INTERSERVICIOS §OTP, R42)

```
RevocarBecaHandler
  1. ValidarAutenticado + cargar Beca (tramos y suspensiones)      404
  2. ExigirCoordinadorDePrograma                                     403
  3. beca.ValidarRevocacion(motivo, grave)    (no consume el OTP)    409/422
  4. IValidadorOtp.ValidarYConsumirAsync(usuario, REVOCAR_BECA,
        becaId, challengeId, codigo, operationId)  --> S1            422/429/503
  5. beca.Revocar(...)                                              
  6. IUnidadTrabajoBecas.ConfirmarDecisionAsync(REVOCACION,
        [BecaRevocada.v1])     (Beca + RegistroDecision + Outbox)    409
```

- **Paso 3 antes del 4:** así no se gasta el código si la revocación no procede.
- **Fallo después del paso 4 (R42):** el código ya quedó consumido. La respuesta indica "No se pudo completar la revocación. Solicita un código nuevo e inténtalo otra vez." (texto propuesto).
- **Idempotencia por `operationId`:** se usa como `CorrelationId` del `RegistroDecision`. Si la beca ya está *Revocada* y existe una decisión `REVOCACION` con ese `CorrelationId`, el handler devuelve `200` con la misma operación confirmada, en lugar de `409`. Esto no requiere migración.

### 3. Validación previa sin código (HU-22.1 E4 y E7)

`POST /api/v1/becas/{becaId}/revocacion/validar` recibe `{motivo, incumplimientoGrave}` y ejecuta los pasos 1 a 3. Responde `204` cuando procede. La interfaz solo pide el desafío a S1 tras un `204`, de modo que «el sistema no envía el código» cuando la revocación no procede. `POST /revocar` repite la validación, porque no confía en el cliente.

**Alternativa descartada:** que S4 pida el desafío a S1. Esa llamada no está en la lista cerrada (ADR-02 y ADR-26), y agregarla exigiría modificar la arquitectura.

### 4. Puerto `IValidadorOtp` y adaptador HTTP hacia S1 (ADR-02 llamada 3, ADR-10)

- **Puerto:** `IValidadorOtp` en `Application`, con el nombre que usa `SEGURIDAD_INTERSERVICIOS`. Solo tiene `ValidarYConsumirAsync`. No se usa `IServicioOtp` del Shared Kernel porque S4 no puede implementar `SolicitarDesafioAsync`.
- **Adaptador `ValidadorOtpS1Http`** en `Infrastructure/Integracion/`:
  - Timeout de 3 s y **sin reintentos**, porque es un POST que consume el código. La idempotencia la da `operationId` en S1.
  - Fail closed: ante un timeout, un `5xx` o falta de configuración responde `OTP_NO_DISPONIBLE` → `503` "No se pudo verificar el código. Intenta de nuevo en unos minutos." (texto propuesto), y la beca no cambia.
  - Traducción de respuestas de S1:
    - `200` con `consumido=false`, `422` o `409` → `OTP_INVALIDO` → `422` "El código no es válido. Solicita uno nuevo." (literal de la HU).
    - `429` → `OTP_BLOQUEADO` → `429`, con el mensaje de S1.
- **Token `client_credentials`:** `ProveedorTokenServicio` lo obtiene de Keycloak (`ServiciosInternos:Keycloak:TokenEndpoint`, `ClientId = ascenso-s4-becas`, `ClientSecret`, scope `otp.consumir`) y lo guarda en caché hasta 30 s antes de que venza.
  - Para desarrollo sin Keycloak se acepta `ServiciosInternos:S1TokenServicio`, igual que el patrón de S2 → S4 (`S4TokenServicio`).
  - Los secretos van solo en `appsettings.*.local.json` o en variables de entorno. Las claves se documentan vacías en `appsettings.json`.
  - La URL es `ServiciosInternos:S1IdentidadBaseUrl`.

### 5. Persistencia y eventos

- **Sin migración:** `estado = 'Revocada'` ya cabe en la columna, y el cierre de la suspensión usa `fin_utc` de RF-21.
- **`RegistroDecision`:** tipo `REVOCACION`, justificación = motivo, estado anterior y nuevo, y `datosJson` con `{incumplimientoGrave, montoNoDesembolsado, moneda, suspensionCerradaId}`.
- **Evento de integración:** `BecaRevocada.v1` (S4 → S2, S3, S6), con el contrato **sin cambios**. S2 libera con `cicloId = null`, porque el cupo liberado vuelve al cupo del programa y no al de la convocatoria (R10, HU-22.2).
- **Concurrencia (HU-22.1 E6, D-7):** un pago confirmado (RF-20) y la revocación modifican la misma raíz `Beca`. La `Version` hace fallar a la segunda operación con `409`, y el `RegistroDecision` conserva el orden real.

### 6. API pública (`contracts/openapi.yaml`)

| Ruta | Cambio |
|---|---|
| `POST /api/v1/becas/{becaId}/revocacion/validar` | **Nueva.** `RevocacionValidacionRequest{motivo, incumplimientoGrave}` → `204` / `401` / `403` / `404` / `409` / `422` |
| `POST /api/v1/becas/{becaId}/revocar` | Ya existe. Se agrega `incumplimientoGrave` (booleano, por defecto `false`) a `RevocacionRequest`; `justificacion` es el motivo. Respuestas: `200` `OperacionConfirmada` / `401` / `403` / `404` / `409` / `422` / `429` / `503` |
| `GET /api/v1/becas/{becaId}/acciones` | Agrega la acción `Revocar` al enum `AccionBeca` |

## Risks / Trade-offs

- **HU-22.2 de punta a punta depende de S2.** S4 publica `BecaRevocada.v1` con el monto, y las pruebas verifican su contenido en el Outbox. Los escenarios de HU-22.2 sobre el disponible del programa (E1 y E4) se cierran cuando Jesús agregue el consumidor. Queda en `INTEGRACION_EQUIPO.md`.
- **Los escenarios con pagos (HU-22.1 E6, HU-22.2 E2 y E3) requieren RF-19/RF-20.** Se cubren con la regla `ExigirDesembolsosPermitidos`, el conflicto de `Version` y el punto de integración `TotalDesembolsado`.
- **Código consumido y transacción fallida (R42).** Mitigación: mensaje explícito de pedir un código nuevo e idempotencia por `operationId`.
- **Credenciales de servicio.** El adaptador nunca registra el token ni el código en los logs, y las pruebas usan un doble de `IValidadorOtp` y un `HttpMessageHandler` falso.
- **Discrepancia del contrato interno (hallazgo de la implementación).** `openapi-interno.yaml` documenta `operacion` como texto, pero S1 la deserializa como número (no registra `JsonStringEnumConverter`). `ValidadorOtpS1Http` envía el número que S1 acepta hoy. Se avisó a Jesús en `INTEGRACION_EQUIPO.md` para alinear el contrato o S1.
- **Rama apilada sobre RF-21.** Si la revisión cambia RF-21, se rebasa esta rama (`git rebase feat/suspender-beca`).

## Migration Plan

1. No hay migración de base de datos.
2. Crear en Keycloak el cliente `ascenso-s4-becas` con `client_credentials` y scope `otp.consumir`, si no existe (S1 ya prueba ese `azp`).
3. Configurar `ServiciosInternos:S1IdentidadBaseUrl` y las credenciales del cliente en S4.
4. **Rollback:** revertir el despliegue de S4. Las becas ya revocadas quedan en su estado final por diseño.

## Open Questions

Preguntas del Anexo B que no se especifican; se implementa la conducta mínima indicada:
- **HU-22.1 #1:** ¿*Inactiva* cuenta como «estado activo» para la revocación directa? No importa para la conducta: *Inactiva* ya se revoca sin exigir incumplimiento grave (R29).
- **HU-22.1 #2:** ¿el retiro de la universidad o la información falsa son incumplimiento grave? Lo indica el coordinador en cada caso con `incumplimientoGrave`.
- **HU-22.1 #3:** reenvío del código. Lo gestiona S1, sin cambios en S4.
- **HU-22.1 #4:** ¿la dirección puede revocar becas de programas que no coordina? No; solo el coordinador del programa.
- **HU-22.2 #1:** el cupo liberado queda disponible y no se ofrece automáticamente a la lista de espera.

Cruce con R32: la HU habla del «periodo aprobado», pero la reserva de la oferta cubre toda la duración. Se libera la suma de los tramos aprobados menos lo desembolsado (decisión del usuario). Debe confirmarse con Leonel (la oferta crea los tramos) y con Jesús (lo otorgado en S2) que esa suma coincide con lo reservado.

Textos de interfaz propuestos (la HU no los fija):
- **Estado no revocable (*Otorgada* o *Renovada*):** "Esta beca no se puede revocar en su estado actual."
- **Estado final:** "Una beca revocada o concluida no cambia de estado."
- **Beca revocada y desembolsos:** "La beca está revocada. No recibe más desembolsos."
- **S1 no disponible:** "No se pudo verificar el código. Intenta de nuevo en unos minutos."
- **Fallo tras consumir el código (R42):** "No se pudo completar la revocación. Solicita un código nuevo e inténtalo otra vez."
