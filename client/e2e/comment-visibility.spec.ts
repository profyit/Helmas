import type { APIRequestContext, Browser, BrowserContext, Page } from '@playwright/test';
import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';

test.use({ trace: 'off', screenshot: 'off', video: 'off', actionTimeout: 15_000 });

function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Comment acceptance requires ${name}.`);
  return value;
}
/**
 * The OAuth token is held in memory so only redirect correlation survives a navigation, so the
 * session can only move through in-app links: a reload after signing in drops back to the welcome
 * page by design.
 */
async function login(page: Page, technician = false): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page
    .getByLabel('Email', { exact: true })
    .fill(required(technician ? 'DEMO_TECHNICIAN_EMAIL' : 'DEMO_DISPATCHER_EMAIL'));
  await page
    .getByLabel('Password', { exact: true })
    .fill(required(technician ? 'DEMO_TECHNICIAN_PASSWORD' : 'DEMO_DISPATCHER_PASSWORD'));
  await page.getByRole('button', { name: 'Continue securely' }).click();
  await expect(page.getByText('Live updates connected', { exact: true })).toBeVisible();
}
async function create(request: APIRequestContext): Promise<string> {
  const title = `Comments ${randomUUID()}`;
  const response = await request.post(
    `${required('FIELD_EVENTS_AGENT_URL')}/api/v1/source/events`,
    {
      headers: { 'X-Api-Key': required('DEMO_SOURCE_API_KEY') },
      data: {
        schemaVersion: 1,
        externalEventId: randomUUID(),
        type: 'comment-acceptance',
        title,
        priority: 4,
        occurredAtUtc: new Date().toISOString(),
      },
    },
  );
  expect(response.status()).toBe(202);
  return title;
}
async function openDispatcher(page: Page, title: string): Promise<void> {
  await page.getByRole('link', { name: 'Events', exact: true }).click();
  await page.getByLabel('Event Filter Input', { exact: true }).fill(title);
  await expect(page.getByRole('gridcell', { name: title, exact: true })).toBeVisible({
    timeout: 30_000,
  });
  await page.getByRole('gridcell', { name: title, exact: true }).click();
  await expect(page.getByRole('heading', { name: title, level: 2 })).toBeVisible();
}
async function assign(page: Page, email: string): Promise<void> {
  await page.getByRole('button', { name: 'Assign', exact: true }).click();
  const option = page
    .getByRole('dialog')
    .locator('option')
    .filter({ hasText: new RegExp(`^${email.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')} ·`) });
  const value = await option.getAttribute('value');
  if (!value) throw new Error('Enabled technician not found');
  await page.getByRole('dialog').getByLabel('Technician', { exact: true }).selectOption(value);
  await page.getByRole('button', { name: 'Confirm assignment', exact: true }).click();
  await expect(page.getByRole('list', { name: 'Event history' })).toContainText(
    'Assign → Assigned',
  );
}
async function session(browser: Browser): Promise<{ context: BrowserContext; page: Page }> {
  const context = await browser.newContext({ serviceWorkers: 'block' });
  return { context, page: await context.newPage() };
}

test('a dispatcher comment reaches the technician without a false validation error', async ({
  browser,
  request,
}) => {
  test.setTimeout(180_000);
  const dispatcher = await session(browser);
  const technician = await session(browser);
  try {
    const title = await create(request);
    await login(dispatcher.page);
    await openDispatcher(dispatcher.page, title);
    await assign(dispatcher.page, required('DEMO_TECHNICIAN_EMAIL'));
    await expect(dispatcher.page.getByRole('region', { name: 'Comments' })).toContainText(
      'No comments.',
    );

    const note = `Dispatcher note ${randomUUID()}`;
    await dispatcher.page.getByLabel('Comment', { exact: true }).fill(note);
    const response = dispatcher.page.waitForResponse(
      (value) => value.request().method() === 'POST' && value.url().endsWith('/commands'),
    );
    await dispatcher.page.getByRole('button', { name: 'Add comment', exact: true }).click();
    expect((await response).status()).toBe(200);

    // An accepted comment empties the field; it must not be re-reported as missing.
    await expect(dispatcher.page.getByLabel('Comment', { exact: true })).toHaveValue('');
    await expect(dispatcher.page.getByRole('region', { name: 'Comments' })).toContainText(note);
    await expect(dispatcher.page.locator('[role="alert"]')).toHaveCount(0);

    await login(technician.page, true);
    await technician.page.getByRole('gridcell', { name: title, exact: true }).click();
    await expect(technician.page.getByRole('heading', { name: title, level: 2 })).toBeVisible();
    await expect(technician.page.getByRole('region', { name: 'Comments' })).toContainText(note);
    await expect(
      technician.page.getByRole('region', { name: 'Comments' }),
    ).toContainText(required('DEMO_DISPATCHER_EMAIL'));
    await expect(
      technician.page.getByRole('list', { name: 'Event history' }),
    ).toContainText('AddComment');
    await expect(technician.page.locator('[role="alert"]')).toHaveCount(0);
  } finally {
    await Promise.all([dispatcher.context.close(), technician.context.close()]);
  }
});
