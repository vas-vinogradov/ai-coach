import { defineConfig, devices } from '@playwright/test';

const webUrl = process.env.ROADMAP80_WEB_URL ?? 'http://localhost:5001';

export default defineConfig({
  testDir: './smoke',
  timeout: 45_000,
  expect: {
    timeout: 12_000
  },
  fullyParallel: false,
  workers: 1,
  reporter: [['list']],
  use: {
    baseURL: webUrl,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure'
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] }
    }
  ]
});
