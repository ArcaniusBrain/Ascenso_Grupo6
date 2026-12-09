# Proposal

## Why

El microservicio **S3 (`Ascenso.S3.PostulacionEvaluacion`)** solo implementa hoy el ciclo de convocatoria (`CicloPostulacion`, `RF-02`), sin permitir que un estudiante complete su perfil, envíe postulaciones ni retire una postulación antes de iniciar la evaluación. Este cambio habilita el flujo completo de entrada y retiro del postulante cubriendo **RF-01** y **RF-05** (`HU-01.1`, `HU-01.2` y `HU-05.1`), incorporando las decisiones del cliente **C2**, **C3**, **C17**, **R1**, **R20**, **R22**, **R23**, **R24** y **R39** (excepción del equipo v1.3 §3.2 *fail closed*), los supuestos **S6** y los lineamientos arquitectónicos **ADR-02**, **ADR-12**, **ADR-16**, **ADR-25**, **ADR-26** y **ADR-30**.

## What Changes

- **Dominio (`S3`)**:
  - Incorporar el agregado `Postulante` (`PostulanteId == UsuarioId`, cédula única proveniente de S1, contacto, `UniversidadId`, `Condicion`, secciones académica y socioeconómica con completitud calculada por sección y emisión de `CopiaPerfil` inmutable).
  - Incorporar el agregado `Postulacion` con máquina de estados explícita en C# (`TransicionesPostulacion`, siguiendo el patrón de `TransicionesBeca` en `S4`, sin agregar `Stateless`), `CopiaPerfil` congelada al postular (`UniversidadId`, `Condicion`, datos académicos y socioeconómicos), documentos requeridos iniciales en estado faltante y retiro voluntario (`RECIBIDA` / `EN_VERIFICACION` → `RETIRADA`) con concurrencia optimista (`Version` explícita, `ADR-25`).
  - Incorporar la política de dominio `PoliticaDobleBeneficio` para evaluar las tres capas de `HU-01.2` (`C2`, `C3`, `C17`, `S6`) y reutilizar `PoliticaVentanaPostulacion` para la ventana del ciclo y cierre por universidad.
- **Aplicación e Integración (`S3`)**:
  - Ampliar `IConsultorCatalogoS2` y `ConsultorCatalogoS2Http` para consultar universidades aliadas, programas (`alcance`, `permiteAcumulacion`, monto por periodo) y costo de matrícula vigente por periodo en `S2`.
  - Incorporar el puerto `IConsultaBeneficiosPersona` y su adaptador HTTP `ConsultaBeneficiosPersonaHttp` hacia `S4` con resiliencia manual sobre `HttpClient` (`ADR-26`, patrón `ConsultorCatalogoS2Http`, *fail closed* ante indisponibilidad según `R39`/v1.3 §3.2).
  - Incorporar consumidor RabbitMQ con patrón Inbox en `S3` para procesar idempotentemente `UsuarioRegistradoV1` (`ADR-30`) y los eventos `Oferta*` y `Beca*` publicados por `S4` (ya existentes en `Ascenso.Contracts`), manteniendo la publicación Outbox de `DecisionRegistradaV1` mediante `UnidadAtomicaDecisiones` (`ADR-12`).
- **Persistencia (`S3`)**:
  - Ampliar `PostulacionEvaluacionDbContext` en el schema `s3_postulacion_evaluacion` con las entidades `Postulante` y `Postulacion`, `ConfigurarVersionExplicita` (`ADR-25`) y nueva migración de EF Core.
- **API y Contratos**:
  - Exponer endpoints Minimal API en `Program.cs` de `S3` para perfil del postulante (`mi-perfil`), creación/consulta de postulaciones (`postulaciones`), retiro voluntario (`postulaciones/{postulacionId}/retirar`) y consulta de retiros por ciclo (`ciclos/{cicloId}/retiros`), aplicando autorización a nivel de campo para datos socioeconómicos (`HU-01.1`) y control horizontal por titular (`HU-01.1`, `HU-05.1`).
  - Actualizar `contracts/openapi.yaml` y los catálogos CSV en `docs/arquitectura/v1.3/04_MATRICES/` de forma coherente.
- **Fronteras explícitas (fuera de alcance)**:
  - No se modifican `S1`, `S2`, `S4`, `S5`, `S6`, `Ascenso.Contracts`, `Ascenso.SharedKernel`, `contracts/openapi-interno.yaml` ni `Directory.Packages.props`. El contrato interno esperado de `S4` para `HU-01.2` se documenta en `design.md`.

## Capabilities

### New Capabilities
- `postulaciones`: Gestión del perfil por secciones del postulante, envío de postulaciones con copia inmutable del perfil y prevención de doble beneficio en tres capas, autorización de datos sensibles y retiro voluntario con trazabilidad e historial por ciclo (`RF-01`, `RF-05`).

### Modified Capabilities
<!-- Ninguna capacidad existente cambia sus requisitos en este cambio. -->

## Impact

- **Servicios afectados**: únicamente **S3** (`services/Ascenso.S3.PostulacionEvaluacion/` en sus cuatro proyectos `Domain`, `Application`, `Infrastructure`, `Api` y sus tres proyectos de pruebas `UnitTests`, `IntegrationTests`, `ArchitectureTests`).
- **Contratos y matrices**: `contracts/openapi.yaml` y catálogos CSV en `docs/arquitectura/v1.3/04_MATRICES/`.
- **Sin cambios en bloques compartidos ni otros servicios**: no se tocan `Ascenso.Contracts`, `Ascenso.SharedKernel`, `contracts/openapi-interno.yaml`, `Directory.Packages.props` ni los servicios `S1`, `S2`, `S4`, `S5` y `S6`.
