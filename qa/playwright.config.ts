import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  outputDir: './results',
  forbidOnly: true,
  retries: 0, // a flaky pass is a failure
  timeout: 45_000,
  reporter: [['list']],
  use: {
    ...devices['Desktop Chrome'],
    baseURL: process.env.BASE_URL,
    // Browsers look for *.localhost on their own machine; here the identity provider is another container.
    launchOptions: { args: ['--host-resolver-rules=MAP idp.localhost idp'] },
    screenshot: 'on',
    trace: 'retain-on-failure',
  },
});
