import { defineConfig, devices } from '@playwright/test';

// Runs against an app that is already started, for example with `docker compose up`.
export default defineConfig({
  testDir: './e2e',
  retries: 0,
  use: { baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:8080', trace: 'retain-on-failure' },
  projects: [{ name: 'chromium', use: devices['Desktop Chrome'] }],
});
