# Implementación

Tras revisión y aprobación de la propuesta, obtener la línea base con dotnet restore Ascenso.sln, dotnet build Ascenso.sln --no-restore y dotnet test Ascenso.sln --no-build. Ejecutar cada incremento en orden. Antes de cerrar cada capa, ejecutar las pruebas del servicio, incluidas las de arquitectura. Nombrar al menos una prueba por escenario con HU y E, y una unitaria por regla de dominio.

En cada incremento acordar primero cualquier dependencia externa del diseño. Al definir rutas o eventos actualizar en el mismo PR OpenAPI, EVENTOS_E_INTERFACES.md, Ascenso.Contracts y CSV afectados según corresponda. Verificar compatibilidad con consumidores v1. Seguir Figma en cada vista y comprobar el paso por BFF y YARP.

## 1. HU-06.1 · Comité inicial

### Domain

- [x] 1.1 Modelar Comite y MiembroComite. Probar vacío, duplicados, una jefatura y miembros internos y externos.

### Application

- [ ] 1.2 Acordar con el responsable de S1 el directorio, los roles COMITE y EVALUADOR y el permiso evaluaciones.puntuar. La validación técnica está cubierta por DirectorioComiteTests e IdentidadApiIntegracionTests.
- [x] 1.3 Crear comandos y consultas MediatR. Probar programa ajeno, consulta vacía y autor y fecha.

### Infrastructure

- [x] 1.4 Mapear en PostulacionEvaluacionDbContext, registrar repositorio y generar migración. Verificar unicidad ante segunda escritura y RegistroDecision en SQLite.
- [ ] 1.4a Aplicar la migración en PostgreSQL de integración y verificar dos altas simultáneas con conexiones independientes.

### Api

- [x] 1.5 Registrar ComitesEndpoints en Program.cs y probar las nueve respuestas con cliente HTTP.

### Frontend

- [x] 1.6 Entregar formulario y consulta por BFF. Verificar mensajes, jefatura única y navegación por rol.
- [ ] 1.6a Verificar el flujo completo en navegador con sesión 2FA, S1, S2, S3, gateway y PostgreSQL de integración.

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

### Domain

- [ ] 3.1 Probar con Jesús los ocho escenarios de configuración en la frontera S2 y la inmutabilidad de RubricaAplicada en S3.

### Application

- [ ] 3.2 Probar apertura por Dirección, copia de versión vigente y bloqueo aun sin notas.

### Infrastructure

- [ ] 3.3 Migrar CicloPostulacion y probar con S2 apertura concurrente, bloqueo y entrega de PeriodoEvaluacionAbierto.v1 y cierre.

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
- [ ] 6.4 Comprobar con S4 una selección por postulación y una sugerencia ante expiración y liberación duplicadas.

### Api

- [x] 6.5 Probar confirmación, consulta interna y bloqueo al postulante. Verificar empate y espera vacía en pantalla.

## 7. HU-31.1 · Avisos del comité

### Domain

- [x] 7.1 Probar destinatarios vigentes, sustitución, bajas y vencimiento UTC-4.

### Application

- [x] 7.2 Extender despacho y recordatorios. Probar exclusión por ciclo y fallo sin revertir asignación.

### Infrastructure

- [x] 7.3 Extender consumidor y migrar referencias en S6. Probar eventos desordenados, reintentos y RegistroEnvio único.

### Api

- [ ] 7.4 Verificar por API y pantalla que la asignación y el cierre siguen disponibles tras fallo de canal.

## 8. HU-40.1 · Indicadores

### Domain

- [x] 8.1 Probar compromisos, liberaciones y beca inactiva, distinguir datos ausentes y cero.
- [ ] 8.1a Obtener definiciones aprobadas antes de calcular y probar activos, aprobación y riesgo.

### Application

- [ ] 8.2 Verificar con responsables S2–S5 la cobertura de eventos por indicador.
- [x] 8.2a Probar consulta agregada e invalidación sin datos individuales.

### Infrastructure

- [x] 8.3 Proyectar en MongoDB y probar repetición, simultaneidad y recuperación de saldos.
- [ ] 8.3a Verificar con RabbitMQ que la actualización no bloquea escrituras transaccionales.

### Api

- [x] 8.4 Probar GET indicadores y hub con Dirección, rol denegado y ciclo vacío. Probar con cliente simulado la recarga de la instantánea al reconectar.
- [ ] 8.4a Probar reconexión de navegador a través de BFF y YARP con servicios desplegados.

### Frontend

- [ ] 8.5 Probar actualización del panel sin recarga tras pago y cambio de estado. Verificar privacidad.

## 9. Verificación final

- [ ] 9.1 Contrastar las 122 referencias HU y E con pruebas ejecutadas y resolver pendientes antes de declarar cobertura completa.
- [x] 9.2 Ejecutar build y pruebas de solución y frontend. Confirmar regresiones verdes de S3, RF-29, RF-30 y RF-34 con PostgreSQL y MongoDB locales aislados. La ejecución predeterminada de Testcontainers sigue requiriendo Docker.
- [ ] 9.3 Validar con openspec validate --all --strict --no-interactive. Solo con tareas y pruebas completas archivar en el mismo PR y pasar openspec validate --archived --no-interactive.
