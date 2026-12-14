# Proposal

## Why

Una vez que la beca está *Activa* y cuenta con su calendario de desembolsos programado (`RF-19`, `HU-19.1`), el personal financiero requiere registrar los pagos efectivamente realizados, confirmarlos mediante un código de verificación de un solo uso (`OTP`) respetando tanto lo aprobado para el periodo (`C1`) como el presupuesto del programa, y gestionar incidencias (desembolsos fallidos o devueltos) mediante marcas inmutables y resoluciones con nuevo pago confirmado por `OTP` (`RF-20`: `HU-20.1`, `HU-20.2`). Paralelamente, cada becario debe poder registrar y modificar sus propios datos de pago con confirmación `OTP` y garantía de confidencialidad (cifrado en reposo, presentación enmascarada y auditoría de lectura), sin permitir que el rol financiero los altere (`HU-20.3`, `C1`, `C3`, `R4`–`R6`, `R9`, `R12`, `R20`, `R42`, `DDD_v3.3 §11a, §11b, §15.4, §15.5, §16.4`, `DDD-07`, `DDD-10`, `DDD-12`, `DDD-13`, `ADR-02`, `ADR-04`, `ADR-05`, `ADR-10`, `ADR-12`, `ADR-13`, `ADR-16`, `ADR-18`, `ADR-25` y pendiente técnico `D5`).

Hoy `S4 · Gestión de Becas` ya cuenta con el agregado `Beca`, la entidad `Desembolso` (`RF-19`), las guardas de compromiso y estado (`RF-17`, `RF-21`, `RF-22`), el cliente `ValidadorOtpS1Http`, `UnidadTrabajoBecasEfCore`, los contratos de eventos `PagoConfirmadoV1`/`PagoFallidoV1`/`PagoDevueltoV1` en `Ascenso.Contracts` y los tipos `PAGO_*` / `DATOS_PAGO_*` en `TipoDecision`, pero `Beca.TotalDesembolsado` sigue siendo un stub (`0m`) y aún faltan la entidad `Pago`, las reglas e incidencias de ejecución de pagos y el agregado cifrado `DatosPago` con su bitácora de lectura.

## What Changes

- **Dominio de pagos e incidencias dentro del agregado `Beca` (`DDD_v3.3 §11b, §15.4, §15.5`):**
  - Incorporar la entidad interna `Pago` y las enumeraciones `EstadoPago` (*Registrado*, *Confirmado*, *Fallido*, *Devuelto*) y `TipoIncidenciaPago` (*Fallido*, *Devuelto*) dentro de `Desembolso` / `Beca`.
  - Calcular `Beca.TotalDesembolsado` desde los pagos en estado *Confirmado* vigentes, conectando directamente con `MontoNoDesembolsado()` en `RF-22`.
  - Implementar registro en dos pasos (`RegistrarPago` sin `OTP` + `ConfirmarPago` con `OTP` `CONFIRMAR_PAGO`), exigiendo método obligatorio, firma previa de compromiso si aplica, coincidencia de destinatario con el calendario (`R9`), tope contra `TramoBeca.MontoAprobado`, validación transaccional contra el presupuesto aprobado del programa (proyección local en `s4_becas` sin tocar `S2`), bloqueo ante beca *Revocada*, *Suspendida*, *Inactiva*, *Concluida* u *Otorgada*, e incremento de `Beca.Version` para resolver carreras de doble confirmación o revocación simultánea (`ADR-25`).
  - Implementar `MarcarIncidenciaDesembolso` (marca inmutable de *Fallido* o *Devuelto* con autor y fecha originales) y `ResolverDesembolso` (nuevo `Pago` confirmado con descripción, autor, fecha y `OTP` `RESOLVER_PAGO`, excluyendo pagos fallidos/devueltos del total pagado).
- **Agregado raíz `DatosPago` y confidencialidad (`DDD_v3.3 §11a`, `DDD-12`, `DDD-13`, `D5`, `ADR-18`):**
  - Modelar `DatosPago` con `CuentaBancaria`, `NumeroCuentaCifrado` detrás del puerto `ICifradorDatosPago` y `ConsultaDatosPago` para bitácora de lectura dedicada.
  - Restringir registro y modificación exclusivamente al becario titular mediante `OTP` `MODIFICAR_DATOS_PAGO` (bloqueando en becas *Revocada* o *Concluida*), y habilitar consulta siempre enmascarada (`****1234`) para titular y rol financiero autorizado con registro de auditoría en lectura y trazabilidad inmutable en escritura.
- **Persistencia, API, contratos e integración (`s4_becas`):**
  - Persistir `s4_becas.pagos_beca`, `s4_becas.datos_pago`, `s4_becas.bitacora_consultas_datos_pago` y columnas de presupuesto aprobado en `s4_becas.referencia_programas` con migración oficial EF Core.
  - Exponer endpoints de registro/confirmación de pagos, marcación/resolución de incidencias y consulta/actualización de datos de pago con `ClaimsPrincipal` + fallback `X-Actor-*`, actualizar `contracts/openapi.yaml` y documentar los puntos de integración en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.

## Capabilities

### New Capabilities

### Modified Capabilities
- `desembolsos-pagos`: añade el registro y confirmación de pagos con `OTP` y control de presupuesto (`HU-20.1`), la marcación inmutable y resolución con nuevo pago de desembolsos fallidos o devueltos (`HU-20.2`), y el registro, modificación, cifrado, consulta enmascarada y auditoría de lectura de los datos de pago del becario (`HU-20.3`).

## Impact

- **Servicios afectados:** únicamente `S4 · Gestión de Becas` (`services/Ascenso.S4.Becas/` en `Domain`, `Application`, `Infrastructure`, `Api`, pruebas `Unit`/`Integration`/`Architecture`, migración EF Core y `INTEGRACION_EQUIPO.md`).
- **Contratos:** actualización de rutas y esquemas de `RF-20` (`pagos` en dos pasos, `marcar-incidencia`, `resolver` y `datos-pago` `GET`/`PUT`) en `contracts/openapi.yaml`.
- **Sin modificaciones en otros servicios ni bloques compartidos:** `S1`, `S2`, `S3`, `S5`, `S6`, `Ascenso.SharedKernel` (los valores de `TipoDecision`, `TipoSujeto` y `TipoOperacionSensible` ya existen) y `Ascenso.Contracts` (`PagoConfirmadoV1`, `PagoFallidoV1`, `PagoDevueltoV1` y `DecisionRegistradaV1` ya están definidos) permanecen sin cambios.
