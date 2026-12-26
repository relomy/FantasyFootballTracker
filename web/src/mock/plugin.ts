// Vite dev-server plugin for mock-data mode (VITE_USE_MOCK=true, see vite.config.ts): answers
// /api/* from the checked-in fixtures, so the UI runs with no backend and no credentials. It
// applies to `vite` (serve) only; a production build never contains it.
import type { Plugin } from "vite";
import { mockResponse } from "./routes.ts";

export const MOCK_PLUGIN_NAME = "fft-mock-api";

export function mockApi(): Plugin {
  return {
    name: MOCK_PLUGIN_NAME,
    apply: "serve",
    configureServer(server) {
      server.middlewares.use("/api", (req, res) => {
        const { status, body } = mockResponse(
          req.method ?? "GET",
          req.originalUrl ?? req.url ?? "/",
        );
        res.statusCode = status;
        res.setHeader(
          "content-type",
          status < 400 ? "application/json" : "application/problem+json",
        );
        res.end(JSON.stringify(body));
      });
    },
  };
}
