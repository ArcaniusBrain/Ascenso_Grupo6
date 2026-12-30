# Tareas

- [x] 1.1 S1: crear puerto `IEscritorOutboxIdentidad`, `EscritorOutboxIdentidadEfCore` y emitir `UsuarioRegistrado.v1` en `CrearUsuarioInternoHandler`.
- [x] 1.2 S1: implementar `ProcesadorEventosIdentidad` y `ConsumidorEventosIdentidadRabbitMqWorker` (`s1.identidad-eventos`) para promover `POSTULANTE → BECARIO` ante `OfertaAceptada.v1`.
- [x] 2.1 S2: exponer `GET /api/v1/periodos/actual` para cualquier persona autenticada manteniendo `GET /api/v1/periodos` restringido al personal interno.
- [x] 2.2 S2: implementar `ProcesadorEventosPresupuesto` y `ConsumidorEventosCatalogoRabbitMqWorker` (`s2.presupuesto-eventos`) para los 9 eventos de ciclo de vida presupuestario.
- [x] 3.1 Frontend: fallback a `/api/v1/periodos/actual` ante `403` en `periodo.ts`, `cache: "no-store"` en `client.ts` y mejoras de estado de carga en `CalendarioVista.tsx`.
- [x] 4.1 Agregar pruebas de integración en S1/S2 y pruebas unitarias en frontend; validar `dotnet test`, `npm test` y `openspec validate --all --strict`.
