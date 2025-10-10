/** @type {import('tailwindcss').Config} */
import { fontFamily } from "tailwindcss/defaultTheme";
import tailwindcssAnimate from "tailwindcss-animate";

export default {
  darkMode: ["class"],
  content: ["./index.html", "./src/**/*.{ts,tsx}"],
  theme: {
    extend: {
      colors: {
        primary: {
          DEFAULT: "#10B981", // emerald-500
          foreground: "#FFFFFF",
        },
        secondary: {
          DEFAULT: "#064E3B", // emerald-900 for darker accents
          foreground: "#A7F3D0",
        },
        accent: {
          DEFAULT: "#34D399", // emerald-400
          foreground: "#064E3B",
        },
      },
      fontFamily: {
        sans: ["Inter", ...fontFamily.sans],
      },
    },
  },
  plugins: [tailwindcssAnimate],
};
