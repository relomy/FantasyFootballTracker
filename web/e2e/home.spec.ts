import { expect, expectLayout, test } from "./support";

test.describe("Home", () => {
  test("opens first, with players to add and ones the experts have", async ({
    page,
    theme,
  }) => {
    await page.goto("/");

    await expect(page.getByText("Week 9")).toBeVisible();
    const worth = page.getByRole("region", { name: "Worth adding" });
    await expect(worth.getByRole("listitem").first()).toContainText("+18k");
    const quiet = page.getByRole("region", { name: /quiet on Sleeper/ });
    await expect(quiet.getByRole("listitem")).toContainText(["Jonah Pike"]);
    await expectLayout(page, theme);

    await quiet.getByRole("button", { name: /Jonah Pike/ }).click();
    await expect(
      quiet.getByRole("group", { name: "Jonah Pike" }),
    ).toContainText("Yours");

    await page
      .getByRole("button", { name: "Harbor League", exact: true })
      .click();
    await expectLayout(page, theme);
    await page.getByRole("link", { name: "See everyone in Market" }).click();
    await expect(page).toHaveURL(/\/trending$/);
  });
});
