import type { APIRequestContext, Browser, BrowserContext, Page } from '@playwright/test';
import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';

test.use({ trace: 'off', screenshot: 'off', video: 'off', actionTimeout: 15_000 });
function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Workflow acceptance requires ${name}.`);
  return value;
}
async function login(
  page: Page,
  role: 'DISPATCHER' | 'TECHNICIAN' | 'SECOND_TECHNICIAN',
): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page.getByLabel('Email', { exact: true }).fill(required(`DEMO_${role}_EMAIL`));
  await page.getByLabel('Password', { exact: true }).fill(required(`DEMO_${role}_PASSWORD`));
  await page.getByRole('button', { name: 'Continue securely' }).click();
  await expect(page.getByText('Live updates connected', { exact: true })).toBeVisible();
}
async function create(request: APIRequestContext): Promise<string> {
  const title = `Workflow ${randomUUID()}`;
  const response = await request.post(
    `${required('FIELD_EVENTS_AGENT_URL')}/api/v1/source/events`,
    {
      headers: { 'X-Api-Key': required('DEMO_SOURCE_API_KEY') },
      data: {
        schemaVersion: 1,
        externalEventId: randomUUID(),
        type: 'workflow-acceptance',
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
  await expect(page.getByRole('heading', { name: title, exact: true, level: 2 })).toBeVisible();
}
async function assign(page: Page, email: string, reassign = false): Promise<void> {
  await page.getByRole('button', { name: reassign ? 'Reassign' : 'Assign', exact: true }).click();
  const option = page
    .getByRole('dialog')
    .locator('option')
    .filter({ hasText: new RegExp(`^${email.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')} ·`) });
  const value = await option.getAttribute('value');
  if (!value) throw new Error('Enabled technician not found');
  await page.getByRole('dialog').getByLabel('Technician', { exact: true }).selectOption(value);
  await page.getByRole('button', { name: 'Confirm assignment', exact: true }).click();
}
async function action(page: Page, trigger: string, next: string): Promise<void> {
  const response = page.waitForResponse(
    (value) => value.request().method() === 'POST' && value.url().endsWith('/commands'),
  );
  await page.getByRole('button', { name: trigger, exact: true }).click();
  expect((await response).status()).toBe(200);
  await expect(page.getByRole('list', { name: 'Event history' })).toContainText(
    `${trigger} → ${next}`,
  );
}
async function session(
  browser: Browser,
  mobile = false,
): Promise<{ context: BrowserContext; page: Page }> {
  const context = await browser.newContext({
    ...(mobile ? { viewport: { width: 390, height: 844 } } : {}),
    serviceWorkers: 'block',
  });
  return { context, page: await context.newPage() };
}
async function available(page: Page, title: string): Promise<ReturnType<Page['locator']>> {
  await page.getByRole('link', { name: 'Available events', exact: true }).click();
  await page.getByLabel('Search available titles', { exact: true }).fill(title);
  await page.getByRole('button', { name: 'Search available events', exact: true }).click();
  const row = page.locator('app-available-events article').filter({ hasText: title });
  await expect(row).toBeVisible({ timeout: 30_000 });
  return row;
}

