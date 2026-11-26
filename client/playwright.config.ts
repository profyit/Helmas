import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: './e2e',
  use: {
    ...devices['Desktop Edge'],
    channel: 'msedge',
    baseURL: process.env['FIELD_EVENTS_CLIENT_URL'] ?? 'https://localhost:4300',
    trace: 'retain-on-failure',
  },
});
