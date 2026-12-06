// Recently opened players, persisted under the key earlier versions already used.
import { jsonField } from "./jsonField";

export type Recent = {
  playerId: string;
  fullName: string;
  position?: string;
  nflTeam?: string;
};

const KEY = "fft:recentPlayers";
const MAX = 5;
const NONE: Recent[] = [];

const isText = (v: unknown, key: string): boolean =>
  typeof jsonField(v, key) === "string";
const isOptionalText = (v: unknown, key: string): boolean =>
  jsonField(v, key) === undefined || isText(v, key);

function isRecent(v: unknown): v is Recent {
  return (
    isText(v, "playerId") &&
    isText(v, "fullName") &&
    isOptionalText(v, "position") &&
    isOptionalText(v, "nflTeam")
  );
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
