# Proposal

## Why

`RF-25` pide que las consecuencias de un incumplimiento de permanencia (llamado de atención, suspensión o revocación) se apliquen "según la política del programa" (`HU-25.1`, `HU-25.2`). Hoy el `Programa` de S2 no guarda ninguna política: el value object `PoliticaConsecuencias` del DDD (§8, `Contempladas: Set<Consecuencia>` y `Descripcion`) no existe en el código. Sin él, S4 no puede cumplir `HU-25.2` FA-3 / Escenario 8: ofrecer solo las consecuencias que contempla la política **vigente**.

Este cambio es la **parte 2 de 3 de `RF-25`**, en la misma rama `feat/evaluar-cumplimiento-permanencia` y el mismo PR #25, en borrador hasta completar el RF:

1. `evaluar-cumplimiento-permanencia` (S5): archivado.
2. **Este cambio**, `definir-politica-consecuencias` (S2): `HU-25.1`, Escenarios 1, 2, 7 y 9.
3. `aplicar-consecuencia-incumplimiento` (S4): `HU-25.2`.

La configuración que vive en `Programa` para `HU-25.1` se acuerda entre el dueño del RF (Sebas) y Jesús, dueño de S2 (DDD §2.2, nota de reparto).

## What Changes

- **Value object `PoliticaConsecuencias` en `Programa`** (DDD §8): las consecuencias contempladas (`LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`, la enumeración `Consecuencia` que ya usa `contracts/openapi.yaml`) y la descripción de la política. Se reemplaza completa en cada guardado e incrementa la `Version` de la raíz.
- **Reglas en el dominio:**
  - Al menos una consecuencia marcada, con el literal "Marca al menos una consecuencia de la política del programa." (`HU-25.1` FA-1, E2).
  - El programa debe tener condiciones de permanencia, con el literal "Este programa no tiene condiciones de permanencia definidas." (`HU-25.1` FA-2, E9).
- **Consulta y registro de la política** por el coordinador del programa, o por Dirección (alcance global, C17). Un coordinador de otro programa no la ve ni la modifica (`HU-25.1` FA-4, E7). La política no se incluye en el detalle general del programa, que puede leer cualquier usuario autenticado.
- **Evento de integración nuevo `PoliticaConsecuenciasConfigurada.v1`** (S2 → S4): foto completa de la política, escrita en el Outbox en la misma transacción. S4 lo consumirá en `aplicar-consecuencia-incumplimiento` para ofrecer solo las consecuencias vigentes (`HU-25.2` E8).
- **Trazabilidad:** igual que las condiciones (`HU-11.2`) y el compromiso (`HU-17.1`), la política es configuración del programa, no una decisión sobre una persona. Por eso no deja `RegistroDecision`: el cambio queda en la `Version` de la raíz y en el evento del Outbox. Las decisiones que usan la política (la consecuencia aplicada) sí lo dejan, en `HU-25.2`.
- **API pública** de S2: `GET` y `PUT /api/v1/programas/{programaId}/politica-consecuencias` (YARP ya enruta `/api/v1/programas/**` a S2), documentados en `contracts/openapi.yaml`.

## Capabilities

### New Capabilities

<!-- Ninguna. -->

### Modified Capabilities

- `programas`: se agregan los requisitos de la política de consecuencias del programa (`HU-25.1` E1, E2, E7 y E9): registro de las consecuencias contempladas y su descripción, al menos una consecuencia, programa con condiciones de permanencia y alcance por programa.

## Impact

- **S2 (`services/Ascenso.S2.CatalogoFondos/`, de Jesús):** cambio de dominio en `Programa` (value object nuevo), handlers de comando y consulta, endpoints, migración EF Core `AgregarPoliticaConsecuencias` y pruebas. **Exige acuerdo con Jesús**: se anota en la tabla de acuerdos de `INTEGRACION_EQUIPO.md` de S2.
- **`Ascenso.Contracts`:** **se agrega** `PoliticaConsecuenciasConfiguradaV1`. Es aditivo, pero **exige acuerdo del equipo**.
- **`Ascenso.SharedKernel`:** no se modifica.
- **DDD (`docs/dominio/DDD_v3.3.md`):** `PoliticaConsecuencias` ya existe. Solo se anota en el Context Map que Fondos publica la política hacia Becas (entrada en el registro de cambios de la v3.3).
- **S4, S5 y S6:** sin cambios de código. S4 consume el evento en el cambio 3.
- **Contratos y catálogos:** `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md` y `docs/arquitectura/v1.3/04_MATRICES/CATALOGO_EVENTOS_INTEGRACION.csv`.
- **Frontend:** fuera de alcance, igual que en el cambio 1.
