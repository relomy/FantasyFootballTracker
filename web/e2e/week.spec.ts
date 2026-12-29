// Defense ranks in This week: shown for the ESPN league, said once when unread, absent for Sleeper.
import type { Locator, Page } from "@playwright/test";
import { expect, expectNoHorizontalOverflow, test } from "./support";

const EXPLANATION = "Rank is by fantasy points allowed to the position";

async function openWeek(page: Page, league: string): Promise<Locator> {
  await page.goto(`/league/${league}`);
  const around = page.getByRole("region", { name: "Around the league" });
  await around.getByRole("button", { name: "This week", exact: true }).click();
  await expect(around).toContainText("Week 9");
  return around;
}

test.describe("Defense ranks in This week", () => {
  test.use({ viewport: { width: 360, height: 780 } });

  test("show under starters on both sides, with one explanation", async ({
    page,
  }) => {
    const around = await openWeek(page, "espn/mock-espn-1");

    await expect(
      around.getByText("vs DAL · 28th of 32 against RB"),
    ).toBeAttached();
    await expect(
      around.getByText("vs LV · 21st of 32 against QB"),
    ).toBeAttached();
    await expect(around.getByText("Bye", { exact: true })).toBeVisible();
    await expect(around.getByText(EXPLANATION)).toBeVisible();
    await expectNoHorizontalOverflow(page);
  });

  test("say once that they couldn't be loaded", async ({ page }) => {
    await page.route("**/api/leagues/espn/**", async (route) => {
      const response = await route.fetch();
      const body = (await response.text()).replaceAll(
        /"opponentDefense":\{"state":"known","value":(null|\{[^}]*\})\}/g,
        '"opponentDefense":{"state":"unknown","reason":"readFailed"}',
      );
      await route.fulfill({ response, body });
    });
    const around = await openWeek(page, "espn/mock-espn-1");

    await expect(around.getByText("Couldn't load defense ranks.")).toHaveCount(
      1,
    );
    await expect(around.getByText(EXPLANATION)).not.toBeVisible();
    await expectNoHorizontalOverflow(page);
  });

  test("leave a Sleeper league as it was", async ({ page }) => {
    const around = await openWeek(page, "sleeper/mock-sl-1");

    await expect(around.getByText(EXPLANATION)).not.toBeVisible();
    await expect(around.getByText(/defense ranks/)).not.toBeVisible();
    await expect(around.getByText(/^vs [A-Z]/)).toHaveCount(0);
  });
});
