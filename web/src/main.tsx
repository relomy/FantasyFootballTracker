import React from "react";
import ReactDOM from "react-dom/client";
import { RouterProvider } from "react-router-dom";
import { router } from "./app/router";
import "./styles/tailwind.css";

import { QueryClientProvider } from "@tanstack/react-query";
import { ReactQueryDevtools } from "@tanstack/react-query-devtools";
import { queryClient } from "@/lib/queryClient";
import { Toaster } from "@/components/ui/sonner";
// import { toast } from "sonner";

const enableDevtools = import.meta.env.VITE_ENABLE_QUERY_DEVTOOLS === "true";

ReactDOM.createRoot(document.getElementById("root")!).render(
  <React.StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
      {enableDevtools && <ReactQueryDevtools initialIsOpen={false} />}
      <Toaster richColors closeButton />
    </QueryClientProvider>
  </React.StrictMode>,
);
