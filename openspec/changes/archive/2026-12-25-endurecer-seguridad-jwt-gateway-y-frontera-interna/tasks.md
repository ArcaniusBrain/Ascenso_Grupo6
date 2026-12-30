# Tareas

- [x] 1.1 S1: incluir `cedula`, `universidad_id` y `programas_asignados` en el JWT firmado de sesión (`ServicioSesionAutenticadaJwt`).
- [x] 1.2 Gateway: implementar `ValidadorJwtSesionGateway` y `AutenticacionYSaneamientoMiddleware` con saneamiento de `X-Actor-*`, validación HS256 fail-closed y convivencia con `/api/v1/auth/**` y `/api/v1/universidades/{id}/reportes-academicos/**`.
- [x] 2.1 S1 y S2: endurecer `ValidadorScopeInternoOtp` y `ValidadorScopeInternoFondos` con firma HS256/RS256, validación `exp`/`nbf` y fail-closed.
- [x] 3.1 Deploy y S6: añadir rol `becario` en `realm-ascenso.json`, documentar variables en `deploy/.env.example` y declarar secciones `Notificaciones`/`Hangfire` en `S6/appsettings.json`.
- [x] 4.1 Actualizar pruebas en `Ascenso.Gateway.Tests`, `S1.IntegrationTests` y `S2.IntegrationTests`; validar `dotnet test` y `openspec validate --all --strict`.
