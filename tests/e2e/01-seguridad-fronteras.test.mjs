/**
 * Suite E2E 01 — Salud de servicios, fronteras de seguridad inter-servicios
 * (SEGURIDAD_INTERSERVICIOS_V1.1, ADR-02, ADR-09, ADR-10, H-8) e inmutabilidad
 * física append-only RF-35 en PostgreSQL.
 */

import test from "node:test";
import assert from "node:assert/strict";
import crypto from "node:crypto";
import { execFileSync } from "node:child_process";
import {
  cargarConfigE2E,
  crearTokenM2M,
  firmarJwtHs256,
  httpJson,
  assertStatus,
} from "./helpers.mjs";

const cfg = cargarConfigE2E();

test("01.1 Salud (/health) de Gateway y microservicios S1..S6", async () => {
  const servicios = [
    ["Gateway", cfg.gatewayUrl],
    ["S1", cfg.s1Url],
    ["S2", cfg.s2Url],
    ["S3", cfg.s3Url],
    ["S4", cfg.s4Url],
    ["S5", cfg.s5Url],
    ["S6", cfg.s6Url],
  ];

  for (const [nombre, base] of servicios) {
    const res = await httpJson(`${base}/health`);
    assertStatus(res, 200, `Health ${nombre}`);
    assert.equal(res.json?.status, "Healthy", `${nombre} debe reportar status=Healthy`);
  }
});

test("01.2 Gateway YARP: rechaza acceso sin JWT, token adulterado, alg=none y spoofing X-Actor-* (H-8)", async () => {
  // Sin token + intento de suplantación X-Actor-*
  const sinToken = await httpJson(`${cfg.gatewayUrl}/api/v1/programas`, {
    headers: {
      "X-Actor-Usuario-Id": crypto.randomUUID(),
      "X-Actor-Rol": "DIRECCION",
    },
  });
  assertStatus(sinToken, 401, "Gateway sin JWT con X-Actor-* falsificado");
  assert.ok(sinToken.headers.get("x-correlation-id"), "Gateway debe devolver X-Correlation-Id");

  // Token con algoritmo alg=none
  const fakeHeader = Buffer.from(JSON.stringify({ alg: "none", typ: "JWT" })).toString("base64url");
  const fakePayload = Buffer.from(
    JSON.stringify({ sub: crypto.randomUUID(), roles: ["DIRECCION"], exp: Math.floor(Date.now() / 1000) + 3600 })
  ).toString("base64url");
  const algNone = await httpJson(`${cfg.gatewayUrl}/api/v1/programas`, {
    token: `${fakeHeader}.${fakePayload}.firma`,
  });
  assertStatus(algNone, 401, "Gateway debe rechazar alg=none");

  // Token firmado con clave incorrecta
  const firmaInvalida = firmarJwtHs256(
    {
      sub: crypto.randomUUID(),
      iss: "ascenso-s1-identidad",
      aud: "ascenso-plataforma",
      roles: ["DIRECCION"],
      exp: Math.floor(Date.now() / 1000) + 3600,
    },
    "clave-totalmente-incorrecta-de-al-menos-32-caracteres"
  );
  const resFirmaMala = await httpJson(`${cfg.gatewayUrl}/api/v1/programas`, { token: firmaInvalida });
  assertStatus(resFirmaMala, 401, "Gateway debe rechazar JWT con firma inválida");
});

test("01.3 Gateway YARP bloquea estrictamente cualquier ruta /internal/* (ADR-02, ADR-11)", async () => {
  const rutasInternas = [
    ["POST", "/internal/v1/otp/validar-y-consumir"],
    ["GET", `/internal/v1/fondos/${crypto.randomUUID()}/disponibilidad`],
    ["POST", "/internal/v1/fondos/reservas"],
    ["GET", `/internal/v1/beneficios-persona/${crypto.randomUUID()}/vigentes`],
  ];

  for (const [method, ruta] of rutasInternas) {
    const res = await httpJson(`${cfg.gatewayUrl}${ruta}`, { method, body: method === "POST" ? {} : undefined });
    assertStatus(res, 403, `Gateway bloquea ${method} ${ruta}`);
  }
});

