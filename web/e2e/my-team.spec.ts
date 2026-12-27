import type { Locator, Page } from "@playwright/test";
import { expect, expectLayout, isPhone, test } from "./support";

const around = (page: Page) =>
  page.getByRole("region", { name: "Around the league" });

const leftEdge = async (item: Locator) => (await item.boundingBox())?.x;

async function openTab(page: Page, name: string): Promise<Locator> {
  await around(page).getByRole("button", { name, exact: true }).click();
  return around(page);
}

test.describe("My team", () => {
  test("opens the default league on the owned-by-me team with injuries and Sleeper counts", async ({
    page,
    theme,
  }) => {
    await page.goto("/league");

    await expect(page).toHaveURL(/\/league\/sleeper\/mock-sl-1$/);
    await expect(
      page.getByRole("heading", { name: "Maple Street Dynasty" }),
    ).toBeVisible();

    const mine = page.getByRole("region", { name: "Your team" });
    await expect(
      mine.getByRole("button", { name: /Theo Vance/ }),
    ).toContainText("Questionable");
    await expect(mine.getByRole("button", { name: /^Bench:/ })).toHaveCount(3);
    await expect(mine).toContainText("IR spots Fischer");

    await expectLayout(page, theme);
  });

  test("ranks the league, and shows a tapped team until you go back", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const standings = around(page);
    await expect(standings).toContainText("scored the most but sits");
    await expect(standings.getByRole("listitem").first()).toContainText(
      "Fourth and Long",
    );
    await expectLayout(page, theme);

    await standings.getByRole("button", { name: /Red Zone Rebels/ }).click();
    await expect(page).toHaveURL(/\?team=t3$/);
    await expect(page.getByText(/^Viewing Red Zone Rebels/)).toContainText(
      "7–3–1",
    );
    await expect(page.getByText(/^Viewing Red Zone/)).toBeInViewport();
    await expect(
      page.getByRole("region", { name: "Their team" }),
    ).toBeVisible();
    await expectLayout(page, theme);

    await page.goBack();
    await expect(page.getByRole("region", { name: "Your team" })).toBeVisible();
  });

  test("sets your starters beside this week's opponent", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const week = await openTab(page, "This week");
    await expect(week).toContainText("Week 9");
    await expect(week).toContainText("Fourth and Long");
    await expect(week.getByRole("listitem").first()).toContainText("QB");
    await expectLayout(page, theme);
  });

  test("lists moves by day and expands with Show all", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const moves = await openTab(page, "Moves");
    await expect(moves.getByRole("heading", { level: 3 })).toHaveText([
      "Wed 4",
      "Tue 3",
      "Mon 2",
      "Sat 31",
    ]);
    await expect(moves.getByText("Pending")).toBeVisible();
    await expect(moves.getByText("(you)").first()).toBeVisible();
    await expectLayout(page, theme);

    await moves.getByRole("button", { name: "Show all 10" }).click();
    await expect(moves.getByRole("heading", { level: 3 })).toHaveCount(6);
    await expect(
      moves.getByRole("group", { name: "Red Zone Rebels got" }),
    ).toContainText("2027 round 2 pick");
    await expectLayout(page, theme);
  });

  test("lines the left column up with the league's name", async ({ page }) => {
    test.skip(isPhone(page), "phones have one column");
    await page.goto("/league/sleeper/mock-sl-1");

    const lineup = page.getByRole("region", { name: "Fix your lineup" });
    // The heading is replaced when the team arrives, so measure once it has.
    await expect(lineup.getByRole("link").first()).toBeVisible();
    const name = await leftEdge(page.getByRole("heading", { level: 1 }));
    expect(await leftEdge(lineup.getByRole("heading"))).toBe(name);
    expect(await leftEdge(lineup.getByRole("link").first())).toBe(name);
  });

  test("opens a roster player's detail from the team", async ({ page }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const mine = page.getByRole("region", { name: "Your team" });
    await mine.getByRole("button", { name: /Theo Vance/ }).click();
    await mine.getByRole("link", { name: "Theo Vance" }).click();

    await expect(page).toHaveURL(/\/player\?playerId=m-202$/);
    await expect(
      page.getByRole("heading", { level: 2, name: "Theo Vance" }),
    ).toBeVisible();
  });
});

test.describe("My team: what needs you", () => {
  test("puts the lineup and the players being dropped ahead of your team", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const lineup = page.getByRole("region", { name: "Fix your lineup" });
    const cards = lineup.getByRole("link");
    await expect(cards).toHaveCount(3);
    await expect(cards.first()).toContainText("On bye");
    await expect(cards.last()).toContainText("Questionable");
    const dropping = page.getByRole("region", { name: "Others are dropping" });
    await expect(dropping.getByRole("link")).toContainText(/Calvin Hart.*age/);
    await expect(
      page.getByRole("link", { name: "Open in Sleeper" }),
    ).toBeInViewport();
    await expectLayout(page, theme);

    await cards.first().click();
    await expect(page).toHaveURL(/\/player\?playerId=m-203$/);
  });
});
