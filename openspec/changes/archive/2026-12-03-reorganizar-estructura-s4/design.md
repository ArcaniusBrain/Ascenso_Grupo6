# Diseño: reorganizar la estructura interna de S4

## Context

Ver `proposal.md` (sección Why). Estado actual relevante:

- S4 tiene los cuatro proyectos de ADR-04 (`Domain`, `Application`, `Infrastructure`, `Api`) y las referencias entre capas ya son correctas: las pruebas de `tests/Architecture/ArquitecturaS4Tests.cs` validan que `Domain` no referencia capas exteriores, que `Application` no referencia `Infrastructure`/`Api` ni mensajería, y que `Infrastructure` no referencia `Api`. Lo que difiere es solo la organización **interna** de carpetas y namespaces.
- Molde de referencia (S2, igual en S1, S3 y S6):
  - `Domain/{Agregados,Eventos,Repositorios,Servicios}`
  - `Application/{CasosDeUso/<Tema>,Puertos}`
  - `Infrastructure/{Persistencia,Integracion,Seguridad}`
- Los agregados que intervienen son `Beca` (con las entidades internas `Suspension` y `TramoBeca`), `Oferta` y `BeneficiosPersona` (DDD_v3.3 §11a y §11b). Los eventos de dominio son `BecaActivada`, `BecaSuspendida`, `BecaReanudada`, `BecaRevocada`, `RevisionSuspensionAlcanzada`, `OfertaEmitida`, `OfertaAceptada`, `OfertaRechazada` y `OfertaExpirada`. El servicio de dominio es `ServicioAceptacionOferta` (excepción D-3). Ninguno cambia de comportamiento.
- Hay piezas que dependen del nombre completo de los tipos:
  - el snapshot de EF Core (`BecaDbContextModelSnapshot.cs`, 16 referencias a `Ascenso.S4.Becas.Domain.*`);
  - los trabajos recurrentes de Hangfire (`VigilarRevisionesSuspensionJob`, `ExpirarOfertasVencidasJob`), que se registran con `AddOrUpdate` y un identificador fijo.

## Goals / Non-Goals

**Goals:**
- Ubicar cada archivo de S4 en la carpeta equivalente del molde de S2, con su namespace igual a su carpeta.
- Mantener el mismo comportamiento: todas las pruebas existentes de S4 deben pasar sin cambiar sus aserciones; solo cambian `using`.
- Fijar la convención con una prueba de arquitectura, para que no se pierda en los próximos RF.

**Non-Goals:**
- Migrar los controladores a Minimal APIs.
- Renombrar las carpetas de pruebas.
- Renombrar archivos o clases.
- Partir o fusionar archivos, salvo los de puertos (D3).
- Cambiar el esquema de base de datos, rutas, contratos o eventos de integración (no hay eventos nuevos ni modificados).
- Tocar `Ascenso.SharedKernel` o `Ascenso.Contracts`.

## Decisions

### D1. Mapa de carpetas del dominio

| Origen | Destino | Namespace |
|---|---|---|
| `Becas/Beca.cs`, `Suspension.cs`, `TramoBeca.cs`, `BecaFactory.cs`, `EnumsBeca.cs`, `AccionesBeca.cs`, `MensajesBeca.cs`, `TransicionesBeca.cs` | `Agregados/` | `Domain.Agregados` |
| `Ofertas/Oferta.cs`, `OfertaFactory.cs`, `EstadoOferta.cs`, `MensajesOferta.cs`, `BeneficiosPersona.cs`, `CondicionesPermanencia.cs` | `Agregados/` | `Domain.Agregados` |
| `Becas/EventosDominioBeca.cs`, `Ofertas/EventosDominioOferta.cs` | `Eventos/` | `Domain.Eventos` |
| `Becas/PoliticaAccesoHistorialBecas.cs`, `Becas/PoliticaEstadoBeca.cs`, `Ofertas/ServicioAceptacionOferta.cs` | `Servicios/` | `Domain.Servicios` |
| (nuevo, extraído de Application) | `Repositorios/` | `Domain.Repositorios` |

