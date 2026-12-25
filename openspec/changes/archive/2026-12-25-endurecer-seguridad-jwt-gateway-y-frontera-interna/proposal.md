# Propuesta: Endurecimiento de seguridad JWT en Gateway y fronteras privadas (H-8, H-11)

## Por qué

En la auditoría de seguridad transversal (**H-8**, prioridad P0) se detectó que:
1. El API Gateway YARP reenviaba cabeceras `X-Actor-*` entrantes sin verificar la firma del token Bearer, lo que permitiría a un cliente externo suplantar roles (`X-Actor-Rol: DIRECCION`) si alcanzara el borde.
2. `ValidadorScopeInternoOtp` (`S1`) y `ValidadorScopeInternoFondos` (`S2`) validaban los claims del payload JWT sin verificar su firma criptográfica ni su expiración (`exp`).
3. En `S6` (`H-11`) y `deploy/.env.example` convenía documentar explícitamente la configuración SMTP/Hangfire y añadir el rol `becario` en el realm de Keycloak.

## Qué cambia

- **Gateway (`Ascenso.Gateway`):** añade `ValidadorJwtSesionGateway` y `AutenticacionYSaneamientoMiddleware` para eliminar siempre las cabeceras `X-Actor-*` entrantes, permitir `/health` y `/api/v1/auth/**` sin JWT, reenviar el Bearer de universidades en `/api/v1/universidades/{id}/reportes-academicos/**` hacia `S5` sin `X-Actor-*`, y exigir JWT HS256 verificado en el resto de rutas reconstruyendo `X-Actor-*` exclusivamente desde claims firmados (fallando cerrado en producción sin clave).
- **S1 (`ServiciosSeguridadS1`, `ValidadorScopeInternoOtp`):** añade `cedula`, `universidad_id` y `programas_asignados` al JWT firmado de sesión y exige firma criptográfica (`HS256` o `RS256`) + vigencia `exp`/`nbf` en `/internal/v1/otp/validar-y-consumir`.
- **S2 (`ValidadorScopeInternoFondos`):** exige firma criptográfica (`HS256` o `RS256`) + vigencia `exp`/`nbf` en `/internal/v1/fondos/**`.
- **Deploy y S6:** añade el rol `becario` a `deploy/keycloak/realm-ascenso.json`, expone las secciones `Notificaciones` y `Hangfire` en `S6/appsettings.json` y documenta las variables en `deploy/.env.example`.
