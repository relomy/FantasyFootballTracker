import { expect, expectLayout, test } from "./support";

const NARROW = { width: 360, height: 800 };

test.describe("Next matchup in player details", () => {
  test("Waiver ranks names this week's opponent and how easy it is", async ({
    page,
    theme,
  }) => {
    await page.goto("/trending");
    await page.getByRole("button", { name: "FantasyPros" }).click();
    await page.getByRole("button", { name: /^Marcus Reed, RB/ }).click();

    const details = page.getByRole("group", { name: "Marcus Reed" });
    await expect(details).toContainText("This week");
    await expect(details).toContainText("vs DAL · Easy");
    await expect(details).toContainText(
      "Allows 27.4 points a game to RBs: 28th of 32. The average defense allows 22.9. 32nd allows the most. From ESPN.",
    );
    await expectLayout(page, theme);
    await page.setViewportSize(NARROW);
    // The desktop side panel stays until the app hears of the new width.
    await expect(page.getByRole("complementary")).toHaveCount(0);
    await expectLayout(page, theme);
  });

  test("Rising, Falling and Home show it too", async ({ page, theme }) => {
    await page.setViewportSize(NARROW);
    await page.goto("/trending");
    await page.getByRole("button", { name: "Rising" }).click();
    await page.getByRole("button", { name: /Jalen Brooks/ }).click();
    const rising = page.getByRole("group", { name: "Jalen Brooks" });
    await expect(rising).toContainText("Next week");
    await expect(rising).toContainText("vs ARI · Easy");
    await expectLayout(page, theme);

    await page.getByRole("button", { name: "Falling" }).click();
    await page.getByRole("button", { name: /Owen Fischer/ }).click();
    await expect(
      page.getByRole("group", { name: "Owen Fischer" }),
    ).toContainText("vs NYG · Easy");
    await expectLayout(page, theme);

    await page.goto("/");
    await page
      .getByRole("region", { name: /quiet on Sleeper/ })
      .getByRole("button", { name: /Jonah Pike/ })
      .click();
    const home = page.getByRole("group", { name: "Jonah Pike" });
    await expect(home).toContainText("Week 10");
    await expect(home).toContainText("On a bye this week.");
    await expectLayout(page, theme);
  });

  test("a failed read leaves the rest of the card", async ({ page, theme }) => {
    await page.route("**/api/players/*/next-matchup", (route) =>
      route.fulfill({
        json: { nextMatchup: { state: "unknown", reason: "readFailed" } },
      }),
    );
    await page.setViewportSize(NARROW);
    await page.goto("/trending");
    await page.getByRole("button", { name: /^Theo Vance, RB/ }).click();

    const details = page.getByRole("group", { name: "Theo Vance" });
    await expect(details).toContainText("Couldn't check the matchup");
    await expect(details).toContainText("FAAB");
    await expectLayout(page, theme);
  });
});