test("01.4 Fronteras privadas S1, S2 y S4: rechazan JWT de usuario final y scopes incorrectos (SEGURIDAD_INTERSERVICIOS a y b)", async () => {
  const now = Math.floor(Date.now() / 1000);

  // (a) Token de usuario final (con email/role) firmado incluso con la clave interna -> 403
  const tokenUsuarioFinal = firmarJwtHs256(
    {
      sub: crypto.randomUUID(),
      email: "postulante@ascenso.org",
      role: "POSTULANTE",
      scope: "otp.consumir fondos.reservar fondos.liberar fondos.consultar beneficios.consultar",
      exp: now + 3600,
    },
    cfg.internaSigningKey
  );

  // (b) Token M2M válido pero con scope insuficiente
  const tokenSoloConsultar = crearTokenM2M(cfg.internaSigningKey, "fondos.consultar");

  // Token M2M expirado
  const tokenExpirado = crearTokenM2M(cfg.internaSigningKey, "beneficios.consultar", { exp: now - 300 });

  // S1 /internal/v1/otp/validar-y-consumir
  const s1User = await httpJson(`${cfg.s1Url}/internal/v1/otp/validar-y-consumir`, {
    method: "POST",
    token: tokenUsuarioFinal,
    body: {
      usuarioId: crypto.randomUUID(),
      operacion: "CONFIRMAR_PAGO",
      recursoId: crypto.randomUUID(),
      challengeId: crypto.randomUUID(),
      codigo: "123456",
      operationId: crypto.randomUUID(),
    },
  });
  assertStatus(s1User, 403, "S1 internal OTP rechaza usuario final");

  const s1WrongScope = await httpJson(`${cfg.s1Url}/internal/v1/otp/validar-y-consumir`, {
    method: "POST",
    token: tokenSoloConsultar,
    body: {
      usuarioId: crypto.randomUUID(),
      operacion: "CONFIRMAR_PAGO",
      recursoId: crypto.randomUUID(),
      challengeId: crypto.randomUUID(),
      codigo: "123456",
      operationId: crypto.randomUUID(),
    },
  });
  assertStatus(s1WrongScope, 403, "S1 internal OTP rechaza scope incorrecto");

  // S2 /internal/v1/fondos/reservas/{id}/liberar sin scope fondos.liberar
  const s2WrongScope = await httpJson(`${cfg.s2Url}/internal/v1/fondos/reservas/${crypto.randomUUID()}/liberar`, {
    method: "POST",
    token: tokenSoloConsultar,
    body: { operationId: crypto.randomUUID(), motivo: "RECHAZO" },
  });
  assertStatus(s2WrongScope, 403, "S2 liberar reserva sin scope fondos.liberar -> 403");

  // S4 /internal/v1/beneficios-persona/{id}/vigentes
  const personaId = crypto.randomUUID();
  const s4User = await httpJson(`${cfg.s4Url}/internal/v1/beneficios-persona/${personaId}/vigentes`, {
    token: tokenUsuarioFinal,
  });
  assertStatus(s4User, 403, "S4 beneficios-persona rechaza usuario final");

  const s4Expirado = await httpJson(`${cfg.s4Url}/internal/v1/beneficios-persona/${personaId}/vigentes`, {
    token: tokenExpirado,
  });
  assertStatus(s4Expirado, 401, "S4 beneficios-persona rechaza token expirado");

  const tokenBeneficios = crearTokenM2M(cfg.internaSigningKey, "beneficios.consultar");
  const s4Ok = await httpJson(`${cfg.s4Url}/internal/v1/beneficios-persona/${personaId}/vigentes`, {
    token: tokenBeneficios,
  });
  assertStatus(s4Ok, 200, "S4 beneficios-persona acepta M2M válido con scope beneficios.consultar");
  assert.equal(s4Ok.json?.tieneBecaActiva, false);
});

test("01.5 PostgreSQL: triggers append-only RF-35 instalados en los 6 schemas (s1..s6)", () => {
  const pgContainer = process.env.E2E_PG_CONTAINER ?? "ascenso-postgres";
  const pgUser = process.env.POSTGRES_ADMIN_USER ?? "ascenso_admin";
  const pgDb = process.env.POSTGRES_DB ?? "ascenso";

  const sql = `
SELECT event_object_schema, COUNT(*) AS triggers
FROM information_schema.triggers
WHERE event_object_table = 'registro_decisiones'
  AND action_statement ILIKE '%impedir_modificacion_registro_decisiones%'
GROUP BY event_object_schema
ORDER BY event_object_schema;
`;
  const salida = execFileSync(
    "docker",
    ["exec", "-i", pgContainer, "psql", "-U", pgUser, "-d", pgDb, "-t", "-A", "-F", ","],
    { input: sql, encoding: "utf8" }
  ).trim();

  const encontrados = new Map(
    salida
      .split(/\r?\n/)
      .filter(Boolean)
      .map((l) => l.split(","))
      .map(([schema, count]) => [schema.trim(), Number.parseInt(count, 10)])
  );

  const esperados = [
    "s1_identidad",
    "s2_catalogo_fondos",
    "s3_postulacion_evaluacion",
    "s4_becas",
    "s5_seguimiento",
    "s6_comunicaciones",
  ];
  for (const s of esperados) {
    assert.ok(
      (encontrados.get(s) ?? 0) >= 1,
      `El schema '${s}' debe tener instalado el trigger append-only RF-35 sobre registro_decisiones.`
    );
  }
});
