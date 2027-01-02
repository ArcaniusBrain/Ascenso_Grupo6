#!/usr/bin/env node
/**
 * Bootstrap idempotente del entorno E2E (Keycloak + S1 PostgreSQL).
 * Asegura la existencia del usuario semilla de DIRECCION (direccion.e2e@ascenso.org)
 * y sincroniza a laura.coordinadora@ascenso.org en s1_identidad.usuarios para poder
 * ejecutar flujos E2E completos con login real + 2FA real vía Mailpit.
 */

import crypto from "node:crypto";
import { execFileSync } from "node:child_process";

const KEYCLOAK_URL = (process.env.E2E_KEYCLOAK_URL ?? "http://127.0.0.1:8085").replace(/\/$/, "");
const KEYCLOAK_ADMIN = process.env.KEYCLOAK_ADMIN ?? "admin";
const KEYCLOAK_ADMIN_PASSWORD = process.env.KEYCLOAK_ADMIN_PASSWORD ?? "dev_change_me";
const PG_CONTAINER = process.env.E2E_PG_CONTAINER ?? "ascenso-postgres";
const PG_USER = process.env.POSTGRES_ADMIN_USER ?? "ascenso_admin";
const PG_DB = process.env.POSTGRES_DB ?? "ascenso";

export const E2E_USERS = {
  direccion: {
    id: "11111111-1111-4111-8111-111111111101",
    cedula: "V-10000001",
    nombre: "Elena Directora E2E",
    correo: "direccion.e2e@ascenso.org",
    telefono: "+584140000001",
    password: process.env.E2E_DIRECCION_PASSWORD ?? "AscensoE2E2026!",
    tipoNombre: "DIRECCION",
    keycloakRole: "direccion",
  },
  coordinador: {
    id: "11111111-1111-4111-8111-111111111102",
    cedula: "V-10000002",
    nombre: "Laura Coordinadora",
    correo: "laura.coordinadora@ascenso.org",
    telefono: "+584140000002",
    password: process.env.E2E_COORDINADOR_PASSWORD ?? "AscensoDev2026!",
    tipoNombre: "COORDINADOR",
    keycloakRole: "coordinador",
  },
};

function base64Url(buf) {
  return Buffer.from(buf).toString("base64url");
}

export function firmarJwtHs256(payload, signingKey) {
  const header = base64Url(JSON.stringify({ alg: "HS256", typ: "JWT" }));
  const body = base64Url(JSON.stringify(payload));
  const sig = crypto.createHmac("sha256", signingKey).update(`${header}.${body}`).digest("base64url");
  return `${header}.${body}.${sig}`;
}

async function obtenerAdminTokenKeycloak() {
  const url = `${KEYCLOAK_URL}/realms/master/protocol/openid-connect/token`;
  const form = new URLSearchParams({
    grant_type: "password",
    client_id: "admin-cli",
    username: KEYCLOAK_ADMIN,
    password: KEYCLOAK_ADMIN_PASSWORD,
  });
  const res = await fetch(url, { method: "POST", body: form });
  if (!res.ok) {
    throw new Error(`No se pudo autenticar admin en Keycloak (${res.status}): ${await res.text()}`);
  }
  const data = await res.json();
  return data.access_token;
}

