# Proposal

## Why

La capacidad `ofertas` aún no existe en `Ascenso.S4.Becas`, por lo que un postulante seleccionado no puede aceptar ni rechazar formalmente una oferta ni hacer cumplir la regla de no doble beneficio antes de convertirse en becario. Este cambio implementa **RF-16 (`HU-16.1` y `HU-16.2`)** sobre la línea base ya fusionada de `S4` (`RF-18`, `RF-21`, `RF-22`), aplicando las decisiones del cliente **`C1`**, **`C2`**, **`R11`**, **`R20`**, **`R32`** y supuestos **`S2`**, **`S3`**, **`S6`**, **`S10`**, el modelo de **`DDD_v3.3`** (§11a, §15.3, §16.4b–c, §17 y excepción **`D-3`**) y los **`ADR-02`**, **`ADR-05`**, **`ADR-08`**, **`ADR-12`**, **`ADR-13`**, **`ADR-16`** y **`ADR-25`**, sin exigir OTP/2FA al postulante (descartado explícitamente en `HU-16.1`, `HU-16.2` y `contracts/openapi.yaml`).

## What Changes

- Modelar en `Ascenso.S4.Becas.Domain` el agregado raíz **`Oferta`** (`EstadoOferta`, `CondicionesPermanencia`, `Aceptar`, `Rechazar`, `Expirar` con cierre `23:59 UTC-4`, esqueleto completo reutilizable por `RF-15`) y el agregado raíz **`BeneficiosPersona`** (`BeneficioVigente`, verificación conjunta de la regla **`C2`**: no dos becas activas de programas distintos marcados como *completo* y suma de montos del periodo ≤ costo de matrícula vigente; estado *Inactiva* excluido según `S6`).
- Implementar el servicio de dominio **`ServicioAceptacionOferta`** como única excepción **`D-3`** que coordina `Oferta` y `BeneficiosPersona` en una sola transacción con control de concurrencia optimista (`Version`) para serializar aceptaciones simultáneas.
- Incorporar **`BecaFactory.DesdeOferta`** y **`Beca.Activar`** (`Otorgada -> Activa`, supuesto `S10`, reutilizando `TransicionesBeca` existente) ejecutados tras el commit de aceptación mediante el manejador idempotente `CrearBecaAlAceptar`.
- Implementar los casos de uso **`AceptarOferta`** (idempotente por `operationId`, validación de titularidad, estado de postulación y regla `C2`) y **`RechazarOferta`** (confirmación de rechazo, validación de titularidad y vigencia, sin exigir OTP), registrando cada decisión en `RegistroDecision` (`RF-35`) y publicando `OfertaAceptadaV1`, `OfertaRechazadaV1`, `BecaActivadaV1` y `DecisionRegistradaV1` vía Outbox.
- Definir puertos desacoplados en `Application` para las dependencias interservicio aún no conectadas en `main` (`IConsultaEstadoPostulacion` para `S3`, `IConsultaCostoMatricula` sobre proyección local en `s4_becas` para `S2`, más la extensión de `ReferenciaPrograma` con `Modalidad`) y documentar el punto de conexión de `BeneficiosPersona.ActualizarEstado` para `Revocar`/`Inactivar`/`Concluir` en `S4`.
- Persistir `ofertas`, `beneficios_persona`, `beneficios_vigentes` y `costos_matricula_vigentes` en el schema `s4_becas` con migración oficial de EF Core (`DesignTimeMigrations=true`), y exponer en `OfertasController` las rutas definidas en `contracts/openapi.yaml`: `POST /api/v1/ofertas/{ofertaId}/aceptar` y `POST /api/v1/ofertas/{ofertaId}/rechazar` con soporte `ClaimsPrincipal` y fallback `X-Actor-*`.

## Capabilities

### New Capabilities
- `ofertas`: Gestión del ciclo de respuesta a la oferta de beca (`RF-16`, `HU-16.1`, `HU-16.2`): aceptación formal por el titular antes de las `23:59 UTC-4`, validación simultánea y concurrente de no doble beneficio (`C2`), creación y activación automática de la beca cuando no exige compromiso (`S10`), rechazo formal con liberación de cupo/presupuesto y trazabilidad inmutable de decisiones (`RF-35`).

### Modified Capabilities
<!-- Sin cambios sobre requisitos de capacidades existentes; reutiliza el agregado Beca y su máquina de estados ya definidos en `becas` y `registro-decisiones`. -->

## Impact

- **Servicios afectados:** únicamente **`S4` (`services/Ascenso.S4.Becas`)** en sus cuatro capas (`Domain`, `Application`, `Infrastructure`, `Api`), sus pruebas (`Unit`, `Integration`, `Architecture`) y `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.
- **Contratos y núcleo compartido:** **sin cambios** en `Ascenso.Contracts` (`OfertaAceptadaV1`, `OfertaRechazadaV1` y `BecaActivadaV1` ya existen en `EventosBecasV1.cs`), **sin cambios** en `Ascenso.SharedKernel` y **sin cambios estructurales** en `contracts/openapi.yaml` (las operaciones `AceptarOferta` y `S4postapiv1ofertasofertaIdrechazar` y sus esquemas `AceptarOfertaCommand`, `JustificarCommand` y `OperacionConfirmada` ya están definidos).
- **Otros módulos (`S1`, `S2`, `S3`, `S5`, `S6`, `gateway/`, `frontend/`):** **sin modificaciones**; las dependencias externas se aíslan mediante puertos y proyecciones locales en `s4_becas`.
