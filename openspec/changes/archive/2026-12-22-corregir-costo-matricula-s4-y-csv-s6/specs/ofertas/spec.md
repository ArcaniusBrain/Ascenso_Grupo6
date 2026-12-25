# Spec Delta

## ADDED Requirements

### Requirement: Sincronización automática del costo de matrícula vigente desde Catálogo (HU-16.1, HU-14.2)

El sistema SHALL proyectar automáticamente el costo de matrícula vigente publicado por universidad y periodo para validar el tope de no doble beneficio (`C2`) al aceptar ofertas, de forma idempotente y conservando siempre la versión más reciente aunque los avisos lleguen duplicados o desordenados.

#### Scenario: Aceptación exitosa tras recibir el costo de matrícula vigente
- **GIVEN** que no existía un costo de matrícula registrado localmente para la universidad y el periodo `2026-2`
- **WHEN** Catálogo publica el costo de matrícula vigente de esa universidad para `2026-2` y el titular acepta una oferta vigente cuyo monto no supera el tope
- **THEN** la aceptación utiliza ese costo vigente proyectado automáticamente y no falla por falta de costo de matrícula configurado

#### Scenario: Actualización del costo vigente y descarte de avisos desordenados o duplicados
- **GIVEN** que existe un costo de matrícula vigente registrado para la universidad y el periodo `2026-2` en la versión `2`
- **WHEN** se recibe un aviso duplicado, un aviso con versión `1` (anterior) o un aviso con versión `3` (posterior)
- **THEN** el sistema ignora el duplicado y la versión `1` sin retroceder el valor vigente, y actualiza el tope únicamente con la versión `3`
