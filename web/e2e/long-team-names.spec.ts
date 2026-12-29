// An ESPN team's name is its full ESPN name, which can run long. It wraps and is never cut off.
import type { Locator, Page } from "@playwright/test";
import { expect, expectNoHorizontalOverflow, test } from "./support";

// About 40 characters each, standing in for two of Office Gridiron's teams.
const MINE = "The Perpetually Rebuilding Marmot Cartel";
const THEIRS = "Extraordinarily Overcaffeinated Walruses";
const LONG = {
  "Cubicle Kings": MINE,
  "Break Room Ballers": THEIRS,
};
const WIDTHS = [360, 390, 768, 1280];

async function useLongNames(page: Page): Promise<void> {
  await page.route("**/api/**", async (route) => {
    const response = await route.fetch();
    let body = await response.text();
    for (const [short, long] of Object.entries(LONG))
      body = body.replaceAll(short, long);
    await route.fulfill({ response, body });
  });
}

/** Every line of the name lies on screen and inside every box that would clip it. */
async function expectUncut(scope: Locator, name: string): Promise<void> {
  const holder = scope.getByText(name).filter({ visible: true }).first();
  await expect(holder).toBeVisible();
  const cut = await holder.evaluate((element) => {
    const range = document.createRange();
    range.selectNodeContents(element);
    const lines = [...range.getClientRects()];
    if (lines.some((l) => l.left < -0.5 || l.right > window.innerWidth + 0.5))
      return true;
    for (let el: Element | null = element; el; el = el.parentElement) {
      const { overflowX, overflowY } = getComputedStyle(el);
      const box = el.getBoundingClientRect();
      const cutAcross = (l: DOMRect) =>
        l.left < box.left - 0.5 || l.right > box.right + 0.5;
      const cutDown = (l: DOMRect) =>
        l.top < box.top - 0.5 || l.bottom > box.bottom + 0.5;
      if (overflowX !== "visible" && lines.some(cutAcross)) return true;
      // The page itself scrolls down, so only an inner box can cut a line off.
      const inner = el !== document.documentElement && el !== document.body;
      if (inner && overflowY !== "visible" && lines.some(cutDown)) return true;
    }
    return false;
  });
  expect(cut, `"${name}" is cut off`).toBe(false);
}

async function expectWrapped(
  page: Page,
  scope: Locator,
  name: string,
): Promise<void> {
  await expectUncut(scope, name);
  await expectNoHorizontalOverflow(page);
}

for (const width of WIDTHS) {
  test.describe(`Long team names at ${width}px`, () => {
    test.use({ viewport: { width, height: 844 } });
    // Width is the only thing under test, so one project is enough.
    test.beforeEach(async ({ page }, info) => {
      test.skip(info.project.name !== "phone-light", "sets its own width");
      await useLongNames(page);
    });

    test("wrap in Standings, This week and Moves", async ({ page }) => {
      await page.goto("/league/espn/mock-espn-1");
      const around = page.getByRole("region", { name: "Around the league" });
      const open = (name: string) =>
        around.getByRole("button", { name, exact: true }).click();

      await expectWrapped(page, around.getByRole("list"), MINE);
      await expectWrapped(page, around.getByRole("list"), THEIRS);

      await open("This week");
      await expect(around).toContainText("Week 9");
      await expectWrapped(page, around, MINE);
      await expectWrapped(page, around, THEIRS);

      await open("Moves");
      await expect(around.getByRole("heading", { level: 3 })).not.toHaveCount(
        0,
      );
      await expectWrapped(page, around, MINE);
      await expectWrapped(page, around, THEIRS);
    });

    test("wrap on the player page", async ({ page }) => {
      // Rostered by the other team in Office Gridiron, then dropped by it.
      await page.goto("/player?playerId=m-101");
      await expectWrapped(page, page.getByRole("main"), THEIRS);
      await page.goto("/player?playerId=m-305");
      await expectWrapped(page, page.getByRole("main"), THEIRS);
    });
  });
}
