import path from "node:path";
import { defineConfig } from "vitest/config";

export default defineConfig({
  // Los componentes se prueban pintándolos a HTML con react-dom/server (sin jsdom).
  esbuild: { jsx: "automatic" },
  test: {
    environment: "node",
    include: ["src/**/*.test.ts"],
  },
  resolve: {
    alias: {
      "@": path.resolve(__dirname, "src"),
    },
  },
});
