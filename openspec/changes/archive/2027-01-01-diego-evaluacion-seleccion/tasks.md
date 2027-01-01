# Implementación

Tras revisión y aprobación de la propuesta, obtener la línea base con dotnet restore Ascenso.sln, dotnet build Ascenso.sln --no-restore y dotnet test Ascenso.sln --no-build. Ejecutar cada incremento en orden. Antes de cerrar cada capa, ejecutar las pruebas del servicio, incluidas las de arquitectura. Nombrar al menos una prueba por escenario con HU y E, y una unitaria por regla de dominio.

En cada incremento acordar primero cualquier dependencia externa del diseño. Al definir rutas o eventos actualizar en el mismo PR OpenAPI, EVENTOS_E_INTERFACES.md, Ascenso.Contracts y CSV afectados según corresponda. Verificar compatibilidad con consumidores v1. Seguir Figma en cada vista y comprobar el paso por BFF y YARP.

## 1. HU-06.1 · Comité inicial

### Domain

- [x] 1.1 Modelar Comite y MiembroComite. Probar vacío, duplicados, una jefatura y miembros internos y externos.

### Application

- [x] 1.2 Acordar con el responsable de S1 el directorio, los roles COMITE y EVALUADOR y el permiso evaluaciones.puntuar. Validación técnica cubierta por DirectorioComiteTests e IdentidadApiIntegracionTests e integrado en main (#59).
- [x] 1.3 Crear comandos y consultas MediatR. Probar programa ajeno, consulta vacía y autor y fecha.

### Infrastructure

- [x] 1.4 Mapear en PostulacionEvaluacionDbContext, registrar repositorio y generar migración. Verificar unicidad ante segunda escritura y RegistroDecision en SQLite.

### Api

- [x] 1.5 Registrar ComitesEndpoints en Program.cs y probar las nueve respuestas con cliente HTTP.

### Frontend

- [x] 1.6 Entregar formulario y consulta por BFF. Verificar mensajes, jefatura única y navegación por rol.

## 2. HU-39.1 y HU-06.2 · Conflictos y asignaciones

### Domain

- [x] 2.1 Probar unicidad permanente de ConflictoInteres y alcance sobre postulaciones posteriores.
- [x] 2.2 Extender Postulacion con Daniel. Probar mínimo, excepción, estado, retiro, reemplazo y versión.

### Application

- [x] 2.3 Probar handlers de declaración y asignación contra comité, programa y conflictos simultáneos.
- [x] 2.4 Revisar políticas, detalle, listados y descargas. Probar denegación inmediata tras conflicto.

### Infrastructure

- [x] 2.5 Migrar asignaciones conservando filas. Verificar claves, sustituciones, auditoría y Outbox con datos previos.

### Api

- [x] 2.6 Probar declaración, asignación y reemplazo por HTTP y repetir PostulacionesApiTests y DocumentosYElegibilidadApiTests.

### Frontend

- [x] 2.7 Probar en la vista del coordinador el reemplazo y en la del evaluador la pérdida de acceso (renderizado con Vitest y autorización HTTP en S3).

## 3. HU-07.1 y HU-07.2 · Rúbrica

### Api

- [x] 3.4 Probar abrir-evaluacion y verificar en pantalla el cierre independiente de convocatoria (HTTP con fuente de prueba y renderizado Vitest).

## 4. HU-08.1 y HU-08.2 · Evaluación

### Domain

- [x] 4.1 Probar Puntuacion y Evaluacion con límites exactos, comentarios, criterios faltantes y envío.

### Application

- [x] 4.2 Probar consultas propias y ajenas antes, durante y después del día de cierre UTC-4.

### Infrastructure

- [x] 4.3 Migrar evaluaciones y probar dos borradores simultáneos con autores distintos sin pérdida de datos.

### Api

- [x] 4.4 Probar guardar, enviar y consultar por acceso directo. Verificar que el token determina al evaluador.

### Frontend

- [x] 4.5 Probar listado vacío, formulario y ocultamiento de puntuaciones ajenas en Next.js.

## 5. HU-09.1 y HU-09.2 · Consolidación y ranking

### Domain

- [x] 5.1 Probar estrategia configurada, envíos pendientes, sustitución, excepción y discrepancias con totales conocidos.
- [x] 5.2 Probar límites por cupo, monto fijo y ofertas pendientes sin mutar estados.

### Application

- [x] 5.3 Probar consolidación automática duplicada y ranking sin autorización o sin método.

### Infrastructure

- [x] 5.4 Migrar consolidación y comprobar registro único ante reintentos. Contrastar disponibilidad del cliente S2 con su contrato (HTTP interceptado, sin servicio desplegado).

### Api

- [x] 5.5 Probar consulta protegida y vista ordenada con marcas, límite financiero y ciclo sin resultados.

## 6. HU-10.1 y HU-10.2 · Selección y espera

### Domain

- [x] 6.1 Probar justificación, límites, puesto fijo, exclusiones y vencimientos por universidad sin transiciones.

### Application

- [x] 6.2 Probar coordinador, jefatura, conflicto y revalidación de fondos al confirmar.

### Infrastructure

- [x] 6.3 Migrar Seleccion y ListaEspera. Verificar persistencia del puesto y auditoría inmutable en reintentos.

### Api

- [x] 6.5 Probar confirmación, consulta interna y bloqueo al postulante. Verificar empate y espera vacía en pantalla.

## 7. HU-31.1 · Avisos del comité

### Domain

- [x] 7.1 Probar destinatarios vigentes, sustitución, bajas y vencimiento UTC-4.

### Application

- [x] 7.2 Extender despacho y recordatorios. Probar exclusión por ciclo y fallo sin revertir asignación.

### Infrastructure

- [x] 7.3 Extender consumidor y migrar referencias en S6. Probar eventos desordenados, reintentos y RegistroEnvio único.

## 8. HU-40.1 · Indicadores

### Domain

- [x] 8.1 Probar compromisos, liberaciones y beca inactiva, distinguir datos ausentes y cero.

### Application

- [x] 8.2a Probar consulta agregada e invalidación sin datos individuales.

### Infrastructure

- [x] 8.3 Proyectar en MongoDB y probar repetición, simultaneidad y recuperación de saldos.

### Api

- [x] 8.4 Probar GET indicadores y hub con Dirección, rol denegado y ciclo vacío. Probar con cliente simulado la recarga de la instantánea al reconectar.

## 9. Verificación final

- [x] 9.2 Ejecutar build y pruebas de solución y frontend. Confirmar regresiones verdes de S3, RF-29, RF-30 y RF-34 con PostgreSQL y MongoDB locales aislados y en GitHub Actions CI (#59).
- [x] 9.3 Validar con `openspec validate --all --strict --no-interactive`, sincronizar las 5 capacidades en `openspec/specs/` y archivar con `openspec validate --archived --no-interactive`.

## Pendientes de integración E2E diferidos (seguimiento en PRs de acople entre servicios)

Las siguientes verificaciones transversales dependen de contratos o despliegue conjunto con otros servicios (`S2`, `S4`, RabbitMQ, Docker Compose) y se rastrean fuera de este cambio archivado:

- `1.4a` / `1.6a`: Verificación conjunta en navegador y PostgreSQL de integración con sesión 2FA, S1, S2, S3 y Gateway.
- `3.1` / `3.2` / `3.3`: Configuración y provisión de rúbricas desde `S2` (`HU-07.1`) con apertura concurrente y entrega de `PeriodoEvaluacionAbierto.v1`.
- `6.4`: Consumo de `PostulacionSeleccionada.v1` y sugerencias de lista de espera en `S4`.
- `7.4`: Verificación conjunta API + pantalla de avisos al comité tras un fallo real de canal.
- `8.1a` / `8.2` / `8.3a` / `8.4a` / `8.5`: Definición funcional de los 3 indicadores pendientes de `RF-40`, cobertura de eventos `S2`–`S5` sobre RabbitMQ real y reconexión en navegador a través de BFF y YARP.
- `9.1`: Auditoría final cruzada de las 122 referencias HU/E tras completar las integraciones anteriores.
