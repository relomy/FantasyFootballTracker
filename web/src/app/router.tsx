import { createBrowserRouter } from "react-router-dom";
import App from "./App";
import LeaguePage from "@/pages/LeaguePage";
import HomePage from "@/pages/HomePage";
import DefaultLeagueRedirect from "@/pages/DefaultLeagueRedirect";
import PlayerPage from "@/pages/PlayerPage";
import TrendingPlayersPage from "@/pages/TrendingPlayersPage";

export const router = createBrowserRouter([
  {
    path: "/",
    element: <App />,
    children: [
      { index: true, element: <HomePage /> },
      // Bare `/league` resolves the default league (last-selected else first
      // configured) and redirects to /league/:provider/:leagueId.
      { path: "league", element: <DefaultLeagueRedirect /> },
      { path: "league/:provider/:leagueId", element: <LeaguePage /> },
      { path: "player", element: <PlayerPage /> },
      { path: "trending", element: <TrendingPlayersPage /> },
    ],
  },
]);
