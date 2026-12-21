/**
 * Quién ve cada sección de «Mi beca» de este bloque (mostrar-desembolsos-pagos D1). Sin componentes, para poder
 * probarlo en `node`. Coinciden con lo que autoriza S4: el titular (BECARIO o POSTULANTE que ya aceptó la oferta),
 * el coordinador del programa (solo desembolsos) y Finanzas.
 */
export const ROLES_SECCION_DESEMBOLSOS = ["BECARIO", "POSTULANTE", "COORDINADOR", "FINANZAS"] as const;
export const ROLES_SECCION_DATOS_PAGO = ["BECARIO", "POSTULANTE", "FINANZAS"] as const;

export const esFinanzas = (roles: readonly string[]) => roles.some((r) => r.trim().toUpperCase() === "FINANZAS");
