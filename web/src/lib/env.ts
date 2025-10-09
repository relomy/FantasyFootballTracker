export function apiBase(): string {
  // Use Vite env if provided, else relative '/api' (works with dev proxy)
  const fromEnv = import.meta.env.VITE_API_BASE as string | undefined;
  return fromEnv?.replace(/\/+$/, "") || "";
}
