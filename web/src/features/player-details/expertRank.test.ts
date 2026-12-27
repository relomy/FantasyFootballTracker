import { describe, expect, it } from "vitest";
import { ranking, ready } from "@/test/waiverRanksPage";
import { expertRank } from "./expertRank";

const data = ready([
  ranking("WR", []),
  { position: "DST", state: "unavailable" },
]);
const rankOf = (position: string) =>
  expertRank(
    "fantasyFootballers",
    { data, isError: false },
    { playerId: "p1", position },
  ).state;

describe("expertRank", () => {
  it("can't check only when the player's own position list failed", () => {
    expect(rankOf("WR")).toBe("unranked");
    expect(rankOf("DEF")).toBe("unchecked");
  });
});
