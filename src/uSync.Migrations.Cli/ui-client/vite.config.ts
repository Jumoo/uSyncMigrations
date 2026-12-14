import { defineConfig } from "vite";

// builds the local UI into the tool's wwwroot folder (git ignored),
// which is copied next to usync-migrate when it's built.
export default defineConfig({
  base: "./",
  build: {
    outDir: "../wwwroot",
    emptyOutDir: true,
    sourcemap: true,
  },
});
