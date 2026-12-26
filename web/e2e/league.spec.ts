import type { Page } from "@playwright/test";
import { expect, expectLayout, test } from "./support";

/** Phones hide the theme controls behind a settings button; wider screens show them inline. */
async function openThemeSettings(page: Page): Promise<void> {
  const settings = page.getByRole("button", { name: "Theme settings" });
  if (await settings.isVisible()) await settings.click();
}

test.describe("League page", () => {
  test("switches leagues from the league nav", async ({ page, theme }) => {
    await page.goto("/league/sleeper/mock-sl-1");
    const leagues = page.getByRole("navigation", { name: "Leagues" });

    await leagues.getByTitle("Office Gridiron").click();
    await expect(page).toHaveURL(/\/league\/espn\/mock-espn-1$/);
    await expect(
      page.getByRole("heading", { name: "Office Gridiron · 2026 season" }),
    ).toBeVisible();
    await expect(
      page.getByRole("heading", { level: 2, name: "Cubicle Kings" }),
    ).toBeVisible();
    await expectLayout(page, theme);

    await leagues.getByTitle("Harbor League").click();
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
    await primary.getByRole("link", { name: "My team" }).click();
    // My team returns to the last league visited.
    await expect(page).toHaveURL(/\/league\/espn\/mock-espn-1$/);

    const other = theme === "dark" ? "light" : "dark";
    await openThemeSettings(page);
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
