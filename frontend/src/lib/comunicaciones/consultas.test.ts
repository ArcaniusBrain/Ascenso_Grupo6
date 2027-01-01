import { describe, expect, it } from "vitest";
import {
  MENSAJE_CONSULTA_VACIA,
  MENSAJE_ELEGIR_REFERENCIA,
  MENSAJE_RESPUESTA_VACIA,
  MENSAJE_SIN_POSTULACION_NI_BECA,
  aplicarAvisoTiempoRealADetalle,
  combinarReferenciasPropias,
  normalizarBandejaConsultas,
  presentacionEstadoConsulta,
  resolverNombrePrograma,
  validarNuevaConsulta,
  validarRespuestaConsulta,
} from "@/lib/comunicaciones/consultas";
import {
  contieneEtiquetasPotencialmentePeligrosas,
  escaparHtmlParaTextoPlano,
  normalizarTextoPlano,
} from "@/lib/comunicaciones/textoPlano";
import type { DetalleConsultaDto } from "@/lib/contratos/s6-comunicaciones";

describe("consultas — referencias propias y creación (HU-32.1, R30, R44)", () => {
  it("combina postulaciones y becas propias incluyendo becas Inactiva (HU-32.1 Escenarios 7 y 8, R30)", () => {
    const refs = combinarReferenciasPropias(
      [
        {
          id: "post-1",
          programaId: "prog-ing",
          nombrePrograma: "Becas Ingeniería",
          codigoPeriodo: "2026-2",
          estado: "En evaluación",
        },
      ],
      {
        items: [
          {
            becaId: "beca-activa",
            postulanteId: "u1",
            nombrePostulante: "Lucía",
            cedulaPostulante: "V-123",
            programaId: "prog-ing",
            nombrePrograma: "Becas Ingeniería",
            alcance: "PARCIAL",
            periodo: "2026-1",
            montoPeriodo: 500,
            moneda: "USD",
            estado: "Activa",
            cuentaComoActiva: true,
          },
          {
            becaId: "beca-inactiva",
            postulanteId: "u1",
            nombrePostulante: "Lucía",
            cedulaPostulante: "V-123",
            programaId: "prog-salud",
            nombrePrograma: "Becas Salud",
            alcance: "PARCIAL",
            periodo: "2026-1",
            montoPeriodo: 400,
            moneda: "USD",
            estado: "Inactiva",
            cuentaComoActiva: false,
          },
        ],
      }
    );

    expect(refs).toHaveLength(3);
    expect(refs.map((r) => `${r.tipo}:${r.referenciaId}`)).toEqual([
      "POSTULACION:post-1",
      "BECA:beca-activa",
      "BECA:beca-inactiva",
    ]);
    expect(refs[2].estado).toBe("Inactiva");
  });

  it("tolera respuestas vacías o nulas de S3/S4 sin bloquear (HU-32.1 Escenario 4)", () => {
    expect(combinarReferenciasPropias(null, undefined)).toEqual([]);
    expect(combinarReferenciasPropias([], { items: [] })).toEqual([]);
  });

  it("bloquea consulta vinculada sin referencias con el mensaje literal (HU-32.1 Escenario 3)", () => {
    const res = validarNuevaConsulta({
      asunto: "Duda",
      mensaje: "¿Cuándo sale el resultado?",
      modoSujeto: "VINCULADA",
      referenciaSeleccionadaId: "",
      referenciasDisponibles: [],
    });
    expect(res.valido).toBe(false);
    expect(res.error).toBe(MENSAJE_SIN_POSTULACION_NI_BECA);
  });

  it("exige seleccionar una referencia en modo vinculado (HU-32.1 Escenario 2)", () => {
    const res = validarNuevaConsulta({
      asunto: "Duda",
      mensaje: "¿Cuándo sale el resultado?",
      modoSujeto: "VINCULADA",
      referenciaSeleccionadaId: "",
      referenciasDisponibles: [
        {
          tipo: "POSTULACION",
          referenciaId: "post-1",
          programaId: "prog-1",
          etiqueta: "Postulación · Becas Ingeniería",
          estado: "Recibida",
        },
      ],
    });
    expect(res.valido).toBe(false);
    expect(res.error).toBe(MENSAJE_ELEGIR_REFERENCIA);
  });

  it("permite crear consulta sin sujeto según excepción v1.3 de R44 y rechaza mensaje vacío (HU-32.1 Esc. 6)", () => {
    const sinSujeto = validarNuevaConsulta({
      asunto: "Consulta general",
      mensaje: "¿Cuándo abre la próxima convocatoria?",
      modoSujeto: "SIN_SUJETO",
      referenciaSeleccionadaId: "",
      referenciasDisponibles: [],
      programaGeneralId: "prog-ing",
    });
    expect(sinSujeto.valido).toBe(true);
    expect(sinSujeto.payload).toEqual({
      asunto: "Consulta general",
      mensaje: "¿Cuándo abre la próxima convocatoria?",
      sujeto: null,
      programaId: "prog-ing",
    });

    const vacia = validarNuevaConsulta({
      asunto: "Consulta general",
      mensaje: "   ",
      modoSujeto: "SIN_SUJETO",
      referenciaSeleccionadaId: "",
      referenciasDisponibles: [],
    });
    expect(vacia.valido).toBe(false);
    expect(vacia.error).toBe(MENSAJE_CONSULTA_VACIA);
  });
});

