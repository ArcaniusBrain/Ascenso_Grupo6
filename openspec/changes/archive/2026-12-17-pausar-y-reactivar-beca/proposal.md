# Proposal

## Why

Un becario que no puede estudiar por una licencia médica o por un retiro temporal autorizado por su universidad hoy solo tiene dos salidas: que el coordinador suspenda su beca como sanción (RF-21) o perderla. **RF-27** pide una pausa temporal solicitada por el becario y resuelta por el coordinador, que detenga los desembolsos sin concluir la beca (**HU-27.1**), y una reactivación que exija verificar de nuevo el estatus académico antes de reanudar los pagos (**HU-27.2**). Si la pausa vence sin reactivarse, la beca queda *Inactiva* y sin ingresos (**C3**, **R18b**), sin liberar su cupo ni su presupuesto (**R27**) y sin contar para el doble beneficio (**C3**, supuesto **S6**).

El agregado `Beca` de S4 ya modela la pausa como una `Suspension` de tipo `Pausa` (supuesto **S5**) y ya rechaza "Reanudar" sobre una beca en pausa remitiendo a la reactivación (HU-21.2 FA-2), pero nadie puede crear ni resolver una pausa. La duración máxima de pausa por programa ya existe en S2 (`DuracionMaxPausaMeses`, **HU-11.2**, decisión **C17**: `0` = el programa no permite pausas) y la rama `feat/evaluar-cumplimiento-permanencia` (RF-25) la publica en el evento `CondicionesPermanenciaConfiguradas.v1` precisamente para este RF.

