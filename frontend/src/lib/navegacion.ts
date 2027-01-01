export interface ItemNavegacion {
  id: string;
  etiqueta: string;
  href: string;
  rolesPermitidos: string[];
  descripcion: string;
  rf: string;
}

/**
 * Mapa único de secciones de la plataforma (alineado con la barra de navegación del Figma).
 * Cada integrante del equipo agrega su página en src/app/(app)/<ruta>/page.tsx.
 */
export const SECCIONES_PLATAFORMA: ItemNavegacion[] = [
  // Orden global (20-dic-2026): lo que cada rol usa a diario primero; la configuración del catálogo al final, porque
  // lo que no cabe en la barra va en «Más». Los bloques del frontend de becas insertan sus entradas después de «becas»
  // (ofertas, desembolsos, estado-financiero, seguimiento-academico, mi-universidad, permanencia, suspensiones,
  // renovaciones, pausas, historial-becas) y «auditoria» después de «reporte-institucional».
  {
    id: "inicio",
    etiqueta: "Inicio",
    href: "/inicio",
    rolesPermitidos: ["*"],
    descripcion: "Resumen de tu espacio de trabajo y accesos rápidos según tu rol.",
    rf: "Base",
  },
  {
    id: "convocatorias",
    etiqueta: "Convocatorias",
    href: "/convocatorias",
    rolesPermitidos: ["POSTULANTE", "COORDINADOR", "DIRECCION", "COMITE"],
    descripcion: "Ciclos y convocatorias de becas disponibles.",
    rf: "RF-02",
  },
  {
    id: "postulaciones",
    etiqueta: "Postulaciones",
    href: "/postulaciones",
    rolesPermitidos: ["POSTULANTE", "COORDINADOR"],
    descripcion: "Tu perfil y postulaciones o la bandeja de documentos, elegibilidad y retiros de tus programas.",
    rf: "RF-01 / RF-03 / RF-04 / RF-05",
  },
  {
    id: "becas",
    etiqueta: "Becas",
    href: "/becas",
    // Finanzas no tiene lista de becas: trabaja desde la bandeja de desembolsos (design §14).
    // El postulante no tiene lista de becas: entra por «Ofertas» (S4 solo da el historial al BECARIO).
    rolesPermitidos: ["BECARIO", "COORDINADOR", "DIRECCION"],
    descripcion: "Tu beca o las becas de los programas que gestionas, con sus desembolsos, reportes y renovación.",
    rf: "RF-17 a RF-28",
  },
  {
    id: "ofertas",
    etiqueta: "Ofertas",
    href: "/ofertas",
    rolesPermitidos: ["POSTULANTE", "BECARIO", "COORDINADOR"],
    descripcion: "Tus ofertas de beca o las postulaciones seleccionadas de tus programas, con su oferta.",
    rf: "RF-15 / RF-16",
  },
  {
    id: "consultas",
    etiqueta: "Consultas",
    href: "/consultas",
    rolesPermitidos: ["POSTULANTE", "BECARIO", "COORDINADOR"],
    descripcion: "Mensajería y seguimiento de consultas sobre tus postulaciones, becas o programas.",
    rf: "RF-32",
  },
  {
    id: "desembolsos",
    etiqueta: "Desembolsos",
    href: "/desembolsos",
    // Entrada de Finanzas (design §14 de la base): bandeja del mes y becas por periodo para definir su calendario.
    rolesPermitidos: ["FINANZAS"],
    descripcion: "Desembolsos del mes por registrar, confirmar o resolver, y calendarios de las becas por periodo.",
    rf: "RF-19 / RF-20",
  },
  {
    id: "estado-financiero",
    etiqueta: "Estado financiero",
    href: "/estado-financiero",
    rolesPermitidos: ["FINANZAS", "DIRECCION"],
    descripcion: "Presupuesto, comprometido, desembolsado y disponible de cada programa, con su exportación para el donante.",
    rf: "RF-23",
  },
  {
    id: "seguimiento-academico",
    etiqueta: "Seguimiento",
    href: "/seguimiento-academico",
    rolesPermitidos: ["COORDINADOR"],
    descripcion: "Fecha límite de reportes académicos y alertas de entrega tardía y de matrícula de tus programas.",
    rf: "RF-24",
  },
  {
    id: "mi-universidad",
    etiqueta: "Mi universidad",
    href: "/mi-universidad",
    rolesPermitidos: ["ENLACE_UNIVERSIDAD"],
    descripcion: "Becarios de tu universidad, sus códigos de estudiante y el registro de sus reportes académicos.",
    rf: "RF-24",
  },
  {
    id: "permanencia",
    etiqueta: "Permanencia",
    href: "/permanencia",
    rolesPermitidos: ["COORDINADOR"],
    descripcion: "Reportes académicos por evaluar y consecuencias por aplicar de los programas que coordinas.",
    rf: "RF-25",
  },
  {
    id: "suspensiones",
    etiqueta: "Suspensiones",
    href: "/suspensiones",
    rolesPermitidos: ["COORDINADOR"],
    descripcion: "Becas suspendidas de tus programas, con las que llegaron a su fecha de revisión primero.",
    rf: "RF-21",
  },
  {
    id: "renovaciones",
    etiqueta: "Renovaciones",
    href: "/renovaciones",
    rolesPermitidos: ["COORDINADOR"],
    descripcion: "Solicitudes de renovación de tus programas, ventanas de renovación y becas sin solicitud.",
    rf: "RF-26",
  },
  {
    id: "pausas",
    etiqueta: "Pausas",
    href: "/pausas",
    // Solo la coordinación: S4 autoriza las bandejas de pausa únicamente al coordinador (Anexo B #2 abierto).
    rolesPermitidos: ["COORDINADOR"],
    descripcion: "Solicitudes de pausa de tus programas y becas en pausa que puedes reactivar.",
    rf: "RF-27",
  },
  {
    id: "historial-becas",
    etiqueta: "Historial",
    href: "/historial-becas",
    rolesPermitidos: ["COORDINADOR", "DIRECCION"],
    descripcion: "Historial de becas por cédula, programa o periodo.",
    rf: "RF-18",
  },
  {
    id: "notificaciones",
    etiqueta: "Notificaciones",
    href: "/notificaciones",
    rolesPermitidos: ["COORDINADOR"],
    descripcion: "Canales de notificación, recordatorios, envíos masivos y trazabilidad de tus programas.",
    rf: "RF-29 / RF-30",
  },
  {
    id: "evaluaciones",
    etiqueta: "Evaluaciones",
    href: "/evaluaciones",
    rolesPermitidos: ["COORDINADOR", "COMITE", "EVALUADOR", "DIRECCION"],
    descripcion: "Asignaciones del comité y declaraciones de conflicto de interés.",
    rf: "RF-06 / RF-39",
  },
  {
    id: "programas",
    etiqueta: "Programas",
    href: "/programas",
    rolesPermitidos: ["DIRECCION", "COORDINADOR", "FINANZAS", "ADMINISTRADOR"],
    descripcion: "Configuración de programas de becas, elegibilidad, presupuesto y cupos.",
    rf: "RF-11 / RF-12",
  },
  {
    id: "donantes",
    etiqueta: "Donantes",
    href: "/donantes",
    rolesPermitidos: ["DIRECCION", "COORDINADOR", "FINANZAS", "ADMINISTRADOR"],
    descripcion: "Registro de donantes e historial inmutable de aportes por periodo.",
    rf: "RF-13",
  },
  {
    id: "universidades",
    etiqueta: "Universidades",
    href: "/universidades",
    rolesPermitidos: ["DIRECCION", "COORDINADOR", "ADMINISTRADOR"],
    descripcion: "Universidades aliadas, convenios, carreras elegibles y costos de matrícula.",
    rf: "RF-14",
  },
  {
    id: "calendario",
    etiqueta: "Calendario",
    href: "/calendario",
    rolesPermitidos: ["DIRECCION", "COORDINADOR", "ADMINISTRADOR"],
    descripcion: "Periodos académicos, periodo actual e inicios de inscripciones.",
    rf: "RF-38",
  },
  {
    id: "reportes-impacto",
    etiqueta: "Impacto",
    href: "/reportes-impacto",
    rolesPermitidos: ["DIRECCION", "COORDINADOR", "ADMINISTRADOR"],
    descripcion: "Reportes de impacto a donantes anonimizados y con generación asíncrona.",
    rf: "RF-33",
  },
  {
    id: "indicadores",
    etiqueta: "Indicadores",
    href: "/indicadores",
    rolesPermitidos: ["DIRECCION"],
    descripcion: "Indicadores de gestión y presupuesto por programa en tiempo real.",
    rf: "RF-40",
  },
  {
    id: "reporte-institucional",
    etiqueta: "Institucional",
    href: "/reporte-institucional",
    rolesPermitidos: ["DIRECCION"],
    descripcion: "Reporte consolidado de todos los programas por periodo, universidad y carrera.",
    rf: "RF-34",
  },
  {
    id: "auditoria",
    etiqueta: "Auditoría",
    href: "/auditoria",
    rolesPermitidos: ["DIRECCION"],
    descripcion: "Exportación del uso de los fondos y del registro de decisiones para auditorías externas.",
    rf: "RF-36",
  },
  {
    id: "usuarios",
    etiqueta: "Usuarios y roles",
    href: "/usuarios",
    rolesPermitidos: ["DIRECCION", "ADMINISTRADOR"],
    descripcion: "Tipos de usuario, permisos, cuentas internas y seguridad 2FA.",
    rf: "RF-37",
  },
  {
    id: "consentimientos",
    etiqueta: "Consentimientos",
    href: "/consentimientos",
    rolesPermitidos: ["BECARIO"],
    descripcion: "Consentimiento explícito e irrevocable para presentación ante donantes.",
    rf: "RF-33",
  },
];