test('two technicians complete offline assignment, lost response recovery, work and reassignment live', async ({
  browser,
  request,
}) => {
  test.setTimeout(180_000);
  const dispatcher = await session(browser);
  const first = await session(browser, true);
  const second = await session(browser, true);
  try {
    await login(dispatcher.page, 'DISPATCHER');
    const title = await create(request);
    await openDispatcher(dispatcher.page, title);
    const id = dispatcher.page.url().split('/').at(-1);
    if (!id) throw new Error('Missing event route');
    await assign(dispatcher.page, required('DEMO_TECHNICIAN_EMAIL'));
    await expect(dispatcher.page.getByRole('list', { name: 'Event history' })).toContainText(
      'Assign → Assigned',
    );
    await login(first.page, 'TECHNICIAN');
    await first.page.getByRole('gridcell', { name: title, exact: true }).click();
    let loseResponse = true;
    await first.page.route('**/api/v1/events/*/commands', async (route) => {
      if (!loseResponse) {
        await route.continue();
        return;
      }
      loseResponse = false;
      const response = await route.fetch();
      expect(response.status()).toBe(200);
      await route.abort('failed');
    });
    await first.page.getByRole('button', { name: 'Start', exact: true }).click();
    await expect(
      first.page.getByText('The action outcome is unconfirmed.', { exact: false }),
    ).toBeVisible();
    await first.page.getByRole('button', { name: 'Retry previous action', exact: true }).click();
    await expect(first.page.getByRole('list', { name: 'Event history' })).toContainText(
      'Start → InProgress',
    );
    await first.page.unroute('**/api/v1/events/*/commands');
    await action(first.page, 'Wait', 'Waiting');
    await action(first.page, 'Resume', 'InProgress');
    await first.page.getByLabel('Comment', { exact: true }).fill('Technician field note');
    const commentResponse = first.page.waitForResponse(
      (value) => value.request().method() === 'POST' && value.url().endsWith('/commands'),
    );
    await first.page.getByRole('button', { name: 'Add comment', exact: true }).click();
    expect((await commentResponse).status()).toBe(200);
    await expect(first.page.getByRole('region', { name: 'Comments' })).toContainText(
      'Technician field note',
    );
    await expect(dispatcher.page.getByRole('region', { name: 'Comments' })).toContainText(
      'Technician field note',
    );
    await expect(dispatcher.page.getByRole('region', { name: 'Comments' })).toContainText(
      required('DEMO_TECHNICIAN_EMAIL'),
    );
    await login(second.page, 'SECOND_TECHNICIAN');
    await assign(dispatcher.page, required('DEMO_SECOND_TECHNICIAN_EMAIL'), true);
    await expect(first.page.getByRole('alert')).toContainText('no longer have access');
    await expect(first.page.getByLabel('Comment', { exact: true })).toHaveCount(0);
    await expect(second.page.getByRole('gridcell', { name: title, exact: true })).toBeVisible();
    await second.page.getByRole('gridcell', { name: title, exact: true }).click();
    await action(second.page, 'Wait', 'Waiting');
    await action(second.page, 'Resume', 'InProgress');
    await expect(
      dispatcher.page
        .getByRole('list', { name: 'Event history' })
        .getByRole('listitem')
        .filter({ hasText: 'Resume → InProgress' }),
    ).toHaveCount(2);
    await dispatcher.page.getByLabel('New priority', { exact: true }).selectOption('High');
    const priorityResponse = dispatcher.page.waitForResponse(
      (value) => value.request().method() === 'POST' && value.url().endsWith('/commands'),
    );
    await dispatcher.page.getByRole('button', { name: 'Change priority', exact: true }).click();
    expect((await priorityResponse).status()).toBe(200);
    await expect(dispatcher.page.getByRole('list', { name: 'Event history' })).toContainText(
      'ChangePriority',
    );
    await expect(second.page.getByRole('list', { name: 'Event history' })).toContainText(
      'ChangePriority',
    );
    await dispatcher.page.getByRole('button', { name: 'Close', exact: true }).click();
    await dispatcher.page
      .getByRole('dialog')
      .getByRole('button', { name: 'Confirm Close', exact: true })
      .click();
    await expect(second.page.getByRole('list', { name: 'Event history' })).toContainText(
      'Close → Closed',
    );
    await expect(second.page.getByRole('button', { name: 'Wait', exact: true })).toHaveCount(0);
    await dispatcher.page.getByRole('link', { name: 'Events', exact: true }).click();
    await dispatcher.page.getByLabel('Event Filter Input', { exact: true }).fill(title);
    await dispatcher.page.getByRole('button', { name: 'Choose technician', exact: true }).click();
    const option = dispatcher.page
      .getByRole('dialog')
      .locator('option')
      .filter({ hasText: required('DEMO_SECOND_TECHNICIAN_EMAIL') });
    const selected = await option.getAttribute('value');
    if (!selected) throw new Error('Filter technician unavailable');
    await dispatcher.page
      .getByRole('dialog')
      .getByLabel('Technician', { exact: true })
      .selectOption(selected);
    await dispatcher.page.getByRole('button', { name: 'Use technician', exact: true }).click();
    await dispatcher.page.getByRole('button', { name: 'Apply filters', exact: true }).click();
    await expect(dispatcher.page.getByRole('gridcell', { name: title, exact: true })).toBeVisible();
    // The title filter now lives in the grid, so the totals read the technician-filtered
    // aggregates: the event closed above must be counted as closed.
    await expect(
      dispatcher.page.getByRole('region', { name: 'Event totals' }).getByRole('article', {
        name: /^Closed: [1-9]\d*$/,
      }),
    ).toBeVisible();
    await dispatcher.page.getByRole('link', { name: 'Technicians', exact: true }).click();
    await expect(dispatcher.page.getByRole('table')).toContainText(
      required('DEMO_SECOND_TECHNICIAN_EMAIL'),
    );
    await expect(dispatcher.page.getByRole('table')).toContainText('Online');
  } finally {
    await Promise.all([dispatcher.context.close(), first.context.close(), second.context.close()]);
  }
});

