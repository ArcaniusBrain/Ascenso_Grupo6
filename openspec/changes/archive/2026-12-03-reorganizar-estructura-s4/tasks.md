# Tasks

> Refactor estructural sin cambios de comportamiento (ver `design.md`). Cada movimiento se hace con `git mv` y solo se toca el `namespace` y los `using` de los archivos afectados. Las aserciones de las pruebas existentes no cambian.

## 0. Coordinación

- [x] 0.1 Avisar a Leonel del alcance (archivos de Ofertas e Historial que se mueven) y confirmar que no tiene trabajo sin integrar sobre `services/Ascenso.S4.Becas`. Verificación: confirmación de Leonel registrada en la descripción del PR.

## 1. Domain

- [x] 1.1 Mover a `Ascenso.S4.Becas.Domain/Agregados/` (namespace `Ascenso.S4.Becas.Domain.Agregados`) los archivos de agregados de `Becas/` y `Ofertas/` según el mapa D1: `Beca`, `Suspension`, `TramoBeca`, `BecaFactory`, `EnumsBeca`, `AccionesBeca`, `MensajesBeca`, `TransicionesBeca`, `Oferta`, `OfertaFactory`, `EstadoOferta`, `MensajesOferta`, `BeneficiosPersona` y `CondicionesPermanencia`. Verificación: `dotnet build services/Ascenso.S4.Becas/Ascenso.S4.Becas.Domain` sin errores.
- [x] 1.2 Mover `EventosDominioBeca.cs` y `EventosDominioOferta.cs` a `Domain/Eventos/` (namespace `Domain.Eventos`), y `PoliticaAccesoHistorialBecas.cs`, `PoliticaEstadoBeca.cs` y `ServicioAceptacionOferta.cs` a `Domain/Servicios/` (namespace `Domain.Servicios`). Eliminar las carpetas vacías `Becas/` y `Ofertas/`. Verificación: `dotnet build` del proyecto Domain sin errores y `git status` muestra los archivos como renombrados (`R`), no como borrados y creados.
- [x] 1.3 Extraer `IBecaRepository`, `IOfertaRepository`, `IBeneficiosPersonaRepository` e `IBecaPorOfertaRepository` desde `Application/GestionBeca/Puertos.cs` y `Application/Ofertas/PuertosOfertas.cs` a un archivo por interfaz en `Domain/Repositorios/` (namespace `Domain.Repositorios`), sin cambiar sus firmas ni sus comentarios XML (D2). Verificación: `dotnet build` de Domain y la prueba `Domain_NoReferenciaInfraestructuraNiCapasSuperiores` en verde.
- [x] 1.4 Actualizar los `using` de `tests/Unit` que usan tipos del dominio (`Domain.Becas`/`Domain.Ofertas` → `Domain.Agregados`/`Eventos`/`Servicios`/`Repositorios`). Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Unit --filter "FullyQualifiedName~Dominio|FullyQualifiedName~Politica|FullyQualifiedName~Suspension|FullyQualifiedName~Revocacion"` en verde, con el mismo número de pruebas que en `main`.

## 2. Application

- [x] 2.1 Mover los casos de uso a `Application/CasosDeUso/GestionBeca/`, `CasosDeUso/Ofertas/` y `CasosDeUso/HistorialBecas/` (namespace `Application.CasosDeUso.<Tema>`) según el mapa D3, incluidos `VigilarRevisionesSuspensionJob`, `ExpirarOfertasVencidasJob` y las clases internas `GestionBecaComun` y `OfertasComun`. Verificación: `dotnet build` del proyecto Application sin errores.
- [x] 2.2 Crear `Application/Puertos/` (namespace `Application.Puertos`) con:
  - `ActorActual.cs`;
  - `PuertosGestionBeca.cs`: `IReferenciaPersonasBeca`, `EventoIntegracionSaliente`, `IUnidadTrabajoBecas` y `ExcepcionConflictoConcurrencia`;
  - `PuertosOfertas.cs`: los puertos no repositorio, sus DTO de firma e `IUnidadTrabajoOfertas`;
  - `PuertosHistorialBecas.cs`: `IConsultaHistorialBecas`;
  - `ValidadorOtp.cs`: `IValidadorOtp` y `ErroresOtp`;
  - `PoliticaAutorizacionGestionBeca.cs`.

  Eliminar las carpetas vacías `GestionBeca/`, `Ofertas/` y `HistorialBecas/` de la raíz de Application. Verificación: `dotnet build` de Application sin errores y ninguna interfaz pública fuera de `Application.Puertos`.
- [x] 2.3 Agregar a `tests/Architecture/ArquitecturaS4Tests.cs` las pruebas de D7:
  - toda interfaz `I*Repository` está en `Ascenso.S4.Becas.Domain.Repositorios`;
  - ningún `I*Repository` vive en el ensamblado `Application`;
  - toda interfaz pública de `Application` está en `Ascenso.S4.Becas.Application.Puertos`.

  Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Architecture` en verde. Comprobar además que las pruebas fallan si se devuelve temporalmente una interfaz a su carpeta anterior.