describe("consultas — texto plano anti-XSS y seguimiento (HU-32.1 Esc. 5, HU-32.2)", () => {
  it("conserva etiquetas <script> como texto plano literal sin ejecutarlas", () => {
    const entrada = "<script>alert('xss')</script>";
    expect(normalizarTextoPlano(`  ${entrada}  `)).toBe(entrada);
    expect(contieneEtiquetasPotencialmentePeligrosas(entrada)).toBe(true);
    expect(escaparHtmlParaTextoPlano(entrada)).toBe(
      "&lt;script&gt;alert(&#39;xss&#39;)&lt;/script&gt;"
    );
  });

  it("rechaza respuesta vacía con el mensaje literal (HU-32.2 Escenario 4)", () => {
    expect(validarRespuestaConsulta("   ")).toEqual({
      valido: false,
      error: MENSAJE_RESPUESTA_VACIA,
      textoLimpio: "",
    });
    expect(validarRespuestaConsulta("Tu expediente está completo.")).toEqual({
      valido: true,
      error: null,
      textoLimpio: "Tu expediente está completo.",
    });
  });

  it("aplica eventos de tiempo real sin duplicar mensajes y actualiza estado/versión (HU-32.2 Esc. 2 y 3)", () => {
    const detalle: DetalleConsultaDto = {
      consultaId: "c-1",
      autorUsuarioId: "u-post",
      programaId: "prog-ing",
      asunto: "Estado de postulación",
      estado: "ABIERTA",
      sujeto: { tipo: "POSTULACION", referenciaId: "post-1" },
      version: 1,
      creadaEnUtc: "2026-12-20T10:00:00Z",
      actualizadaEnUtc: "2026-12-20T10:00:00Z",
      cerradaEnUtc: null,
      mensajes: [
        {
          mensajeId: "m-1",
          autorUsuarioId: "u-post",
          autorRol: "POSTULANTE",
          texto: "¿Cuándo sabré el resultado?",
          enviadoEnUtc: "2026-12-20T10:00:00Z",
        },
      ],
    };

    const respondida = aplicarAvisoTiempoRealADetalle(detalle, {
      consultaId: "c-1",
      estado: "RESPONDIDA",
      version: 2,
      actualizadaEnUtc: "2026-12-20T10:05:00Z",
      mensaje: {
        mensajeId: "m-2",
        autorUsuarioId: "u-coord",
        autorRol: "COORDINADOR",
        texto: "El resultado se publica el viernes.",
        enviadoEnUtc: "2026-12-20T10:05:00Z",
      },
    });

    expect(respondida.estado).toBe("RESPONDIDA");
    expect(respondida.version).toBe(2);
    expect(respondida.mensajes).toHaveLength(2);

    const duplicada = aplicarAvisoTiempoRealADetalle(respondida, {
      consultaId: "c-1",
      estado: "RESPONDIDA",
      version: 2,
      mensaje: respondida.mensajes[1],
    });
    expect(duplicada.mensajes).toHaveLength(2);

    const cerrada = aplicarAvisoTiempoRealADetalle(respondida, {
      consultaId: "c-1",
      estado: "CERRADA",
      version: 3,
      cerradaEnUtc: "2026-12-20T10:10:00Z",
    });
    expect(cerrada.estado).toBe("CERRADA");
    expect(cerrada.cerradaEnUtc).toBe("2026-12-20T10:10:00Z");
    expect(presentacionEstadoConsulta(cerrada.estado).etiqueta).toBe("Cerrada");
  });

  it("normaliza bandeja paginada y resuelve nombres de programa vía S2", () => {
    const bandeja = normalizarBandejaConsultas({ items: [], pagina: 2, tamanoPagina: 10, total: 0 });
    expect(bandeja).toEqual({ items: [], pagina: 2, tamanoPagina: 10, total: 0 });
    expect(resolverNombrePrograma("prog-ing", { "prog-ing": "Becas Ingeniería" })).toBe(
      "Becas Ingeniería"
    );
    expect(resolverNombrePrograma(null, {})).toBe("Consulta general");
  });
});
