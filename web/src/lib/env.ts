// The VITE_ variables the app reads (see .env.example), typed so reads are not `any`.
declare global {
  interface ImportMetaEnv {
    readonly VITE_API_BASE?: string;
    readonly VITE_ENABLE_QUERY_DEVTOOLS?: string;
    readonly VITE_USE_MOCK?: string;
  }
}

export function apiBase(): string {
  // Use Vite env if provided, else relative '/api' (works with dev proxy)
  return import.meta.env.VITE_API_BASE?.replace(/\/+$/, "") || "";
}

/** False in mock-data mode, so nothing there (or in the browser checks) reaches Sleeper. */
export const remoteImagesAllowed = (): boolean =>
  import.meta.env.VITE_USE_MOCK !== "true";
