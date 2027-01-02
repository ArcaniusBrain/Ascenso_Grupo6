/**
 * Helpers compartidos para la suite E2E Full-Stack y Seguridad de ASCENSO.
 * Lee la configuración viva desde artifacts/test-reports/e2e-runtime.json (generada por stack-e2e.ps1)
 * o desde variables de entorno E2E_*.
 */

import assert from "node:assert/strict";
import crypto from "node:crypto";
import fs from "node:fs";
import path from "node:path";

const RUNTIME_PATH = path.resolve("artifacts/test-reports/e2e-runtime.json");

export function cargarConfigE2E() {
  let fileCfg = {};
  if (fs.existsSync(RUNTIME_PATH)) {
    fileCfg = JSON.parse(fs.readFileSync(RUNTIME_PATH, "utf8").replace(/^\uFEFF/, ""));
  }
  return {
    gatewayUrl: (process.env.E2E_GATEWAY_URL ?? fileCfg.gatewayUrl ?? "http://127.0.0.1:5000").replace(/\/$/, ""),
    frontendUrl: (process.env.E2E_FRONTEND_URL ?? fileCfg.frontendUrl ?? "http://127.0.0.1:3000").replace(/\/$/, ""),
    s1Url: (process.env.E2E_S1_URL ?? fileCfg.s1Url ?? "http://127.0.0.1:5101").replace(/\/$/, ""),
    s2Url: (process.env.E2E_S2_URL ?? fileCfg.s2Url ?? "http://127.0.0.1:5102").replace(/\/$/, ""),
    s3Url: (process.env.E2E_S3_URL ?? fileCfg.s3Url ?? "http://127.0.0.1:5103").replace(/\/$/, ""),
    s4Url: (process.env.E2E_S4_URL ?? fileCfg.s4Url ?? "http://127.0.0.1:5104").replace(/\/$/, ""),
    s5Url: (process.env.E2E_S5_URL ?? fileCfg.s5Url ?? "http://127.0.0.1:5105").replace(/\/$/, ""),
    s6Url: (process.env.E2E_S6_URL ?? fileCfg.s6Url ?? "http://127.0.0.1:5106").replace(/\/$/, ""),
    mailpitUrl: (process.env.E2E_MAILPIT_URL ?? fileCfg.mailpitUrl ?? "http://127.0.0.1:8025").replace(/\/$/, ""),
    keycloakUrl: (process.env.E2E_KEYCLOAK_URL ?? fileCfg.keycloakUrl ?? "http://127.0.0.1:8085").replace(/\/$/, ""),
    sesionSigningKey: process.env.E2E_SESION_SIGNING_KEY ?? fileCfg.sesionSigningKey ?? "ascenso-e2e-sesion-jwt-signing-key-2027-min-32-bytes-segura",
    internaSigningKey: process.env.E2E_INTERNA_SIGNING_KEY ?? fileCfg.internaSigningKey ?? "ascenso-e2e-interna-m2m-signing-key-2027-min-32-bytes-segura",
    comiteBffKey: process.env.E2E_COMITE_BFF_KEY ?? fileCfg.comiteBffKey ?? "ascenso-e2e-comite-bff-hmac-key-2027-independiente-32-bytes",
    direccionCorreo: process.env.E2E_DIRECCION_CORREO ?? "direccion.e2e@ascenso.org",
    direccionPassword: process.env.E2E_DIRECCION_PASSWORD ?? "AscensoE2E2026!",
  };
}

export function firmarJwtHs256(payload, signingKey, headerOverride = {}) {
  const header = Buffer.from(JSON.stringify({ alg: "HS256", typ: "JWT", ...headerOverride })).toString("base64url");
  const body = Buffer.from(JSON.stringify(payload)).toString("base64url");
  const sig = crypto.createHmac("sha256", signingKey).update(`${header}.${body}`).digest("base64url");
  return `${header}.${body}.${sig}`;
}

export function crearTokenM2M(signingKey, scope, extra = {}) {
  const now = Math.floor(Date.now() / 1000);
  return firmarJwtHs256(
    {
      sub: "ascenso-e2e-runner",
      scope,
      iat: now,
      exp: now + 3600,
      ...extra,
    },
    signingKey
  );
}

