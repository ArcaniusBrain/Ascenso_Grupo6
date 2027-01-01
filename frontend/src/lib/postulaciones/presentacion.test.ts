import { describe, expect, it } from "vitest";
import {
  bytesABase64,
  esPerfilCompletandoRegistro,
  estadoCicloVisual,
  estadoDocumentoVisual,
  estadoPostulacionVisual,
  fechaLimiteVencidaUtc4,
  formatearFechaLimiteUtc4,
  formatearVentanaUtc4,
  identificadorCortoPostulante,
  MENSAJE_RETIRO_EN_EVALUACION,
  MENSAJE_SIN_CONVOCATORIAS,
  MENSAJE_SIN_RETIROS,
  puedeAnularNoElegible,
  puedeCargarDocumento,
  puedeEditarOPublicarCiclo,
  puedePostularEnVentana,
  puedeRechazarDocumento,
  puedeRetirarPostulacion,
  puedeVerificarElegibilidad,
  resumirCriterio,
  tonoFranjaPostulacion,
  validarAnulacionNoElegible,
  validarFormularioCiclo,
  validarRechazoDocumento,
} from "@/lib/postulaciones/presentacion";
import type { CicloPostulacionDto, DocumentoCargadoDto, PerfilPostulanteDto, VentanaCicloDto } from "@/lib/contratos/s3";

function crearCicloBase(overrides: Partial<CicloPostulacionDto> = {}): CicloPostulacionDto {
  return {
    id: "ciclo-1",
    programaId: "prog-1",
    codigoPeriodo: "2026-2",
    fechaApertura: "2026-08-01",
    fechaCierre: "2026-08-31",
    cupoNuevos: 20,
    publicado: false,
    fechaPublicacionUtc: null,
    version: 1,
    criterios: [],
    documentos: [],
    ...overrides,
  };
}

function crearDocumentoBase(overrides: Partial<DocumentoCargadoDto> = {}): DocumentoCargadoDto {
  return {
    id: "doc-1",
    nombre: "Constancia de ingresos",
    obligatorio: true,
    estado: "Faltante",
    nombreArchivoOriginal: null,
    tipoMime: null,
    tamanoBytes: null,
    cargadoEnUtc: null,
    motivoRechazo: null,
    fechaLimiteResubida: null,
    rechazadoEnUtc: null,
    ...overrides,
  };
}

