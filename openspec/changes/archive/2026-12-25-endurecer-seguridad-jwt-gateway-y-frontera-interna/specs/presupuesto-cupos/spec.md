# Spec Delta

## ADDED Requirements

### Requirement: Verificación criptográfica de firma y expiración en frontera privada de fondos (H-8, ADR-10)

`ValidadorScopeInternoFondos` MUST verificar criptográficamente la firma (`HS256` o `RS256`) y la vigencia (`exp`/`nbf`) del token Bearer en `/internal/v1/fondos/**`, rechazando con `401 Unauthorized` tokens `alg=none`, con firma inválida, expirados o cuando ninguna clave de verificación esté configurada (fail closed).

#### Scenario: Token interno sin firma, alterado o expirado es rechazado en /internal/v1/fondos/**
- **GIVEN** una solicitud a `/internal/v1/fondos/**` con un scope válido
- **WHEN** el token usa `alg=none`, fue firmado con otra clave o tiene `exp` vencido
- **THEN** `S2` responde `401 Unauthorized` sin modificar reservas ni exponer disponibilidad
