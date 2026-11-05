/** /player URL carrying the search text and the open player, both optional. */
export function playersUrl(q: string, playerId?: string | null): string {
  const sp = new URLSearchParams();
  if (q) sp.set("q", q);
  if (playerId) sp.set("playerId", playerId);
  const s = sp.toString();
  return s ? `/player?${s}` : "/player";
}
