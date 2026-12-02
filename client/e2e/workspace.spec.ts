import { expect, test } from '@playwright/test';

test('production workspace connects to the independent HTTPS backend', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Keep every event in view.' })).toBeVisible();
  await page.getByRole('button', { name: 'Check connection' }).click();
  await expect(page.getByRole('status')).toContainText('Connected to the workspace.');
});

test('deep links load the SPA and keyboard users can skip to content', async ({ page }) => {
  await page.goto('/dispatcher/events/test-link');
  await page.keyboard.press('Tab');
  await expect(page.getByRole('link', { name: 'Skip to content' })).toBeFocused();
  await expect(page.getByRole('heading', { name: 'Keep every event in view.' })).toBeVisible();
});

test('the production service worker registers on the client origin', async ({ page }) => {
  await page.goto('/');
  const scope = await page.evaluate(async () => (await navigator.serviceWorker.ready).scope);
  expect(new URL(scope).origin).toBe(new URL(page.url()).origin);
});

test('deployment metadata and worker scripts are not cached by the web server', async ({ browser, baseURL }) => {
  if (!baseURL) throw new Error('A client base URL is required.');
  const context = await browser.newContext({ serviceWorkers: 'block' });
  try {
    const page = await context.newPage();
    // The CSP allows only the framework's invariant inline script by hash; a changed
    // script body would silently come back as a blocked-script console error.
    const cspViolations: string[] = [];
    page.on('console', (message) => {
      if (message.text().includes('Content Security Policy')) cspViolations.push(message.text());
    });
    for (const path of ['/ngsw.json', '/ngsw-worker.js', '/index.html']) {
      const response = await page.goto(new URL(path, baseURL).href);
      if (!response) throw new Error('Expected an HTTP response.');
      expect(response.status()).toBe(200);
      expect(response.headers()['cache-control']).toBe('no-cache, no-store, must-revalidate');
      expect(response.headers()['x-content-type-options']).toBe('nosniff');
      expect(response.headers()['content-security-policy']).toContain("frame-ancestors 'none'");
    }
    expect(cspViolations).toEqual([]);
  } finally {
    await context.close();
  }
});
