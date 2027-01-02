#!/usr/bin/env node
/**
 * Runner de la suite E2E Full-Stack y Seguridad de ASCENSO.
 * Ejecuta tests/e2e/*.test.mjs usando `node --test` y escribe un resumen en artifacts/test-reports/e2e-resultado.md.
 */

import { spawnSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const testDir = path.join(repoRoot, "tests", "e2e");
const reportDir = path.join(repoRoot, "artifacts", "test-reports");
fs.mkdirSync(reportDir, { recursive: true });

const archivos = fs
  .readdirSync(testDir)
  .filter((f) => f.endsWith(".test.mjs"))
  .sort()
  .map((f) => path.join(testDir, f));

console.log(`[e2e] Ejecutando ${archivos.length} suites contra el stack vivo...`);
const inicio = Date.now();
const res = spawnSync(process.execPath, ["--test", "--test-reporter=spec", ...archivos], {
  cwd: repoRoot,
  encoding: "utf8",
  stdio: ["inherit", "pipe", "pipe"],
});

process.stdout.write(res.stdout ?? "");
process.stderr.write(res.stderr ?? "");

const duracion = ((Date.now() - inicio) / 1000).toFixed(2);
const estado = res.status === 0 ? "PASS" : "FAIL";
const md = [
  "# Resultado de Pruebas E2E Full-Stack — ASCENSO",
  "",
  `- **Fecha:** \`${new Date().toISOString()}\``,
  `- **Estado:** **${estado}**`,
  `- **Duración:** ${duracion}s`,
  `- **Suites:** ${archivos.map((a) => `\`${path.basename(a)}\``).join(", ")}`,
  "",
  "## Salida detallada",
  "",
  "```text",
  (res.stdout ?? "").trim(),
  (res.stderr ?? "").trim(),
  "```",
  "",
].join("\n");

const outFile = path.join(reportDir, "e2e-resultado.md");
fs.writeFileSync(outFile, md, "utf8");
console.log(`[e2e] Reporte guardado en ${outFile}`);

process.exit(res.status ?? 1);
