import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';

// Authentication traces/screenshots would retain credentials and token responses.
test.use({ trace: 'off', screenshot: 'off', video: 'off' });

function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Authentication browser checks require ${name}.`);
  return value;
}

function backendUrl(path: string): string {
  return new URL(path, required('FIELD_EVENTS_BACKEND_URL')).href;
}

async function signIn(page: Page): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toBeVisible();
  await page.getByLabel('Email', { exact: true }).fill(required('DEMO_DISPATCHER_EMAIL'));
  await page.getByLabel('Password', { exact: true }).fill(required('DEMO_DISPATCHER_PASSWORD'));
  await page.getByRole('button', { name: 'Continue securely' }).click();
}

test('Angular login, memory-only tokens, reload SSO and CSRF-protected logout', async ({ page, context, baseURL }) => {
  await signIn(page);
  await expect(page.getByRole('button', { name: 'Sign out', exact: true })).toBeVisible();
  expect(new URL(page.url()).origin).toBe(new URL(baseURL ?? '').origin);
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  const persisted = await page.evaluate(async (backendOrigin) => ({
    localKeys: Object.keys(localStorage), sessionKeys: Object.keys(sessionStorage),
    databases: (await indexedDB.databases()).map(database => database.name),
    privateCache: (await Promise.all((await caches.keys()).map(async name =>
      (await (await caches.open(name)).keys()).some(request => new URL(request.url).origin === backendOrigin)))).some(Boolean),
  }), new URL(backendUrl('/')).origin);
  expect(persisted.localKeys.some(key => /token|claims|session/i.test(key))).toBe(false);
  expect(persisted.sessionKeys).toEqual([]);
  expect(persisted.databases).toEqual([]);
  expect(persisted.privateCache).toBe(false);
  const cookie = (await context.cookies(backendUrl('/'))).find(value => value.name === '__Host-FieldEvents.Login');
  expect(cookie?.httpOnly).toBe(true);
  expect(cookie?.secure).toBe(true);
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Sign out', exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toHaveCount(0);
  // The end-session POST stays antiforgery-protected now that the confirmation page is gone.
  const rejected = await context.request.post(backendUrl('/connect/logout'), {
    failOnStatusCode: false,
    form: { client_id: 'field-events-client' },
  });
  expect(rejected.status()).toBe(400);
  await page.getByRole('button', { name: 'Sign out', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Sign in', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toBeVisible();
});

test('automatic token renewal uses the real issuer and remains memory-only', async ({ page }) => {
  await page.clock.install({ time: new Date() });
  await signIn(page);
  await expect(page.getByRole('button', { name: 'Sign out', exact: true })).toBeVisible();
  const renewed = page.waitForResponse(response => response.url() === backendUrl('/connect/token')
    && (response.request().postData() ?? '').includes('grant_type=refresh_token'));
  await page.clock.fastForward('07:31');
  const response = await renewed;
  expect(response.status()).toBe(200);
  await expect(page.getByRole('button', { name: 'Sign out', exact: true })).toBeVisible();
  expect(await page.evaluate(() => Object.keys(sessionStorage).some(key => /token/i.test(key)))).toBe(false);
});

test.describe('OIDC negative protocol responses', () => {
test.use({ serviceWorkers: 'block' });

test('OIDC client rejects a mismatched redirect state', async ({ page }) => {
  await page.route(`${backendUrl('/connect/authorize')}?**`, async route => {
    const response = await route.fetch({ maxRedirects: 0 });
    const location = response.headers()['location'];
    if (location && new URL(location).pathname === '/auth/callback') {
      const target = new URL(location);
      target.searchParams.set('state', 'unrelated-correlation-state');
      await route.fulfill({ response, headers: { ...response.headers(), location: target.href } });
    } else await route.fulfill({ response });
  });
  await signIn(page);
  await expect(page.getByText('Sign-in is unavailable or the sign-in response was rejected. Try again.', { exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Sign out', exact: true })).toHaveCount(0);
});

test('OIDC client rejects a mismatched identity-token nonce', async ({ page }) => {
  await page.route(backendUrl('/connect/token'), async route => {
    const response = await route.fetch();
    const body: unknown = await response.json();
    if (body === null || typeof body !== 'object') throw new Error('Expected a token response object.');
    const idToken: unknown = Reflect.get(body, 'id_token');
    if (typeof idToken !== 'string') throw new Error('Expected an identity token.');
    const parts = idToken.split('.');
    const payload: unknown = JSON.parse(Buffer.from(parts[1] ?? '', 'base64url').toString('utf8'));
    if (payload === null || typeof payload !== 'object') throw new Error('Expected identity claims.');
    Reflect.set(payload, 'nonce', 'unrelated-nonce');
    parts[1] = Buffer.from(JSON.stringify(payload)).toString('base64url');
    Reflect.set(body, 'id_token', parts.join('.'));
    await route.fulfill({ response, json: body });
  });
  await signIn(page);
  await expect(page.getByText('Sign-in is unavailable or the sign-in response was rejected. Try again.', { exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Sign out', exact: true })).toHaveCount(0);
});
});
