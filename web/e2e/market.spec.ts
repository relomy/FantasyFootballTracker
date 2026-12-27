import {
  expect,
  expectInjuryBadge,
  expectLayout,
  expectWaiverTag,
  test,
} from "./support";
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
  test("splits trending adds into worth a look, on the move and rostered", async ({
    page,
    theme,
  }) => {
    await openRising(page);

    await expect(
      page.getByRole("heading", { level: 1, name: "Market" }),
    ).toBeVisible();
    const worth = page.getByRole("region", { name: "Worth a look" });
    await expect(worth.getByRole("heading")).toHaveText("Worth a look · 3");
    const brooks = worth
      .getByRole("listitem")
      .filter({ hasText: "Jalen Brooks" });
    await expectInjuryBadge(brooks, "Questionable", "Q");
    await expectWaiverTag(brooks, "W · Thu");
    await expect(brooks).toContainText("+18k");
    // Rostered by my team in one league: the chip says so; another team's does not.
    const cole = worth.getByRole("listitem").filter({ hasText: "Darius Cole" });
    await expect(cole.getByText("Yours: on your team")).toHaveCount(1);
    await expect(brooks.getByText("Yours: on your team")).toHaveCount(0);
    await expect(
      page.getByRole("region", { name: "On the move" }).getByRole("listitem"),
    ).toHaveText([/Theo Vance/, /Kai Mercer/]);
    await expectLayout(page, theme);

    const rostered = page.getByRole("button", {
      name: "Rostered in every league (1)",
    });
    await rostered.click();
    await expect(rostered).toHaveAttribute("aria-expanded", "true");
    await expectInjuryBadge(
      page.getByRole("region", { name: "Rostered in every league" }),
      "Out",
      "O",
    );
    await expectLayout(page, theme);
  });

  test("direction, lookback, league chips and filters change the list", async ({
    page,
    theme,
  }) => {
    await openRising(page);
    const worth = page.getByRole("region", { name: "Worth a look" });

    await page.getByRole("button", { name: "7d" }).click();
    await expect(page.getByRole("button", { name: "7d" })).toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(page.getByText(/over the last 7 days/)).toBeVisible();

    await page.getByRole("textbox", { name: "Find a player" }).fill("cole");
    await expect(worth.getByRole("listitem")).toHaveText([/Darius Cole/]);
    await page.getByRole("textbox", { name: "Find a player" }).fill("");

    await page.getByRole("combobox", { name: "Position" }).click();
    await page.getByRole("option", { name: "RB" }).click();
    await expect(worth).toContainText("Nothing worth a look right now.");
    await page.getByRole("combobox", { name: "Position" }).click();
    await page.getByRole("option", { name: "All positions" }).click();

    // A league chip shows its code and is named in full.
    await page.getByRole("button", { name: "Maple Street Dynasty" }).click();
    await expect(
      page.getByText("Trending up and available in Maple Street Dynasty."),
    ).toBeVisible();
    await expect(worth.getByRole("listitem")).toHaveText([
      /Jalen Brooks/,
      /Nolan Price/,
    ]);

    await page.getByRole("button", { name: "Falling" }).click();
    const onRoster = page.getByRole("region", { name: "On your roster" });
    await expectInjuryBadge(onRoster, "Injured reserve", "IR");
    await expect(onRoster.getByRole("listitem")).toHaveText([
      /Owen Fischer/,
      /Calvin Hart/,
    ]);
    await expectLayout(page, theme);

    await page.getByRole("button", { name: "All leagues" }).click();
    await expect(
      page.getByRole("region", { name: "Being dropped" }).getByRole("listitem"),
    ).toHaveText([/Owen Fischer/, /Dante Morrow/, /Calvin Hart/]);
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
    await expect(
      page.getByRole("heading", { name: "Some ranks didn't load" }),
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
    ).toContainText("MSD: could drop Calvin Hart (dropped 4k this week)");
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
      page.getByRole("region", { name: "Worth a look" }),
    ).toBeVisible();
  });
});
