import { afterEach, describe, expect, it, vi } from "vitest";
import type { UserConfig } from "vite";
import viteConfig from "./vite.config";

async function resolveConfig(): Promise<UserConfig> {
  if (typeof viteConfig !== "function")
    throw new Error("vite.config.ts must export a function");
  return viteConfig({ command: "serve", mode: "test" });
}

describe("vite config allowed hosts", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it("adds no extra allowed hosts when WEB_ALLOWED_HOSTS is unset", async () => {
    vi.stubEnv("WEB_ALLOWED_HOSTS", undefined);

    const config = await resolveConfig();

    expect(config.server?.allowedHosts).toEqual([]);
  });

  it("takes comma-separated allowed hosts from WEB_ALLOWED_HOSTS", async () => {
    vi.stubEnv(
      "WEB_ALLOWED_HOSTS",
      "host-a.example.ts.net, host-b.example.ts.net",
    );

    const config = await resolveConfig();

    expect(config.server?.allowedHosts).toEqual([
      "host-a.example.ts.net",
      "host-b.example.ts.net",
    ]);
  });
});
