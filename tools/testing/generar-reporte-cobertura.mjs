#!/usr/bin/env node
/**
 * Consolida reportes de cobertura Cobertura XML (.NET Coverlet) y JSON/Cobertura de Vitest (frontend),
 * además de resultados TRX (.NET), generando un reporte ejecutivo en Markdown y JSON en artifacts/test-reports/.
 *
 * Uso:
 *   node tools/testing/generar-reporte-cobertura.mjs --dir artifacts/test-reports
 */

import fs from "node:fs";
import path from "node:path";

const args = process.argv.slice(2);
const dirIdx = args.indexOf("--dir");
const reportDir = dirIdx >= 0 && args[dirIdx + 1]
  ? path.resolve(args[dirIdx + 1])
  : path.resolve("artifacts/test-reports");

function walk(dir, predicate, out = []) {
  if (!fs.existsSync(dir)) return out;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walk(full, predicate, out);
    } else if (predicate(full, entry.name)) {
      out.push(full);
    }
  }
  return out;
}

function parseAttr(tag, name) {
  const m = new RegExp(`\\b${name}="([^"]*)"`).exec(tag);
  return m ? m[1] : null;
}

function parseCoberturaPackages(xml) {
  const packages = new Map();
  const pkgRegex = /<package\b([^>]*)>/g;
  let match;
  while ((match = pkgRegex.exec(xml)) !== null) {
    const attrs = match[1];
    const name = parseAttr(attrs, "name");
    if (!name || name.endsWith("Tests")) continue;
    const lineRate = Number.parseFloat(parseAttr(attrs, "line-rate") ?? "NaN");
    const branchRate = Number.parseFloat(parseAttr(attrs, "branch-rate") ?? "NaN");

    // También contamos líneas válidas/cubiertas dentro de ese bloque de paquete para agregación exacta.
    const pkgStart = match.index + match[0].length;
    const pkgEnd = xml.indexOf("</package>", pkgStart);
    const block = pkgEnd > pkgStart ? xml.slice(pkgStart, pkgEnd) : "";

    const lines = new Map();
    const fileRegex = /<class\b[^>]*filename="([^"]+)"[^>]*>([\s\S]*?)<\/class>/g;
    let cMatch;
    while ((cMatch = fileRegex.exec(block)) !== null) {
      const filename = cMatch[1];
      const classBody = cMatch[2];
      const lineRegex = /<line\b([^>]*)\/>/g;
      let lMatch;
      while ((lMatch = lineRegex.exec(classBody)) !== null) {
        const num = parseAttr(lMatch[1], "number");
        const hits = Number.parseInt(parseAttr(lMatch[1], "hits") ?? "0", 10);
        if (!num) continue;
        const key = `${filename}:${num}`;
        const prev = lines.get(key) ?? 0;
        lines.set(key, Math.max(prev, hits));
      }
    }

    const existing = packages.get(name) ?? { name, lines: new Map(), branchRates: [], lineRates: [] };
    for (const [k, hits] of lines.entries()) {
      existing.lines.set(k, Math.max(existing.lines.get(k) ?? 0, hits));
    }
    if (Number.isFinite(lineRate)) existing.lineRates.push(lineRate);
    if (Number.isFinite(branchRate)) existing.branchRates.push(branchRate);
    packages.set(name, existing);
  }
  return packages;
}

function mergePackages(target, source) {
  for (const [name, pkg] of source.entries()) {
    const cur = target.get(name) ?? { name, lines: new Map(), branchRates: [], lineRates: [] };
    for (const [k, hits] of pkg.lines.entries()) {
      cur.lines.set(k, Math.max(cur.lines.get(k) ?? 0, hits));
    }
    cur.branchRates.push(...pkg.branchRates);
    cur.lineRates.push(...pkg.lineRates);
    target.set(name, cur);
  }
}

