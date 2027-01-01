import { afterEach, describe, expect, it, vi } from "vitest";
import { resolverNegociacionTiempoReal } from "@/lib/comunicaciones/negociacionTiempoReal";
import {
  SEPARADOR_SIGNALR,
  crearClienteSignalRConsultas,
  type EstadoConexionTiempoReal,
  type WebSocketMinimo,
} from "@/lib/comunicaciones/signalrCliente";
import type { SesionSellada } from "@/lib/auth/session";
import type {
  AvisoConsultaTiempoRealDto,
  EventoTiempoRealConsulta,
} from "@/lib/contratos/s6-comunicaciones";

class FakeWebSocket implements WebSocketMinimo {
  readyState = 0;
  onopen: ((ev: Event) => void) | null = null;
  onmessage: ((ev: MessageEvent) => void) | null = null;
  onerror: ((ev: Event) => void) | null = null;
  onclose: ((ev: CloseEvent) => void) | null = null;
  readonly enviados: string[] = [];
  readonly url: string;

  constructor(url: string) {
    this.url = url;
  }

  send(data: string): void {
    this.enviados.push(data);
  }

  close(): void {
    this.readyState = 3;
    this.onclose?.({} as CloseEvent);
  }

  simularApertura(): void {
    this.readyState = 1;
    this.onopen?.({} as Event);
  }

  simularMensaje(data: string): void {
    this.onmessage?.({ data } as MessageEvent);
  }

  simularCaida(): void {
    this.readyState = 3;
    this.onclose?.({} as CloseEvent);
  }
}

describe("negociación BFF de tiempo real (ADR-28 §4)", () => {
  const sesion: SesionSellada = {
    usuarioId: "u-1",
    correo: "maria@example.com",
    nombreCompleto: "María Pérez",
    roles: ["POSTULANTE"],
    permisos: [],
    segundoFactorVerificado: true,
    expiraEnUtc: "2030-01-01T00:00:00Z",
    accessToken: "jwt-principal-secreto",
    selloSeguridad: "sello-1",
  };

  it("responde 401 sin sesión y degrada limpiamente sin exponer el accessToken principal", async () => {
    const sinSesion = await resolverNegociacionTiempoReal(null);
    expect(sinSesion.status).toBe(401);

    const sinConfig = await resolverNegociacionTiempoReal(sesion, {
      wsHubUrl: null,
      wsTokenUrl: null,
    });
    expect(sinConfig).toEqual({
      status: 200,
      body: { disponible: false, motivo: "CANAL_TIEMPO_REAL_NO_CONFIGURADO" },
    });
    expect(JSON.stringify(sinConfig)).not.toContain("jwt-principal-secreto");
  });

  it("rechaza devolver el token si el emisor intenta reutilizar el JWT principal de sesión", async () => {
    const res = await resolverNegociacionTiempoReal(sesion, {
      wsHubUrl: "wss://gateway.ascenso.org/hubs/comunicaciones",
      wsTokenUrl: "http://s1.interno:5101/api/v1/auth/ws-token",
      fetchImpl: vi.fn(async () => new Response(JSON.stringify({ tokenCorto: "jwt-principal-secreto" }), { status: 200 })),
    });
    expect(res).toEqual({
      status: 200,
      body: { disponible: false, motivo: "TOKEN_EFIMERO_INVALIDO" },
    });
  });
});

