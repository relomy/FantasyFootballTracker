// Injury status codes the API sends (GLOSSARY.md "Injury status"); the backend
// normalizes Sleeper's raw strings, so the web only knows these codes. The table
// mirrors tests/fixtures/injury-status.json, which injury.test.ts asserts against.
import type { InjuryInput, InjuryReason } from "@/types/dtos";

export type InjurySeverity = "warn" | "serious";

export type Injury = { code: string; label: string; severity: InjurySeverity };

const INJURIES: Record<string, Omit<Injury, "code">> = {
  Q: { label: "Questionable", severity: "warn" },
  D: { label: "Doubtful", severity: "warn" },
  O: { label: "Out", severity: "serious" },
  IR: { label: "Injured reserve", severity: "serious" },
  PUP: { label: "Physically unable to perform", severity: "serious" },
  SUS: { label: "Suspended", severity: "serious" },
  NA: { label: "Not active", severity: "serious" },
  DNR: { label: "Did not report", severity: "serious" },
  COV: { label: "COVID-19 list", severity: "serious" },
};

/** Every code the web understands; tests pin it to the shared fixture. */
export const INJURY_CODES: readonly string[] = Object.keys(INJURIES);

/** The injury for a status code; null when healthy or the code is unrecognised. */
export function injuryOf(code: string | null | undefined): Injury | null {
  const known = code ? INJURIES[code] : undefined;
  return code && known ? { code, ...known } : null;
}

const LEADS: Record<string, string> = {
  IR: "is on",
  COV: "is on the",
  DNR: "",
};

/** The label as the end of a sentence about a player: "is" + "out", "is on" + "injured reserve". */
export function injurySentence({ code, label }: Injury) {
  return {
    lead: LEADS[code] ?? "is",
    status: code === "COV" ? label : label.toLowerCase(),
  };
}

/** A roster row's injury status as read: the code (null when none), or why it couldn't be. */
export function injuryRead(
  status: InjuryInput | undefined,
):
  | { known: true; code: string | null }
  | { known: false; reason: InjuryReason } {
  if (typeof status !== "object" || !status)
    return { known: true, code: status || null };
  return status.state === "known"
    ? { known: true, code: status.value || null }
    : { known: false, reason: status.reason };
}

/** A roster row's injury; null when healthy, unrecognised or unread. */
export function rosterInjury(status: InjuryInput | undefined): Injury | null {
  const read = injuryRead(status);
  return read.known ? injuryOf(read.code) : null;
}

/** The text colour each severity is written in. */
export const SEVERITY_TONE: Record<InjurySeverity, string> = {
  warn: "text-wait",
  serious: "text-cant-play",
};
