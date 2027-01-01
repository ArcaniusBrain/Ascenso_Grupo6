import { describe, expect, it } from "vitest";
import { resolverDestinoBackend } from "@/lib/bff/router";
import { filtrarNavegacionPorRoles, obtenerIniciales } from "@/lib/navegacion";
import type { ConfiguracionBff } from "@/lib/config/env";

const CONFIG_SERVICIOS: ConfiguracionBff = {
  sessionSecret: "secreto-prueba-ascenso-2026-con-mas-de-treinta-y-dos-bytes",
  gatewayUrl: null,
  esProduccion: false,
  servicios: {
    S1: "http://s1.interno:5101",
    S2: "http://s2.interno:5102",
    S3: "http://s3.interno:5103",
    S4: "http://s4.interno:5104",
    S5: "http://s5.interno:5105",
    S6: "http://s6.interno:5106",
  },
};

describe("Enrutamiento BFF y protección de fronteras privadas (ADR-28)", () => {
  it("bloquea siempre rutas privadas /internal/* y path traversal con 403", () => {
    const r1 = resolverDestinoBackend("/internal/v1/fondos/reservas", "", CONFIG_SERVICIOS);
    expect(r1.ok).toBe(false);
    if (!r1.ok) {
      expect(r1.status).toBe(403);
      expect(r1.codigo).toBe("FRONTERA_PRIVADA_BLOQUEADA");
    }

    const r2 = resolverDestinoBackend("/api/v1/programas/../../internal/v1/otp/validar-y-consumir", "", CONFIG_SERVICIOS);
    expect(r2.ok).toBe(false);
    if (!r2.ok) {
      expect(r2.status).toBe(403);
    }
  });

  it("enruta por YARP cuando ASCENSO_GATEWAY_URL está definido", () => {
    const conGateway: ConfiguracionBff = {
      ...CONFIG_SERVICIOS,
      gatewayUrl: "https://api.ascenso.org",
    };

    const res = resolverDestinoBackend("/api/v1/programas", "?activo=true", conGateway);
    expect(res).toEqual({
      ok: true,
      servicio: "GATEWAY",
      urlDestino: "https://api.ascenso.org/api/v1/programas?activo=true",
    });
  });

  it("enruta por microservicio configurado cuando no hay gateway en desarrollo local", () => {
    const s2 = resolverDestinoBackend("/api/v1/periodos/actual", "", CONFIG_SERVICIOS);
    expect(s2).toEqual({
      ok: true,
      servicio: "S2",
      urlDestino: "http://s2.interno:5102/api/v1/periodos/actual",
    });

    const s3Ciclos = resolverDestinoBackend("/api/v1/ciclos", "?soloPublicados=true", CONFIG_SERVICIOS);
    expect(s3Ciclos).toEqual({
      ok: true,
      servicio: "S3",
      urlDestino: "http://s3.interno:5103/api/v1/ciclos?soloPublicados=true",
    });

    const s3Convocatorias = resolverDestinoBackend("/api/v1/convocatorias/vigentes", "", CONFIG_SERVICIOS);
    expect(s3Convocatorias).toEqual({
      ok: true,
      servicio: "S3",
      urlDestino: "http://s3.interno:5103/api/v1/convocatorias/vigentes",
    });

    const s6 = resolverDestinoBackend("/api/v1/reportes/impacto", "", CONFIG_SERVICIOS);
    expect(s6).toEqual({
      ok: true,
      servicio: "S6",
      urlDestino: "http://s6.interno:5106/api/v1/reportes/impacto",
    });
  });

  it("filtra la navegación según el rol del usuario", () => {
    const navBecario = filtrarNavegacionPorRoles(["BECARIO"]).map((x) => x.id);
    expect(navBecario).toEqual(["inicio", "becas", "ofertas", "consultas", "consentimientos"]);

    const navDir = filtrarNavegacionPorRoles(["DIRECCION"]).map((x) => x.id);
    expect(navDir).toContain("programas");
    expect(navDir).toContain("reportes-impacto");
    expect(navDir).toContain("usuarios");
    expect(navDir).toContain("calendario");
    expect(obtenerIniciales("Luis Herrera")).toBe("LH");
  });
});

describe("Rutas nuevas de preparar-base-frontend-becas", () => {
  it("envía la línea de tiempo a S6 y el resumen de beca a S4", () => {
    const linea = resolverDestinoBackend("/api/v1/lineas-tiempo/becas/b1", "?pagina=2", CONFIG_SERVICIOS);
    const beca = resolverDestinoBackend("/api/v1/becas/b1", "", CONFIG_SERVICIOS);

    expect(linea.ok && linea.urlDestino).toBe("http://s6.interno:5106/api/v1/lineas-tiempo/becas/b1?pagina=2");
    expect(beca.ok && beca.urlDestino).toBe("http://s4.interno:5104/api/v1/becas/b1");
  });

  it("las rutas de renovación de una beca van a S4, no al prefijo de renovaciones de S5", () => {
    const r = resolverDestinoBackend("/api/v1/becas/renovaciones/solicitudes", "", CONFIG_SERVICIOS);
    expect(r.ok && r.urlDestino).toBe("http://s4.interno:5104/api/v1/becas/renovaciones/solicitudes");
  });
});

