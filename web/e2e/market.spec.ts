import { expect, expectLayout, test } from "./support";
import type { Page } from "@playwright/test";
import { waiverRanks } from "../src/mock/fixtures/waiverRanks";
import type { WaiverRanks } from "../src/types/dtos";

async function openRising(page: Page) {
  await page.goto("/trending");
  await page.getByRole("button", { name: "Rising" }).click();
}

const cells = (page: Page, position: string) =>
  page.getByRole("region", { name: position }).getByRole("listitem");

// No cell's name is wider than the cell: long names wrap, never cut off.
async function expectNamesToFit(page: Page) {
  // Measured before Archivo arrives, the fallback face is wider and can't condense.
  await page.evaluate(() => document.fonts.ready);
  const cut = await page
    .locator("[data-state] .type-cell")
    .evaluateAll((names) =>
      names
        .filter((n) => n.scrollWidth > n.clientWidth)
        .map((n) => n.textContent),
    );
  expect(cut).toEqual([]);
}

function oldRanksWithLongNames() {
  const old = structuredClone(waiverRanks);
  old.isStale = true;
  for (const r of old.positions)
    if (r.state === "ready") {
      r.isStale = true;
      const player = r.entries[0]?.player;
      if (player)
        player.fullName =
          r.position === "WR"
            ? "Invented Longfellow-Winterbottom"
            : "Invented Christiansen";
    }
  return old;
}