function parseTrxFiles(trxFiles) {
  const results = [];
  for (const file of trxFiles) {
    const xml = fs.readFileSync(file, "utf8");
    const countersMatch = /<Counters\b([^>]*)\/>/.exec(xml);
    if (!countersMatch) continue;
    const attrs = countersMatch[1];
    results.push({
      archivo: path.basename(file),
      total: Number.parseInt(parseAttr(attrs, "total") ?? "0", 10),
      executed: Number.parseInt(parseAttr(attrs, "executed") ?? "0", 10),
      passed: Number.parseInt(parseAttr(attrs, "passed") ?? "0", 10),
      failed: Number.parseInt(parseAttr(attrs, "failed") ?? "0", 10),
      skipped: Number.parseInt(parseAttr(attrs, "notExecuted") ?? "0", 10),
    });
  }
  return results.sort((a, b) => a.archivo.localeCompare(b.archivo));
}

function parseFrontendCoverage(dir) {
  const summaryPath = path.join(dir, "frontend-coverage", "coverage-summary.json");
  if (!fs.existsSync(summaryPath)) return null;
  try {
    const data = JSON.parse(fs.readFileSync(summaryPath, "utf8"));
    return data.total ?? null;
  } catch {
    return null;
  }
}

function fmtPct(num, den) {
  if (!den) return "N/A";
  return `${((num / den) * 100).toFixed(2)}%`;
}

const coberturaFiles = walk(reportDir, (_full, name) => name === "coverage.cobertura.xml");
const trxFiles = walk(reportDir, (_full, name) => name.endsWith(".trx"));

const allPackages = new Map();
for (const f of coberturaFiles) {
  const xml = fs.readFileSync(f, "utf8");
  mergePackages(allPackages, parseCoberturaPackages(xml));
}

const rows = [];
let totalLines = 0;
let coveredLines = 0;

for (const pkg of [...allPackages.values()].sort((a, b) => a.name.localeCompare(b.name))) {
  const valid = pkg.lines.size;
  let cov = 0;
  for (const hits of pkg.lines.values()) {
    if (hits > 0) cov++;
  }
  totalLines += valid;
  coveredLines += cov;
  const pct = valid > 0 ? (cov / valid) * 100 : 0;
  rows.push({
    ensamblado: pkg.name,
    lineasCubiertas: cov,
    lineasValidas: valid,
    porcentajeLineas: Number(pct.toFixed(2)),
  });
}

// Agrupar por servicio/módulo
const moduleGroups = new Map();
function moduleOf(assembly) {
  if (assembly.startsWith("Ascenso.S1.")) return "S1 · Identidad y Acceso";
  if (assembly.startsWith("Ascenso.S2.")) return "S2 · Catálogo y Fondos";
  if (assembly.startsWith("Ascenso.S3.")) return "S3 · Postulación y Evaluación";
  if (assembly.startsWith("Ascenso.S4.")) return "S4 · Gestión de Becas";
  if (assembly.startsWith("Ascenso.S5.")) return "S5 · Seguimiento Académico";
  if (assembly.startsWith("Ascenso.S6.")) return "S6 · Comunicaciones y Reportería";
  if (assembly.startsWith("Ascenso.Gateway")) return "Gateway · YARP";
  return "Building Blocks (SharedKernel/Contracts/Outbox)";
}

for (const r of rows) {
  const mod = moduleOf(r.ensamblado);
  const g = moduleGroups.get(mod) ?? { modulo: mod, cubiertas: 0, validas: 0 };
  g.cubiertas += r.lineasCubiertas;
  g.validas += r.lineasValidas;
  moduleGroups.set(mod, g);
}

const trxSummary = parseTrxFiles(trxFiles);
const feCov = parseFrontendCoverage(reportDir);

const nowIso = new Date().toISOString();
const md = [];
md.push("# Reporte Consolidado de Pruebas y Cobertura — ASCENSO");
md.push("");
md.push(`> Generado automáticamente el \`${nowIso}\`.`);
md.push("");

