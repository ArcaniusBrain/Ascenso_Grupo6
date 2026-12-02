# Proposal

## Why

El coordinador de programa necesita pausar los desembolsos de un becario sin cancelar su beca, dejar registrado por qué y qué debe resolver el becario, reanudarla cuando el caso se resuelva y recibir un aviso cuando llegue la fecha de revisión para que ningún caso quede olvidado (**RF-21**, **HU-21.1**, **HU-21.2**, **HU-21.3**). Hoy el agregado `Beca` de S4 solo tiene el esqueleto compartido que dejó RF-18 y no admite ninguna transición de ciclo de vida.

El cambio se apoya en las decisiones del cliente sobre la suspensión: el correo al becario **incluye el motivo**; los desembolsos que vencen durante la suspensión **no se pierden y se pagan al reanudar** (**R12**, DDD-09); las fechas se evalúan en **UTC-4** con el día completo hasta las 23:59 (**R20**); y el aviso de fecha de revisión llega al coordinador sin cambiar el estado de la beca (**R18c**). También se apoya en la máquina de estados de `DDD_v3.3 §15.2` (*Activa* → *Suspendida* → *Activa*; *Revocada* y *Concluida* son finales) y en **ADR-02**, **ADR-08** (máquina de estados explícita), **ADR-12** (`RegistroDecision` en la misma transacción), **ADR-13** (Outbox), **ADR-16**/**ADR-25** (versión explícita) y la lámina de decisiones obligatorias (Hangfire para tareas programadas).

## What Changes

- Incorporar al agregado `Beca` la entidad `Suspension` (tipo, motivo, acción requerida, fecha de revisión o marca de indefinida, inicio, fin y marca de aviso de revisión enviado) y los métodos de dominio `Suspender` y `Reanudar`, con las transiciones *Activa* → *Suspendida* y *Suspendida* → *Activa* (esta última solo cuando la suspensión no es de tipo pausa).
- Exponer en `Beca` la regla de dominio que indica si se permite registrar un desembolso. Mientras la beca esté *Suspendida*, esa regla lo impide con el mensaje literal de la HU. Leonel la consume al implementar los desembolsos (RF-19/RF-20), donde se aplican los estados *Aplazado* y *Programado* del desembolso (`DDD_v3.3 §15.4`).
- Exponer las acciones disponibles de una beca para el coordinador (Suspender y Reanudar, con la indicación de remitir a la reactivación tras pausa o de que una beca concluida no se reactiva).
- Registrar cada suspensión y reanudación como `RegistroDecision` inmutable (`SUSPENSION` y `REANUDACION`) en la misma transacción que la beca, con su mensaje de Outbox.
- Publicar `BecaSuspendida.v1` con dos propiedades **opcionales** nuevas (`Motivo` y `AccionRequerida`) para que S6 arme el correo al becario. El cambio es compatible y no sube la versión del esquema.
- Publicar `BecaActivada.v1` al reanudar, para que las proyecciones informativas de S3 y S6 vuelvan a ver la beca como *Activa*.
- Agregar un proceso programado con Hangfire en S4 que detecta las suspensiones cuya fecha de revisión llegó (UTC-4), comprueba que la beca siga *Suspendida* y publica un único aviso por suspensión con el evento nuevo `RevisionSuspensionAlcanzada.v1` (S4 → S6).
- Agregar las rutas públicas `POST /api/v1/becas/{becaId}/suspender`, `POST /api/v1/becas/{becaId}/reanudar` y `GET /api/v1/becas/{becaId}/acciones`, restringidas al coordinador del programa de la beca, y `GET /api/v1/becas/{becaId}/suspension`, para que el becario dueño de la beca (o su coordinador) vea el motivo, lo que debe resolver y la fecha de revisión.
- Registrar en S4 el despachador de Outbox hacia RabbitMQ (`AddOutboxRabbitMqDispatcher`). S4 ya tiene las tablas de Outbox, pero todavía no publica nada.

## Capabilities

### New Capabilities
<!-- Ninguna: la suspensión pertenece a la capacidad existente `becas` del catálogo (RF-21). -->

### Modified Capabilities
- `becas`: se agregan los requisitos de suspensión con motivo, acción requerida y fecha de revisión o marca de indefinida (HU-21.1); la pausa de los desembolsos mientras la beca está suspendida (HU-21.1); la reanudación justificada y sus restricciones (HU-21.2); y el aviso al coordinador al llegar la fecha de revisión (HU-21.3). Los requisitos del historial (HU-18.1) no cambian.

## Impact

- **Servicios afectados:**
  - **S4** (`services/Ascenso.S4.Becas`): dominio, aplicación, infraestructura (EF Core, migración y Hangfire) y API.
  - **S6** es consumidor: el envío real del correo al becario y del aviso al coordinador lo resuelve **RF-29 (HU-29.1, Daniel)** con los eventos que publica este cambio. Este cambio no modifica código de S6.
- **Contratos de eventos (`Ascenso.Contracts`), que exigen acuerdo de todo el equipo:**
  - Propiedades opcionales `Motivo` y `AccionRequerida` en `BecaSuspendidaV1`.
  - Evento nuevo `RevisionSuspensionAlcanzadaV1`.
  - Actualización de `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`.
- **Shared Kernel:** no se modifica. Se reutilizan `Justificacion`, `FechaLimite`, `IRelojNegocio`, `RegistroDecision` (tipos `SUSPENSION` y `REANUDACION`, que ya existen) y `UnidadAtomicaDecisiones`.
- **Agregado compartido con Leonel:** el cambio agrega métodos y la entidad `Suspension` sobre `Beca.cs`, sin duplicar `EstadoBeca` ni `BecaDbContext` (acuerdo de `INTEGRACION_EQUIPO.md`). Los desembolsos (RF-19/RF-20) quedan fuera del alcance y se coordinan a través de la regla de dominio expuesta.
- **API pública:** cuatro rutas nuevas bajo `/api/v1/becas` en `contracts/openapi.yaml`. El Gateway YARP y el BFF ya enrutan ese prefijo hacia S4, así que no requieren cambios.
- **Dependencias:** paquetes de Hangfire (`Hangfire.Core`, `Hangfire.AspNetCore` y `Hangfire.PostgreSql`) en `Directory.Packages.props`. Es la primera vez que el repositorio configura Hangfire.
- **Persistencia:** migración de EF Core en el schema `s4_becas` para la tabla de suspensiones.
