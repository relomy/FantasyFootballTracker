import { defineConfig, loadEnv } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), "");
  // If VITE_API_BASE is set (e.g., in preview), we won't use proxy
  const apiBase = env.VITE_API_BASE;

  return {
    plugins: [react(), tailwindcss()],
    server: {
      port: 5173,
      proxy: apiBase
        ? undefined
        : {
            "/api": {
              target: "http://localhost:5059", // change if your API port differs
              changeOrigin: true,
            },
          },
    },
    resolve: {
      alias: {
        "@": "/src",
      },
    },
  };
});
