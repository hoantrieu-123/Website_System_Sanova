/// <reference types="vitest" />
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Khi chạy "npm run dev", mọi lời gọi /api và /health được chuyển tới API (mặc định API local ở cổng 8080).
// Trỏ sang máy chủ khác: SANOVA_API=https://sanova-wms.duckdns.org npm run dev
const api = process.env.SANOVA_API ?? "http://localhost:8080";

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/api": { target: api, changeOrigin: true, secure: true },
      "/health": { target: api, changeOrigin: true, secure: true },
    },
  },
  build: {
    outDir: "dist",
    sourcemap: false,
    chunkSizeWarningLimit: 900,
  },
  test: {
    environment: "node",
  },
});