El cambio se apoya en `DDD_v3.3` (entidad `SolicitudPausa` en `Beca`, métodos `SolicitarPausa`, `AprobarPausa`, `RechazarPausa`, `ReactivarTrasPausa`, `VencerPausa`; máquinas de estado §15.2 y §15.12; disparador por fecha `Beca.VencerPausa` en §16.2), en las fechas en UTC-4 con el día límite completo hasta las 23:59 (**R20**) y en **ADR-02** (lista cerrada de llamadas síncronas: S4 no llama a S5), **ADR-08**, **ADR-12**, **ADR-13**, **ADR-16**/**ADR-25** y la lámina de decisiones obligatorias (Hangfire).

## What Changes

- Incorporar al agregado `Beca` la entidad `SolicitudPausa` (motivo `LicenciaMedica` o `RetiroTemporal`, duración en meses, explicación, estado *Pendiente*/*Aprobada*/*Rechazada*, autor y justificación de la resolución) y los métodos de dominio `SolicitarPausa`, `AprobarPausa`, `RechazarPausa`, `ReactivarTrasPausa` y `VencerPausa`, reutilizando la entidad `Suspension` (tipo `Pausa`, motivo "Pausa", fecha de vencimiento como fecha de revisión) y la tabla `TransicionesBeca` sin agregarle transiciones.
- Validar la solicitud contra la duración máxima de pausa del programa que S4 proyecta localmente desde `CondicionesPermanenciaConfiguradas.v1` (S2 → S4, Inbox), sin leer el schema de S2 ni llamarlo de forma síncrona.
- Al aprobar, dejar la beca *Suspendida* con el motivo "Pausa" y detener sus desembolsos programados que caen dentro de la pausa. Al reactivar, volver a *Activa* solo con una verificación favorable del estatus académico registrada por el coordinador; los desembolsos con fecha posterior a la reactivación vuelven a poder registrarse. Los desembolsos cuya fecha cayó **durante** la pausa quedan detenidos, sin pagarse ni cancelarse, hasta que el cliente responda el **Anexo B #12**.
- Agregar un proceso programado con Hangfire que, el día del vencimiento de la pausa (UTC-4), avisa al coordinador una sola vez y, pasado ese día sin reactivación, deja la beca *Inactiva*, cierra la pausa y publica `BecaInactivada.v1`.
- Hacer que S4 consuma su propio `BecaInactivada.v1` para excluir la beca *Inactiva* del doble beneficio en `BeneficiosPersona`, reutilizando el consumidor `s4.beneficios-persona` de RF-22.
- Registrar la solicitud, la aprobación, el rechazo, la verificación (favorable o no) y el vencimiento como `RegistroDecision` inmutables (`PAUSA`, `REACTIVACION`, `INACTIVACION`, tipos que ya existen) en la misma transacción que la beca.
- Agregar una propiedad **opcional** `TipoSuspension` a `RevisionSuspensionAlcanzada.v1` para que S6 distinga el aviso de vencimiento de pausa del aviso de revisión de una suspensión. Es compatible y no sube la versión del esquema.
- Rutas públicas nuevas bajo `/api/v1/becas` (solicitar pausa, consultar las solicitudes de una beca, listar solicitudes pendientes y becas en pausa del coordinador, resolver una solicitud y reactivar tras pausa), reemplazando el esqueleto genérico `POST /api/v1/becas/{becaId}/pausas` que hoy figura en `contracts/openapi.yaml`.

## Capabilities

### New Capabilities
<!-- Ninguna: la pausa pertenece a la capacidad existente `becas` del catálogo (RF-27). -->

### Modified Capabilities
- `becas`: se agregan los requisitos de solicitud de pausa con motivo y duración máxima del programa (HU-27.1), resolución de la solicitud por el coordinador (HU-27.1), desembolsos detenidos durante la pausa (HU-27.1, HU-27.2), reactivación tras verificar el estatus académico (HU-27.2), aviso al coordinador al llegar el vencimiento de la pausa (HU-27.2) y paso a *Inactiva* cuando la pausa vence sin reactivarse (HU-27.2, C3). Los requisitos de RF-18, RF-21, RF-22 y RF-17 no cambian.

## Impact

- **Servicios afectados:**
  - **S4** (`services/Ascenso.S4.Becas`): dominio, aplicación, infraestructura (EF Core, migración, consumidor Inbox, Hangfire) y API. El agregado `Beca` es compartido con **Leonel**; los métodos se agregan sin duplicar `EstadoBeca`, `Suspension` ni `BecaDbContext`.
  - **S2** (Jesús) no cambia: S4 consume `CondicionesPermanenciaConfiguradas.v1`, que publica la rama `feat/evaluar-cumplimiento-permanencia` (RF-25). **Este cambio depende de que esa rama se fusione antes en `main`.**
  - **S5** (Seguimiento Académico) no cambia: la información académica que el coordinador revisa antes de reactivar la muestra la interfaz leyendo la ruta pública existente de S5 (`GET /api/v1/reportes-academicos?becaId=`). S4 no llama a S5 (ADR-02).
  - **S6** (Daniel) es consumidor: la notificación al becario de la decisión y el aviso al coordinador los resuelve **RF-29 (HU-29.1)** con los eventos que publica este cambio. **S3** ya consume `BecaInactivada.v1`. Este cambio no modifica código de S3 ni de S6.
- **Contratos de eventos (`Ascenso.Contracts`), que exigen acuerdo de todo el equipo:**
  - Propiedad opcional `TipoSuspension` en `RevisionSuspensionAlcanzadaV1`.
  - Primer productor de `BecaInactivadaV1` (el contrato ya existe) con el motivo `PAUSA_VENCIDA`, y S4 como consumidor nuevo de ese evento y de `CondicionesPermanenciaConfiguradasV1`.
  - Actualización de `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`.
- **Shared Kernel:** no se modifica. Se reutilizan `Justificacion`, `IRelojNegocio`, `RelojSistemaCaracas`, `RegistroDecision` (`PAUSA`, `REACTIVACION`, `INACTIVACION`) y `UnidadAtomicaDecisiones`.
- **`DDD_v3.3`:** no se modifica; el diseño sigue §11b, §15.2, §15.12 y §16.2. El pendiente de §15.4 (Anexo B #12) sigue abierto.
- **API pública:** rutas nuevas bajo `/api/v1/becas` en `contracts/openapi.yaml`. El Gateway YARP ya enruta ese prefijo hacia S4.
- **Persistencia:** migración de EF Core en `s4_becas` para las solicitudes de pausa y la proyección local de la duración máxima de pausa por programa.
