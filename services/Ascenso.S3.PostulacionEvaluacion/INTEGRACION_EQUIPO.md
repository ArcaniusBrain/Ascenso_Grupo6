# Integración del Equipo — S3 · Postulación y Evaluación (`Ascenso.S3.PostulacionEvaluacion`)

Este documento registra cómo se conecta el trabajo de otros integrantes con S3 (dueños: Daniel y Diego, `DDD_v3.3.md` §2.2).

---

## `RF-34` · Reporte consolidado institucional (S6, Sebas)

S3 publica `PostulacionRecibida.v1` al crear la postulación, con la universidad y la carrera de la copia del perfil (`CopiaPerfil`). Con eso, S6 cuenta los postulantes por periodo, universidad y carrera (`HU-34.1`). El evento no lleva cédula ni datos socioeconómicos. Ver `services/Ascenso.S6.ComunicacionesReporteria/INTEGRACION_EQUIPO.md`.

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | Evento nuevo `PostulacionRecibidaV1` en `building-blocks/Ascenso.Contracts` (fila 1 de S6) | Todo el equipo | `Ascenso.Contracts` es compartido. | **Acordado (18-dic-2026, Jesús)** |
| 2 | Publicar `PostulacionRecibida.v1` por Outbox desde `CrearPostulacionHandler`, en la misma transacción, sin cambios de dominio ni migración (fila 3 de S6) | Daniel y Diego | El cambio vive en S3. | **Pendiente** |
| 3 | Alinear el texto de `CopiaPerfil.Carrera` con el nombre de `CarreraElegible` de los convenios de S2, o agregar su identificador a la copia (fila 3 de S6) | Daniel y Diego | S6 compara la carrera por nombre normalizado; un texto distinto al del convenio no aparece en el desglose por carrera. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** en este archivo y en el de la otra parte.

---

## Postulaciones seleccionadas para la bandeja de ofertas (`mostrar-ofertas-compromiso-historial`, RF-15, HU-15.2)

Sin cambios de código en S3. La bandeja «Ofertas» del coordinador lee la proyección `s4_becas.postulaciones_seleccionadas`, que S4 espera alimentar desde S3 (detalle en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`).

### Acuerdos pendientes con el equipo (antes de fusionar el PR)

| # | Qué se acuerda | Con quién | Por qué | Estado |
|---|---|---|---|---|
| 1 | S3 publica `PostulacionSeleccionada.v1` y el paso de la postulación a *Retirada* para la proyección de S4 (H5) | Diego y Daniel (S3), Leonel (consumidor en S4) | Sin esos eventos la bandeja queda vacía en entornos reales; hoy muestra un aviso de dependencia. | **Pendiente** |
| 2 | El ranking y la lista de espera («el siguiente a considerar», `HU-15.2` Escenarios 2, 3 y 7, `HU-16.2` Escenario 2) se muestran en S3 | Diego y Daniel (S3) | No se planificaron en este cambio; son de S3. | **Pendiente** |
| 3 | S3 entrega a S4 la cédula y el nombre del postulante para `referencia_personas` (H9) | Diego y Daniel (S3), Jesús (S1), Leonel (S4) | El historial omite becas sin persona proyectada y la bandeja muestra «—» como nombre. | **Pendiente** |

Al cerrar cada acuerdo, cambiar su estado a **Acordado (fecha, quién)** aquí y en `services/Ascenso.S4.Becas/INTEGRACION_EQUIPO.md`.