describe("consulta dentro de la ruta (páginas del servidor)", () => {
  it("encuentra el servicio aunque la consulta vaya pegada al prefijo", () => {
    const desembolsos = resolverDestinoBackend("/api/v1/desembolsos?desde=2026-12-01&hasta=2026-12-31", "", CONFIG_SERVICIOS);
    const reportes = resolverDestinoBackend("/api/v1/reportes-academicos?becaId=b1", "", CONFIG_SERVICIOS);

    expect(desembolsos.ok && desembolsos.urlDestino).toBe("http://s4.interno:5104/api/v1/desembolsos?desde=2026-12-01&hasta=2026-12-31");
    expect(reportes.ok && reportes.urlDestino).toBe("http://s5.interno:5105/api/v1/reportes-academicos?becaId=b1");
  });
});

describe("Rutas nuevas de mostrar-ofertas-compromiso-historial", () => {
  it("envía «Mis ofertas», las candidatas y el compromiso a S4", () => {
    const mias = resolverDestinoBackend("/api/v1/ofertas/mias", "", CONFIG_SERVICIOS);
    const candidatas = resolverDestinoBackend("/api/v1/ofertas/candidatas", "?programaId=p1", CONFIG_SERVICIOS);
    const compromiso = resolverDestinoBackend("/api/v1/becas/b1/compromiso/firmar", "", CONFIG_SERVICIOS);

    expect(mias.ok && mias.urlDestino).toBe("http://s4.interno:5104/api/v1/ofertas/mias");
    expect(candidatas.ok && candidatas.urlDestino).toBe("http://s4.interno:5104/api/v1/ofertas/candidatas?programaId=p1");
    expect(compromiso.ok && compromiso.urlDestino).toBe("http://s4.interno:5104/api/v1/becas/b1/compromiso/firmar");
  });

  it("muestra «Ofertas» al postulante, al becario y a la coordinación, e «Historial» solo a coordinación y Dirección", () => {
    const postulante = filtrarNavegacionPorRoles(["POSTULANTE"]).map((x) => x.id);
    expect(postulante).toContain("ofertas");
    expect(postulante).not.toContain("historial-becas");
    expect(filtrarNavegacionPorRoles(["BECARIO"]).map((x) => x.id)).not.toContain("historial-becas");
    const coordinador = filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id);
    expect(coordinador).toEqual(expect.arrayContaining(["ofertas", "historial-becas"]));
    const direccion = filtrarNavegacionPorRoles(["DIRECCION"]).map((x) => x.id);
    expect(direccion).toContain("historial-becas");
    expect(direccion).not.toContain("ofertas");
  });
});

