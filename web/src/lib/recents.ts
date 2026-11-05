// Recently opened players, persisted under the key earlier versions already used.
export type Recent = {
  playerId: string;
  fullName: string;
  position?: string;
  nflTeam?: string;
};

const KEY = "fft:recentPlayers";
const MAX = 5;

const optionalText = (v: object, key: string): boolean => {
  const value: unknown = Reflect.get(v, key);
  return value === undefined || typeof value === "string";
};

function isRecent(v: unknown): v is Recent {
  if (typeof v !== "object" || v === null) return false;
  if (!("playerId" in v) || typeof v.playerId !== "string") return false;
  if (!("fullName" in v) || typeof v.fullName !== "string") return false;
  return optionalText(v, "position") && optionalText(v, "nflTeam");
}

export function readRecents(): Recent[] {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(KEY) ?? "[]");
    return Array.isArray(parsed) ? parsed.filter(isRecent).slice(0, MAX) : [];
  } catch {
    return [];
  }
}

/** Returns the updated list so callers can set state from it. */
export function addRecent(item: Recent): Recent[] {
  const { playerId, fullName, position, nflTeam } = item;
  const next = [
    { playerId, fullName, position, nflTeam },
    ...readRecents().filter((r) => r.playerId !== playerId),
  ].slice(0, MAX);
  localStorage.setItem(KEY, JSON.stringify(next));
  return next;
}

export function clearRecents(): Recent[] {
  localStorage.removeItem(KEY);
  return [];
}
