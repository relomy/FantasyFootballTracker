import { defineConfig, loadEnv } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import { mockApi } from "./src/mock/plugin";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), "");
  // If VITE_API_BASE is set (e.g., in preview), we won't use proxy
  const apiBase = env.VITE_API_BASE;
  // Mock-data mode (`vite --mode mock`, see .env.mock): the dev server answers /api/* from
  // src/mock fixtures. The app must call it same-origin, so an API base would bypass the mocks.
  const useMock = env.VITE_USE_MOCK === "true";
  if (useMock && apiBase) {
    throw new Error(
      `VITE_USE_MOCK=true needs an empty VITE_API_BASE, but it is "${apiBase}"`,
    );
  }
  // Extra hosts (comma-separated), e.g. the tailnet name from the host config file. Unset adds
  // none. `vite preview` inherits server.allowedHosts.
  const allowedHosts = (env.WEB_ALLOWED_HOSTS ?? "")
    .split(",")
    .map((host) => host.trim())
    .filter((host) => host !== "");

  return {
    plugins: [react(), tailwindcss(), ...(useMock ? [mockApi()] : [])],
    server: {
      port: 5173,
      allowedHosts,
      proxy:
        apiBase || useMock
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
