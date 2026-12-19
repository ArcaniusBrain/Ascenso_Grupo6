# Tasks

## 1. Domain (S5)

- [ ] 1.1 `ReporteAcademico.Registrar` exige la universidad de origen también para `API_UNIVERSIDAD`. Verificación: pruebas unitarias del origen por integración y de la universidad ausente.
- [ ] 1.2 `ClasificadorEstadoMatricula` acepta sinónimos por universidad sobre el diccionario general. Verificación: pruebas unitarias con sinónimo propio, sinónimo de otra universidad y texto no reconocido.
- [ ] 1.3 `LoteReportes` y sus filas: recepción, huella del contenido, resultado por fila y cierre. Verificación: pruebas unitarias de mismo contenido, contenido distinto, fila ya resuelta y lote terminado.
- [ ] 1.4 `CodigoEstudiante`: normalización y asignación. Verificación: pruebas unitarias de espacios, mayúsculas y código vacío.

## 2. Contratos

- [ ] 2.1 `ConvenioUniversidadActualizadoV1` y `LoteAcademicoRecibidoV1` en `Ascenso.Contracts`. Verificación: prueba de serialización en `BuildingBlocks.Tests`.
- [ ] 2.2 Actualizar `contracts/openapi.yaml` (lote, resultado, código de estudiante y alerta), `EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`. Verificación: el lint de Redocly mantiene los 6 errores que ya hay en `main`.

## 3. Application (S5)

- [ ] 3.1 `RecibirLoteReportesCommand`: convenio, límite de filas, idempotencia y Outbox. Verificación: pruebas de convenio sin la vía API, universidad desconocida, mismo lote repetido y `loteId` reutilizado.
- [ ] 3.2 `ProcesarLoteReportesCommand`: registra por fila y por beca con la fecha de recepción, compartiendo el registro con `RegistrarReporteAcademicoHandler`. Verificación: pruebas de los Escenarios 1 y 3 a 7, dos becas, recibido a tiempo y procesado después, y reanudación tras una caída.
- [ ] 3.3 `ConsultarResultadoLoteQuery`, solo para la universidad dueña. Verificación: pruebas del resultado por fila y del lote de otra universidad (`404`).
- [ ] 3.4 `AsignarCodigoEstudianteCommand`, y el código en la lista de becarios del enlace. Verificación: pruebas de código asignado, corregido, usado por otra persona y becario de otra universidad.
- [ ] 3.5 Alerta de matrícula no reconocida para el coordinador y el enlace, y origen «(integración)» en la lista de reportes. Verificación: pruebas de alcance por programa y por universidad.

## 4. Infrastructure (S5 y S2)

- [ ] 4.1 Migración `AgregarLotesPorApi`, repositorios e índice único parcial. Verificación: se aplica sobre PostgreSQL y una prueba confirma que dos procesos simultáneos registran un solo reporte.
- [ ] 4.2 Consumidor `s5.lotes-academicos` con Inbox. Verificación: pruebas de evento duplicado y de arranque sin RabbitMQ.
- [ ] 4.3 S5 proyecta `ConvenioUniversidadActualizado.v1` y `PeriodoAbierto.v1`. Verificación: pruebas de foto vieja descartada y de periodo abierto que no es el actual.
- [ ] 4.4 S2 publica `ConvenioUniversidadActualizado.v1` al registrar y al actualizar una universidad, en la misma transacción. Verificación: pruebas de integración en S2, sin el contacto designado en el mensaje.

## 5. Api, gateway y Keycloak

- [ ] 5.1 Esquema `UniversidadApi` con `Microsoft.AspNetCore.Authentication.JwtBearer`. Verificación: pruebas con token válido, firma ajena, vencido, otra audiencia, sin el permiso, otra universidad y solo cabeceras `X-Actor-*`.
- [ ] 5.2 Rutas del lote, del código de estudiante y de la alerta. Verificación: pruebas de integración de punta a punta, una por escenario de la especificación.
- [ ] 5.3 Ruta YARP hacia S5. Verificación: pruebas del gateway: el lote va a S5 y el resto de `/api/v1/universidades/**` sigue en S2.
- [ ] 5.4 Cliente de universidad de desarrollo en `realm-ascenso.json` y variables en `.env.example`. Verificación: Keycloak local emite un token con `universidad_id`, la audiencia y el permiso.

## 6. Documentación y cierre

- [ ] 6.1 DDD-23 en `docs/dominio/DDD_v3.3.md`: el código identifica a la persona (R40, C2). Verificación: los contratos y el DDD dicen lo mismo.
- [ ] 6.2 `INTEGRACION_EQUIPO.md` de S5 y S2: conexiones y acuerdos con Jesús (S2, gateway, paquetes, contratos), y el aviso de que el resto de las rutas no verifica el token. Verificación: revisión del diff.
- [ ] 6.3 Prueba manual con Keycloak, RabbitMQ y PostgreSQL locales: enviar un lote por el gateway y consultar su resultado. Verificación: evidencia en el PR, sin secretos.
- [ ] 6.4 Verificar toda la solución. Verificación: `dotnet build Ascenso.sln --configuration Release` sin advertencias, `dotnet test Ascenso.sln` sin fallos y `openspec validate --all --strict` sin errores.

## Workflow follow-up

- Archivar el cambio en el mismo pull request, antes de fusionarlo.
