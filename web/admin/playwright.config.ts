import { randomUUID } from "node:crypto";
import { defineConfig } from "@playwright/test";

process.env.OWNER_SETUP_CODE ??= randomUUID();
const port = process.env.GATEWAY_PORT ?? "8090";
const address = `http://localhost:${port}`;
const minute = 60_000;

export default defineConfig({
  testDir: "e2e",
  timeout: 2 * minute,
  workers: 1,
  forbidOnly: Boolean(process.env.CI),
  reporter: "list",
  use: {
    baseURL: address,
    ...(process.env.BROWSER_PATH && { launchOptions: { executablePath: process.env.BROWSER_PATH } }),
  },
  webServer: {
    command: `dotnet run --project ../../src/AppHost -- --Local:GatewayPort=${port} --Local:OwnerSetupCode=${process.env.OWNER_SETUP_CODE}`,
    url: address,
    timeout: 5 * minute,
    gracefulShutdown: { signal: "SIGTERM", timeout: minute / 2 },
  },
});