describe("cliente SignalR JSON de consultas (/hubs/comunicaciones, ADR-28)", () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("completa handshake, recibe ConsultaCreada, RespuestaRegistrada y ConsultaCerrada, y responde pings", async () => {
    const sockets: FakeWebSocket[] = [];
    const recibidos: Array<{ evento: EventoTiempoRealConsulta; payload: AvisoConsultaTiempoRealDto }> = [];
    const estados: EstadoConexionTiempoReal[] = [];

    const cliente = crearClienteSignalRConsultas({
      consultaId: "c-42",
      negociar: async () => ({
        disponible: true,
        urlHub: "https://gateway.ascenso.org/hubs/comunicaciones",
        tokenCorto: "tok-efimero-1",
        expiraEnUtc: "2030-01-01T00:05:00Z",
      }),
      alRecibirEvento: (evento, payload) => recibidos.push({ evento, payload }),
      alReconectar: vi.fn(),
      alCambiarEstado: (e) => estados.push(e),
      crearWebSocket: (url) => {
        const ws = new FakeWebSocket(url);
        sockets.push(ws);
        return ws;
      },
    });

    await cliente.iniciar();
    expect(sockets).toHaveLength(1);
    expect(sockets[0].url).toBe(
      "wss://gateway.ascenso.org/hubs/comunicaciones?access_token=tok-efimero-1"
    );

    sockets[0].simularApertura();
    expect(sockets[0].enviados[0]).toBe(`{"protocol":"json","version":1}${SEPARADOR_SIGNALR}`);

    sockets[0].simularMensaje(`{}${SEPARADOR_SIGNALR}`);
    expect(estados).toContain("conectado");
    expect(sockets[0].enviados[1]).toBe(
      `{"type":1,"target":"UnirseAConsulta","arguments":["c-42"]}${SEPARADOR_SIGNALR}`
    );

    sockets[0].simularMensaje(
      `${JSON.stringify({ type: 6 })}${SEPARADOR_SIGNALR}` +
        `${JSON.stringify({
          type: 1,
          target: "ConsultaCreada",
          arguments: [{ consultaId: "c-42", estado: "ABIERTA", version: 1 }],
        })}${SEPARADOR_SIGNALR}` +
        `${JSON.stringify({
          type: 1,
          target: "RespuestaRegistrada",
          arguments: [{ consultaId: "c-42", estado: "RESPONDIDA", version: 2 }],
        })}${SEPARADOR_SIGNALR}` +
        `${JSON.stringify({
          type: 1,
          target: "ConsultaCerrada",
          arguments: [{ consultaId: "c-42", estado: "CERRADA", version: 3 }],
        })}${SEPARADOR_SIGNALR}`
    );

    expect(sockets[0].enviados[2]).toBe(`{"type":6}${SEPARADOR_SIGNALR}`);
    expect(recibidos.map((r) => r.evento)).toEqual([
      "ConsultaCreada",
      "RespuestaRegistrada",
      "ConsultaCerrada",
    ]);

    cliente.detener();
  });

  it("reconsulta vía API al reconectar tras una caída y degrada limpiamente si disponible es false", async () => {
    vi.useFakeTimers();
    const sockets: FakeWebSocket[] = [];
    const alReconectar = vi.fn();

    const cliente = crearClienteSignalRConsultas({
      consultaId: "c-99",
      negociar: async () => ({
        disponible: true,
        urlHub: "wss://gateway.ascenso.org/hubs/comunicaciones",
        tokenCorto: "tok-efimero-2",
        expiraEnUtc: "2030-01-01T00:05:00Z",
      }),
      alRecibirEvento: vi.fn(),
      alReconectar,
      retrasosReconexionMs: [50],
      crearWebSocket: (url) => {
        const ws = new FakeWebSocket(url);
        sockets.push(ws);
        return ws;
      },
    });

    await cliente.iniciar();
    sockets[0].simularApertura();
    sockets[0].simularMensaje(`{}${SEPARADOR_SIGNALR}`);
    expect(alReconectar).not.toHaveBeenCalled();

    sockets[0].simularCaida();
    await vi.advanceTimersByTimeAsync(60);

    expect(sockets).toHaveLength(2);
    sockets[1].simularApertura();
    sockets[1].simularMensaje(`{}${SEPARADOR_SIGNALR}`);
    expect(alReconectar).toHaveBeenCalledTimes(1);
    cliente.detener();

    const degradado = crearClienteSignalRConsultas({
      negociar: async () => ({ disponible: false, motivo: "CANAL_TIEMPO_REAL_NO_CONFIGURADO" }),
      alRecibirEvento: vi.fn(),
      alReconectar: vi.fn(),
      crearWebSocket: (url) => new FakeWebSocket(url),
    });
    await degradado.iniciar();
    expect(degradado.obtenerEstado()).toBe("degradado");
  });

  it("no accede nunca a localStorage ni sessionStorage (ADR-28)", async () => {
    const getItemLocal = vi.fn();
    const setItemLocal = vi.fn();
    const getItemSession = vi.fn();
    const setItemSession = vi.fn();
    vi.stubGlobal("localStorage", { getItem: getItemLocal, setItem: setItemLocal });
    vi.stubGlobal("sessionStorage", { getItem: getItemSession, setItem: setItemSession });

    const cliente = crearClienteSignalRConsultas({
      negociar: async () => ({ disponible: false, motivo: "CANAL_TIEMPO_REAL_NO_CONFIGURADO" }),
      alRecibirEvento: vi.fn(),
      alReconectar: vi.fn(),
      crearWebSocket: (url) => new FakeWebSocket(url),
    });

    await cliente.iniciar();
    cliente.detener();

    expect(getItemLocal).not.toHaveBeenCalled();
    expect(setItemLocal).not.toHaveBeenCalled();
    expect(getItemSession).not.toHaveBeenCalled();
    expect(setItemSession).not.toHaveBeenCalled();
  });
});
