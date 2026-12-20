import type { Locator } from "@playwright/test";
import {
  expect,
  expectInjuryBadge,
  expectLayout,
  expectWaiverTag,
  test,
} from "./support";

async function boxOf(item: Locator): Promise<{ x: number; y: number }> {
  const box = await item.boundingBox();
  if (!box) throw new Error("Opponent starter has no box");
  return box;
}

test.describe("My team", () => {
  test("opens the default league on the owned-by-me team with injuries and a waiver target", async ({
    page,
    theme,
  }) => {
    await page.goto("/");

    await expect(page).toHaveURL(/\/league\/sleeper\/mock-sl-1$/);
    await expect(
      page.getByRole("heading", { name: "Maple Street Dynasty · 2026 season" }),
    ).toBeVisible();
    await expect(
      page.getByRole("heading", { level: 2, name: "Pigskin Prophets" }),
    ).toBeVisible();
    await expect(page.getByLabel("Viewing as")).toHaveValue("t1");
    const opponent = page.getByRole("region", { name: "This week's opponent" });
    await expect(opponent).toContainText("Fourth and Long");
    await expect(opponent).toContainText("Week 9");

    const roster = page.getByRole("region", { name: "Your roster" });
    const vance = roster
      .getByRole("listitem")
      .filter({ hasText: "Theo Vance" });
    await expectInjuryBadge(vance, "Questionable", "Q");
    await expect(vance).toContainText("Trending up");
    const fischer = roster
      .getByRole("listitem")
      .filter({ hasText: "Owen Fischer" });
    await expectInjuryBadge(fischer, "Injured reserve", "IR");
    await expect(fischer).toContainText("Dropped widely");

    const worth = page.getByRole("region", { name: "Worth a look" });
    const brooks = worth
      .getByRole("listitem")
      .filter({ hasText: "Jalen Brooks" });
    await expectInjuryBadge(brooks, "Questionable", "Q");
    await expectWaiverTag(brooks, "W · Thu");
    await expect(
      worth.getByRole("listitem").filter({ hasText: "Nolan Price" }),
    ).toBeVisible();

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

  test("switches the Viewing-as team from the picker and from Other teams", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    await page.getByLabel("Viewing as").selectOption("t2");
    await expect(
      page.getByRole("heading", { level: 2, name: "Fourth and Long" }),
    ).toBeVisible();
    await expectInjuryBadge(
      page.getByRole("region", { name: "Your roster" }),
      "Doubtful",
      "D",
    );

    const others = page.getByRole("region", { name: "Other teams" });
    const rebels = others.getByRole("button", { name: /Red Zone Rebels/ });
    await expect(rebels).toContainText("7-3-1 · 1,142 pts");
    await rebels.click();
    await expect(rebels).toHaveAttribute("aria-expanded", "true");
    await expectInjuryBadge(others, "Out", "O");
    await expectLayout(page, theme);

    await others.getByRole("button", { name: "View as this team" }).click();
    await expect(
      page.getByRole("heading", { level: 2, name: "Red Zone Rebels" }),
    ).toBeVisible();
    await expect(page.getByLabel("Viewing as")).toHaveValue("t3");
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

  test("opens a roster player's detail", async ({ page }) => {
    await page.goto("/league/sleeper/mock-sl-1");

    await page
      .getByRole("region", { name: "Your roster" })
      .getByRole("link", { name: "Theo Vance" })
      .click();

    await expect(page).toHaveURL(/\/player\?playerId=m-202$/);
    await expect(
      page.getByRole("heading", { level: 2, name: "Theo Vance" }),
    ).toBeVisible();
  });
});