async function asegurarUsuarioKeycloak(token, usuario) {
  const headers = { Authorization: `Bearer ${token}`, "Content-Type": "application/json" };
  const searchUrl = `${KEYCLOAK_URL}/admin/realms/ascenso/users?username=${encodeURIComponent(usuario.correo)}&exact=true`;
  const searchRes = await fetch(searchUrl, { headers });
  if (!searchRes.ok) {
    throw new Error(`Error consultando usuario ${usuario.correo} en Keycloak (${searchRes.status}).`);
  }
  const existentes = await searchRes.json();
  let kcId = existentes[0]?.id ?? null;

  if (!kcId) {
    const [firstName, ...rest] = usuario.nombre.split(" ");
    const createRes = await fetch(`${KEYCLOAK_URL}/admin/realms/ascenso/users`, {
      method: "POST",
      headers,
      body: JSON.stringify({
        username: usuario.correo,
        email: usuario.correo,
        firstName,
        lastName: rest.join(" ") || "E2E",
        enabled: true,
        emailVerified: true,
        credentials: [{ type: "password", value: usuario.password, temporary: false }],
      }),
    });
    if (!createRes.ok && createRes.status !== 409) {
      throw new Error(`No se pudo crear usuario ${usuario.correo} en Keycloak (${createRes.status}): ${await createRes.text()}`);
    }
    const recheck = await (await fetch(searchUrl, { headers })).json();
    kcId = recheck[0]?.id;
    if (!kcId) throw new Error(`No se encontró ID de Keycloak para ${usuario.correo} tras crearlo.`);
  }

  // Asegurar rol de realm
  const roleRes = await fetch(`${KEYCLOAK_URL}/admin/realms/ascenso/roles/${encodeURIComponent(usuario.keycloakRole)}`, { headers });
  if (roleRes.ok) {
    const roleObj = await roleRes.json();
    await fetch(`${KEYCLOAK_URL}/admin/realms/ascenso/users/${kcId}/role-mappings/realm`, {
      method: "POST",
      headers,
      body: JSON.stringify([{ id: roleObj.id, name: roleObj.name }]),
    });
  }

  return kcId;
}

function ejecutarPsql(sql) {
  return execFileSync(
    "docker",
    ["exec", "-i", PG_CONTAINER, "psql", "-U", PG_USER, "-d", PG_DB, "-v", "ON_ERROR_STOP=1", "-q"],
    { input: sql, encoding: "utf8" }
  );
}

async function main() {
  const token = await obtenerAdminTokenKeycloak();
  for (const key of Object.keys(E2E_USERS)) {
    const u = E2E_USERS[key];
    const kcId = await asegurarUsuarioKeycloak(token, u);
    const sello = crypto.randomUUID();
    const sql = `
DO $$
DECLARE
    v_tipo_id uuid;
BEGIN
    SELECT id INTO v_tipo_id
    FROM s1_identidad.tipos_usuario
    WHERE nombre_normalizado = '${u.tipoNombre}'
    LIMIT 1;

    IF v_tipo_id IS NULL THEN
        RAISE EXCEPTION 'No existe tipo predefinido % en s1_identidad.tipos_usuario. Ejecuta deploy/migrar-bd.ps1 primero.', '${u.tipoNombre}';
    END IF;

    INSERT INTO s1_identidad.usuarios (
        id, cedula, nombre_completo, correo, telefono,
        canal_preferido, estado, es_evaluador_externo, universidad_id,
        keycloak_user_id, sello_seguridad, bloqueado_2fa_hasta_utc,
        version, tipo_usuario_ids_json
    )
    VALUES (
        '${u.id}', '${u.cedula}', '${u.nombre}', '${u.correo}', '${u.telefono}',
        'CORREO', 'ACTIVO', false, NULL,
        '${kcId}', '${sello}', NULL,
        1, json_build_array(v_tipo_id)::text
    )
    ON CONFLICT (correo) DO UPDATE
        SET keycloak_user_id = EXCLUDED.keycloak_user_id,
            estado = 'ACTIVO';
END $$;
`;
    ejecutarPsql(sql);
    console.log(`[bootstrap-e2e] Usuario '${u.correo}' (${u.tipoNombre}) listo (kcId=${kcId}).`);
  }
}

if (import.meta.url === `file://${process.argv[1].replace(/\\/g, "/")}` || process.argv[1]?.endsWith("bootstrap-e2e.mjs")) {
  main().catch((err) => {
    console.error("[bootstrap-e2e] ERROR:", err);
    process.exit(1);
  });
}