- `TransicionesBeca` queda en `Agregados/` porque es la tabla de la máquina de estados del propio agregado `Beca`. No es un servicio de dominio.
- `CondicionesPermanencia` queda en `Agregados/`, igual que su homónimo en S2. No se crea una carpeta `ValueObjects/` porque S2 no la usa.
- *Alternativa descartada:* conservar una subcarpeta por agregado (`Agregados/Becas/`, `Agregados/Ofertas/`). Ningún otro servicio lo hace, y con tres agregados no aporta.

### D2. Interfaces de repositorio en `Domain/Repositorios`

Se mueven estas interfaces, una por archivo como en S2 y S3:

- `IBecaRepository`
- `IOfertaRepository`
- `IBeneficiosPersonaRepository`
- `IBecaPorOfertaRepository`

Sus firmas solo usan tipos del dominio y primitivos, así que `Domain` sigue sin depender de nada nuevo.

Quedan en `Application/Puertos/`:

- **Las unidades de trabajo** (`IUnidadTrabajoBecas`, `IUnidadTrabajoOfertas`). Reciben `EventoIntegracionSaliente`, que es un tipo de aplicación del Outbox (ADR-13). Llevarlas a `Domain` obligaría a llevar ese tipo también.
- **Los puertos de consulta y de integración**, que son puertos de aplicación y no repositorios de agregado:
  - `IReferenciaPersonasBeca`
  - `IReferenciaProgramaOferta`
  - `IConsultaCostoMatricula`
  - `IConsultaEstadoPostulacion`
  - `IConsultaPostulacionSeleccionada`
  - `IConsultaHistorialBecas`
  - `IClienteReservasS2`
  - `IAlmacenamientoArchivos`
  - `IValidadorOtp`

*Alternativa descartada:* mover también las unidades de trabajo a `Domain`. Esa variante rompe ADR-13 en el dominio y la prueba `Domain_NoReferenciaContratosNiMensajeria`.

### D3. Mapa de carpetas de aplicación

| Origen | Destino |
|---|---|
| `GestionBeca/{ConsultasGestionBeca,ContratosGestionBeca,ReanudarBeca,RevocarBeca,SuspenderBeca,VigilarRevisionesSuspensionJob}.cs` | `CasosDeUso/GestionBeca/` |
| `Ofertas/{AceptarOferta,ConsultarOferta,ConsultarVinculoReserva,ContratosOfertas,EmitirOferta,ExpirarOfertasVencidas,RechazarOferta}.cs` | `CasosDeUso/Ofertas/` |
| `HistorialBecas/{ConsultarHistorialBecasHandler,ContratosHistorialBecas}.cs` | `CasosDeUso/HistorialBecas/` |
| `GestionBeca/Puertos.cs` (sin los repositorios) | `Puertos/PuertosGestionBeca.cs` + `Puertos/ActorActual.cs` |
| `GestionBeca/ValidadorOtp.cs` | `Puertos/ValidadorOtp.cs` |
| `GestionBeca/PoliticaAutorizacionGestionBeca.cs` | `Puertos/PoliticaAutorizacionGestionBeca.cs` |
| `Ofertas/PuertosOfertas.cs` (sin los repositorios) | `Puertos/PuertosOfertas.cs` |
| `IConsultaHistorialBecas` (dentro de `ContratosHistorialBecas.cs`) | `Puertos/PuertosHistorialBecas.cs` |

- `ActorActual` va en su propio archivo (`Puertos/ActorActual.cs`), como en S3, porque lo usan los tres temas.
- Las políticas de autorización van a `Puertos/`, siguiendo a S2 (`PoliticaAutorizacion*.cs`).
- Los DTO que firman los puertos (`ReferenciaProgramaOfertaDto`, `PostulacionSeleccionadaDto`, `ResultadoReservaS2`, `SolicitudCartaOferta`) se quedan con su puerto en `Puertos/`. Los DTO de respuesta de los casos de uso se quedan en sus `Contratos*.cs`.
- Las clases `internal` auxiliares (`GestionBecaComun`, `OfertasComun`) se quedan con sus casos de uso.

### D4. Infraestructura

- Se crea `Seguridad/` y se mueve ahí `ValidadorScopeInternoS4.cs`, con sus tipos `EstadoAutorizacionInternaS4` y `ResultadoAutorizacionInternaS4`.
- `ProveedorTokenServicio.cs` se queda en `Integracion/`: obtiene el token de los clientes salientes S4 → S1 y S4 → S2 y solo lo usan esos adaptadores.
- `Persistencia/` y `TareasProgramadas/` no cambian de lugar. S2 no tiene trabajos Hangfire con los que comparar.

