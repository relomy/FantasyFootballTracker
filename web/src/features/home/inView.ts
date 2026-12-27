import type { LabelledLeague } from "@/lib/leagueMeta";

/** The leagues Home is showing: every configured one, or the chosen one and its code. */
export type InView = { leagues: LabelledLeague[]; code: string | undefined };

export const nothingIn = (code: string | undefined) => code ?? "your leagues";
