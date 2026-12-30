import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

const find = (path: string) => fileURLToPath(new URL(path, import.meta.url));

export default defineConfig({
  plugins: [react()],
  resolve: { alias: { "@config": find("../../config"), "@": find("src") } },
  server: {
    port: Number(process.env.PORT ?? 5173),
    strictPort: true,
    fs: { allow: [find("."), find("../../config")] },
  },
  build: { sourcemap: false, target: "es2023" },
  test: {
    environment: "jsdom",
    setupFiles: ["src/testing/setup.ts"],
    include: ["{src,tools}/**/*.test.{ts,tsx}"],
    restoreMocks: true,
    css: true,
    coverage: {
      include: ["src/**/*.{ts,tsx}"],
      exclude: ["src/testing/**", "src/main.tsx", "src/**/*.test.*"],
      thresholds: { lines: 90 },
    },
  },
});
