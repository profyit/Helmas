import type { Page } from '@playwright/test';
import { expect, test } from '@playwright/test';

// Production service-worker behavior has its own suites; block workers here so
// native Playwright page routing can inject the API outage.
test.use({
  trace: 'off',
  screenshot: 'off',
  video: 'off',
  colorScheme: 'light',
  serviceWorkers: 'block',
});
function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Frontend acceptance requires ${name}.`);
  return value;
}
async function login(page: Page, technician = false): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  const email = page.getByLabel('Email', { exact: true });
  await expect(email).toBeVisible();
  await expect
    .poll(
      async () => {
        await email.fill(required(technician ? 'DEMO_TECHNICIAN_EMAIL' : 'DEMO_DISPATCHER_EMAIL'));
        await page
          .getByLabel('Password', { exact: true })
          .fill(required(technician ? 'DEMO_TECHNICIAN_PASSWORD' : 'DEMO_DISPATCHER_PASSWORD'));
        const response = page.waitForResponse(
          (value) =>
            value.request().method() === 'POST' &&
            new URL(value.url()).pathname === '/api/v1/account/login',
        );
        await page.getByRole('button', { name: 'Continue securely', exact: true }).click();
        const status = (await response).status();
        if (status !== 204 && status !== 429) throw new Error(`Login failed: ${String(status)}`);
        return status;
      },
      { timeout: 75_000, intervals: [5000] },
    )
    .toBe(204);
  await expect(page.getByText('Live updates connected', { exact: true })).toBeVisible();
}
async function fits(page: Page): Promise<void> {
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= document.documentElement.clientWidth,
    ),
  ).toBe(true);
}

async function readableBody(page: Page): Promise<void> {
  const colors = await page.locator('body').evaluate((element) => {
    const style = getComputedStyle(element);
    return { text: style.color, background: style.backgroundColor };
  });
  // WCAG relative luminance for the resolved opaque sRGB body colors.
  const luminance = (value: string): number => {
    const channels = value.match(/\d+(?:\.\d+)?/g);
    if (!value.startsWith('rgb(') || channels?.length !== 3)
      throw new Error('Expected opaque sRGB colors.');
    const linear = channels.map((channel) => {
      const normalized = Number(channel) / 255;
      return normalized <= 0.04045 ? normalized / 12.92 : ((normalized + 0.055) / 1.055) ** 2.4;
    });
    const [red = 0, green = 0, blue = 0] = linear;
    return red * 0.2126 + green * 0.7152 + blue * 0.0722;
  };
  const text = luminance(colors.text);
  const background = luminance(colors.background);
  expect(
    (Math.max(text, background) + 0.05) / (Math.min(text, background) + 0.05),
  ).toBeGreaterThanOrEqual(4.5);
}

test('theme preference persists and keyboard skip reaches main content on a narrow screen', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/');
  await page.keyboard.press('Tab');
  await expect(page.getByRole('link', { name: 'Skip to content' })).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.locator('#main-content')).toBeFocused();
  const toggle = page.getByRole('button', { name: 'Dark theme', exact: true });
  await expect(toggle).toHaveAttribute('aria-pressed', 'false');
  await readableBody(page);
  const light = await page
    .locator('body')
    .evaluate((element) => getComputedStyle(element).backgroundColor);
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-pressed', 'true');
  await readableBody(page);
  await expect
    .poll(() =>
      page.locator('body').evaluate((element) => getComputedStyle(element).backgroundColor),
    )
    .not.toBe(light);
  await page.reload();
  await expect(toggle).toHaveAttribute('aria-pressed', 'true');
  expect(await page.evaluate(() => localStorage.getItem('field-events-theme'))).toBe('dark');
  await fits(page);
});

test('dispatcher grid themes, keyboard detail navigation, dialog focus and API recovery work on tablet', async ({
  page,
}) => {
  test.setTimeout(150_000);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(error.name));
  await page.setViewportSize({ width: 768, height: 1024 });
  await login(page);
  const grid = page.locator('.ag-root-wrapper');
  await expect(grid).toBeVisible();
  const light = await grid.evaluate((element) => getComputedStyle(element).backgroundColor);
  await page.getByRole('button', { name: 'Dark theme', exact: true }).click();
  await expect(page.locator('html')).toHaveAttribute('data-ag-theme-mode', 'dark');
  await expect
    .poll(() => grid.evaluate((element) => getComputedStyle(element).backgroundColor))
    .not.toBe(light);
  await fits(page);
  // The grid loads every state, so narrow it to an assignable one before opening a row;
  // a closed or cancelled event offers no Assign/Reassign button to focus.
  await page.getByLabel('State Filter Input', { exact: true }).fill('New');
  const firstRow = page.locator('.ag-row').first();
  await expect(firstRow.locator('[col-id="status"]')).toHaveText('New');
  // Floating-filter header cells also expose role=gridcell, so target the first body cell.
  const cell = firstRow.getByRole('gridcell').first();
  await expect(cell).toBeVisible();
  const title = await cell.innerText();
  await cell.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: title, exact: true, level: 2 })).toBeVisible();
  await expect(page.locator('app-event-workspace div[tabindex="-1"]')).toBeFocused();
  const assign = page.getByRole('button', { name: /^(Assign|Reassign)$/ });
  await assign.click();
  await expect(page.getByRole('dialog').getByLabel('Technician', { exact: true })).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(assign).toBeFocused();
  await page.getByRole('link', { name: 'Back to events', exact: true }).click();
  await page.route('**/api/v1/events?**', (route) =>
    route.fulfill({
      status: 503,
      contentType: 'application/problem+json',
      body: JSON.stringify({ title: 'Unavailable' }),
    }),
  );
  await page.getByRole('button', { name: 'Refresh events', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('Events could not be loaded');
  await page.unroute('**/api/v1/events?**');
  await page.getByRole('button', { name: 'Refresh events', exact: true }).click();
  await expect(page.locator('.ag-row').first().getByRole('gridcell').first()).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
  expect(errors).toEqual([]);
});

test('technician cards, theme, native search and refresh on window focus work on mobile', async ({
  page,
}) => {
  test.setTimeout(150_000);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(error.name));
  await page.setViewportSize({ width: 390, height: 844 });
  await login(page, true);
  await expect(page.getByRole('heading', { name: 'My events', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Dark theme', exact: true }).click();
  await fits(page);
  await page.getByRole('link', { name: 'Available events', exact: true }).click();
  const input = page.getByLabel('Search available titles', { exact: true });
  await input.fill('Phase 7 absent fixture');
  await input.press('Enter');
  await expect(page.getByText('No available events.', { exact: true })).toBeVisible();
  const refreshed = page.waitForResponse(
    (value) =>
      value.request().method() === 'GET' &&
      new URL(value.url()).pathname === '/api/v1/available-events',
  );
  await page.evaluate(() => {
    window.dispatchEvent(new Event('focus'));
  });
  expect((await refreshed).status()).toBe(200);
  await page.getByRole('link', { name: 'My events', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'My events', exact: true })).toBeVisible();
  await fits(page);
  expect(errors).toEqual([]);
});
