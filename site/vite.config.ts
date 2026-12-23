import { defineConfig } from "vite";
import { fileURLToPath } from "node:url";

export default defineConfig({
  base: process.env.VITE_SITE_BASE_PATH ?? "/",
  build: {
    rollupOptions: {
      input: {
        site: fileURLToPath(new URL("./index.html", import.meta.url)),
        pageview: fileURLToPath(new URL("./src/pageview.ts", import.meta.url)),
      },
    },
  },
});
