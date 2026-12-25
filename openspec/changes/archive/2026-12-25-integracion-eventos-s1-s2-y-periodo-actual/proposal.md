# Propuesta: Integración de eventos en S1/S2 y periodo actual para roles no internos

## Por qué

Al revisar los hallazgos de integración pendientes sobre `main` (`8bc090b`) se identificaron cuatro brechas en `S1`, `S2` y el frontend de calendario que impedían cerrar el flujo asíncrono entre servicios:

1. `S1` creaba usuarios sin persistir `UsuarioRegistrado.v1` en `s1_identidad.outbox_messages`, bloqueando la proyección automática de `Postulante` en `S3` (`ADR-30`), `referencia_personas` en `S4` y `notif_contactos_usuario` en `S6` (`RF-29`).
2. `S1` no consumía `OfertaAceptada.v1`, dejando al titular con rol `POSTULANTE` en lugar de promoverlo a `BECARIO` al aceptar su oferta.
3. `S2` exponía los comandos de ciclo de vida de `PresupuestoPrograma`, pero no contaba con consumidor RabbitMQ/Inbox para sincronizar ofertas, revocaciones, pagos confirmados, ciclos publicados y renovaciones.
4. `GET /api/v1/periodos` respondía `403` a `BECARIO` y `POSTULANTE` (correcto por `HU-38.1 E8`), dejando sin periodo actual la barra superior de Figma 09; además, el frontend de calendario no forzaba `cache: "no-store"` ni mostraba carga por botón al pulsar «Marcar actual».

## Qué cambia

- **S1 (`Ascenso.S1.Identidad`):**
  - Nuevo puerto `IEscritorOutboxIdentidad` y persistencia atómica de `UsuarioRegistrado.v1` en `CrearUsuarioInternoHandler`.
  - Consumidor RabbitMQ + Inbox idempotente (`s1.identidad-eventos`) para `OfertaAceptada.v1` que promueve `POSTULANTE → BECARIO`, rota `SelloSeguridad` y cierra sesiones activas (`C14`).
- **S2 (`Ascenso.S2.CatalogoFondos`):**
  - Nuevo endpoint `GET /api/v1/periodos/actual` accesible a cualquier usuario autenticado (manteniendo `GET /api/v1/periodos` restringido al personal interno).
  - Consumidor RabbitMQ + Inbox idempotente (`s2.presupuesto-eventos`) para sincronizar `PresupuestoPrograma` ante `OfertaAceptada.v1`, `OfertaRechazada.v1`, `OfertaExpirada.v1`, `BecaRevocada.v1`, `PagoConfirmado.v1`, `CicloPublicado.v1`, `RenovacionSolicitada.v1`, `RenovacionAprobada.v1` y `RenovacionRechazada.v1`.
- **Frontend:**
  - Fallback en `cargarListaPeriodosServidor()` hacia `GET /api/v1/periodos/actual` ante `403`.
  - `cache: "no-store"` por defecto en `llamarApiBff` y control de estado de carga/concurrencia en `CalendarioVista.tsx`.
