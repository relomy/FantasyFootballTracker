export function apiBase(): string {
  // Use Vite env if provided, else relative '/api' (works with dev proxy)
  const fromEnv: string | undefined = import.meta.env.VITE_API_BASE;
  return fromEnv?.replace(/\/+$/, "") || "";
}