test('request withdrawal, rejection, approval and cancellation reconcile both available lists live', async ({
  browser,
  request,
}) => {
  test.setTimeout(180_000);
  const dispatcher = await session(browser);
  const first = await session(browser, true);
  const second = await session(browser, true);
  try {
    await login(dispatcher.page, 'DISPATCHER');
    await login(first.page, 'TECHNICIAN');
    await login(second.page, 'SECOND_TECHNICIAN');
    const title = await create(request);
    const firstRow = await available(first.page, title);
    const secondRow = await available(second.page, title);
    await firstRow.getByRole('button', { name: 'Request assignment' }).click();
    await first.page.getByRole('link', { name: 'My requests', exact: true }).click();
    const mine = first.page.locator('app-assignment-requests article').filter({ hasText: title });
    await mine.getByRole('button', { name: 'Withdraw', exact: true }).click();
    await expect(mine).toHaveCount(0);
    await (
      await available(first.page, title)
    )
      .getByRole('button', { name: 'Request assignment' })
      .click();
    await openDispatcher(dispatcher.page, title);
    const review = dispatcher.page
      .locator('app-assignment-requests article')
      .filter({ hasText: title });
    await review.getByRole('button', { name: 'Reject', exact: true }).click();
    await expect(review).toHaveCount(0);
    await expect(firstRow.getByRole('button', { name: 'Request assignment' })).toBeVisible();
    await firstRow.getByRole('button', { name: 'Request assignment' }).click();
    await expect(review.getByRole('button', { name: 'Approve', exact: true })).toBeVisible();
    await review.getByRole('button', { name: 'Approve', exact: true }).click();
    await expect(secondRow).toHaveCount(0);
    await expect(firstRow).toHaveCount(0);
    await first.page.getByRole('link', { name: 'My events', exact: true }).click();
    await expect(first.page.getByRole('gridcell', { name: title, exact: true })).toBeVisible();
    // Totals are not dispatcher-only: the technician's cards aggregate their own assignments.
    await expect(first.page.getByRole('region', { name: 'Event totals' })).toBeVisible();
    await dispatcher.page.getByRole('button', { name: 'Cancel', exact: true }).click();
    await dispatcher.page
      .getByRole('dialog')
      .getByRole('button', { name: 'Confirm Cancel', exact: true })
      .click();
    // Cancellation keeps the assignment, and "My events" loads every state, so the live update
    // shows the event in its cancelled state instead of dropping it.
    await expect(first.page.getByRole('row').filter({ hasText: title })).toContainText('Cancelled');
    const unassigned = await create(request);
    await available(second.page, unassigned);
    await openDispatcher(dispatcher.page, unassigned);
    await dispatcher.page.getByRole('button', { name: 'Change priority', exact: true }).click();
    await expect(
      second.page.locator('app-available-events article').filter({ hasText: unassigned }),
    ).toContainText('High');
    await dispatcher.page.getByRole('button', { name: 'Cancel', exact: true }).click();
    await dispatcher.page
      .getByRole('dialog')
      .getByRole('button', { name: 'Confirm Cancel', exact: true })
      .click();
    await expect(
      second.page.locator('app-available-events article').filter({ hasText: unassigned }),
    ).toHaveCount(0);
  } finally {
    await Promise.all([dispatcher.context.close(), first.context.close(), second.context.close()]);
  }
});