if (trxSummary.length > 0) {
  const sumTotal = trxSummary.reduce((a, x) => a + x.total, 0);
  const sumPassed = trxSummary.reduce((a, x) => a + x.passed, 0);
  const sumFailed = trxSummary.reduce((a, x) => a + x.failed, 0);
  const sumSkipped = trxSummary.reduce((a, x) => a + x.skipped, 0);
  md.push("## 1. Resultados de Ejecución (.NET TRX)");
  md.push("");
  md.push(`- **Total:** ${sumTotal} · **Superadas:** ${sumPassed} · **Fallidas:** ${sumFailed} · **Omitidas:** ${sumSkipped}`);
  md.push("");
  md.push("| Suite (.trx) | Total | Superadas | Fallidas | Omitidas |");
  md.push("|---|---:|---:|---:|---:|");
  for (const t of trxSummary) {
    md.push(`| \`${t.archivo}\` | ${t.total} | ${t.passed} | ${t.failed} | ${t.skipped} |`);
  }
  md.push("");
}

md.push("## 2. Cobertura de Código Backend (.NET 10 · Coverlet)");
md.push("");
if (rows.length === 0) {
  md.push("_No se encontraron archivos `coverage.cobertura.xml` en este directorio._");
} else {
  md.push(`**Cobertura global de líneas (sin migraciones EF ni boilerplate):** **${fmtPct(coveredLines, totalLines)}** (${coveredLines} / ${totalLines} líneas).`);
  md.push("");
  md.push("### Resumen por módulo");
  md.push("");
  md.push("| Módulo | Líneas cubiertas | Líneas válidas | Cobertura |");
  md.push("|---|---:|---:|---:|");
  for (const g of [...moduleGroups.values()].sort((a, b) => a.modulo.localeCompare(b.modulo))) {
    md.push(`| ${g.modulo} | ${g.cubiertas} | ${g.validas} | **${fmtPct(g.cubiertas, g.validas)}** |`);
  }
  md.push("");
  md.push("### Detalle por ensamblado");
  md.push("");
  md.push("| Ensamblado | Líneas cubiertas | Líneas válidas | Cobertura |");
  md.push("|---|---:|---:|---:|");
  for (const r of rows) {
    md.push(`| \`${r.ensamblado}\` | ${r.lineasCubiertas} | ${r.lineasValidas} | ${r.porcentajeLineas.toFixed(2)}% |`);
  }
}
md.push("");

if (feCov) {
  md.push("## 3. Cobertura de Código Frontend (Next.js / Vitest)");
  md.push("");
  md.push("| Métrica | Cubierto | Total | Porcentaje |");
  md.push("|---|---:|---:|---:|");
  for (const [k, label] of [["lines", "Líneas"], ["statements", "Sentencias"], ["functions", "Funciones"], ["branches", "Ramas"]]) {
    const m = feCov[k];
    if (m) md.push(`| ${label} | ${m.covered} | ${m.total} | **${Number(m.pct).toFixed(2)}%** |`);
  }
  md.push("");
}

fs.mkdirSync(reportDir, { recursive: true });
const mdPath = path.join(reportDir, "resumen-cobertura.md");
const jsonPath = path.join(reportDir, "resumen-cobertura.json");

fs.writeFileSync(mdPath, md.join("\n"), "utf8");
fs.writeFileSync(
  jsonPath,
  JSON.stringify(
    {
      generadoEnUtc: nowIso,
      trx: trxSummary,
      backend: {
        lineasCubiertas: coveredLines,
        lineasValidas: totalLines,
        porcentajeLineas: totalLines > 0 ? Number(((coveredLines / totalLines) * 100).toFixed(2)) : 0,
        modulos: [...moduleGroups.values()],
        ensamblados: rows,
      },
      frontend: feCov,
    },
    null,
    2
  ),
  "utf8"
);

console.log(`Reporte consolidado generado en:\n  - ${mdPath}\n  - ${jsonPath}`);
if (totalLines > 0) {
  console.log(`Cobertura global .NET: ${fmtPct(coveredLines, totalLines)} (${coveredLines}/${totalLines} líneas)`);
}
if (feCov?.lines) {
  console.log(`Cobertura Frontend (líneas): ${Number(feCov.lines.pct).toFixed(2)}% (${feCov.lines.covered}/${feCov.lines.total})`);
}
