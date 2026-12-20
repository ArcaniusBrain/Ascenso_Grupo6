import { describe, expect, it } from "vitest";
import {
  armarRutaEvento,
  armarRutaLineaTiempo,
  hrefEvento,
  hrefLineaTiempo,
  leerPagina,
} from "@/lib/linea-tiempo/consulta";
import { armarPaginacion, textoCantidadEventos } from "@/lib/linea-tiempo/paginacion";

describe("consulta de la línea de tiempo", () => {
  it("lee la página de la dirección y trata un valor inválido como la primera", () => {
    expect(leerPagina("3")).toBe(3);
    expect(leerPagina(undefined)).toBe(1);
    expect(leerPagina("0")).toBe(1);
    expect(leerPagina("-2")).toBe(1);
    expect(leerPagina("abc")).toBe(1);
    expect(leerPagina("2.5")).toBe(1);
    expect(leerPagina(["4", "5"])).toBe(4);
  });

  it("arma la ruta de S6 con la paginación y el orden", () => {
    expect(armarRutaLineaTiempo("b1")).toBe("/api/v1/lineas-tiempo/becas/b1");
    expect(armarRutaLineaTiempo("b1", { orden: "desc", tamanoPagina: 4 })).toBe(
      "/api/v1/lineas-tiempo/becas/b1?tamanoPagina=4&orden=desc"
    );
    expect(armarRutaLineaTiempo("b1", { pagina: 2, tamanoPagina: 50 })).toBe(
      "/api/v1/lineas-tiempo/becas/b1?pagina=2&tamanoPagina=50"
    );
    expect(armarRutaEvento("b1", "e/1")).toBe("/api/v1/lineas-tiempo/becas/b1/eventos/e%2F1");
  });

  it("las direcciones de la plataforma conservan la página solo si no es la primera", () => {
    expect(hrefLineaTiempo("b1")).toBe("/becas/b1/linea-tiempo");
    expect(hrefLineaTiempo("b1", 2)).toBe("/becas/b1/linea-tiempo?pagina=2");
    expect(hrefEvento("b1", "e1")).toBe("/becas/b1/linea-tiempo/e1");
    expect(hrefEvento("b1", "e1", 3)).toBe("/becas/b1/linea-tiempo/e1?pagina=3");
  });
});

describe("paginación de la vista completa", () => {
  const href = (p: number) => hrefLineaTiempo("b1", p);

  it("Escenario 1: siete eventos en orden cronológico en una sola página, sin control de páginas", () => {
    expect(armarPaginacion(7, 1, 50, href)).toBeNull();
    expect(armarPaginacion(0, 1, 50, href)).toBeNull();
    expect(textoCantidadEventos(7)).toBe("7 eventos");
    expect(textoCantidadEventos(1)).toBe("1 evento");
  });

  it("con 120 eventos ofrece anterior y siguiente y dice en qué página está", () => {
    const primera = armarPaginacion(120, 1, 50, href);
    expect(primera).toMatchObject({ texto: "Página 1 de 3", textoTotal: "120 eventos", anterior: null });
    expect(primera?.siguiente).toBe("/becas/b1/linea-tiempo?pagina=2");

    const segunda = armarPaginacion(120, 2, 50, href);
    expect(segunda?.anterior).toBe("/becas/b1/linea-tiempo");
    expect(segunda?.siguiente).toBe("/becas/b1/linea-tiempo?pagina=3");

    const ultima = armarPaginacion(120, 3, 50, href);
    expect(ultima?.siguiente).toBeNull();
  });

  it("una página fuera de rango vuelve a la última que existe", () => {
    const fuera = armarPaginacion(120, 999, 50, href);
    expect(fuera?.anterior).toBe("/becas/b1/linea-tiempo?pagina=3");
    expect(fuera?.siguiente).toBeNull();
  });
});
