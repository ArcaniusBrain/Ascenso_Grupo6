# Proposal

## Why

La universidad con convenio de intercambio de datos debe poder enviar por API los reportes académicos de sus becarios, sin que nadie los transcriba (RF-24, HU-24.3, C5). Es la única parte de RF-24 sin backend: HU-24.1 y HU-24.2 ya están en `main`. La arquitectura v1.3 ya define la recepción asíncrona por lote (N7, T5) y la traducción del código de estudiante en S5 (R40, ADR-19).

## What Changes

- **Envío por lote:** la universidad envía uno o varios reportes de un periodo. El sistema confirma la recepción, los procesa en segundo plano y permite consultar el resultado de cada fila, con su motivo si se rechazó.
- **Reglas por fila:** se rechaza solo la fila con datos incompletos, código desconocido, becario de otra universidad, periodo no registrado o reporte ya enviado por la API. Las demás se registran.
- **Convenio:** el envío completo se rechaza si el convenio de la universidad no habilita la vía API.
- **Código de estudiante:** el enlace de la universidad asigna y corrige el código de sus becarios (decisión del usuario del 19-dic-2026). Ningún documento definía quién lo registra.
- **Identidad de la universidad:** S5 verifica el token de Keycloak de la universidad (firma, emisor, audiencia y permiso) en estas rutas y no acepta las cabeceras `X-Actor-*` (decisión del usuario del 19-dic-2026).
- **Estado de matrícula:** sinónimos configurables por universidad, y alerta para el coordinador y el enlace cuando el texto no se reconoce (ADR-29).
- **Contrato del lote:** en cada fila solo queda obligatorio el código de estudiante. Con todos los campos obligatorios, un reporte incompleto tumbaría el envío entero y no se cumpliría HU-24.3 FA-3. La ruta no estaba implementada, así que no hay consumidores afectados.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `seguimiento-academico`: recepción de reportes por API, resultado por fila, código de estudiante y alerta de matrícula no reconocida (HU-24.3, HU-24.1, HU-24.2).

## Impact

- **S5:** dominio, casos de uso, persistencia (una migración), consumidor propio y rutas. Es el grueso del cambio.
- **S2 (Jesús):** publica un evento nuevo al registrar o actualizar el convenio de una universidad. Sin cambios de dominio, rutas ni migración.
- **Gateway (Jesús):** una ruta YARP nueva hacia S5. Hoy `/api/v1/universidades/**` va completa a S2.
- **Compartidos, con acuerdo del equipo:** `Ascenso.Contracts` (`ConvenioUniversidadActualizadoV1`), `Directory.Packages.props` (`Microsoft.AspNetCore.Authentication.JwtBearer`), `contracts/` y `docs/dominio/DDD_v3.3.md` (DDD-23). El Shared Kernel no cambia.
- **Keycloak:** un cliente de desarrollo para una universidad, sin secretos en el repositorio.
