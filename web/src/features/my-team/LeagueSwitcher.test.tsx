import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useLocation } from "react-router-dom";
import LeagueSwitcher from "./LeagueSwitcher";
import { renderWithProviders } from "@/test/renderWithProviders";

const useLeaguesQuery = vi.fn<() => unknown>();
vi.mock("@/queries/leagues", () => ({
  useLeaguesQuery: () => useLeaguesQuery(),
}));

const LEAGUES = [
  { provider: "espn", leagueId: "1", name: "Sunday Funday", season: 2026 },
  { provider: "sleeper", leagueId: "2", name: "Office League", season: 2026 },
];

function Where() {
  return <div data-testid="where">{useLocation().pathname}</div>;
}

const renderSwitcher = (route: string) =>
  renderWithProviders(
    <>
      <LeagueSwitcher />
      <Where />
    </>,
    route,
  );

const chips = () => screen.getByRole("navigation", { name: "Leagues" });
const chip = (name: string) => within(chips()).getByRole("link", { name });

beforeEach(() => {
  useLeaguesQuery.mockReturnValue({ data: LEAGUES });
});

describe("League switcher", () => {
  it("shows short codes, named in full, linking to each league", () => {
    renderSwitcher("/league/sleeper/2");
    expect(chip("Sunday Funday")).toHaveTextContent(/^SF$/);
    expect(chip("Sunday Funday")).toHaveAttribute("href", "/league/espn/1");
    expect(chip("Sunday Funday")).not.toHaveAttribute("aria-current");
    expect(chip("Office League")).toHaveTextContent(/^OL$/);
    expect(chip("Office League")).toHaveAttribute("aria-current", "page");
  });

  it("switches leagues by navigating", async () => {
    renderSwitcher("/league/espn/1");
    await userEvent.click(chip("Office League"));
    expect(screen.getByTestId("where")).toHaveTextContent("/league/sleeper/2");
    expect(chip("Office League")).toHaveAttribute("aria-current", "page");
  });

  it("shows a notice instead of chips when leagues fail to load", () => {
    useLeaguesQuery.mockReturnValue({ data: undefined, isError: true });
    renderSwitcher("/league/espn/1");
    expect(screen.getByText("Leagues unavailable")).toBeInTheDocument();
  });
});
