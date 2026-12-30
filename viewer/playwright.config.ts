import { defineConfig, devices } from '@playwright/test';

const PORT = 4317;

// QUIRK(Playwright): its workers read this config again without the runner's arguments.
if (process.argv.includes('--project=full-stack')) process.env['DYDO_E2E_FULL_STACK'] = '1';
const fullStack = process.env['DYDO_E2E_FULL_STACK'] === '1';
const chrome = { ...devices['Desktop Chrome'], viewport: { width: 1600, height: 1000 } };

export default defineConfig({
  testDir: 'e2e',
  fullyParallel: true,
  forbidOnly: Boolean(process.env['CI']),
  reporter: [['list']],
  timeout: 60_000,
  expect: { timeout: 30_000 },
  use: {
    baseURL: `http://localhost:${String(PORT)}`,
    trace: 'retain-on-failure',
  },
  projects: fullStack
    ? [{ name: 'full-stack', testMatch: 'full-stack.spec.ts', use: chrome }]
    : [{ name: 'chromium', testIgnore: 'full-stack.spec.ts', use: chrome }],
  ...(fullStack
    ? {}
    : {
        webServer: {
          command: `pnpm run build && pnpm exec vite preview --port ${String(PORT)} --strictPort`,
          url: `http://localhost:${String(PORT)}`,
          reuseExistingServer: !process.env['CI'],
          timeout: 120_000,
        },
      }),
});
