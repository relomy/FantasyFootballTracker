import { defineConfig, loadEnv } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import { mockApi } from "./src/mock/plugin.ts";

export default defineConfig(({ command, mode }) => {
  const env = loadEnv(mode, process.cwd(), "");
  // If VITE_API_BASE is set (e.g., in preview), we won't use proxy
  const apiBase = env.VITE_API_BASE;
  // Mock-data mode (`vite --mode mock`, see .env.mock): the dev server answers /api/* from
  // src/mock fixtures. The app must call it same-origin, so an API base would bypass the mocks.
  const useMock = env.VITE_USE_MOCK === "true";
  // A build must never come from mock mode, so a mock build cannot be produced or deployed.
  if (useMock && command === "build") {
    throw new Error(
      "VITE_USE_MOCK=true cannot be used with `vite build`; unset it (mock mode is dev-server only)",
    );
  }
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
