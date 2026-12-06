import {
  expect,
  expectInjuryBadge,
  expectLayout,
  expectWaiverTag,
  test,
} from "./support";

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
