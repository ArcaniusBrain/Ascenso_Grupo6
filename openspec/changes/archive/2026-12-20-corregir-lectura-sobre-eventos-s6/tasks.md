# Tasks

## 1. Infrastructure: pruebas que reproducen el fallo

- [x] 1.1 Agregar en `ProyectorEventosImpactoTests` dos pruebas que entreguen `PagoConfirmado.v1`, por un lado, y `PeriodoMarcadoActual.v1` con `AporteRegistrado.v1`, por otro, dentro del sobre `IntegrationEventEnvelope` y comprueben periodo, programa, monto y moneda proyectados. Verificación: falla con el código actual y se anota el error.
  - Error con el código anterior: `PagoConfirmado.v1` → `SQLite Error 19: 'NOT NULL constraint failed: proyeccion_desembolsos_impacto.moneda'`; `PeriodoMarcadoActual.v1` → `System.NullReferenceException`.
- [x] 1.2 Agregar en `ProyectorEstadoFinancieroTests` una prueba que entregue los eventos de S4 (ofertas, becas, renovaciones y pagos) dentro del sobre, junto con un `AporteRegistrado.v1` solo, como lo publica S2, y compruebe las cifras del programa (presupuesto, comprometido, desembolsado, disponible y moneda) y que los hechos quedan con sus identificadores reales. Verificación: falla con el código actual y se anota el error.
  - Error con el código anterior: `Assert.Equal() Failure: HashSets differ` en las ofertas del programa (`Actual: []`, porque se proyectaron con `Guid.Empty`).
- [x] 1.3 Agregar en `ConsolidadoInstitucionalMongoTests` una prueba que entregue `PeriodoMarcadoActual.v1`, `BecaActivada.v1`, `PagoConfirmado.v1` y `AporteRegistrado.v1` dentro del sobre y compruebe los documentos `ci_*` (beca, programa, periodo, monto y moneda) y las cifras del consolidado. Verificación: falla con el código actual y se anota el error.
  - Error con el código anterior: `System.InvalidOperationException : Sequence contains no elements` (no existe el documento de la beca con su `becaId` real).

## 2. Infrastructure: lector compartido del sobre

- [x] 2.1 Crear `Infrastructure/Mensajeria/LectorEventoIntegracion.cs` (clase interna) con `Deserializar<T>(string json, JsonSerializerOptions opciones)`, que acepte el sobre (`payload`) o el evento solo. Verificación: compila y lo cubren las pruebas de 1.1 a 1.3 (sobre) y las existentes (evento solo).
- [x] 2.2 Usar el lector en `ProyectorEventosImpacto`, `ProyectorEstadoFinanciero` y `ProyectorConsolidadoInstitucional`. Verificación: las pruebas de 1.1 a 1.3 pasan y las existentes de esos proyectores siguen en verde.
- [x] 2.3 Usar el lector en `ProyectorLineaTiempoBeca` y `ProyectorAuditoriaDecisiones` sin cambiar su comportamiento. Verificación: `ProyectorLineaTiempoBecaTests` y `ProyectorAuditoriaDecisionesTests` siguen en verde.

## 3. Documentación

- [x] 3.1 Anotar en `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md` la corrección y el acuerdo pendiente con Daniel y Diego (base de S6), Jesús (`RF-33`), Leonel (`RF-23`) y Sebas (`RF-34`), con el aviso de reproyección de los datos con `Guid.Empty`. Verificación: revisión del diff.

## 4. Verificación

- [x] 4.1 Ejecutar `dotnet test` de los proyectos de pruebas unitarias, de integración y de arquitectura de S6. Verificación: todas en verde.
- [x] 4.2 Ejecutar `openspec validate --all --strict`. Verificación: sin errores.
