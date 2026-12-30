# Spec Delta

## ADDED Requirements

### Requirement: Publicación de registro de usuario y promoción automática a becario (RF-37, ADR-30, C14)

El sistema SHALL persistir `UsuarioRegistrado.v1` en el Outbox de S1 dentro de la misma transacción al crear un usuario, y SHALL consumir idempotentemente `OfertaAceptada.v1` mediante Inbox para promover al titular de `POSTULANTE` a `BECARIO` rotando su sello de seguridad e invalidando sus sesiones previas.

#### Scenario: Alta de usuario publica UsuarioRegistrado.v1 atómicamente
- **GIVEN** que Dirección crea un usuario con rol `POSTULANTE` o un rol interno
- **WHEN** la operación se confirma en S1
- **THEN** se persiste el evento `UsuarioRegistrado.v1` en `outbox_messages` en la misma transacción con el `TipoUsuario` normalizado correspondiente

#### Scenario: Aceptación de oferta promueve al postulante a becario sin duplicar cambios
- **GIVEN** que existe un usuario con rol `POSTULANTE` en S1
- **WHEN** S1 recibe `OfertaAceptada.v1` (en sobre `IntegrationEventEnvelope` o JSON plano) y posteriormente recibe el mismo `EventId` duplicado
- **THEN** el rol del usuario cambia de `POSTULANTE` a `BECARIO`, se rota su `SelloSeguridad`, se cierran sus sesiones activas y el evento duplicado se omite por Inbox
