// The injuries this device has been shown (lib/injuryNews.ts decides what is new among them).
// Missing or broken storage reads as never having looked.
import type { Seen } from "./injuryNews";
import { jsonField } from "./jsonField";

const KEY = "fft:injuriesSeen";

const isRecord = (v: unknown): v is Record<string, unknown> =>
  typeof v === "object" && v !== null && !Array.isArray(v);

function isLeague(v: unknown): v is Seen[string] {
  const injuries = jsonField(v, "injuries");
  return (
    typeof jsonField(v, "teamId") === "string" &&
    isRecord(injuries) &&
    Object.values(injuries).every((code) => typeof code === "string")
  );
}

function isSeen(v: unknown): v is Seen {
  return isRecord(v) && Object.values(v).every(isLeague);
}

export function readSeenInjuries(): Seen | null {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(KEY) ?? "null");
    return isSeen(parsed) ? parsed : null;
  } catch {
    return null;
  }
}

export function writeSeenInjuries(seen: Seen): void {
  try {
    localStorage.setItem(KEY, JSON.stringify(seen));
  } catch {
    // ignore storage failures (private mode, etc.)
  }
}
