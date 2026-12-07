# Tasks: `configurar-compromiso-programa` (`HU-17.1`)

- [x] 1. Definir `CompromisoRequeridoV1` en `Ascenso.Contracts` y actualizar `contracts/openapi.yaml`, `contracts/EVENTOS_E_INTERFACES.md` y `CATALOGO_EVENTOS_INTEGRACION.csv`.
- [x] 2. Agregar `ExigeCompromiso`, `CondicionesCompromiso`, `ConfigurarCompromiso` y `CompromisoProgramaConfiguradoEvento` al dominio de `S2`.
- [x] 3. Implementar `ConfigurarCompromisoProgramaCommand`/Handler con autorización `ExigirGestionCompromiso`, Outbox `CompromisoRequerido.v1` y exposición en `ProgramaDetalleDto` y `PUT /api/v1/programas/{programaId}/compromiso`.
- [x] 4. Configurar mapeo en `CatalogoFondosDbContext` y generar migración EF Core `AgregarCompromisoPrograma`.
- [x] 5. Actualizar `frontend/` (`contratos/s2.ts` y `ProgramaDetalleVista.tsx`) con la sección y modal independientes del compromiso del becario.
- [x] 6. Añadir pruebas unitarias, de integración (E1–E6) y de contratos, y validar `dotnet test`, `frontend` y `openspec validate`.
