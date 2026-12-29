// Defense ranks in This week: shown for the ESPN league, said once when unread, absent for Sleeper.
import type { Locator, Page } from "@playwright/test";
import { expect, expectNoHorizontalOverflow, test } from "./support";

const EXPLANATION = "32nd allows the most";

async function openWeek(page: Page, league: string): Promise<Locator> {
  await page.goto(`/league/${league}`);
  const around = page.getByRole("region", { name: "Around the league" });
  await around.getByRole("button", { name: "This week", exact: true }).click();
  await expect(around).toContainText("Week 9");
  return around;
}

test.describe("Defense ranks in This week", () => {
  test.use({ viewport: { width: 360, height: 780 } });

  test("show the opponent on closed rows, in words", async ({ page }) => {
    const around = await openWeek(page, "espn/mock-espn-1");

    await expect(around.getByText("vs DAL · Easy")).toBeVisible();
    await expect(around.getByText("vs PIT · Tough")).toBeVisible();
    await expect(around.getByText("vs JAX", { exact: true })).toBeVisible();
    await expect(around.getByText("Doubtful")).toBeVisible();
    await expect(around.getByText("Bye", { exact: true })).toBeVisible();
    await expect(around.getByText(/of 32/)).toHaveCount(0);
    await expect(around.locator("li button[aria-expanded=true]")).toHaveCount(
      0,
    );
    // The row with a bye and nobody opposite has nothing to open.
    await expect(around.getByRole("button", { name: /D\. Cole/ })).toHaveCount(
      0,
    );
    const heights = await around
      .locator("li button")
      .evaluateAll((rows) => rows.map((r) => r.getBoundingClientRect().height));
    expect(Math.min(...heights)).toBeGreaterThanOrEqual(44);
    await expectNoHorizontalOverflow(page);
  });

  test("open one row at a time, and Escape closes it", async ({ page }) => {
    const around = await openWeek(page, "espn/mock-espn-1");
    const quarterbacks = around.getByRole("button", {
      name: /S\. Grant.*A\. Stone/,
    });
    const backs = around.getByRole("button", { name: /M\. Reed/ });

    await backs.click();
    await expect(backs).toHaveAttribute("aria-expanded", "true");
    await expect(
      around.getByText("DAL allows 27.4 points a game to RBs: 28th of 32."),
    ).toBeVisible();
    await expect(
      around.getByText("The average defense allows 22.9."),
    ).toBeVisible();
    await expectNoHorizontalOverflow(page);

    await quarterbacks.click();
    await expect(backs).toHaveAttribute("aria-expanded", "false");
    await expect(
      around.getByText("LV allows 17.8 points a game to QBs: 21st of 32."),
    ).toBeVisible();
    await expect(around.getByText(EXPLANATION)).toHaveCount(1);
    await expectNoHorizontalOverflow(page);

    await page.keyboard.press("Escape");
    await expect(quarterbacks).toHaveAttribute("aria-expanded", "false");
    await expect(quarterbacks).toBeFocused();
    await expect(around.getByText(EXPLANATION)).toHaveCount(0);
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
    await expect(around.locator("li button")).toHaveCount(0);
    await expectNoHorizontalOverflow(page);
  });

  test("leave a Sleeper league as it was", async ({ page }) => {
    const around = await openWeek(page, "sleeper/mock-sl-1");

    await expect(around.locator("li button")).toHaveCount(0);
    await expect(around.getByText(/defense ranks/)).not.toBeVisible();
    await expect(around.getByText(/^vs [A-Z]/)).toHaveCount(0);
  });
});
