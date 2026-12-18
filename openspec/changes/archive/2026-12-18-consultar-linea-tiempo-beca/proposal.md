# Proposal

## Why

**RF-28** (*Debe tener*, **HU-28.1**) pide que el coordinador vea la línea de tiempo completa de una beca de sus programas y que el becario vea la de la suya. Hoy esa historia está repartida entre servicios: el otorgamiento, los desembolsos y las suspensiones quedan en el registro de decisiones de **S4**, y los reportes académicos (**HU-24.1/24.2**) y la evaluación de cumplimiento (**HU-25.1**, rama de RF-25) quedan en el de **S5**. Nadie puede ver la historia sin reconstruirla a mano.

La arquitectura ya decidió cómo se arma:
- **Anexo A de HU-28.1:** la línea de tiempo lee el registro *append-only* único de decisiones (**RF-35**, **HU-35.1**), filtrado por beca y ordenado por fecha. No hace *join* en lectura con las tablas de cada área. Pagina. Aplica el alcance en la consulta.
- **DDD v3.3:** §18 define el modelo de lectura `linea_tiempo_beca` (fuente `RegistroDecision`, puerto `IConsultaLineaTiempo`), y **D-10/D-14** dicen que los modelos de lectura viven fuera del dominio y los escriben solo los proyectores de S6.
- **Matriz de RF (v1.3):** dueño S4, colaboración «S6 proyección para línea temporal, S4 eventos autoritativos».
- **Contratos:** en `contracts/EVENTOS_E_INTERFACES.md`, S6 es el consumidor de `DecisionRegistrada.v1` para proyectar `linea_tiempo_beca`.

Ya existen todos los productores. Ahora falta el consumidor y la consulta. Conviene hacerlo antes de RF-26 y RF-27 (renovación, pausa, paso a *Inactiva*), para que esas decisiones aparezcan en la línea de tiempo sin trabajo extra.

## What Changes

- **S6, proyección:** un proyector idempotente nuevo de `DecisionRegistrada.v1`:
  - consume las decisiones cuyo sujeto es una beca, y la aceptación de la oferta, que S4 registra sobre la postulación con el `becaId` en sus datos y que la línea de tiempo muestra como otorgamiento;
  - alimenta `linea_tiempo_beca`: una cabecera por beca, con su programa y su titular, y sus eventos;
  - usa una cola propia y un Inbox idempotente en MongoDB.
- **S6, consulta:** tres rutas públicas de solo lectura, publicadas por YARP:
  - listar las becas que el usuario puede consultar;
  - ver la línea de tiempo paginada de una beca, en orden cronológico;
  - ver el detalle completo de un evento.

  El becario solo ve sus becas y el coordinador solo las de los programas que tiene asignados. Ninguna ruta permite editar ni eliminar eventos.
- **Reglas en el dominio de S6:**
  - el catálogo de tipos de la línea de tiempo (otorgamiento, desembolso, reporte académico, renovación, suspensión, paso a *Inactiva*, etc.);
  - la política de acceso por rol y alcance;
  - el orden cronológico estable;
  - qué campos del detalle ve cada audiencia. Para el becario es provisional, hasta que se responda el Anexo B HU-28.1 #1.
- **Contratos y documentación:**
  - las nuevas rutas, en `contracts/openapi.yaml`;
  - la ruta del gateway, en `gateway/Ascenso.Gateway/appsettings.json`;
  - en `EVENTOS_E_INTERFACES.md` y en `CATALOGO_EVENTOS_INTEGRACION.csv`, el campo `becaId` que S4 ya envía en los datos de `OFERTA_ACEPTADA` (es aditivo y el esquema no cambia);
  - el puerto de lectura, en `CATALOGO_PUERTOS_ADAPTADORES.csv`.
- **Acuerdos de equipo:** tablas «Acuerdos pendientes con el equipo» en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` (archivo nuevo) y en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.

No hay cambios **BREAKING**. No cambia ningún esquema de evento ni ninguna ruta existente, y no se toca `Ascenso.SharedKernel`.

## Capabilities

### New Capabilities
<!-- Ninguna. RF-28 ya figura en la capacidad `becas` del catálogo. -->

### Modified Capabilities
- `becas`: se agregan los requisitos de **HU-28.1**:
  - la línea de tiempo completa de una beca en orden cronológico, con fecha, tipo y detalle;
  - el paso a *Inactiva*, con su fecha y su motivo;
  - eventos de solo lectura;
  - acceso del becario a su propia beca, con elección previa si tiene varias;
  - acceso del coordinador solo a sus programas.

## Impact

- **Servicios afectados:**
  - **S6** (`services/Ascenso.S6.ComunicacionesReporteria`), donde se implementa todo:
    - Domain: modelo de lectura y políticas;
    - Application: consultas MediatR y puerto de lectura;
    - Infrastructure: proyector, *worker* RabbitMQ y adaptador MongoDB (colecciones `linea_tiempo_beca`, sus cabeceras y `lt_inbox`), sin migración EF Core;
    - Api: tres rutas GET.

    Es la base de Daniel y Diego (DDD v3.3 §2.2), así que hace falta su acuerdo.
  - **S4:** sin cambios de código. Es el dueño de RF-28 en la matriz y su registro de decisiones es la fuente autoritativa. Solo se documenta el campo `becaId` de `OFERTA_ACEPTADA` en su `INTEGRACION_EQUIPO.md`, con aviso a Leonel, que comparte S4.
  - **S5:** sin cambios. Sus decisiones `REPORTE_ACADEMICO` y, cuando se fusione RF-25, `CUMPLIMIENTO_EVALUADO` ya tienen la beca como sujeto.
  - **S1, S2 y S3:** sin cambios.
- **Gateway YARP** (compartido): una ruta nueva `/api/v1/lineas-tiempo/{**catch-all}` hacia S6.
- **`Ascenso.Contracts`:** el código no cambia. Solo se documenta el campo `becaId` en `DatosResumenJson` de `OFERTA_ACEPTADA`. Por ser un contrato compartido, necesita el acuerdo del equipo.
- **`Ascenso.SharedKernel` y `Ascenso.Messaging.Outbox`:** no se modifican. Se reutilizan `TipoDecision`, `RabbitMqOptions` e `IRelojNegocio`.
- **Persistencia de la proyección:** MongoDB, decidido por el usuario el 17-dic-2026 (ADR-07, D-14, v1.3 §7.2), detrás del puerto `IConsultaLineaTiempo`. Es el primer uso de MongoDB en S6, compartido con RF-34 (`generar-reporte-institucional`): el cambio que se aplique primero agrega `MongoDB.Driver`, `Testcontainers.MongoDb` y la conexión `LecturaMongo`, y el otro los reutiliza.
- **Frontend:** fuera de este cambio, igual que en los RF anteriores de S4. Las pantallas de HU-28.1 se planifican aparte.
