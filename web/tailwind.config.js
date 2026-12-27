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
        raised: withOpacity("--raised"),
        heading: withOpacity("--heading"),
        foreground: withOpacity("--foreground"),
        scrim: withOpacity("--scrim"),
        unchecked: withOpacity("--unchecked"),
        "cant-play": withOpacity("--cant-play"),
        "being-added": withOpacity("--being-added"),
        "being-dropped": withOpacity("--being-dropped"),
        card: {
          DEFAULT: withOpacity("--card"),
          foreground: withOpacity("--card-foreground"),
        },
        popover: {
          DEFAULT: withOpacity("--popover"),
          foreground: withOpacity("--popover-foreground"),
        },
        primary: {
          DEFAULT: withOpacity("--primary"),
          foreground: withOpacity("--primary-foreground"),
        },
        secondary: {
          DEFAULT: withOpacity("--secondary"),
          foreground: withOpacity("--secondary-foreground"),
        },
        accent: {
          DEFAULT: withOpacity("--accent"),
          foreground: withOpacity("--accent-foreground"),
        },
        muted: {
          DEFAULT: withOpacity("--muted"),
          foreground: withOpacity("--muted-foreground"),
        },
        // Signal colours, one meaning each (docs/design-system.md). `-cell` is its filled form.
        "add-now": {
          DEFAULT: withOpacity("--add-now"),
          cell: withOpacity("--add-now-cell"),
          "cell-foreground": withOpacity("--add-now-cell-foreground"),
        },
        wait: {
          DEFAULT: withOpacity("--wait"),
          cell: withOpacity("--wait-cell"),
          "cell-foreground": withOpacity("--wait-cell-foreground"),
        },
        yours: {
          DEFAULT: withOpacity("--yours"),
          cell: withOpacity("--yours-cell"),
          "cell-foreground": withOpacity("--yours-cell-foreground"),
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
