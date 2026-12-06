import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import { fileURLToPath } from "node:url";

// Standalone Vitest config so the tailwind/proxy dev setup in vite.config.ts stays out of the test
// run. Mirrors the "@" -> src alias and jsdom environment the components expect. The "config"
// project tests vite.config.ts itself; it needs node, because Vite's esbuild breaks under jsdom.
export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },
  test: {
    projects: [
      {
        extends: true,
        test: {
          name: "app",
          include: ["src/**/*.test.{ts,tsx}"],
          environment: "jsdom",
          globals: true,
          setupFiles: ["./src/test/setup.ts"],
          css: false,
        },
      },
      {
        test: {
          name: "config",
          include: ["vite.config.test.ts"],
          environment: "node",
        },
      },
      {
        test: {
          name: "scripts",
          include: ["scripts/*.test.mjs"],
          environment: "node",
        },
      },
      {
        test: {
          name: "lint-rules",
          include: ["lint-rules/*.test.js"],
          environment: "node",
        },
      },
    ],
  },
});
