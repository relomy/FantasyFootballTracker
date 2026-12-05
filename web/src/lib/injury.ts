// Injury status codes the API sends (GLOSSARY.md "Injury status"); the backend
// normalizes Sleeper's raw strings, so the web only knows these codes. The table
// mirrors tests/fixtures/injury-status.json, which injury.test.ts asserts against.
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
