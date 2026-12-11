import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Dev: Vite on 5173 proxies /api to WPSM API (5128) so the refresh cookie stays same-origin.
// changeOrigin stays false: the API compares Origin with Host before rotating the refresh token.
// Build: output goes to src/API/wwwroot and the API serves it.
export default defineConfig({
  // No "@" alias: imports are relative so the editor resolves them without extra config.
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/api": { target: "http://localhost:5128", changeOrigin: false },
      // SignalR (payment events): WebSocket upgrade passes through.
      "/hubs": { target: "http://localhost:5128", changeOrigin: false, ws: true },
    },
  },
  build: {
    outDir: "../API/wwwroot",
    emptyOutDir: true,
    rolldownOptions: {
      output: {
        manualChunks(id) {
          if (!id.includes("node_modules")) return undefined;
          if (id.includes("@mui/icons-material")) return "mui-icons";
          if (id.includes("@mui/") || id.includes("@emotion/")) return "mui-vendor";
          if (id.includes("react-dom") || id.includes("react-router") || id.includes("react-redux") || id.includes("@reduxjs/toolkit") || id.includes("\\react\\") || id.includes("/react/")) {
            return "react-vendor";
          }
          if (id.includes("@microsoft/signalr") || id.includes("axios") || id.includes("jwt-decode")) return "network-vendor";
          return "vendor";
        },
      },
    },
  },
});