export async function httpJson(url, { method = "GET", token, headers = {}, body } = {}) {
  const reqHeaders = {
    Accept: "application/json",
    "X-Correlation-Id": crypto.randomUUID(),
    ...headers,
  };
  if (token) {
    reqHeaders.Authorization = `Bearer ${token}`;
  }
  let payload;
  if (body !== undefined) {
    reqHeaders["Content-Type"] = "application/json";
    payload = JSON.stringify(body);
  }

  const res = await fetch(url, { method, headers: reqHeaders, body: payload });
  const text = await res.text();
  let json = null;
  if (text) {
    try {
      json = JSON.parse(text);
    } catch {
      json = null;
    }
  }
  return { status: res.status, ok: res.ok, headers: res.headers, text, json };
}

export function assertStatus(resp, expected, contexto) {
  const allowed = Array.isArray(expected) ? expected : [expected];
  assert.ok(
    allowed.includes(resp.status),
    `[${contexto}] Se esperaba HTTP ${allowed.join(" o ")}, se recibió ${resp.status}. Cuerpo: ${resp.text}`
  );
}

export async function esperarCondicion(fn, { timeoutMs = 15000, intervaloMs = 500, descripcion = "condición" } = {}) {
  const inicio = Date.now();
  let ultimoError = null;
  while (Date.now() - inicio < timeoutMs) {
    try {
      const val = await fn();
      if (val) return val;
    } catch (err) {
      ultimoError = err;
    }
    await new Promise((r) => setTimeout(r, intervaloMs));
  }
  throw new Error(
    `Timeout (${timeoutMs}ms) esperando ${descripcion}.${ultimoError ? ` Último error: ${ultimoError.message}` : ""}`
  );
}

/**
 * Busca en Mailpit el correo más reciente enviado a `correo` después de `desdeMs`
 * y extrae el código numérico de 6 dígitos (para 2FA u OTP).
 */
export async function obtenerCodigoDeMailpit(mailpitUrl, correo, desdeMs, { timeoutMs = 15000 } = {}) {
  const correoNorm = correo.toLowerCase();
  return esperarCondicion(
    async () => {
      const lista = await httpJson(`${mailpitUrl}/api/v1/messages?limit=30`);
      if (!lista.ok || !lista.json?.messages) return null;

      for (const msg of lista.json.messages) {
        const createdMs = Date.parse(msg.Created);
        if (Number.isFinite(createdMs) && createdMs < desdeMs - 5000) continue;

        const destinos = (msg.To ?? []).map((t) => (t.Address ?? "").toLowerCase());
        if (!destinos.includes(correoNorm)) continue;

        const detalle = await httpJson(`${mailpitUrl}/api/v1/message/${msg.ID}`);
        if (!detalle.ok || !detalle.json) continue;

        const texto = `${detalle.json.Text ?? ""}\n${detalle.json.HTML ?? ""}`;
        const match = /\b(\d{6})\b/.exec(texto);
        if (match) {
          return { codigo: match[1], messageId: msg.ID, subject: msg.Subject, texto };
        }
      }
      return null;
    },
    { timeoutMs, intervaloMs: 400, descripcion: `código 6 dígitos en Mailpit para ${correo}` }
  );
}

/**
 * Inicia sesión real en S1 vía Gateway (Paso 1 + lectura 2FA en Mailpit + Paso 2 si aplica).
 */
export async function autenticarCon2Fa(cfg, correo, contrasena) {
  const inicio = Date.now();
  const paso1 = await httpJson(`${cfg.gatewayUrl}/api/v1/auth/login`, {
    method: "POST",
    body: { correo, contrasena },
  });
  assertStatus(paso1, [200, 202], `Login paso 1 (${correo})`);
  assert.ok(paso1.json, "La respuesta de login paso 1 debe ser JSON.");

  if (!paso1.json.requiereSegundoFactor) {
    assert.ok(paso1.json.sesion?.accessToken, "Se esperaba accessToken cuando no requiere 2FA.");
    return paso1.json.sesion;
  }

  const desafioId = paso1.json.desafioId;
  assert.ok(desafioId, "Se esperaba desafioId cuando requiereSegundoFactor=true.");

  const { codigo } = await obtenerCodigoDeMailpit(cfg.mailpitUrl, correo, inicio);
  const paso2 = await httpJson(`${cfg.gatewayUrl}/api/v1/auth/2fa/verificar`, {
    method: "POST",
    body: { desafioId, codigo },
  });
  assertStatus(paso2, 200, `Verificación 2FA (${correo})`);
  assert.ok(paso2.json?.accessToken, "Se esperaba accessToken tras verificar 2FA.");
  return paso2.json;
}