describe("ciclos-postulacion — reglas de presentación y validación (RF-02)", () => {
  it("Escenario: Creación de ciclo en borrador y validación de fechas y cupo (HU-02.1)", () => {
    expect(
      validarFormularioCiclo({
        programaId: "prog-1",
        codigoPeriodo: "2026-2",
        fechaApertura: "2026-08-15",
        fechaCierre: "2026-08-15",
        cupoNuevos: 10,
        criterios: [],
        documentos: [],
      })
    ).toBe("La fecha de cierre debe ser posterior a la fecha de apertura.");

    expect(
      validarFormularioCiclo({
        programaId: "prog-1",
        codigoPeriodo: "2026-2",
        fechaApertura: "2026-08-01",
        fechaCierre: "2026-08-31",
        cupoNuevos: 0,
        criterios: [],
        documentos: [],
      })
    ).toBe("Indica el cupo disponible del ciclo.");

    expect(
      validarFormularioCiclo({
        programaId: "prog-1",
        codigoPeriodo: "2026-2",
        fechaApertura: "2026-08-01",
        fechaCierre: "2026-08-31",
        cupoNuevos: 15,
        criterios: [{ tipo: "PROMEDIO_MINIMO", operador: "MAYOR_O_IGUAL", valor: "15" }],
        documentos: [{ nombre: "Cédula", obligatorio: true }],
      })
    ).toBeNull();
  });

  it("Escenario: Edición de criterios y documentos requeridos antes de publicar (HU-02.1)", () => {
    expect(
      validarFormularioCiclo({
        esEdicion: true,
        fechaApertura: "2026-08-01",
        fechaCierre: "2026-08-31",
        cupoNuevos: 10,
        criterios: [{ tipo: "PROMEDIO_MINIMO", operador: "MAYOR_O_IGUAL", valor: "  " }],
        documentos: [],
      })
    ).toBe("Indica el valor de 'Promedio mínimo'.");

    expect(
      validarFormularioCiclo({
        esEdicion: true,
        fechaApertura: "2026-08-01",
        fechaCierre: "2026-08-31",
        cupoNuevos: 10,
        criterios: [],
        documentos: [{ nombre: "", obligatorio: true }],
      })
    ).toBe("Indica el nombre del documento.");

    expect(resumirCriterio({ tipo: "PROMEDIO_MINIMO", operador: "MAYOR_O_IGUAL", valor: "16" })).toBe(
      "Promedio mínimo ≥ 16"
    );
  });

  it("Escenario: Publicación del ciclo desde la vista de convocatorias (HU-02.1)", () => {
    expect(puedeEditarOPublicarCiclo(crearCicloBase({ publicado: false }))).toBe(true);
    expect(puedeEditarOPublicarCiclo(crearCicloBase({ publicado: true }))).toBe(false);
    expect(estadoCicloVisual(false)).toEqual({ texto: "Borrador", tono: "neutro" });
    expect(estadoCicloVisual(true)).toEqual({ texto: "Publicada", tono: "exito" });
  });

  it("Escenario: Lista vacía y consulta de ventana UTC-4 cerrada o por universidad (HU-02.2)", () => {
    expect(MENSAJE_SIN_CONVOCATORIAS).toBe("No hay convocatorias publicadas en este momento.");
    expect(formatearVentanaUtc4("2026-08-01", "2026-08-31")).toBe("01 ago 2026 — 31 ago 2026 (23:59 UTC-4)");

    const ventanaCerradaUniversidad: VentanaCicloDto = {
      cicloId: "ciclo-1",
      admitePostulaciones: false,
      codigoEstado: "CERRADA_POR_UNIVERSIDAD",
      mensaje: "Las inscripciones de tu universidad ya iniciaron.",
      inscripcionesUniversidadIniciadas: true,
      fechaApertura: "2026-08-01",
      fechaCierre: "2026-08-31",
      inicioInscripcionesUniversidad: "2026-08-20",
    };
    expect(puedePostularEnVentana(ventanaCerradaUniversidad)).toBe(false);
    expect(puedePostularEnVentana({ ...ventanaCerradaUniversidad, admitePostulaciones: true })).toBe(true);
  });
});