export function filtrarNavegacionPorRoles(rolesUsuario: readonly string[]): ItemNavegacion[] {
  const normalizados = new Set(rolesUsuario.map((r) => r.trim().toUpperCase()));

  return SECCIONES_PLATAFORMA.filter((item) => {
    if (item.rolesPermitidos.includes("*")) {
      return true;
    }
    return item.rolesPermitidos.some((rol) => normalizados.has(rol.toUpperCase()));
  });
}

/** Una sección está activa en su ruta y en sus subrutas; «Inicio» solo en la suya. */
export function esSeccionActiva(pathname: string, href: string): boolean {
  return pathname === href || (href !== "/inicio" && pathname.startsWith(`${href}/`));
}

/**
 * Resuelve el destino contextual del botón de campana en la barra superior según el rol:
 * - COORDINADOR -> /notificaciones (RF-29 / RF-30)
 * - POSTULANTE o BECARIO -> /consultas (RF-32)
 * - Otros roles -> null (botón informativo sin navegar a una ruta restringida)
 */
export function resolverDestinoCampana(
  rolesUsuario: readonly string[]
): { href: string; titulo: string } | null {
  const normalizados = new Set(rolesUsuario.map((r) => r.trim().toUpperCase()));
  if (normalizados.has("COORDINADOR")) {
    return { href: "/notificaciones", titulo: "Notificaciones y recordatorios" };
  }
  if (normalizados.has("POSTULANTE") || normalizados.has("BECARIO")) {
    return { href: "/consultas", titulo: "Consultas y comunicaciones" };
  }
  return null;
}

