import type { HubConnection } from "@microsoft/signalr";
import type { SesionSellada } from "./auth/session";

export function puedeVerPanel(s: Pick<SesionSellada, "roles" | "permisos" | "segundoFactorVerificado">) {
  return s.segundoFactorVerificado && s.roles.includes("DIRECCION") && s.permisos.includes("reportes.institucional");
}

type Indicador = { estado: string; valor: number | null };
export type Panel = {
  actualizadoEnUtc: string | null;
  consultadoEnUtc: string;
  ciclos: { cicloId: string; programaId: string; codigoPeriodo: string; cierre: string }[];
  indicadores: {
    postulantesActivos: Indicador; tasaAprobacion: Indicador; becariosEnRiesgo: Indicador;
    presupuestos: { programaId: string; moneda: string | null; ejecutado: number | null;
      disponible: number | null; estado: string }[];
  };
};

export function mostrar(i: Indicador) {
  if (i.estado === "SIN_CICLOS") return "Sin ciclos abiertos en la proyección";
  if (i.estado === "DEFINICION_PENDIENTE") return "Definición pendiente";
  return i.valor == null ? "Sin datos" : i.valor.toLocaleString("es-VE");
}

export function suscribir(hub: Pick<HubConnection, "on" | "off" | "start" | "stop" | "onreconnected" | "onreconnecting" | "onclose">,
  leer: () => void, conectado: (valor: boolean) => void) {
  let cerrado = false;
  let espera: ReturnType<typeof setTimeout> | undefined;
  function recuperar() {
    if (!cerrado) { conectado(true); leer(); }
  }
  function reiniciar() {
    if (cerrado) return;
    conectado(false);
    clearTimeout(espera);
    espera = setTimeout(iniciar, 5000);
  }
  function iniciar() { if (!cerrado) void hub.start().then(recuperar, reiniciar); }
  hub.on("IndicadoresActualizados", leer);
  hub.onreconnected(recuperar);
  hub.onreconnecting(() => { if (!cerrado) conectado(false); });
  hub.onclose(reiniciar);
  iniciar();
  return () => {
    cerrado = true;
    clearTimeout(espera);
    hub.off("IndicadoresActualizados", leer);
    void hub.stop();
  };
}