describe("postulaciones — perfil, documentos, elegibilidad y retiro (RF-01, RF-03, RF-04, RF-05)", () => {
  it("Escenario: Perfil en proceso de creación inicial (HU-01.1, ADR-30)", () => {
    const perfilPendiente: PerfilPostulanteDto = {
      usuarioId: "usr-1",
      estadoRegistro: "COMPLETANDO_REGISTRO",
      cedula: null,
      correo: null,
      telefono: null,
      universidadId: null,
      condicion: null,
      carrera: null,
      periodoActual: null,
      ingresoFamiliar: null,
      monedaIngreso: null,
      composicionFamiliar: null,
      seccionPersonalAcademicaCompleta: false,
      seccionSocioeconomicaCompleta: false,
      seccionesCompletas: false,
      camposFaltantesPersonalAcademica: [],
      camposFaltantesSocioeconomica: [],
      camposFaltantes: [],
      mensajeFaltantesPersonalAcademica: null,
      mensajeFaltantesSocioeconomica: null,
      version: 0,
      actualizadoEnUtc: null,
    };

    expect(esPerfilCompletandoRegistro(perfilPendiente)).toBe(true);
    expect(esPerfilCompletandoRegistro({ ...perfilPendiente, estadoRegistro: "ACTIVO" })).toBe(false);
  });

  it("Escenario: Indicador de completitud, rechazo y resubida dentro o fuera de plazo UTC-4 (HU-03.1, HU-03.2)", () => {
    expect(puedeCargarDocumento("Recibida", crearDocumentoBase({ estado: "Faltante" }))).toBe(true);
    expect(puedeCargarDocumento("Recibida", crearDocumentoBase({ estado: "Rechazado" }))).toBe(true);
    expect(puedeCargarDocumento("Recibida", crearDocumentoBase({ estado: "Cargado" }))).toBe(false);
    expect(puedeCargarDocumento("EnVerificacion", crearDocumentoBase({ estado: "Faltante" }))).toBe(false);

    expect(puedeRechazarDocumento("Recibida", crearDocumentoBase({ estado: "Cargado" }))).toBe(true);
    expect(puedeRechazarDocumento("EnEvaluacion", crearDocumentoBase({ estado: "Cargado" }))).toBe(false);

    expect(validarRechazoDocumento("   ", "2026-09-10")).toBe("Indica el motivo del rechazo.");
    expect(validarRechazoDocumento("Imagen borrosa", "")).toBe(
      "Indica la fecha límite para volver a subir el documento."
    );
    expect(validarRechazoDocumento("Imagen borrosa", "2026-09-10")).toBeNull();

    // Regla R20: día límite incluido hasta las 23:59 UTC-4
    expect(formatearFechaLimiteUtc4("2026-09-10")).toBe("10 sep 2026, hasta las 23:59 UTC-4");
    expect(fechaLimiteVencidaUtc4("2026-09-10", "2026-09-10")).toBe(false);
    expect(fechaLimiteVencidaUtc4("2026-09-10", "2026-09-11")).toBe(true);
    expect(estadoDocumentoVisual("Rechazado")).toEqual({ texto: "Rechazado", tono: "peligro" });
    expect(bytesABase64(new Uint8Array([65, 83, 67]))).toBe("QVND");
  });

  it("Escenario: Visualización de elegibilidad y anulación justificada por coordinador (HU-04.1, HU-04.2)", () => {
    expect(puedeVerificarElegibilidad("EnVerificacion")).toBe(true);
    expect(puedeVerificarElegibilidad("Recibida")).toBe(false);
    expect(puedeAnularNoElegible("NoElegible")).toBe(true);
    expect(puedeAnularNoElegible("EnEvaluacion")).toBe(false);

    expect(validarAnulacionNoElegible("")).toBe("Indica la justificación para anular este resultado.");
    expect(validarAnulacionNoElegible("Caso límite aprobado por comité")).toBeNull();

    expect(estadoPostulacionVisual("NoElegible")).toEqual({ texto: "No elegible", tono: "alerta" });
    expect(tonoFranjaPostulacion("EnVerificacion")).toBe("proceso");
    expect(tonoFranjaPostulacion("Otorgada")).toBe("logrado");
    expect(identificadorCortoPostulante("12345678-aaaa-bbbb-cccc-1234567890ab")).toBe("POST-12345678");
  });

  it("Escenario: Retiro voluntario permitido en Recibida/EnVerificacion y bloqueado en EnEvaluacion (HU-05.1)", () => {
    expect(puedeRetirarPostulacion("Recibida")).toBe(true);
    expect(puedeRetirarPostulacion("EnVerificacion")).toBe(true);
    expect(puedeRetirarPostulacion("EnEvaluacion")).toBe(false);
    expect(puedeRetirarPostulacion("Retirada")).toBe(false);
    expect(MENSAJE_RETIRO_EN_EVALUACION).toBe("Tu postulación ya está en evaluación. No se puede retirar.");
    expect(MENSAJE_SIN_RETIROS).toBe("No hay postulaciones retiradas en este ciclo.");
  });
});
