import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import { readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";

const apiOrigin = process.env.IOTMATE_DEV_API_ORIGIN || process.env.IOTMATE_DEV_API_ORIGIN || "http://localhost:8090";
const packageInfo = JSON.parse(readFileSync(new URL("./package.json", import.meta.url), "utf8"));
let commit = process.env.IOTMATE_BUILD_COMMIT || process.env.IOTMATE_BUILD_COMMIT || "";
if (!commit) {
  try { commit = execFileSync("git", ["rev-parse", "HEAD"], { timeout: 2000, windowsHide: true, encoding: "utf8", stdio: ["ignore", "pipe", "ignore"] }).trim(); } catch { /* Source archives may omit Git metadata. */ }
}
const buildInfo = {
  version: packageInfo.version,
  release: process.env.IOTMATE_RELEASE || process.env.IOTMATE_RELEASE || "本地构建",
  commit: /^[a-f0-9]{40}$/i.test(commit) ? commit : null,
  builtAt: new Date(process.env.IOTMATE_BUILD_TIME || process.env.IOTMATE_BUILD_TIME || Date.now()).toISOString(),
};
if ((process.env.IOTMATE_RELEASE || process.env.IOTMATE_RELEASE) && !buildInfo.commit) throw new Error("Release builds require a full IOTMATE_BUILD_COMMIT SHA.");

export default defineConfig({
  // The IoTMate portal owns public pages and downloads. Never copy old installers.
  publicDir: buildInfo.release.startsWith("iotmate-online-") ? false : "public",
  define: { __IOTMATE_BUILD__: JSON.stringify(buildInfo) },
  plugins: [react(), {
    name: "iotmate-build-info",
    generateBundle() { this.emitFile({ type: "asset", fileName: "build-info.json", source: JSON.stringify(buildInfo, null, 2) + "\n" }); },
  }],
  server: {
    port: 5174,
    proxy: {
      "/api/online/models": {
        target: apiOrigin,
        changeOrigin: true,
        rewrite: () => "/v1/models",
      },
      "/api/sonnet": {
        target: apiOrigin,
        changeOrigin: true,
      },
      "/api/iotmate": {
        target: apiOrigin,
        changeOrigin: true,
      },
      "/v1": {
        target: apiOrigin,
        changeOrigin: true,
      },
    },
  },
});
