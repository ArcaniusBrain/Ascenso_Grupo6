import type {
  AvisoConsultaTiempoRealDto,
  EventoTiempoRealConsulta,
} from "@/lib/contratos/s6-comunicaciones";
import type { NegociacionTiempoRealResponse } from "@/lib/comunicaciones/negociacionTiempoReal";

export const SEPARADOR_SIGNALR = "\x1e";

export type EstadoConexionTiempoReal =
  | "conectando"
  | "conectado"
  | "reconectando"
  | "degradado"
  | "cerrado";

export interface WebSocketMinimo {
  readonly readyState: number;
  onopen: ((ev: Event) => void) | null;
  onmessage: ((ev: MessageEvent) => void) | null;
  onerror: ((ev: Event) => void) | null;
  onclose: ((ev: CloseEvent) => void) | null;
  send(data: string): void;
  close(code?: number, reason?: string): void;
}

export type FabricaWebSocket = (url: string) => WebSocketMinimo;

export interface OpcionesClienteSignalR {
  consultaId?: string | null;
  negociar: () => Promise<NegociacionTiempoRealResponse>;
  alRecibirEvento: (evento: EventoTiempoRealConsulta, payload: AvisoConsultaTiempoRealDto) => void;
  alReconectar: () => void | Promise<void>;
  alCambiarEstado?: (estado: EstadoConexionTiempoReal) => void;
  crearWebSocket?: FabricaWebSocket;
  retrasosReconexionMs?: readonly number[];
}

export interface ControladorSignalR {
  iniciar: () => Promise<void>;
  detener: () => void;
  obtenerEstado: () => EstadoConexionTiempoReal;
}

const EVENTOS_CONSULTA: ReadonlySet<string> = new Set<EventoTiempoRealConsulta>([
  "ConsultaCreada",
  "RespuestaRegistrada",
  "ConsultaCerrada",
]);

const RETRASOS_POR_DEFECTO = [1000, 2000, 4000, 8000, 15000] as const;

export function construirUrlWebSocketHub(urlHub: string, tokenCorto: string): string {
  const base = urlHub.trim().replace(/^http:/i, "ws:").replace(/^https:/i, "wss:");
  const separador = base.includes("?") ? "&" : "?";
  return `${base}${separador}access_token=${encodeURIComponent(tokenCorto)}`;
}

export function serializarTramaSignalR(payload: Record<string, unknown>): string {
  return `${JSON.stringify(payload)}${SEPARADOR_SIGNALR}`;
}

export function decodificarTramasSignalR(texto: string): Array<Record<string, unknown>> {
  const tramas: Array<Record<string, unknown>> = [];
  for (const parte of texto.split(SEPARADOR_SIGNALR)) {
    const limpia = parte.trim();
    if (!limpia) {
      continue;
    }
    try {
      const objeto = JSON.parse(limpia) as Record<string, unknown>;
      if (objeto && typeof objeto === "object") {
        tramas.push(objeto);
      }
    } catch {
      // Trama malformada ignorada sin tumbar la conexión.
    }
  }
  return tramas;
}

/**
 * Cliente liviano del protocolo SignalR JSON v1 sobre WebSocket nativo (/hubs/comunicaciones).
 * Cumple ADR-28: nunca lee ni escribe en localStorage ni sessionStorage; mantiene el token
 * efímero únicamente en memoria durante el handshake y reconsulta vía API al reconectar.
 */