describe("Estado financiero y auditoría (mostrar-estado-financiero-auditoria, RF-23 y RF-36)", () => {
  it("las rutas del estado financiero y de la auditoría van a S6", () => {
    const financiero = resolverDestinoBackend(
      "/api/v1/reportes/financiero/exportaciones/e1/archivo",
      "",
      CONFIG_SERVICIOS
    );
    const auditoria = resolverDestinoBackend("/api/v1/reportes/auditoria/exportaciones", "", CONFIG_SERVICIOS);

    expect(financiero.ok && financiero.urlDestino).toBe(
      "http://s6.interno:5106/api/v1/reportes/financiero/exportaciones/e1/archivo"
    );
    expect(auditoria.ok && auditoria.urlDestino).toBe("http://s6.interno:5106/api/v1/reportes/auditoria/exportaciones");
  });

  it("un coordinador no ve ninguna de las dos secciones (HU-23.1 FA-4, HU-36.1 Escenario 8)", () => {
    const nav = filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id);
    expect(nav).not.toContain("estado-financiero");
    expect(nav).not.toContain("auditoria");
  });

  it("Finanzas ve «Estado financiero» y no «Auditoría»; Dirección ve las dos", () => {
    const finanzas = filtrarNavegacionPorRoles(["FINANZAS"]).map((x) => x.id);
    expect(finanzas).toContain("estado-financiero");
    expect(finanzas).not.toContain("auditoria");

    const direccion = filtrarNavegacionPorRoles(["DIRECCION"]).map((x) => x.id);
    expect(direccion).toContain("estado-financiero");
    expect(direccion).toContain("auditoria");
  });
});
  it("mostrar-reportes-academicos: los becarios de la universidad y los reportes académicos van a S5", () => {
    const becarios = resolverDestinoBackend("/api/v1/seguimiento/universidad/becarios", "", CONFIG_SERVICIOS);
    const reportes = resolverDestinoBackend("/api/v1/reportes-academicos", "?becaId=b1", CONFIG_SERVICIOS);

    expect(becarios.ok && becarios.urlDestino).toBe("http://s5.interno:5105/api/v1/seguimiento/universidad/becarios");
    expect(reportes.ok && reportes.urlDestino).toBe("http://s5.interno:5105/api/v1/reportes-academicos?becaId=b1");
  });

  it("mostrar-reportes-academicos: el becario no ve Seguimiento ni Mi universidad; el enlace solo Mi universidad", () => {
    const becario = filtrarNavegacionPorRoles(["BECARIO"]).map((x) => x.id);
    expect(becario).not.toContain("seguimiento-academico");
    expect(becario).not.toContain("mi-universidad");

    expect(filtrarNavegacionPorRoles(["ENLACE_UNIVERSIDAD"]).map((x) => x.id)).toEqual(["inicio", "mi-universidad"]);
    expect(filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id)).toContain("seguimiento-academico");
  });
  it("RF-25 (mostrar-permanencia): pendientes y evaluación a S5, consecuencias a S4", () => {
    const pendientes = resolverDestinoBackend("/api/v1/seguimiento/evaluaciones-cumplimiento/pendientes", "?programaId=p1", CONFIG_SERVICIOS);
    const evaluacion = resolverDestinoBackend("/api/v1/reportes-academicos/r1/evaluacion-cumplimiento", "", CONFIG_SERVICIOS);
    const consecuencias = resolverDestinoBackend("/api/v1/becas/consecuencias/pendientes", "", CONFIG_SERVICIOS);

    expect(pendientes.ok && pendientes.servicio).toBe("S5");
    expect(evaluacion.ok && evaluacion.servicio).toBe("S5");
    expect(consecuencias.ok && consecuencias.servicio).toBe("S4");
  });

  it("solo la coordinación ve «Permanencia» en la navegación (RF-25)", () => {
    expect(filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id)).toContain("permanencia");
    expect(filtrarNavegacionPorRoles(["BECARIO"]).map((x) => x.id)).not.toContain("permanencia");
    expect(filtrarNavegacionPorRoles(["FINANZAS"]).map((x) => x.id)).not.toContain("permanencia");
  });

describe("Rutas de mostrar-renovacion (RF-26)", () => {
  it("la renovación de una beca, sus solicitudes, ventanas y excepciones van a S4, no al prefijo /api/v1/renovaciones de S5", () => {
    const rutas = [
      "/api/v1/becas/b1/renovacion",
      "/api/v1/becas/b1/renovaciones",
      "/api/v1/becas/b1/renovaciones/s1/aprobar",
      "/api/v1/becas/b1/renovaciones/excepciones",
      "/api/v1/becas/renovaciones/ventanas",
      "/api/v1/becas/renovaciones/ventanas/v1/becas-sin-solicitud",
    ];
    for (const ruta of rutas) {
      const r = resolverDestinoBackend(ruta, "", CONFIG_SERVICIOS);
      expect(r.ok && r.servicio).toBe("S4");
    }
    const s5 = resolverDestinoBackend("/api/v1/renovaciones", "", CONFIG_SERVICIOS);
    expect(s5.ok && s5.servicio).toBe("S5");
  });

  it("el presupuesto, los programas y los periodos que usa la pantalla van a S2", () => {
    for (const ruta of ["/api/v1/programas/p1/presupuesto", "/api/v1/programas", "/api/v1/periodos"]) {
      const r = resolverDestinoBackend(ruta, "", CONFIG_SERVICIOS);
      expect(r.ok && r.servicio).toBe("S2");
    }
  });
});

describe("Rutas de la pausa (mostrar-pausa, RF-27)", () => {
  it("las bandejas y la reactivación van a S4 y los reportes académicos a S5 con la query intacta", () => {
    const pendientes = resolverDestinoBackend("/api/v1/becas/pausas/pendientes", "", CONFIG_SERVICIOS);
    const reactivar = resolverDestinoBackend("/api/v1/becas/b1/reactivar-tras-pausa", "", CONFIG_SERVICIOS);
    const reportes = resolverDestinoBackend("/api/v1/reportes-academicos", "?becaId=b1", CONFIG_SERVICIOS);

    expect(pendientes.ok && pendientes.urlDestino).toBe("http://s4.interno:5104/api/v1/becas/pausas/pendientes");
    expect(reactivar.ok && reactivar.urlDestino).toBe("http://s4.interno:5104/api/v1/becas/b1/reactivar-tras-pausa");
    expect(reportes.ok && reportes.urlDestino).toBe("http://s5.interno:5105/api/v1/reportes-academicos?becaId=b1");
  });

  it("solo el coordinador ve «Pausas» en la navegación", () => {
    expect(filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id)).toContain("pausas");
    for (const rol of ["BECARIO", "DIRECCION", "FINANZAS", "POSTULANTE"]) {
      expect(filtrarNavegacionPorRoles([rol]).map((x) => x.id)).not.toContain("pausas");
    }
  });
});
