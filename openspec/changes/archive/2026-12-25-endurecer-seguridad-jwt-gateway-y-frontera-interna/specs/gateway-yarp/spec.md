# Spec Delta

## ADDED Requirements

### Requirement: Verificación criptográfica JWT y saneamiento estricto de cabeceras X-Actor-* en el borde (H-8, ADR-09, ADR-11)

`AutenticacionYSaneamientoMiddleware` MUST eliminar toda cabecera `X-Actor-*` entrante y verificar criptográficamente el JWT HS256 en rutas protegidas (reconstruyendo `X-Actor-*` solo desde claims verificados y fallando cerrado sin clave en producción). Solo `/health` y `/api/v1/auth/**` pasan sin token; las rutas M2M universitarias hacia `S5` reenvían su Bearer sin `X-Actor-*`.

#### Scenario: Cabeceras X-Actor-* falsificadas son descartadas y reconstruidas desde el JWT verificado
- **GIVEN** un cliente externo que envía un JWT HS256 válido con rol `COORDINADOR` junto con `X-Actor-Rol: DIRECCION` falsificada
- **WHEN** la solicitud pasa por el Gateway hacia un microservicio protegido
- **THEN** el Gateway elimina la cabecera falsificada y reenvía exclusivamente `X-Actor-Rol: COORDINADOR` y los claims verificados del token

#### Scenario: Solicitudes sin token o con token alterado, sin firma o expirado son rechazadas con 401
- **GIVEN** un cliente que invoca una ruta protegida sin Bearer o con un JWT `alg=none`, firmado con otra clave, alterado o expirado
- **WHEN** la solicitud llega al Gateway
- **THEN** el Gateway responde `401 Unauthorized` en `application/problem+json` sin reenviar la solicitud a ningún microservicio
