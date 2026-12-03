import type { APIRequestContext, Page } from '@playwright/test';
import { expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';

export function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Notification acceptance requires ${name}.`);
  return value;
}
export async function login(page: Page, technician = false): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  const email = page.getByLabel('Email', { exact: true });
  const live = page.getByText('Live updates connected', { exact: true });
  await expect(email.or(live).first()).toBeVisible();
  if (await email.isVisible()) await continueSignIn(page, technician);
  await expect(live).toBeVisible();
}
/**
 * Submits credentials on a `/sign-in` page that is already open, so the authorization request in
 * its `returnUrl` survives. The whole suite shares one per-IP login budget, so only an explicit
 * 429 is retried after the server window; any other failure still fails the run.
 */
export async function continueSignIn(page: Page, technician = false): Promise<void> {
  const email = page.getByLabel('Email', { exact: true });
  await expect(email).toBeVisible();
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
export async function create(request: APIRequestContext): Promise<string> {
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