### D5. Snapshot de EF Core y migraciones

- Los archivos de migración ya generados (`*.cs` y `*.Designer.cs`) **no se editan**: son historia y EF Core no los recompila contra el modelo vigente.
- Después de mover los tipos se ejecuta `dotnet ef migrations has-pending-model-changes`:
  - Si informa cambios, se genera la migración `ReorganizarNamespacesS4`, que debe tener `Up`/`Down` **vacíos** y solo actualizar el snapshot.
  - Si `Up` trae operaciones de esquema (`RenameTable`, `DropColumn`…), se descarta y se corrige el mapeo. La causa sería que algún nombre de tabla o columna dependía del nombre del tipo.

### D6. Hangfire

`RegistroTareasRecurrentesS4` llama a `AddOrUpdate` con identificadores fijos (`IdRevisionSuspensiones`, `IdExpiracionOfertas`). Al arrancar, sobrescribe la definición guardada con el nuevo nombre de tipo. No hace falta ningún paso manual.

### D7. Prueba de arquitectura que fija la convención

Se agrega en `ArquitecturaS4Tests` una prueba que verifica tres cosas:
- toda interfaz `I*Repository` del ensamblado `Domain` está en `Ascenso.S4.Becas.Domain.Repositorios`;
- ningún `I*Repository` vive en `Application`;
- toda interfaz pública de `Application` está en `Ascenso.S4.Becas.Application.Puertos`.

Se escribe con reflexión, igual que las pruebas existentes, sin agregar paquetes.

### D8. Carpetas de pruebas sin cambios

S1, S2, S3 y S6 usan `tests/Ascenso.S<n>.<Nombre>.{UnitTests,...}/`. En cambio, `CLAUDE.md` y la arquitectura v1.3 §12 fijan `tests/{Unit,Integration,Architecture}`, que es justo lo que tiene S4. Prevalece la convención documentada, así que S4 no se toca. Si el equipo decide adoptar la forma de los demás servicios, se hace en otro cambio que también actualice `CLAUDE.md` y `openspec/config.yaml`.

### Normas que se mantienen

Ninguna decisión cambia reglas del dominio, transacciones (un agregado; excepción D-3), propiedad de schemas, llamadas síncronas de la lista cerrada (ADR-02), `RegistroDecision` (ADR-12) ni la versión de las raíces (ADR-16, ADR-25). Tampoco hay cambios en contratos de API ni de eventos.

## Risks / Trade-offs

- **[Conflictos de merge con ramas abiertas sobre S4]** → Avisar a Leonel antes de empezar. Hacer merge de este cambio en un PR corto, solo con movimientos. Las ramas posteriores parten de `main` ya reorganizado.
- **[Git pierde el historial de los archivos movidos]** → Mover con `git mv` y no editar el contenido en el mismo commit (más allá del namespace y los `using`), para que Git detecte el renombrado.
- **[El snapshot de EF genera operaciones de esquema por error]** → D5: comprobar `has-pending-model-changes` y revisar que la migración tenga `Up`/`Down` vacíos antes de commitear.
- **[Trabajos Hangfire ya encolados con el tipo viejo fallan al deserializar]** → Solo afecta a entornos locales con trabajos pendientes en el momento del despliegue. Los recurrentes se re-registran solos (D6). En desarrollo basta con reiniciar S4.
- **[Se pierde de vista un `using` en pruebas]** → La compilación de la solución completa y las tres suites de pruebas de S4 son el criterio de terminado.

## Migration Plan

1. Avisar a Leonel y confirmar que no tiene trabajo sin integrar sobre S4.
2. Aplicar los movimientos por capa, empezando por Domain (son los que más `using` arrastran), compilando después de cada capa.
3. Regenerar el snapshot según D5.
4. Ejecutar `dotnet build Ascenso.sln` y `dotnet test` de las tres suites de S4.
5. Ejecutar `openspec validate --all --strict`.
6. **Reversión:** como el cambio no toca datos ni contratos, revertir el commit o el PR basta para volver atrás.
