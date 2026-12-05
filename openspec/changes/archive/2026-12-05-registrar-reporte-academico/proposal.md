# Proposal

## Why

La Fundación necesita recibir cada periodo el rendimiento académico de sus becarios para poder evaluar la permanencia (`RF-24`, *Debe tener*). Este cambio cubre la entrega del propio becario con alerta de entrega tardía (`HU-24.1`) y el registro manual del enlace de la universidad aliada (`HU-24.2`). Las fechas límite se evalúan en UTC-4 con el día de cierre incluido hasta las 23:59 (`R20`). El estado de matrícula conserva el texto original y su clasificación interna (`R37`/`A7`, `C10`, `ADR-29`). El registro manual es el canal normal de las universidades sin API (`R35`/`A5`, `C5`).

`RF-24` es la raíz de la cadena del bloque de Seguimiento Académico y Renovación. La evaluación de permanencia (`RF-25`, `HU-25.1`) arranca "tras recibir el reporte académico". La renovación (`RF-26`, `HU-26.2`) depende de ese cumplimiento. La reactivación tras una pausa (`RF-27`, `HU-27.2`) exige verificar el estatus académico. La línea de tiempo (`RF-28`, `HU-28.1`) muestra los reportes. Hoy `services/Ascenso.S5.SeguimientoAcademico/` solo contiene un `README.md`, así que también hay que inicializar **S5** (`ADR-01`, `ADR-02`, `ADR-04`, `ADR-05`).

La recepción por API de la universidad (`HU-24.3`: lote asíncrono y traducción del código de estudiante, `R40`) queda para el cambio siguiente, `recibir-reportes-academicos-por-api`. Así este incremento cabe en un solo pull request.

## What Changes

- **Inicializar S5 (`Ascenso.S5.SeguimientoAcademico`)**: crear e incorporar a `Ascenso.sln` los proyectos `Domain`, `Application`, `Infrastructure`, `Api` y `tests/{Unit,Integration,Architecture}`. Incluye el schema `s5_seguimiento` (ya declarado en `deploy/postgres/init-schemas.sql`), el puerto `5105` (ya apuntado por el gateway), la migración inicial con `registro_decisiones` append-only (`RF-35`, `ADR-12`), Outbox e Inbox (`ADR-13`), soporte `--migrar` y el alta en `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
- **Plazo de entrega por programa y periodo (`HU-24.1` Escenario 7)**: agregado `PlazoReporte`. El coordinador del programa registra la fecha límite de un periodo académico registrado. Hay un único plazo por programa y periodo, y la fecha límite se puede consultar por separado (la usará `RF-30`).
- **Reporte académico (`HU-24.1`, `HU-24.2`)**: agregado `ReporteAcademico`, append-only y sin edición ni eliminación. Guarda promedio, materias aprobadas y reprobadas, estado de matrícula clasificado, origen (`BECARIO` o `ENLACE_UNIVERSIDAD`), autor y fecha de entrega. Al registrarse calcula si llegó tarde comparando con el `PlazoReporte` en UTC-4. Cada reporte deja un `RegistroDecision` `REPORTE_ACADEMICO` y publica `ReporteAcademicoRegistradoV1` (ya existe en `Ascenso.Contracts`).
- **Alerta de entrega tardía al coordinador**: consulta de alertas para el coordinador de los programas que tiene asignados. Cada alerta muestra el texto literal de `HU-24.1` E3. El aviso por correo queda del lado de S6 (`RF-29`), que consume `ReporteAcademicoRegistradoV1` con `Tardio = true`.
- **Referencias locales de S5 (ACL, no son agregados)**: becas (programa, universidad, propietario y estado), personas (nombre para la alerta), periodos académicos registrados y vía de datos académicos de cada universidad. Las becas se alimentan con un consumidor Inbox de `BecaActivadaV1`. Periodos, universidades y personas usan tablas sembradas mientras S2 y S3 no publiquen los eventos que las alimentan; su integración queda documentada como pendiente.
- **Cambio acotado en S4**: `Beca` guarda `UniversidadId` (solo el ID), copiado de la `Oferta` al crearse. `BecaActivadaV1` lo publica como campo opcional, compatible con v1. Una migración agrega la columna y completa las becas existentes desde su oferta, que está en el mismo schema.
- **API pública y contratos**: endpoints de S5 bajo `/api/v1/seguimiento/...` y `/api/v1/reportes-academicos/...` (prefijos que YARP ya enruta a `cluster-s5`), documentados en `contracts/openapi.yaml`. Se actualizan `EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`: `BecaActivada.v1` gana el consumidor S5 y el campo `UniversidadId`.

## Capabilities

### New Capabilities

- `seguimiento-academico`: plazos de entrega de reportes por programa y periodo, entrega del reporte académico por el becario y por el enlace de universidad, marca de entrega tardía en UTC-4 con alerta al coordinador, y reportes append-only con origen y autor (`RF-24`, `HU-24.1`, `HU-24.2`). Más adelante esta capacidad también tendrá la recepción por API (`HU-24.3`) y la evaluación de permanencia (`RF-25`). Ya figura en el catálogo de `openspec/config.yaml`.

### Modified Capabilities

<!-- Ninguna: guardar UniversidadId en Beca y publicarlo en BecaActivadaV1 no cambia ningún requisito de `becas`. -->

## Impact

- **S5 (`services/Ascenso.S5.SeguimientoAcademico/`)**: servicio nuevo con agregados `ReporteAcademico` y `PlazoReporte`, schema `s5_seguimiento`, Outbox/Inbox, consumidor de `BecaActivadaV1` y API pública.
- **S4 (`services/Ascenso.S4.Becas/`)**: `Beca.UniversidadId` (un ID más en la raíz), `BecaFactory.DesdeOferta`, publicación del campo en `AceptarOferta` y `ReanudarBeca`, y migración EF Core `AgregarUniversidadBeca`. El agregado `Beca` es compartido con Leonel (avisar y anotar en `INTEGRACION_EQUIPO.md`).
- **`Ascenso.Contracts`**: **se modifica** `BecaActivadaV1` con un parámetro opcional final `Guid? UniversidadId = null`. Es aditivo y no rompe a los consumidores actuales (S3 y S6), pero **exige acuerdo del equipo** según las reglas del proyecto.
- **`Ascenso.SharedKernel`**: **no se modifica**. Ya existen `RaizDeAgregado<TId>` con `Version`, `IRelojNegocio`, `CodigoPeriodo`, `FechaLimite`, `Promedio`, `RegistroDecision` y `TipoDecision.REPORTE_ACADEMICO`.
- **S2, S3 y S6**: sin cambios de código. Quedan como pendientes de integración: los eventos de periodos registrados y de vía de datos académicos del convenio (S2, Jesús), la vinculación `PostulanteId` → usuario y el nombre de la persona (S3, Daniel), y el consumo de `ReporteAcademicoRegistradoV1` para el correo de alerta (S6, Daniel).
- **Gateway**: sin cambios de rutas, porque `/api/v1/seguimiento/**` y `/api/v1/reportes-academicos/**` ya van a `cluster-s5`. Se agrega la prueba de enrutamiento de esos prefijos si falta.
- **Deploy y solución**: `Ascenso.sln`, `deploy/migrar-bd.ps1` y `deploy/migrar-bd.sh`.
- **Contratos HTTP**: `contracts/openapi.yaml` (endpoints nuevos de S5). No hay rutas internas nuevas: S5 no hace llamadas síncronas (lista cerrada del `ADR-02`).
