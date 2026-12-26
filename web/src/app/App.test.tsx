import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes, useLocation } from "react-router-dom";
import App from "./App";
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

function renderApp(route: string) {
  return renderWithProviders(
    <Routes>
      <Route path="/" element={<App />}>
        <Route path="*" element={<Where />} />
      </Route>
    </Routes>,
    route,
  );
}

const primary = () => screen.getByRole("navigation", { name: "Primary" });
const primaryLink = (name: string) =>
  within(primary()).getByRole("link", { name });

beforeEach(() => {
  useLeaguesQuery.mockReturnValue({ data: LEAGUES, isPending: false });
});

describe("App shell", () => {
  it("exposes landmarks, primary destinations and the theme toggle", () => {
    renderApp("/trending");
    expect(primaryLink("My team")).toHaveAttribute("href", "/league");
    expect(primaryLink("Market")).toHaveAttribute("href", "/trending");
    expect(primaryLink("Players")).toHaveAttribute("href", "/player");
    expect(screen.getByRole("main")).toHaveTextContent("/trending");
    expect(screen.getByLabelText("Theme")).toBeInTheDocument();
  });

  it("marks only the current destination with aria-current", () => {
    renderApp("/player");
    expect(
      within(primary()).getByRole("link", { name: "Players" }),
    ).toHaveAttribute("aria-current", "page");
    expect(
      within(primary()).getByRole("link", { name: "Market" }),
    ).not.toHaveAttribute("aria-current");
  });

  it("treats a league route as My team", () => {
    renderApp("/league/espn/1");
    expect(
      within(primary()).getByRole("link", { name: "My team" }),
    ).toHaveAttribute("aria-current", "page");
  });
});

describe("League pills", () => {
  it("link to each league and reflect the league in the URL", () => {
    renderApp("/league/sleeper/2");
    const pills = screen.getByRole("navigation", { name: "Leagues" });
    const sunday = within(pills).getByRole("link", { name: /Sunday Funday/ });
    const office = within(pills).getByRole("link", { name: /Office League/ });
    expect(sunday).toHaveAttribute("href", "/league/espn/1");
    expect(sunday).not.toHaveAttribute("aria-current");
    expect(office).toHaveAttribute("aria-current", "page");
  });

  it("have no active pill outside a league route", () => {
    renderApp("/trending");
    const pills = screen.getByRole("navigation", { name: "Leagues" });
    const links = within(pills).getAllByRole("link");
    expect(links.some((l) => l.hasAttribute("aria-current"))).toBe(false);
  });

  it("switch leagues by navigating", async () => {
    renderApp("/league/espn/1");
    await userEvent.click(screen.getByRole("link", { name: /Office League/ }));
    expect(screen.getByTestId("where")).toHaveTextContent("/league/sleeper/2");
    expect(screen.getByRole("link", { name: /Office League/ })).toHaveAttribute(
      "aria-current",
      "page",
    );
  });

  it("show a notice instead of pills when leagues fail to load", () => {
    useLeaguesQuery.mockReturnValue({ data: undefined, isError: true });
    renderApp("/trending");
    expect(screen.getByText("Leagues unavailable")).toBeInTheDocument();
  });
});
