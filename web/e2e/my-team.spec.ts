import type { Locator } from "@playwright/test";
import { expect, expectInjuryBadge, expectLayout, test } from "./support";

async function boxOf(item: Locator): Promise<{ x: number; y: number }> {
  const box = await item.boundingBox();
  if (!box) throw new Error("Opponent starter has no box");
  return box;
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
    const opponent = page.getByRole("region", { name: "This week's opponent" });
    await expect(opponent).toContainText("Fourth and Long");
    await expect(opponent).toContainText("Week 9");

    const mine = page.getByRole("region", { name: "Your team" });
    await expect(
      mine.getByRole("button", { name: /Theo Vance/ }),
    ).toContainText("Questionable");
    await expect(mine.getByRole("button", { name: /^Bench:/ })).toHaveCount(3);
    await expect(mine).toContainText("IR spots Fischer");

    await expectLayout(page, theme);
  });

  test("reads the opponent's starters down each column", async ({ page }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const items = page
      .getByRole("list", { name: "Opponent starters" })
      .getByRole("listitem");
    await expect(items).toHaveCount(3);
    const first = await boxOf(items.nth(0));
    const second = await boxOf(items.nth(1));
    const third = await boxOf(items.nth(2));

    expect(second.x).toBe(first.x);
    expect(second.y).toBeGreaterThan(first.y);
    const twoColumns = (page.viewportSize()?.width ?? 0) >= 640;
    if (twoColumns) {
      // Column 1 fills first (QB, RB); the last starter tops column 2.
      expect(third.x).toBeGreaterThan(first.x);
      expect(third.y).toBe(first.y);
    } else {
      expect(third.x).toBe(first.x);
      expect(third.y).toBeGreaterThan(second.y);
    }
  });

  test("switches the team from Not your team? and from Other teams", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const mine = page.getByRole("region", { name: "Your team" });
    await mine.getByRole("button", { name: "Not your team?" }).click();
    await page
      .getByRole("region", { name: "Which team is yours?" })
      .getByRole("button", { name: /Fourth and Long/ })
      .click();
    await expect(mine).toContainText("Doubtful");

    const others = page.getByRole("region", { name: "Other teams" });
    const rebels = others.getByRole("button", { name: /Red Zone Rebels/ });
    await expect(rebels).toContainText("7-3-1 · 1,142 pts");
    await rebels.click();
    await expect(rebels).toHaveAttribute("aria-expanded", "true");
    await expectInjuryBadge(others, "Out", "O");
    await expectLayout(page, theme);

    await others.getByRole("button", { name: "View as this team" }).click();
    await expect(mine).toContainText("Alvarez");
  });

  test("lists recent activity of every type, marks my team (you), and expands with Show all", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    const feed = page.getByRole("region", { name: "Recent activity" });
    await expect(feed.getByRole("listitem")).toHaveCount(8);
    await expect(feed.getByTestId("activity-type").first()).toHaveText(
      "Waiver",
    );
    await expect(feed.getByText("Pending")).toBeVisible();
    await expect(feed.getByText("(you)").first()).toBeVisible();
    await expect(feed.getByRole("heading", { level: 3 })).toHaveText([
      "Today",
      "Yesterday",
      "Mon Nov 2",
      "Sat Oct 31",
    ]);

    await feed.getByRole("button", { name: "Show all 10" }).click();
    await expect(feed.getByRole("listitem")).toHaveCount(10);
    await expect(feed.getByRole("heading", { level: 3 })).toHaveCount(6);
    await expect(feed.getByTestId("activity-type")).toHaveText([
      "Waiver",
      "Free agent",
      "Trade",
      "Drop",
      "Commissioner",
      "Waiver",
      "Waiver",
      "Free agent",
      "Drop",
      "Free agent",
    ]);
    await expect(
      feed.getByRole("group", { name: /Pigskin Prophets/ }),
    ).toContainText("Jonah Pike");
    await expect(
      feed.getByRole("group", { name: /Red Zone Rebels/ }),
    ).toContainText("2027 round 2 pick");
    await expectLayout(page, theme);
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
