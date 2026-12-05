import { defineConfig, loadEnv } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), "");
  // If VITE_API_BASE is set (e.g., in preview), we won't use proxy
  const apiBase = env.VITE_API_BASE;
  // Extra hosts (comma-separated), e.g. the tailnet name from the host config file. Unset adds
  // none. `vite preview` inherits server.allowedHosts.
  const allowedHosts = (env.WEB_ALLOWED_HOSTS ?? "")
    .split(",")
    .map((host) => host.trim())
    .filter((host) => host !== "");

  return {
    plugins: [react(), tailwindcss()],
    server: {
      port: 5173,
      allowedHosts,
      proxy: apiBase
        ? undefined
        : {
            "/api": {
              target: "http://localhost:5231",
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