test.describe("Market", () => {
  test("Rising shows who you could add as heat rows, the rest compactly", async ({
    page,
    theme,
  }) => {
    await openRising(page);

    await expect(
      page.getByRole("heading", { level: 1, name: "Market" }),
    ).toBeVisible();
    const could = page.getByRole("region", { name: "You could add" });
    const brooks = could.getByRole("button", { name: /Jalen Brooks/ });
    await expect(brooks).toContainText("Questionable");
    await expect(brooks).toContainText("+18k");
    await expect(brooks).toContainText(/MSD Thu/);
    await expectLayout(page, theme);

    await brooks.click();
    const details = page.getByRole("group", { name: "Jalen Brooks" });
    await expect(details).toBeVisible();
    await expect(brooks).toBeFocused();
    await expectLayout(page, theme);
    await page.keyboard.press("Escape");
    await expect(details).toBeHidden();

    await page
      .getByRole("region", { name: "Everyone else rising" })
      .getByRole("link", { name: /Kai Mercer/ })
      .click();
    await expect(page).toHaveURL(/\/player\?playerId=/);
  });

  test("lookback and league chips carry from Rising to Falling", async ({
    page,
    theme,
  }) => {
    await openRising(page);
    const week = page.getByRole("button", { name: "7d" });
    await week.click();
    const league = page.getByRole("button", {
      name: "Maple Street Dynasty",
      exact: true,
    });
    await league.click();
    await expect(
      page.getByRole("region", { name: "Everyone else rising" }),
    ).toBeVisible();

    await page.getByRole("button", { name: "Falling" }).click();
    await expect(week).toHaveAttribute("aria-pressed", "true");
    await expect(league).toHaveAttribute("aria-pressed", "true");
    const mine = page.getByRole("region", { name: "On your teams" });
    await expect(mine.getByRole("button")).toHaveText([
      /Owen Fischer/,
      /Calvin Hart/,
    ]);
    await expectLayout(page, theme);
  });

  // Theo Vance has no roster slot in Office Gridiron and is Unknown in Harbor League.
  test("a league with no slot says so while another league is Unknown", async ({
    page,
    theme,
  }) => {
    await openRising(page);
    const row = page
      .getByRole("region", { name: "Everyone else rising" })
      .getByRole("listitem")
      .filter({ hasText: "Theo Vance" });
    await expect(row).toContainText("Couldn't check");

    await page
      .getByRole("button", { name: "Office Gridiron", exact: true })
      .click();
    await expect(row).toContainText("No slot in OG");
    await expect(row).not.toContainText("Couldn't check");
    await expectLayout(page, theme);
  });

  test("opens on Waiver ranks, a grid coloured by what you can do", async ({
    page,
    theme,
  }) => {
    await page.goto("/trending");

    await expect(
      page.getByRole("button", { name: "Waiver ranks" }),
    ).toHaveAttribute("aria-pressed", "true");
    await expect(page.getByRole("heading", { level: 2 })).toHaveText([
      "QB",
      "RB",
      "WR",
      "TE",
      "DST",
    ]);
    await expect(cells(page, "RB").first()).toContainText("Theo Vance, RB1");
    await expect(cells(page, "RB")).toHaveText([/Vance/, /no match/, /Pike/]);
    await expect(page.getByRole("list", { name: "Key" })).toContainText(
      "Taken or no slot",
    );
    await expect(cells(page, "QB")).toHaveText(["Not out yet"]);
    await expectNamesToFit(page);
    await expectLayout(page, theme);

    await page.getByRole("button", { name: "FantasyPros" }).click();
    await expect(cells(page, "TE")).toHaveText(["Didn't load"]);
    // The mock's FantasyPros WR list is a stale copy.
    await expect(
      page.getByText(
        "We couldn't refresh wide receivers. Last updated Tuesday at 3:00 PM. Tight ends didn't load at all.",
      ),
    ).toBeVisible();
    await expect(
      page.getByText("FantasyPros list cut: RB top 4 of 12."),
    ).toBeVisible();
    await page.getByRole("button", { name: "Maple Street Dynasty" }).click();
    await expectLayout(page, theme);

    const pike = page.getByRole("button", { name: /^Jonah Pike, RB1/ });
    await pike.click();
    const details = page.getByRole("group", { name: "Jonah Pike" });
    await expect(details).toContainText("Yours");
    await expect(pike).toBeFocused();
    await page.getByRole("button", { name: "All leagues" }).click();
    await page.keyboard.press("Escape");
    await expect(details).toBeHidden();
    await pike.click();
    await expect(
      details.getByRole("link", { name: /on (ESPN|Sleeper)$/ }).first(),
    ).toHaveAttribute("target", "_blank");
    await expectLayout(page, theme);
    await details.getByRole("link", { name: "Jonah Pike" }).click();
    await expect(page).toHaveURL(/\/player\?playerId=m-203/);
  });

  test("Waiver ranks details say who to drop to fit the player", async ({
    page,
    theme,
  }) => {
    await page.goto("/trending");
    await page.getByRole("button", { name: "FantasyPros" }).click();
    await page.getByRole("button", { name: /^Nolan Price, WR1/ }).click();

    await expect(
      page.getByRole("group", { name: "Nolan Price" }),
    ).toContainText(
      "MSD: could drop Calvin Hart (dropped 4k this week). Still ranked (may be out of date).",
    );
    await expectLayout(page, theme);
  });

  // The mock answers "ready"; these answers are swapped in at the network.
  test("Waiver ranks fits long names at 360px, and says old or unpublished", async ({
    page,
    theme,
  }) => {
    const old = oldRanksWithLongNames();
    let answer: WaiverRanks = old;
    await page.route("**/api/waiver-ranks?*", (route) =>
      route.fulfill({ json: answer }),
    );
    await page.setViewportSize({ width: 360, height: 800 });
    await page.goto("/trending");

    await expect(
      page.getByRole("heading", { name: "These are week 9 ranks" }),
    ).toBeVisible();
    await expect(cells(page, "WR").first()).toContainText("Winterbottom");
    await expectNamesToFit(page);
    await expectLayout(page, theme);

    answer = { panel: "fantasyFootballers", state: "notPublished", week: 9 };
    await page.reload();
    await expect(
      page.getByRole("heading", {
        name: "Footballers haven't published week 9 yet",
      }),
    ).toBeVisible();
    await page.getByRole("button", { name: "See Rising" }).click();
    await expect(
      page.getByRole("region", { name: "You could add" }),
    ).toBeVisible();
  });
});
