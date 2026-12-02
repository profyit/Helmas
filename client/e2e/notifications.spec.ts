import type { APIRequestContext, Page } from '@playwright/test';
import { chromium, expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';

test.use({ trace: 'off', screenshot: 'off', video: 'off' });
function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Notification acceptance requires ${name}.`);
  return value;
}
async function login(page: Page, technician = false): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  const email = page.getByLabel('Email', { exact: true });
  const live = page.getByText('Live updates connected', { exact: true });
  await expect(email.or(live).first()).toBeVisible();
  if (await email.isVisible()) {
    // The full suite shares the real per-IP login limit; retry only an explicit
    // 429 after the server window, without raising limits or bypassing login.
    await expect
      .poll(
        async () => {
          await email.fill(
            required(technician ? 'DEMO_TECHNICIAN_EMAIL' : 'DEMO_DISPATCHER_EMAIL'),
          );
          await page
            .getByLabel('Password', { exact: true })
            .fill(required(technician ? 'DEMO_TECHNICIAN_PASSWORD' : 'DEMO_DISPATCHER_PASSWORD'));
          const result = page.waitForResponse(
            (response) =>
              response.request().method() === 'POST' &&
              new URL(response.url()).pathname === '/api/v1/account/login',
          );
          await page.getByRole('button', { name: 'Continue securely', exact: true }).click();
          const status = (await result).status();
          if (status !== 204 && status !== 429)
            throw new Error(`Login failed with HTTP ${String(status)}.`);
          return status;
        },
        { timeout: 75_000, intervals: [5000] },
      )
      .toBe(204);
  }
  await expect(live).toBeVisible();
}
async function create(request: APIRequestContext): Promise<string> {
  const title = `Notifications ${randomUUID()}`;
  const response = await request.post(
    `${required('FIELD_EVENTS_AGENT_URL')}/api/v1/source/events`,
    {
      headers: { 'X-Api-Key': required('DEMO_SOURCE_API_KEY') },
      data: {
        schemaVersion: 1,
        externalEventId: randomUUID(),
        type: 'notifications-acceptance',
        title,
        priority: 2,
        occurredAtUtc: new Date().toISOString(),
      },
    },
  );
  expect(response.status()).toBe(202);
  return title;
}

test('presence counts multiple sessions and becomes offline after the last tab disconnects', async ({
  browser,
}) => {
  test.setTimeout(150_000);
  const dispatcher = await browser.newContext();
  const first = await browser.newContext();
  const second = await browser.newContext();
  try {
    const view = await dispatcher.newPage();
    await login(view);
    await view.getByRole('link', { name: 'Technicians', exact: true }).click();
    const cell = view.getByRole('cell', { name: required('DEMO_TECHNICIAN_EMAIL'), exact: true });
    const row = cell.locator('..');
    const one = await first.newPage();
    await login(one, true);
    await expect(row).toContainText('Online');
    const two = await second.newPage();
    await login(two, true);
    await first.close();
    await expect(row).toContainText('Online');
    await second.close();
    await expect(row).toContainText('Offline', { timeout: 40_000 });
  } finally {
    await dispatcher.close();
    await first.close();
    await second.close();
  }
});

test('merged inbox ACKs are separate from read markers and survive a fresh snapshot', async ({
  page,
  request,
}) => {
  test.setTimeout(150_000);
  await login(page);
  const acknowledgements = new Set<string>();
  page.on('response', (response) => {
    if (
      response.request().method() === 'POST' &&
      response.url().endsWith('/ack') &&
      response.status() === 204
    )
      acknowledgements.add(new URL(response.url()).pathname.split('/').at(-2) ?? '');
  });
  const title = await create(request);
  const cell = page.getByRole('gridcell', { name: title, exact: true });
  await expect(cell).toBeVisible({ timeout: 30_000 });
  await cell.click();
  await expect(page.getByRole('heading', { name: title, exact: true, level: 2 })).toBeVisible();
  const eventId = new URL(page.url()).pathname.split('/').at(-1);
  if (!eventId) throw new Error('Missing event detail');
  await page.getByRole('link', { name: 'Notifications', exact: true }).click();
  const row = page.getByRole('row').filter({ has: page.locator(`a[href$="/${eventId}"]`) });
  await expect(row).toBeVisible();
  const read = page.waitForResponse(
    (response) => response.request().method() === 'POST' && response.url().endsWith('/read'),
  );
  await row.getByRole('button', { name: 'Mark read', exact: true }).click();
  const response = await read;
  expect(response.status()).toBe(204);
  const notificationId = new URL(response.url()).pathname.split('/').at(-2);
  await expect
    .poll(() => notificationId !== undefined && acknowledgements.has(notificationId))
    .toBe(true);
  await expect(row.getByRole('gridcell', { name: 'Read', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Refresh notifications', exact: true }).click();
  await expect(row.getByRole('gridcell', { name: 'Read', exact: true })).toBeVisible();
});

test(
  'real provider delivers a generic notification with the app tab closed',
  { tag: '@provider' },
  async ({ request }) => {
    test.setTimeout(150_000);
    const baseURL = test.info().project.use.baseURL;
    const channel = test.info().project.use.channel;
    if (!baseURL || !channel)
      throw new Error(
        'Provider acceptance requires the configured application URL and browser channel.',
      );
    const context = await chromium.launchPersistentContext('', {
      baseURL,
      channel,
      headless: test.info().project.use.headless ?? true,
      ignoreDefaultArgs: ['--disable-background-networking'],
    });
    const page = context.pages()[0] ?? (await context.newPage());
    try {
      const enrollmentStatuses: number[] = [];
      page.on('response', (response) => {
        if (
          response.request().method() === 'POST' &&
          new URL(response.url()).pathname === '/api/v1/push/subscriptions'
        )
          enrollmentStatuses.push(response.status());
      });
      await page.goto('/');
      await context.grantPermissions(['notifications'], { origin: new URL(page.url()).origin });
      await login(page);
      await page.evaluate(async () => {
        await navigator.serviceWorker.ready;
      });
      await expect(
        page.getByRole('button', { name: 'Enable push for this session', exact: true }),
      ).toBeEnabled();
      await page.getByRole('button', { name: 'Enable push for this session', exact: true }).click();
      try {
        await expect(page.getByRole('region', { name: 'Browser push settings' })).toContainText(
          'Push is enabled for this browser and session.',
          { timeout: 40_000 },
        );
      } finally {
        const metadata = await page.evaluate(async () => {
          const subscription = await (
            await navigator.serviceWorker.ready
          ).pushManager.getSubscription();
          return {
            permission: Notification.permission,
            registered: subscription !== null,
            providerHost: subscription ? new URL(subscription.endpoint).hostname : null,
          };
        });
        await test.info().attach('provider-capability', {
          body: JSON.stringify({ ...metadata, enrollmentStatuses }),
          contentType: 'application/json',
        });
      }
      await page.evaluate(async () => {
        const registration = await navigator.serviceWorker.ready;
        for (const notification of await registration.getNotifications()) notification.close();
      });
      const blank = await context.newPage();
      await page.close();
      await create(request);
      await expect
        .poll(
          async () => {
            expect(context.pages().every((value) => value.url() === 'about:blank')).toBe(true);
            const worker = context
              .serviceWorkers()
              .find((value) => new URL(value.url()).pathname === '/ngsw-worker.js');
            if (!worker) return false;
            return worker.evaluate(async () => {
              const scope: unknown = globalThis;
              if (
                !scope ||
                typeof scope !== 'object' ||
                !('registration' in scope) ||
                !(scope.registration instanceof ServiceWorkerRegistration)
              )
                return false;
              const notifications = await scope.registration.getNotifications();
              return notifications.some(
                (value) =>
                  value.title === 'Field event update' &&
                  value.body === 'Open your workspace to view your notifications.' &&
                  value.tag.length > 0,
              );
            });
          },
          { timeout: 45_000, intervals: [1000, 2000, 5000] },
        )
        .toBe(true);
      const worker = context
        .serviceWorkers()
        .find((value) => new URL(value.url()).pathname === '/ngsw-worker.js');
      if (!worker) throw new Error('Missing service worker after provider delivery.');
      const target = await worker.evaluate(async () => {
        const scope: unknown = globalThis;
        if (
          !scope ||
          typeof scope !== 'object' ||
          !('registration' in scope) ||
          !(scope.registration instanceof ServiceWorkerRegistration)
        )
          return null;
        const notification = (await scope.registration.getNotifications()).find(
          (value) => value.title === 'Field event update',
        );
        const data: unknown = notification?.data;
        if (!data || typeof data !== 'object' || !('onActionClick' in data)) return null;
        const actions: unknown = data.onActionClick;
        if (!actions || typeof actions !== 'object' || !('default' in actions)) return null;
        const action: unknown = actions.default;
        return action &&
          typeof action === 'object' &&
          'url' in action &&
          typeof action.url === 'string'
          ? action.url
          : null;
      });
      expect(target).toBe('/notifications');
      const probe = await context.newPage();
      await blank.close();
      try {
        await probe.goto(target ?? '/notifications');
        await expect(
          probe.getByRole('heading', { name: 'Notification inbox', exact: true }),
        ).toBeVisible();
        await probe.getByRole('button', { name: 'Sign in', exact: true }).click();
        const email = probe.getByLabel('Email', { exact: true });
        const live = probe.getByText('Live updates connected', { exact: true });
        await expect(email.or(live).first()).toBeVisible();
        if (await email.isVisible()) {
          await email.fill(required('DEMO_DISPATCHER_EMAIL'));
          await probe
            .getByLabel('Password', { exact: true })
            .fill(required('DEMO_DISPATCHER_PASSWORD'));
          await probe.getByRole('button', { name: 'Continue securely', exact: true }).click();
        }
        await expect(live).toBeVisible();
        await probe.getByRole('link', { name: 'Notifications', exact: true }).click();
        const inbox = probe.getByRole('grid', { name: 'Notifications' });
        await expect(inbox).toBeVisible();
        await expect(inbox).toContainText('New event');
      } finally {
        if (!probe.isClosed()) {
          const disable = probe.getByRole('button', {
            name: 'Disable push on this browser',
            exact: true,
          });
          if (await disable.isVisible()) {
            await disable.click();
            await expect(
              probe.getByRole('region', { name: 'Browser push settings' }),
            ).toContainText('Push disabled');
          }
          await probe.evaluate(async () => {
            const registration = await navigator.serviceWorker.ready;
            for (const notification of await registration.getNotifications()) notification.close();
          });
        }
      }
    } finally {
      await context.close();
    }
  },
);

