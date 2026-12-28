/// <reference types="vitest/config" />
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// The dev proxy keeps the session cookie same-origin with the page.
const apiTarget = process.env.API_ORIGIN ?? "http://localhost:5000";

export default defineConfig({
  plugins: [react()],
  server: { proxy: { "/api": apiTarget } },
  test: {
    environment: "jsdom",
    setupFiles: ["./src/test/setup.ts"],
    globals: true,
  },
});
