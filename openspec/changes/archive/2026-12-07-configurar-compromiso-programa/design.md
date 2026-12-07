# Design: Configurar compromiso del becario por programa (`HU-17.1`)

## Decisiones clave

1. **Dato separado de las condiciones de permanencia (`HU-17.1` regla 4):**
   - `Programa.ExigeCompromiso` y `Programa.CondicionesCompromiso` viven como propiedades independientes de `Programa.Condiciones` (`CondicionesPermanencia`), tanto en el agregado como en `s2_catalogo_fondos.programas` (`exige_compromiso` y `condiciones_compromiso`), en `ProgramaDetalleDto` y en la UI de detalle del programa.
2. **Reglas e invariantes en el agregado `Programa` (`ADR-04`, `ADR-25`):**
   - Al crear un programa, `ExigeCompromiso = false` y `CondicionesCompromiso = null`.
   - Si `exigeCompromiso == true`, `condicionesCompromiso` (tras `Trim()`) es obligatorio; si está vacío lanza `ExcepcionDeDominio("Escribe las condiciones del compromiso.", "CONDICIONES_COMPROMISO_OBLIGATORIAS")` (`422`).
   - Límite máximo de `4000` caracteres (`CONDICIONES_COMPROMISO_EXCEDIDAS`, `422`), alineado 1:1 con `Compromiso.LongitudMaximaCondiciones` de `S4`.
   - Si `exigeCompromiso == false`, `CondicionesCompromiso` se limpia a `null`.
   - Siempre incrementa `Version` (`ADR-25`) y registra `CompromisoProgramaConfiguradoEvento`.
3. **Autorización (`RF-37`, `HU-17.1` FA-3 y FA-4):**
   - `PoliticaAutorizacionProgramas.ExigirGestionCompromiso` permite únicamente `COORDINADOR` asignado al programa (o `DIRECCION`), negando con `403` a `FINANZAS`, `EVALUADOR`, `BECARIO`, `POSTULANTE` y `ENLACE_UNIVERSIDAD`.
   - Si un `COORDINADOR` tiene alcance de programas y no incluye el `programaId` solicitado, responde `403` con el literal exacto `"No tienes permiso para gestionar este programa."`.
   - `ResolverActor` en `S2` lee `programas` tanto del claim JWT como del header `X-Actor-Programas`.
4. **Integración eventual hacia `S4` (`ADR-13`):**
   - En la misma transacción de guardado, `ConfigurarCompromisoProgramaHandler` escribe `CompromisoRequerido.v1` (`CompromisoRequeridoV1(ProgramaId, ExigeCompromiso, CondicionesCompromiso, ActualizadoEnUtc)`) en `outbox_messages` para alimentar `s4_becas.referencia_programas`.
5. **Persistencia (`ADR-05`):**
   - Migración aditiva `AgregarCompromisoPrograma` en `s2_catalogo_fondos.programas` con `exige_compromiso boolean NOT NULL DEFAULT false` y `condiciones_compromiso varchar(4000) NULL`.
