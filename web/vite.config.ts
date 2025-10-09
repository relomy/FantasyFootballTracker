// vite.config.ts
import { defineConfig, loadEnv } from "vite";
import react from "@vitejs/plugin-react";
import tailwind from "@tailwindcss/vite";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), "");
  const apiBase = env.VITE_API_BASE;

  return {
    plugins: [react(), tailwind()], // ← add this
    server: {
      port: 5173,
      proxy: apiBase
        ? undefined
        : {
            "/api": { target: "http://localhost:5059", changeOrigin: true },
          },
    },
    resolve: { alias: { "@": "/src" } },
  };
});
