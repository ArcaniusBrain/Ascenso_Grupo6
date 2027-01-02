# Suite E2E Full-Stack y Seguridad — ASCENSO

Pruebas automatizadas ejecutadas contra el sistema vivo completo (`Gateway YARP` + `S1`–`S6` + `PostgreSQL` + `MongoDB` + `RabbitMQ` + `Keycloak` + `Mailpit`), sin mocks internos.

## Suites incluidas

1. [`01-seguridad-fronteras.test.mjs`](01-seguridad-fronteras.test.mjs)
   - Salud `/health` de los 7 servicios `.NET`.
   - Gateway YARP (`H-8`, `ADR-02`, `ADR-11`): rechazo sin JWT, `alg=none`, firma inválida, anti-spoofing `X-Actor-*`, bloqueo estricto `/internal/*`.
   - Fronteras privadas S1, S2 y S4 (`SEGURIDAD_INTERSERVICIOS_V1.1` a y b): rechazo de JWT de usuario final, tokens expirados y scopes insuficientes.
   - Verificación física en PostgreSQL de los triggers append-only `RF-35` en los 6 schemas (`s1_identidad`..`s6_comunicaciones`).
2. [`02-flujo-completo-beca.test.mjs`](02-flujo-completo-beca.test.mjs)
   - Login real con 2FA en `S1` + `Keycloak` leyendo el código desde `Mailpit` (`RF-37`).
   - Configuración completa en `S2` (periodo, universidad, carrera, matrícula, inscripciones, donante, programa, aporte y rúbrica `HU-07.1`).
   - Idempotencia de reservas y liberación sin doble liberación (`SEGURIDAD_INTERSERVICIOS_V1.1` c y f).
   - Ciclo y postulación en `S3` con llamadas síncronas reales `S3 ↔ S2` y `S3 ↔ S4` (`HU-01.2`), guardia duplicada (`H-3`) y retiro voluntario (`RF-05`).
   - Flujo OTP real vía `Mailpit` + rechazo de OTP replay (`SEGURIDAD_INTERSERVICIOS_V1.1` d).
   - Proyecciones CQRS MongoDB en `S6` vía RabbitMQ (`RF-23`, `RF-34`, `RF-40`).

## Cómo ejecutar

```powershell
# Orquestación automática (levanta stack, corre suites y apaga)
.\tools\testing\ejecutar-pruebas.ps1 -Perfil e2e

# O contra un stack ya encendido con stack-e2e.ps1 -Accion iniciar
node tests/e2e/run-e2e.mjs
```