export function crearClienteSignalRConsultas(
  opciones: OpcionesClienteSignalR
): ControladorSignalR {
  let estado: EstadoConexionTiempoReal = "cerrado";
  let detenido = false;
  let socket: WebSocketMinimo | null = null;
  let handshakeCompletado = false;
  let yaConectoUnaVez = false;
  let intentosReconexion = 0;
  let temporizadorReconexion: ReturnType<typeof setTimeout> | null = null;

  const retrasos = opciones.retrasosReconexionMs ?? RETRASOS_POR_DEFECTO;

  function cambiarEstado(nuevo: EstadoConexionTiempoReal) {
    estado = nuevo;
    opciones.alCambiarEstado?.(nuevo);
  }

  function limpiarTemporizador() {
    if (temporizadorReconexion !== null) {
      clearTimeout(temporizadorReconexion);
      temporizadorReconexion = null;
    }
  }

  function enviar(payload: Record<string, unknown>) {
    if (socket && socket.readyState === 1) {
      socket.send(serializarTramaSignalR(payload));
    }
  }

  function programarReconexion() {
    if (detenido) {
      return;
    }
    const indice = Math.min(intentosReconexion, retrasos.length - 1);
    const espera = retrasos[indice] ?? 5000;
    intentosReconexion += 1;
    cambiarEstado("reconectando");
    limpiarTemporizador();
    temporizadorReconexion = setTimeout(() => {
      void conectar();
    }, espera);
  }

  async function conectar() {
    if (detenido) {
      return;
    }

    const fabrica: FabricaWebSocket | null =
      opciones.crearWebSocket ??
      (typeof WebSocket !== "undefined" ? (url) => new WebSocket(url) as unknown as WebSocketMinimo : null);

    if (!fabrica) {
      cambiarEstado("degradado");
      return;
    }

    cambiarEstado(yaConectoUnaVez ? "reconectando" : "conectando");

    let negociacion: NegociacionTiempoRealResponse;
    try {
      negociacion = await opciones.negociar();
    } catch {
      cambiarEstado("degradado");
      return;
    }

    if (detenido) {
      return;
    }

    if (!negociacion.disponible) {
      cambiarEstado("degradado");
      return;
    }

    handshakeCompletado = false;
    const urlWs = construirUrlWebSocketHub(negociacion.urlHub, negociacion.tokenCorto);

    let ws: WebSocketMinimo;
    try {
      ws = fabrica(urlWs);
    } catch {
      cambiarEstado("degradado");
      return;
    }

    socket = ws;

    ws.onopen = () => {
      if (detenido) {
        ws.close();
        return;
      }
      ws.send(serializarTramaSignalR({ protocol: "json", version: 1 }));
    };

    ws.onmessage = (evento) => {
      if (detenido || typeof evento.data !== "string") {
        return;
      }

      const tramas = decodificarTramasSignalR(evento.data);
      for (const trama of tramas) {
        if (!handshakeCompletado) {
          if (typeof trama.error === "string" && trama.error.length > 0) {
            cambiarEstado("degradado");
            ws.close();
            return;
          }
          handshakeCompletado = true;
          const fueReconexion = yaConectoUnaVez;
          yaConectoUnaVez = true;
          intentosReconexion = 0;
          cambiarEstado("conectado");

          if (opciones.consultaId) {
            enviar({ type: 1, target: "UnirseAConsulta", arguments: [opciones.consultaId] });
          }

          if (fueReconexion) {
            void opciones.alReconectar();
          }
          continue;
        }

        const tipo = trama.type;
        if (tipo === 6) {
          enviar({ type: 6 });
          continue;
        }

        if (tipo === 7) {
          ws.close();
          continue;
        }

        if (tipo === 1 && typeof trama.target === "string" && EVENTOS_CONSULTA.has(trama.target)) {
          const args = Array.isArray(trama.arguments) ? trama.arguments : [];
          const payload = args[0] as AvisoConsultaTiempoRealDto | undefined;
          if (payload && typeof payload.consultaId === "string") {
            opciones.alRecibirEvento(trama.target as EventoTiempoRealConsulta, payload);
          }
        }
      }
    };

    ws.onerror = () => {
      // El cierre subsequente activa la reconexión controlada.
    };

    ws.onclose = () => {
      socket = null;
      if (detenido) {
        return;
      }
      if (!yaConectoUnaVez) {
        cambiarEstado("degradado");
        return;
      }
      programarReconexion();
    };
  }

  return {
    iniciar: async () => {
      detenido = false;
      await conectar();
    },
    detener: () => {
      detenido = true;
      limpiarTemporizador();
      if (socket) {
        if (handshakeCompletado && opciones.consultaId) {
          enviar({ type: 1, target: "SalirDeConsulta", arguments: [opciones.consultaId] });
        }
        socket.close();
        socket = null;
      }
      cambiarEstado("cerrado");
    },
    obtenerEstado: () => estado,
  };
}
