import { expect, test } from "@playwright/test";

const MAILPIT_URL = (process.env.E2E_MAILPIT_URL ?? "http://127.0.0.1:8025").replace(/\/$/, "");
const DIRECCION_CORREO = process.env.E2E_DIRECCION_CORREO ?? "direccion.e2e@ascenso.org";
const DIRECCION_PASSWORD = process.env.E2E_DIRECCION_PASSWORD ?? "AscensoE2E2026!";

interface MailpitMensajeResumen {
  ID: string;
  Created: string;
  Subject?: string;
  To?: Array<{ Address?: string }>;
}

async function esperarCodigoMailpit(correo: string, desdeMs: number, timeoutMs = 20_000): Promise<string> {
  const objetivo = correo.toLowerCase();
  const limite = Date.now() + timeoutMs;

  while (Date.now() < limite) {
    const res = await fetch(`${MAILPIT_URL}/api/v1/messages?limit=30`);
    if (res.ok) {
      const data = (await res.json()) as { messages?: MailpitMensajeResumen[] };
      for (const msg of data.messages ?? []) {
        const createdMs = Date.parse(msg.Created);
        if (Number.isFinite(createdMs) && createdMs < desdeMs - 5000) {
          continue;
        }
        const destinos = (msg.To ?? []).map((t) => (t.Address ?? "").toLowerCase());
        if (!destinos.includes(objetivo)) {
          continue;
        }
        const detRes = await fetch(`${MAILPIT_URL}/api/v1/message/${msg.ID}`);
        if (!detRes.ok) continue;
        const det = (await detRes.json()) as { Text?: string; HTML?: string };
        const match = /\b(\d{6})\b/.exec(`${det.Text ?? ""}\n${det.HTML ?? ""}`);
        if (match) {
          return match[1];
        }
      }
    }
    await new Promise((r) => setTimeout(r, 400));
  }

  throw new Error(`No llegó un código de 6 dígitos en Mailpit para ${correo} en ${timeoutMs}ms.`);
}

test.describe("ASCENSO Frontend E2E — Autenticación 2FA, seguridad BFF y smoke por módulos", () => {
  test("redirige rutas protegidas hacia /login cuando no hay sesión", async ({ page }) => {
    for (const ruta of ["/inicio", "/programas", "/usuarios", "/indicadores"]) {
      await page.goto(ruta);
      await expect(page).toHaveURL(/\/login/);
    }
  });

  test("valida campos obligatorios en /login", async ({ page }) => {
    await page.goto("/login");
    await page.getByRole("button", { name: "Ingresar" }).click();
    await expect(page.getByText("Ingresa tu correo electrónico y contraseña.")).toBeVisible();
  });

  test("el BFF rechaza intentos de invocar rutas /internal/* desde el navegador", async ({ request }) => {
    const res = await request.post("/api/bff/internal/v1/otp/validar-y-consumir", {
      data: {},
    });
    expect([401, 403, 404]).toContain(res.status());
  });

  test("inicia sesión con 2FA real vía Mailpit y recorre módulos principales sin errores 5xx ni excepciones", async ({
    page,
  }) => {
    const erroresPagina: string[] = [];
    const respuestas5xx: string[] = [];

    page.on("pageerror", (err) => erroresPagina.push(err.message));
    page.on("response", (resp) => {
      if (resp.status() >= 500) {
        respuestas5xx.push(`${resp.status()} ${resp.url()}`);
      }
    });

    await page.goto("/login");
    const inicioLogin = Date.now();

    await page.getByLabel("Correo electrónico").fill(DIRECCION_CORREO);
    await page.getByLabel("Contraseña").fill(DIRECCION_PASSWORD);
    await page.getByRole("button", { name: "Ingresar" }).click();

    await expect(page).toHaveURL(/\/verificacion/);
    await expect(page.getByRole("heading", { name: /Verificación/i })).toBeVisible();

    const codigo = await esperarCodigoMailpit(DIRECCION_CORREO, inicioLogin);
    for (let i = 0; i < 6; i++) {
      await page.getByLabel(`Dígito ${i + 1} de 6`).fill(codigo[i]);
    }

    await page.getByRole("button", { name: "Verificar e ingresar" }).click();
    await expect(page).toHaveURL(/\/inicio/);

    const modulosDireccion = [
      "/programas",
      "/universidades",
      "/donantes",
      "/calendario",
      "/convocatorias",
      "/usuarios",
      "/estado-financiero",
      "/reporte-institucional",
      "/reportes-impacto",
      "/indicadores",
      "/notificaciones",
      "/consultas",
      "/auditoria",
    ];

    for (const ruta of modulosDireccion) {
      const resp = await page.goto(ruta, { waitUntil: "domcontentloaded" });
      expect(resp?.status() ?? 500, `Ruta ${ruta} no debe devolver 5xx`).toBeLessThan(500);
      await expect(page).not.toHaveURL(/\/login/);
    }

    expect(erroresPagina, `Errores JS no controlados: ${erroresPagina.join(" | ")}`).toEqual([]);
    expect(respuestas5xx, `Respuestas HTTP 5xx: ${respuestas5xx.join(" | ")}`).toEqual([]);
  });
});
