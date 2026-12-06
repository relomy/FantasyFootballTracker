// The VITE_ variables the app reads (see .env.example), typed so reads are not `any`.
declare global {
  interface ImportMetaEnv {
    readonly VITE_API_BASE?: string;
    readonly VITE_ENABLE_QUERY_DEVTOOLS?: string;
  }
}

export function apiBase(): string {
  // Use Vite env if provided, else relative '/api' (works with dev proxy)
  return import.meta.env.VITE_API_BASE?.replace(/\/+$/, "") || "";
}
