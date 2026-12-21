import { readdirSync, readFileSync, statSync } from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";

const SRC = path.resolve(__dirname, "..");

function archivos(dir: string): string[] {
  return readdirSync(dir).flatMap((nombre) => {
    const ruta = path.join(dir, nombre);
    if (statSync(ruta).isDirectory()) {
      return archivos(ruta);
    }
    return /\.(tsx|css)$/.test(nombre) ? [ruta] : [];
  });
}

/**
 * La interfaz debe escalar con el tamaño de letra de la persona: las medidas van en rem o em, no en px. Solo se
 * admiten líneas de 1 o 2 px (bordes y marcas), que deben seguir siendo nítidas.
 */
describe("unidades relativas", () => {
  it("no hay medidas mayores de 2 px en componentes ni estilos", () => {
    const encontradas = archivos(SRC).flatMap((archivo) =>
      readFileSync(archivo, "utf-8")
        .split("\n")
        .flatMap((linea, i) =>
          [...linea.matchAll(/(\d+(?:\.\d+)?)px/g)]
            .filter((m) => Number(m[1]) > 2 && !linea.trimStart().startsWith("*") && !linea.trimStart().startsWith("//"))
            .map((m) => `${path.relative(SRC, archivo)}:${i + 1} ${m[0]}`)
        )
    );

    expect(encontradas).toEqual([]);
  });
});
