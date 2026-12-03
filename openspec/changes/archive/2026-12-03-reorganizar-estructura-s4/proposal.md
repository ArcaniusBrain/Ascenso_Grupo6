# Propuesta: reorganizar la estructura interna de S4

## Why

S4 (Gestión de Becas) es el único servicio cuya organización interna de carpetas y namespaces no sigue el molde que ya usan S1, S2, S3 y S6: dominio agrupado por agregado en lugar de `Agregados/`, `Eventos/`, `Repositorios/` y `Servicios/`; casos de uso sin `CasosDeUso/`; puertos repartidos entre las carpetas de cada funcionalidad; y las interfaces de repositorio en `Application` en lugar de en `Domain`. ADR-04 (cuatro capas Clean + puertos/adaptadores) es el mismo para todos los servicios, y S4 es compartido por dos integrantes (reparto oficial DDD_v3.3 §2.2: Leonel y Sebas). Conviene alinearlo **ahora**, antes de que crezca con RF-26, RF-27 y RF-28, para que cualquiera del equipo encuentre las piezas en el mismo lugar en todos los servicios.

## What Changes

- **Domain:** reagrupar `Becas/` y `Ofertas/` en `Agregados/`, `Eventos/`, `Servicios/` y `Repositorios/`. Las interfaces de repositorio de agregados (`IBecaRepository`, `IOfertaRepository`, `IBeneficiosPersonaRepository`, `IBecaPorOfertaRepository`) pasan de `Application` a `Domain/Repositorios/`, igual que en S2 y S3.
- **Application:** mover los casos de uso a `CasosDeUso/{GestionBeca,Ofertas,HistorialBecas}/` y concentrar en `Puertos/` los puertos de salida, el actor actual y las políticas de autorización, que hoy están mezclados con los handlers.
- **Infrastructure:** mover `ValidadorScopeInternoS4` de `Integracion/` a `Seguridad/`, como en S1 y S2. Los adaptadores de salida ya están en `Infrastructure` y conservan sus carpetas `Persistencia/`, `Integracion/` y `TareasProgramadas/`.
- **Namespaces:** cada archivo movido toma el namespace de su nueva carpeta. Se actualizan los `using` en Api, Infrastructure y pruebas.
- **Pruebas de arquitectura:** se agrega una prueba que fija la nueva convención (los repositorios viven en `Domain.Repositorios` y los puertos en `Application.Puertos`).
- **Fuera de alcance:**
  - Los controladores de `Api/Controllers/` se mantienen; no se migran a Minimal APIs.
  - Las carpetas `tests/{Unit,Integration,Architecture}` se mantienen porque coinciden con la convención documentada (arquitectura v1.3 §12).
  - No cambian el comportamiento, las rutas HTTP, el esquema de base de datos, los contratos ni los mensajes.

No hay cambios **BREAKING** para clientes, contratos ni otros servicios.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

Ninguna. Es un refactor estructural puro: no cambia ningún requisito de `becas` ni de `ofertas`. El cambio lleva `skip_specs: true`.

## Impact

- **Servicios afectados:** solo S4 (`services/Ascenso.S4.Becas`): proyectos Domain, Application, Infrastructure y Api (solo `using`), y las tres suites de pruebas (solo `using` y una prueba de arquitectura nueva).
- **Ascenso.Contracts y Ascenso.SharedKernel:** no se tocan.
- **Base de datos:** no cambia el esquema `s4_becas`. El snapshot del modelo de EF Core se regenera porque cambian los nombres completos de los tipos; la migración resultante no debe contener operaciones de esquema.
- **Hangfire:** los trabajos recurrentes de S4 se vuelven a registrar al arrancar con el mismo identificador y el nuevo nombre de tipo.
- **Equipo:** toca archivos de Leonel (Ofertas, Historial) y de Sebas (GestionBeca). Hay que avisar a Leonel y hacer merge antes de abrir nuevas ramas sobre S4, para evitar conflictos por archivos movidos.