export function obtenerIniciales(nombreCompleto: string): string {
  const partes = nombreCompleto
    .trim()
    .split(/\s+/)
    .filter(Boolean);

  if (partes.length === 0) {
    return "AS";
  }
  if (partes.length === 1) {
    return partes[0].slice(0, 2).toUpperCase();
  }
  return `${partes[0][0]}${partes[partes.length - 1][0]}`.toUpperCase();
}

/**
 * Secciones que caben en la barra junto al usuario: 4 desde `lg` (64 rem), 5 desde `xl` (80 rem) y 7 desde 90 rem
 * (1440 px, el ancho de Figma 17). El resto va en «Más».
 */
export const VISIBLES_EN_LG = 4;
export const VISIBLES_EN_XL = 5;
export const VISIBLES_EN_ANCHO = 7;

export interface LugarEnBarra {
  /** Clases del enlace en la barra (dentro de un `nav` que ya es `hidden lg:flex`). */
  enBarra: string;
  /** Clases del enlace dentro de «Más», o null si nunca va ahí. */
  enMas: string | null;
}

/**
 * Dónde se muestra cada sección de la barra (decisión de Sebas, 20-dic-2026: las que no caben van en «Más»). Por debajo
 * de `lg` no aplica: ahí está el botón «Menú» con todas.
 */
/**
 * Clases para marcar «Más» como activo cuando la sección actual está dentro del desplegable. Una sección que entra en la
 * barra desde cierto ancho deja de marcar «Más» a partir de ese ancho. Devuelve "" si «Más» no debe marcarse nunca.
 */
export function marcaActivaMas(indiceActivo: number, total: number): { activa: string; inactiva: string } {
  const lugar = indiceActivo >= 0 && indiceActivo < total ? distribuirNavegacion(total).lugares[indiceActivo] : null;
  if (!lugar || lugar.enMas === null) {
    return { activa: "", inactiva: "" };
  }
  // enMas = "" (siempre en «Más»), "xl:hidden" o "min-[90rem]:hidden": desde ese ancho la sección ya está en la barra.
  const desde = lugar.enMas.replace(":hidden", "");
  return desde ? { activa: `max-${desde}`, inactiva: "" } : { activa: "siempre", inactiva: "" };
}

export function distribuirNavegacion(total: number): {
  lugares: LugarEnBarra[];
  masEnLg: boolean;
  masEnXl: boolean;
  masEnAncho: boolean;
} {
  const lugares = Array.from({ length: total }, (_, i): LugarEnBarra => {
    if (i < VISIBLES_EN_LG) {
      return { enBarra: "flex", enMas: null };
    }
    if (i < VISIBLES_EN_XL) {
      // Entra en la barra desde xl; entre lg y xl va en «Más».
      return { enBarra: "hidden xl:flex", enMas: "xl:hidden" };
    }
    if (i < VISIBLES_EN_ANCHO) {
      // Entra en la barra desde 90 rem; antes va en «Más».
      return { enBarra: "hidden min-[90rem]:flex", enMas: "min-[90rem]:hidden" };
    }
    return { enBarra: "hidden", enMas: "" };
  });
  return {
    lugares,
    masEnLg: total > VISIBLES_EN_LG,
    masEnXl: total > VISIBLES_EN_XL,
    masEnAncho: total > VISIBLES_EN_ANCHO,
  };
}
