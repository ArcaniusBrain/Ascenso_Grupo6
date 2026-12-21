/**
 * Política de consecuencias de un programa (S2, `PoliticaConsecuenciasDto`; `GET` y `PUT
 * /api/v1/programas/{programaId}/politica-consecuencias`, HU-25.1). Copiado de `ComandosPrograma.cs` y de
 * `contracts/openapi.yaml` (design §1, rutas 1 y 2 de `mostrar-permanencia`).
 */
export interface PoliticaConsecuenciasDto {
  programaId: string;
  tieneCondicionesPermanencia: boolean;
  /** Literal de HU-25.1 E9 cuando el programa no tiene condiciones de permanencia. */
  mensajeSinCondiciones?: string | null;
  /** Ruta de la API (no de la interfaz) para configurar las condiciones; la interfaz usa el ancla de la página. */
  rutaConfiguracionPrograma: string;
  /** `LLAMADO_ATENCION`, `SUSPENSION` o `REVOCACION`. */
  contempladas: string[];
  descripcion?: string | null;
}

/** Cuerpo del `PUT` (`ConfigurarPoliticaConsecuenciasRequest`). */
export interface ConfigurarPoliticaConsecuenciasRequest {
  contempladas: string[];
  descripcion: string | null;
}
