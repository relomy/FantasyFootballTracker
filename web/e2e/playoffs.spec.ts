// The Playoffs tab: a bracket that fits a phone without sideways scrolling, with long team names.
import type { Page } from "@playwright/test";
import {
  expect,
  expectLayout,
  expectNoHorizontalOverflow,
  test,
} from "./support";

async function openPlayoffs(page: Page) {
  await page.goto("/league/espn/mock-espn-1");
  const around = page.getByRole("region", { name: "Around the league" });
  await around.getByRole("button", { name: "Playoffs" }).click();
  await expect(around.getByRole("list", { name: /^Final/ })).toBeVisible();
  return around;
}

test("shows the bracket and the other playoff games", async ({
  page,
  theme,
}) => {
  const around = await openPlayoffs(page);

  await expect(
    around.getByRole("list", { name: "Semifinals, week 16, live" }),
  ).toContainText("Cubicle Kings");
  await expect(
    around.getByRole("group", { name: "3rd place, week 17" }),
  ).toBeVisible();
  await expectLayout(page, theme);

  await around
    .getByRole("button", { name: "See both lineups in your semifinal" })
    .click();
  await expect(around.getByRole("button", { name: "This week" })).toBeFocused();
});

for (const width of [360, 390, 768, 1280]) {
  test(`fits ${width}px with 40-character team names`, async ({
    page,
  }, info) => {
    test.skip(info.project.name !== "phone-light", "sets its own width");
    await page.setViewportSize({ width, height: 844 });
    const long = "The Perpetually Rebuilding Marmot Cartel";
    await page.route("**/api/**", async (route) => {
      const response = await route.fetch();
      const body = (await response.text()).replaceAll("Cubicle Kings", long);
      await route.fulfill({ response, body });
    });

    const around = await openPlayoffs(page);

    const names = around.getByText(long);
    await expect(names).not.toHaveCount(0);
    const cut = await names.evaluateAll((all) =>
      all.some((el) => el.scrollWidth > el.clientWidth + 1 && el.clientWidth),
    );
    expect(cut).toBe(false);
    await expectNoHorizontalOverflow(page);
  });
}

test("gives every bracket row room for its name at 360px", async ({
  page,
}, info) => {
  test.skip(info.project.name !== "phone-light", "sets its own width");
  await page.setViewportSize({ width: 360, height: 844 });
  // A one-line name against one that needs two or three lines, as long as the real league's.
  await page.route("**/playoffs", async (route) => {
    const response = await route.fetch();
    const body = (await response.text())
      .replaceAll("Spreadsheet Squad", "Gronk Gronk Touchdowns")
      .replaceAll("Standup Skippers", "Mixon It Up Fellas")
      .replaceAll("Cubicle Kings", "Owls");
    await route.fulfill({ response, body });
  });

  const around = await openPlayoffs(page);

  const squeezed = await around
    .getByRole("list")
    .locator("li p")
    .evaluateAll((rows) =>
      rows
        .filter((row) => {
          const box = row.getBoundingClientRect();
          const { paddingTop, paddingBottom } = getComputedStyle(row);
          return [...row.children].some((child) => {
            const r = child.getBoundingClientRect();
            return (
              r.top < box.top + parseFloat(paddingTop) - 0.5 ||
              r.bottom > box.bottom - parseFloat(paddingBottom) + 0.5
            );
          });
        })
        .map((row) => row.textContent),
    );
  expect(squeezed).toEqual([]);
});

test("shows a Sleeper bracket whose seeds are not known", async ({ page }) => {
  await page.goto("/league/sleeper/mock-sl-2");
  const around = page.getByRole("region", { name: "Around the league" });
  await around.getByRole("button", { name: "Playoffs" }).click();

  const final = around.getByRole("list", { name: "Final, week 17" });
  await expect(final).toContainText("To be decided");
  await expect(around).toContainText("Harbor Hawks");
  await expect(around).not.toContainText("Seed");
  await expectNoHorizontalOverflow(page);
});
