# Proposal

## Why

El coordinador de programa necesita cancelar una beca de forma definitiva (por retiro de la universidad, información falsa o incumplimiento grave), dejando documentado el motivo y confirmando con un código de un solo uso, y el presupuesto y el cupo no desembolsados deben volver al programa (**RF-22**, **HU-22.1**, **HU-22.2**). Hoy S4 ya modela la suspensión (RF-21) y su máquina de estados admite la transición a *Revocada*, pero ninguna operación la ejecuta.

El cambio se apoya en:
- **Decisiones del cliente:**
  - **R19:** incumplir la permanencia cuenta como incumplimiento grave.
  - **R29:** una beca *Inactiva* se puede revocar.
  - **R33:** no se revoca desde *Otorgada* ni desde *Renovada*.
  - **R4a–R4f:** OTP por correo o SMS, válido 15 minutos, con 3 intentos fallidos y espera de 1 hora; se puede reenviar.
  - **R32:** la reserva de la oferta cubre toda la duración.
  - **C1:** monto fijo por periodo.
  - **R42:** si la transacción falla tras validar el OTP, se pide un código nuevo.
- **DDD:** el flujo `DDD_v3.3 §16.4d` (transacción 1 en S4 y liberación posterior en S2 por evento; corrección 31: una transacción, un agregado).
- **ADR:** ADR-02 (llamada síncrona S4 → S1 número 3 de la lista cerrada), ADR-10 (OTP por operación), ADR-12, ADR-13, ADR-16/25 y ADR-26.

## What Changes

- Agregar al agregado `Beca` el método `Revocar(motivo, incumplimientoGrave)`:
  - Admite *Suspendida* e *Inactiva*, y *Activa* solo por incumplimiento grave.
  - Rechaza *Otorgada*, *Renovada*, *Revocada* y *Concluida* con los mensajes literales de la HU.
  - Cierra la suspensión o pausa vigente y calcula el monto no desembolsado: la suma de los tramos aprobados menos lo desembolsado (0 hasta que existan los pagos de RF-20).
- Extender la regla de desembolsos de RF-21: una beca *Revocada* no recibe más desembolsos.
- Agregar «Revocar» a las acciones disponibles de la beca.
- Validar y consumir el código de un solo uso en S1 desde S4 (`POST /internal/v1/otp/validar-y-consumir`, OAuth2 `client_credentials` con scope `otp.consumir`), siempre **después** de las validaciones de dominio para no consumir el código cuando la revocación no procede, y en modo fail closed.
- Registrar la revocación como `RegistroDecision` inmutable (`REVOCACION`) y publicar `BecaRevocada.v1` (ya existente en `Ascenso.Contracts`, sin cambios) en la misma transacción que la beca.
- Exponer:
  - `POST /api/v1/becas/{becaId}/revocacion/validar`: comprueba motivo, estado e incumplimiento grave antes de que la interfaz pida el código a S1, para que «no se envíe el código» cuando la revocación no procede (HU-22.1 E4 y E7).
  - `POST /api/v1/becas/{becaId}/revocar`, que ya figura en el contrato, con el campo nuevo `incumplimientoGrave`.

## Capabilities

### New Capabilities
<!-- Ninguna: la revocación pertenece a la capacidad existente `becas` (RF-22). -->

### Modified Capabilities
- `becas`: se agregan los requisitos de revocación con motivo, incumplimiento grave y código de un solo uso (HU-22.1), y la publicación del monto no desembolsado y el fin de los desembolsos de una beca revocada (HU-22.2, lado S4). La liberación en S2 ya está especificada en `presupuesto-cupos` («Liberación idempotente de reservas…») y no cambia.

## Impact

- **Servicios afectados:**
  - **S4** (`services/Ascenso.S4.Becas`): dominio, aplicación, un cliente HTTP nuevo hacia S1 e integración en la API. No requiere migración: `Revocada` ya existe en `EstadoBeca` y la suspensión cerrada usa la tabla de RF-21.
  - **S1:** solo como proveedor del endpoint interno existente; no se modifica.
  - **S2:** consumidor de `BecaRevocada.v1`. Su lógica (`LiberarBecaRevocadaCommand`) existe, pero falta el consumidor de RabbitMQ. Se coordina con **Jesús** y queda documentado en `INTEGRACION_EQUIPO.md`; este cambio no toca S2.
- **Contratos:**
  - `Ascenso.Contracts` **no** cambia (`BecaRevocadaV1` ya lleva `MontoNoDesembolsado` y `Moneda`).
  - `contracts/openapi.yaml`: se agrega `incumplimientoGrave` a `RevocacionRequest` y la ruta de validación previa.
- **Shared Kernel:** no se modifica; se reutilizan `TipoOperacionSensible.REVOCAR_BECA`, `RegistroDecision` (tipo `REVOCACION` existente) y `UnidadAtomicaDecisiones`.
- **Configuración:** URL interna de S1 y credenciales del cliente de servicio de S4 en Keycloak (`ServiciosInternos:*`), documentadas sin secretos.
- **Dependencias de equipo:**
  - **Jesús:** el consumidor en S2 de `BecaRevocada.v1` cierra HU-22.2 de punta a punta.
  - **Leonel:** RF-19/RF-20 aportan lo desembolsado y la cancelación de los desembolsos pendientes (`§15.4`).
- **Rama:** `feat/revocar-beca`, apilada sobre `feat/suspender-beca` (RF-21).
