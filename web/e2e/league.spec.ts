import type { Locator, Page } from "@playwright/test";
import { expect, expectLayout, isPhone, test } from "./support";

async function toMarket(primary: Locator): Promise<void> {
  await primary.getByRole("link", { name: "Market" }).click();
}

async function boxOf(
  page: Page,
  role: "banner" | "main",
): Promise<{ y: number; height: number }> {
  const box = await page.getByRole(role).boundingBox();
  if (!box) throw new Error(`No ${role}`);
  return box;
}

/** The phone bar is at the bottom of the screen, and scrolled to the end it covers nothing. */
async function expectBottomBar(page: Page): Promise<void> {
  const bar = await boxOf(page, "banner");
  expect(bar.y + bar.height).toBeCloseTo(page.viewportSize()?.height ?? 0, 0);

  await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight));
  const end = await boxOf(page, "main");
  const stuck = await boxOf(page, "banner");
  expect(end.y + end.height).toBeLessThanOrEqual(stuck.y + 0.5);
}

async function expectTopBar(page: Page): Promise<void> {
  expect((await boxOf(page, "banner")).y).toBe(0);
}

test.describe("League page", () => {
  test("switches leagues from the league chips", async ({ page, theme }) => {
    await page.goto("/league/sleeper/mock-sl-1");
    const leagues = page.getByRole("navigation", { name: "Leagues" });

    await leagues.getByRole("link", { name: "Office Gridiron" }).click();
    await expect(page).toHaveURL(/\/league\/espn\/mock-espn-1$/);
    await expect(
      page.getByRole("heading", { name: "Office Gridiron" }),
    ).toBeVisible();
    await expect(
      page.getByRole("heading", { level: 2, name: "Cubicle Kings" }),
    ).toBeVisible();
    await expectLayout(page, theme);

    await leagues.getByRole("link", { name: "Harbor League" }).click();
    await expect(page).toHaveURL(/\/league\/sleeper\/mock-sl-2$/);
    await expect(page.getByText(/Pick your team above/)).toBeVisible();
  });

  test("never guesses a team, and remembers the one the user picks", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/sleeper/mock-sl-2");

    await expect(page.getByLabel("Viewing as")).toHaveValue("");
    await expect(
      page.getByRole("region", { name: "Your roster" }),
    ).not.toBeVisible();
    await expect(
      page.getByRole("heading", { name: "Teams · 3" }),
    ).toBeVisible();
    await expect(
      page.getByText("No moves in the last two weeks."),
    ).toBeVisible();
    await expectLayout(page, theme);

    // selectOption skips the hit test; a trial click proves the picker can be clicked.
    await page.getByLabel("Viewing as").click({ trial: true });
    await page.getByLabel("Viewing as").selectOption("h2");
    await expect(
      page.getByRole("heading", { level: 2, name: "Dockside Dogs" }),
    ).toBeVisible();
    await page.reload();
    await expect(page.getByLabel("Viewing as")).toHaveValue("h2");
    await expect(
      page.getByRole("region", { name: "Your roster" }),
    ).toBeVisible();
  });

  test("keeps the bar at the screen's edge and clear of the page's end", async ({
    page,
  }) => {
    await page.goto("/league/sleeper/mock-sl-1");
    await expect(
      page.getByRole("region", { name: "Recent activity" }),
    ).toBeVisible();
    await (isPhone(page) ? expectBottomBar(page) : expectTopBar(page));
  });

  test("primary nav and theme toggle work from the league page", async ({
    page,
    theme,
  }) => {
    await page.goto("/league/espn/mock-espn-1");
    const primary = page.getByRole("navigation", { name: "Primary" });

    await primary.getByRole("link", { name: "Market" }).click();
    await expect(page.getByRole("heading", { name: "Market" })).toBeVisible();
    await primary.getByRole("link", { name: "Players" }).click();
    await expect(
      page.getByRole("heading", { level: 1, name: "Players" }),
    ).toBeVisible();
    await primary.getByRole("link", { name: "Teams" }).click();
    // Teams returns to the last league visited.
    await expect(page).toHaveURL(/\/league\/espn\/mock-espn-1$/);

    const other = theme === "dark" ? "light" : "dark";
    // Phones have the theme menu on Market; desktop has it in the bar on every page.
    if (isPhone(page)) await toMarket(primary);
    await page.getByRole("button", { name: "Theme" }).click();
    await page
      .getByRole("radiogroup", { name: "Theme" })
      .getByRole("radio", { name: other === "dark" ? "Dark" : "Light" })
      .click();
    await expect(page.locator("html")).toHaveAttribute("data-theme", other);
    await expectLayout(page, other);
  });
});

test.describe("League page when the API fails", () => {
  test.use({ allowApiErrors: true });

  test("names the failure instead of showing an empty league", async ({
    page,
    theme,
  }) => {
    await page.route("**/api/leagues/sleeper/mock-sl-1", (route) =>
      route.fulfill({
        status: 503,
        contentType: "application/problem+json",
        body: JSON.stringify({ title: "Provider down", detail: "Try later" }),
      }),
    );
    await page.goto("/league/sleeper/mock-sl-1");

    await expect(page.getByText("Request failed")).toBeVisible();
    await expect(page.getByText("Provider down — Try later")).toBeVisible();
    await expect(
      page.getByRole("region", { name: "Your roster" }),
    ).not.toBeVisible();
    await expectLayout(page, theme);
  });
});