- [x] 2.4 Actualizar los `using` de `tests/Unit` que usan casos de uso y puertos (`OfertasApplicationTests`, `GestionBecaHandlersTests`, `RevocacionHandlersTests`, `ConsultarHistorialBecasHandlerTests`, `AvisoRevisionSuspensionTests`, `DoblesGestionBeca`, `FabricaBecasPrueba`). Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Unit` completo en verde, con el mismo número de pruebas que en `main`.

## 3. Infrastructure

- [x] 3.1 Mover `Integracion/ValidadorScopeInternoS4.cs` a `Infrastructure/Seguridad/` (namespace `Infrastructure.Seguridad`) y actualizar los `using` de `Infrastructure` (`DependencyInjection.cs`, repositorios EF Core, adaptadores HTTP, `TareasProgramadasS4.cs`, `BecaDbContext.cs`). Verificación: `dotnet build` del proyecto Infrastructure sin errores.
- [x] 3.2 Comprobar el modelo de EF Core según D5 con `dotnet ef migrations has-pending-model-changes --project services/Ascenso.S4.Becas/Ascenso.S4.Becas.Infrastructure`. Si informa cambios:
  - generar la migración `ReorganizarNamespacesS4`;
  - confirmar que `Up` y `Down` están vacíos y que solo cambian los nombres de tipo en `BecaDbContextModelSnapshot.cs`.

  No editar las migraciones anteriores. Verificación: un segundo `has-pending-model-changes` informa que no hay cambios pendientes.
- [x] 3.3 Actualizar los `using` de `tests/Integration` y ejecutar la suite completa, incluidos `PersistenciaOfertasTests`, `PersistenciaSuspensionTests`, `PersistenciaRevocacionTests` y `TareasProgramadasS4Tests` (D6: los trabajos recurrentes se registran con los mismos identificadores). Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Integration` en verde, con el mismo número de pruebas que en `main`.

## 4. Api

- [x] 4.1 Actualizar los `using` de `Program.cs` y de los cuatro controladores de `Api/Controllers/`, sin cambiar rutas, códigos HTTP ni contratos de request/response. Verificación: `dotnet build services/Ascenso.S4.Becas/Ascenso.S4.Becas.Api` sin errores y las pruebas de API (`OfertasApiTests`, `SuspensionBecaApiTests`, `RevocacionBecaApiTests`, `HistorialBecasApiTests`) en verde.

## 5. Verificación de integración

- [x] 5.1 Ejecutar `dotnet build Ascenso.sln --configuration Release` sin errores ni advertencias nuevas, y `dotnet test` de las tres suites de S4 con el mismo total de pruebas que en `main` más las de D7. Verificación: salida de ambos comandos adjunta al PR.
- [x] 5.2 Comprobar que el árbol final de S4 coincide con el molde de S2 (D1–D4). Verificación: el listado de carpetas de `Domain`, `Application` e `Infrastructure` de S4 muestra solo `Agregados/Eventos/Repositorios/Servicios`, `CasosDeUso/Puertos` y `Persistencia/Integracion/Seguridad/TareasProgramadas` (más `Migrations`).
- [x] 5.3 Ejecutar `openspec validate --all --strict`. Verificación: el comando termina sin errores.

## Workflow follow-up

- Abrir el PR `chore/reorganizar-estructura-s4` con revisión de Leonel e integrarlo antes de abrir nuevas ramas sobre S4 (RF-28, RF-26).
- Archivar el cambio con `openspec archive reorganizar-estructura-s4` después del merge.
