// Recently opened players, persisted under the key earlier versions already used.
export type Recent = {
  playerId: string;
  fullName: string;
  position?: string;
  nflTeam?: string;
};

const KEY = "fft:recentPlayers";
const MAX = 5;
const NONE: Recent[] = [];

const isOptionalText = (value: unknown): boolean =>
  value === undefined || typeof value === "string";

function isRecent(v: unknown): v is Recent {
  if (typeof v !== "object" || v === null) return false;
  if (!("playerId" in v) || typeof v.playerId !== "string") return false;
  if (!("fullName" in v) || typeof v.fullName !== "string") return false;
  const position = "position" in v ? v.position : undefined;
  const nflTeam = "nflTeam" in v ? v.nflTeam : undefined;
  return isOptionalText(position) && isOptionalText(nflTeam);
}

function parse(raw: string | null): Recent[] {
  try {
    const parsed: unknown = JSON.parse(raw ?? "[]");
    return Array.isArray(parsed) ? parsed.filter(isRecent).slice(0, MAX) : [];
  } catch {
    return [];
  }
}

export function readRecents(): Recent[] {
  try {
    return parse(localStorage.getItem(KEY));
  } catch {
    return [];
  }
}

// localStorage is the store; these let React subscribe to it (useSyncExternalStore).
const listeners = new Set<() => void>();
let cached: { raw: string | null; list: Recent[] } | undefined;

/** The stored list, as the same array until the stored value changes. */
export function recentsSnapshot(): Recent[] {
  let raw: string | null;
  try {
    raw = localStorage.getItem(KEY);
  } catch {
    return NONE;
  }
  if (cached?.raw !== raw) cached = { raw, list: parse(raw) };
  return cached.list;
}

export function subscribeRecents(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

function changed() {
  for (const listener of listeners) listener();
}

export function addRecent(item: Recent) {
  const { playerId, fullName, position, nflTeam } = item;
  const next = [
    { playerId, fullName, position, nflTeam },
    ...readRecents().filter((r) => r.playerId !== playerId),
  ].slice(0, MAX);
  localStorage.setItem(KEY, JSON.stringify(next));
  changed();
}

export function clearRecents() {
  localStorage.removeItem(KEY);
  changed();
}
