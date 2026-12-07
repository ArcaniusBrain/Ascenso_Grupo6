# Proposal: Configurar compromiso del becario por programa (`HU-17.1`)

## Por qué

En `RF-17`, la firma electrónica del compromiso del becario (`HU-17.2`, ya implementada en `S4` en PR #20) depende de que cada programa de becas en `S2` permita configurar si exige compromiso y cuál es el texto de sus condiciones (`HU-17.1`), manteniéndolo separado de las condiciones de permanencia académica (`HU-11.2`) y publicando el evento `CompromisoRequerido.v1` hacia `S4`.

## Qué cambia

- **Dominio (`S2`):** `Programa` incorpora `ExigeCompromiso` (`bool`, por defecto `false`), `CondicionesCompromiso` (`string?`, máximo 4000 caracteres) y `ConfigurarCompromiso(exigeCompromiso, condiciones, ahoraUtc)` con validación literal de `HU-17.1` FA-2 ("Escribe las condiciones del compromiso."), incremento de `Version` (`ADR-25`) y evento de dominio `CompromisoProgramaConfiguradoEvento`.
- **Aplicación y API (`S2`):** nuevo endpoint `PUT /api/v1/programas/{programaId}/compromiso`, autorización por rol (`COORDINADOR` del programa o `DIRECCION`, rechazando `FINANZAS`/otros roles y coordinadores ajenos con el literal "No tienes permiso para gestionar este programa."), proyección en `ProgramaDetalleDto` y publicación atómica de `CompromisoRequerido.v1` vía Outbox.
- **Persistencia (`S2`):** migración EF Core `AgregarCompromisoPrograma` sobre `s2_catalogo_fondos.programas`.
- **Contratos y Frontend:** `CompromisoRequeridoV1` en `Ascenso.Contracts`, `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md`, `CATALOGO_EVENTOS_INTEGRACION.csv` y sección/modal independiente de compromiso en la vista de detalle de programa en `frontend/`.

## Alcance

- **Incluye:** `HU-17.1` completa en `S2`, contrato de evento `CompromisoRequerido.v1`, migración EF Core, OpenAPI, pruebas unitarias/integración/contratos y UI en detalle de programa.
- **No incluye:** el consumidor RabbitMQ en `S4` ni cambios retroactivos sobre becas que ya firmaron compromiso (FA-5 sin definir en el PRD; `S4` ya guarda copia inmutable del texto firmado en `Beca.Compromiso`).
