import { afterEach, describe, expect, it, vi } from "vitest";
import type { PluginOption, UserConfig } from "vite";
import viteConfig from "./vite.config";
import { MOCK_PLUGIN_NAME } from "./src/mock/plugin";

async function resolveConfig(
  command: "serve" | "build" = "serve",
): Promise<UserConfig> {
  if (typeof viteConfig !== "function")
    throw new Error("vite.config.ts must export a function");
  return viteConfig({ command, mode: "test" });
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

function pluginNames(config: UserConfig): string[] {
  const names: string[] = [];
  const visit = (option: PluginOption) => {
    if (Array.isArray(option)) option.forEach(visit);
    else if (option && "name" in option) names.push(option.name);
  };
  config.plugins?.forEach(visit);
  return names;
}

describe("vite config mock-data mode", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it("proxies /api to the backend and adds no mock plugin by default", async () => {
    vi.stubEnv("VITE_USE_MOCK", undefined);
    vi.stubEnv("VITE_API_BASE", undefined);

    const config = await resolveConfig();

    expect(pluginNames(config)).not.toContain(MOCK_PLUGIN_NAME);
    expect(config.server?.proxy).toHaveProperty("/api");
  });

  it("serves /api from fixtures, with no proxy, when VITE_USE_MOCK is true", async () => {
    vi.stubEnv("VITE_USE_MOCK", "true");
    vi.stubEnv("VITE_API_BASE", "");

    const config = await resolveConfig();

    expect(pluginNames(config)).toContain(MOCK_PLUGIN_NAME);
    expect(config.server?.proxy).toBeUndefined();
  });

  it("refuses mock mode while VITE_API_BASE would bypass the mocks", async () => {
    vi.stubEnv("VITE_USE_MOCK", "true");
    vi.stubEnv("VITE_API_BASE", "http://localhost:5231");

    await expect(resolveConfig()).rejects.toThrow(/VITE_API_BASE/);
  });

  it("fails `vite build` while VITE_USE_MOCK is true, so a mock build cannot be made", async () => {
    vi.stubEnv("VITE_USE_MOCK", "true");
    vi.stubEnv("VITE_API_BASE", "");

    await expect(resolveConfig("build")).rejects.toThrow(/vite build/);
  });

  it("still builds when VITE_USE_MOCK is unset", async () => {
    vi.stubEnv("VITE_USE_MOCK", undefined);
    vi.stubEnv("VITE_API_BASE", undefined);

    const config = await resolveConfig("build");

    expect(pluginNames(config)).not.toContain(MOCK_PLUGIN_NAME);
  });
});
