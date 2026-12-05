/** @type {import('tailwindcss').Config} */
import { fontFamily } from "tailwindcss/defaultTheme";
import tailwindcssAnimate from "tailwindcss-animate";

// Semantic colours are backed by the design tokens in src/styles/tokens.css.
// Each is an HSL channel triplet so utilities can apply alpha, e.g. bg-primary/80.
const withOpacity = (variable) => `hsl(var(${variable}) / <alpha-value>)`;

export default {
  darkMode: ["class"],
  content: ["./index.html", "./src/**/*.{ts,tsx}"],
  theme: {
    extend: {
      colors: {
        border: withOpacity("--border"),
        input: withOpacity("--input"),
        ring: withOpacity("--ring"),
        background: withOpacity("--background"),
        foreground: withOpacity("--foreground"),
        primary: {
          DEFAULT: withOpacity("--primary"),
          foreground: withOpacity("--primary-foreground"),
        },
        secondary: {
          DEFAULT: withOpacity("--secondary"),
          foreground: withOpacity("--secondary-foreground"),
        },
        muted: {
          DEFAULT: withOpacity("--muted"),
          foreground: withOpacity("--muted-foreground"),
        },
        accent: {
          DEFAULT: withOpacity("--accent"),
          foreground: withOpacity("--accent-foreground"),
        },
        destructive: {
          DEFAULT: withOpacity("--destructive"),
          foreground: withOpacity("--destructive-foreground"),
        },
        scrim: withOpacity("--scrim"),
        card: {
          DEFAULT: withOpacity("--card"),
          foreground: withOpacity("--card-foreground"),
        },
        popover: {
          DEFAULT: withOpacity("--popover"),
          foreground: withOpacity("--popover-foreground"),
        },
        // Product status colours — distinct from the brand palette. They
        // communicate Adds, Drops, Attention and Serious (a player who won't
        // play) and must stay readable on both themes and paired with
        // text/structure, never colour alone.
        positive: {
          DEFAULT: withOpacity("--positive"),
          foreground: withOpacity("--positive-foreground"),
        },
        negative: {
          DEFAULT: withOpacity("--negative"),
          foreground: withOpacity("--negative-foreground"),
        },
        attention: {
          DEFAULT: withOpacity("--attention"),
          foreground: withOpacity("--attention-foreground"),
        },
        serious: {
          DEFAULT: withOpacity("--serious"),
          foreground: withOpacity("--serious-foreground"),
        },
      },
      borderRadius: {
        card: "var(--radius-card)",
        lg: "var(--radius)",
        md: "calc(var(--radius) - 2px)",
        sm: "calc(var(--radius) - 4px)",
      },
      fontFamily: {
        sans: ["var(--font-sans)", ...fontFamily.sans],
      },
      fontSize: {
        xs: "var(--text-xs)",
        sm: "var(--text-sm)",
        base: "var(--text-base)",
        lg: "var(--text-lg)",
        xl: "var(--text-xl)",
      },
      spacing: {
        card: "var(--space-card)",
      },
    },
  },
  plugins: [tailwindcssAnimate],
};
