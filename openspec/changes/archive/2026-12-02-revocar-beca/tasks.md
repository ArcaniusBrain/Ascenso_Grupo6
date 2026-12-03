# Tasks

## 1. Domain

- [x] 1.1 Agregar a `Beca` los métodos `ValidarRevocacion(motivo, incumplimientoGrave)` y `Revocar(motivo, incumplimientoGrave, ahoraUtc)`. El orden de validación es: estado final, *Otorgada*/*Renovada* (R33), motivo, y *Activa* sin incumplimiento grave. `Revocar` cierra la suspensión o pausa vigente, pasa a *Revocada* mediante `TransicionesBeca`, incrementa `Version` y registra el evento de dominio `BecaRevocada`. Los mensajes literales y los propuestos van a `MensajesBeca`. Verificación: pruebas en `tests/Unit/RevocacionBecaTests.cs` que nombran HU-22.1 E1, E2, E4, E5, E7, E8, E9, E10 y E11, y comprueban que *Renovada* no se revoca y que la suspensión cerrada conserva su motivo.
- [x] 1.2 Implementar `Beca.TotalDesembolsado` (`0` hasta RF-20) y `Beca.MontoNoDesembolsado()` (suma de los tramos aprobados menos lo desembolsado, nunca negativo; `0 USD` sin tramos). Verificación: pruebas unitarias que nombran HU-22.2 E1 (FA-1: beca sin desembolsos libera todo lo aprobado), varios tramos y beca sin tramos.
- [x] 1.3 Agregar `AccionBeca.Revocar` a `AccionesDisponibles()` y `Beca.ExigirDesembolsosPermitidos()`, que reúne la pausa (RF-21) y el bloqueo de *Revocada*. Verificación: pruebas que nombran HU-22.1 E5, E8 y E9 (acción no disponible), HU-22.2 E3 (una beca revocada rechaza desembolsos) y HU-22.1 E6 (la `Version` cambia, de modo que una confirmación de pago leída antes choca por concurrencia).

## 2. Application

- [x] 2.1 Definir el puerto `IValidadorOtp` (`ValidarYConsumirAsync(usuarioId, TipoOperacionSensible, recursoId, challengeId, codigo, operationId)`) y las excepciones `OTP_INVALIDO`, `OTP_BLOQUEADO` y `OTP_NO_DISPONIBLE` en `Application/GestionBeca/`. Verificación: `dotnet build` de `Application` y prueba de arquitectura que confirma que `Application` sigue sin referenciar `Infrastructure` ni `Http`.
- [x] 2.2 Implementar `ValidarRevocacionBecaQuery` (pasos 1 a 3 del diseño, sin OTP) y `RevocarBecaHandler` (autoriza, valida, consume el OTP, revoca y confirma el `RegistroDecision` `REVOCACION` con `BecaRevocada.v1`), con idempotencia por `operationId` y el mensaje de R42 si la confirmación falla después de consumir el código. Verificación: pruebas unitarias con dobles que nombran HU-22.1 E1 (decisión con autor y motivo), E3 (código inválido: la beca no cambia), E4 y E7 (no se llama a `IValidadorOtp`), FA-6, FA-7 (bloqueo), HU-22.2 E1 (el evento lleva `MontoNoDesembolsado` y `Moneda`), la repetición con el mismo `operationId` y S1 no disponible (fail closed).

## 3. Infrastructure

- [x] 3.1 Implementar `ValidadorOtpS1Http` en `Infrastructure/Integracion/` (POST `/internal/v1/otp/validar-y-consumir`, timeout de 3 s, sin reintentos, fail closed y traducción de `200`/`409`/`422`/`429`/`5xx`) y `ProveedorTokenServicio` (`client_credentials` contra Keycloak con caché, o el token estático de desarrollo `ServiciosInternos:S1TokenServicio`). El token y el código no se escriben en los logs. Verificación: pruebas con un `HttpMessageHandler` falso que cubren cada respuesta de S1, el timeout, la falta de configuración y el encabezado `Authorization: Bearer`.
- [x] 3.2 Registrar en `AddS4Infrastructure` el `HttpClient` del validador y del proveedor de token, y documentar las claves vacías `ServiciosInternos:S1IdentidadBaseUrl`, `ServiciosInternos:S1TokenServicio` y `ServiciosInternos:Keycloak:{TokenEndpoint,ClientId,ClientSecret}` en `appsettings.json`, sin secretos. Verificación: S4 arranca con la configuración vacía (prueba de integración `/health`), y `dotnet build Ascenso.sln --configuration Release` termina sin advertencias.
- [x] 3.3 Implementar la consulta de idempotencia (decisión `REVOCACION` de la beca con `CorrelationId = operationId`) en el repositorio de S4. Verificación: prueba de integración con SQLite que revoca dos veces con el mismo `operationId` y obtiene un solo `RegistroDecision` y un solo `BecaRevocada.v1`.

## 4. Api

- [x] 4.1 Agregar a `GestionBecaController` `POST /api/v1/becas/{becaId}/revocacion/validar` (`204`) y `POST /api/v1/becas/{becaId}/revocar` (`RevocacionRequest` con `justificacion`, `incumplimientoGrave`, `operationId` y `otp`), y mapear en `Program.cs` `BECA_NO_REVOCABLE` → `409`, `OTP_INVALIDO` → `422`, `OTP_BLOQUEADO` → `429` y `OTP_NO_DISPONIBLE` → `503`. Verificación: S4 arranca y las rutas responden en la prueba de integración.
- [x] 4.2 Actualizar `contracts/openapi.yaml`: agregar `incumplimientoGrave` a `RevocacionRequest`, la ruta `/revocacion/validar` con `RevocacionValidacionRequest`, la respuesta `429` en `/revocar` y `Revocar` en el enum `AccionBeca`. Verificación: el YAML carga con un parser y coincide con las rutas y códigos de `GestionBecaController`.
- [x] 4.3 Crear `tests/Integration/RevocacionBecaApiTests.cs` (`WebApplicationFactory`, SQLite, reloj fijo y doble de `IValidadorOtp`) con una prueba por escenario de `specs/becas/spec.md`:
  - HU-22.1: E1, E2, E3, E4 (sin llamada a OTP), E5, E7, E8, E9, E10, E11, FA-6 y FA-7 (`429`).
  - HU-22.2: E1 (`BecaRevocada.v1` en el Outbox con el monto), E3 (la regla rechaza desembolsos) y E4 (dos becas del mismo programa revocadas producen dos eventos, sin pérdida ni duplicado).

  Verificación: `dotnet test services/Ascenso.S4.Becas/tests/Integration` en verde.

## 5. Integración del equipo y cierre

- [x] 5.1 Agregar a `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md` la sección RF-22:
  - **Jesús:** el consumidor de `BecaRevocada.v1` → `LiberarBecaRevocadaCommand` con `cicloId = null`, y la confirmación de que la suma de los tramos coincide con lo otorgado (R32).
  - **Leonel:** usar `ExigirDesembolsosPermitidos()`, implementar `TotalDesembolsado` y pasar a *Cancelado* los desembolsos pendientes al revocar (`§15.4`).

  Verificación: revisión del documento en el PR.
- [x] 5.2 Ejecutar la verificación completa: `dotnet build Ascenso.sln --configuration Release`, `dotnet test Ascenso.sln --configuration Release --no-build` y `openspec validate --all --strict`. Verificación: build y pruebas en verde, y validación sin errores.

## Workflow follow-up

- Abrir el PR de `feat/revocar-beca` contra `feat/suspender-beca` (rama apilada). Cuando se fusione RF-21, rebasar sobre `main` con `git rebase --onto origin/main feat/suspender-beca feat/revocar-beca` y cambiar la base del PR.
- Archivar con `openspec archive revocar-beca` dentro del mismo PR, antes de fusionarlo.
