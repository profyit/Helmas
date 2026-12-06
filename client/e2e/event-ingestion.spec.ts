import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { resolve } from 'node:path';
import { randomUUID } from 'node:crypto';
import { EventPriority } from '../src/app/api/generated/model/eventPriority';

test.use({ trace: 'off', screenshot: 'off', video: 'off' });
const execute = promisify(execFile);
const workspace = resolve(__dirname, '../..');
const deadlines = { delivery: 30_000, reconnect: 40_000, recovery: 60_000, agentRestart: 20_000 };
function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Event acceptance requires ${name}.`);
  return value;
}
async function signIn(page: Page): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page.getByLabel('Email', { exact: true }).fill(required('DEMO_DISPATCHER_EMAIL'));
  await page.getByLabel('Password', { exact: true }).fill(required('DEMO_DISPATCHER_PASSWORD'));
  await page.getByRole('button', { name: 'Continue securely' }).click();
  await expect(page.getByText('Live updates connected', { exact: true })).toBeVisible();
}
function sourcePayload(): { schemaVersion: number; externalEventId: string; type: string; title: string; priority: EventPriority; occurredAtUtc: string } {
  const identity = randomUUID();
  return { schemaVersion: 1, externalEventId: identity, type: 'acceptance', title: `Acceptance event ${identity}`,
    priority: EventPriority.Normal, occurredAtUtc: new Date().toISOString() };
}

test('external source reaches SQL, dispatcher grid, inbox and snackbar without reload', async ({ page, request }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const data = sourcePayload();
  const sourceUrl = `${required('FIELD_EVENTS_AGENT_URL')}/api/v1/source/events`;
  const headers = { 'X-Api-Key': required('DEMO_SOURCE_API_KEY') };
  const receipt = await request.post(sourceUrl, { headers, data });
  expect(receipt.status()).toBe(202);
  const accepted: unknown = await receipt.json();
  await expect(page.getByRole('gridcell', { name: data.title, exact: true })).toBeVisible({ timeout: deadlines.delivery });
  await expect(page.locator('simple-snack-bar')).toContainText('A new field event is available.');
  const duplicate = await request.post(sourceUrl, { headers, data });
  expect(duplicate.status()).toBe(202);
  expect(await duplicate.json()).toEqual(accepted);
  const conflict = await request.post(sourceUrl, { headers, data: { ...data, title: 'Conflicting input' } });
  expect(conflict.status()).toBe(409);
  await expect(page.getByRole('gridcell', { name: data.title, exact: true })).toHaveCount(1);
  await page.getByRole('gridcell', { name: data.title, exact: true }).focus();
  await page.getByRole('gridcell', { name: data.title, exact: true }).press('Enter');
  await expect(page.getByRole('heading', { name: data.title, exact: true })).toBeVisible();
  await expect(page.getByRole('list', { name: 'Event history' })).toContainText('Created → New');
  await page.getByRole('link', { name: 'Notifications', exact: true }).click();
  await expect(page.getByRole('grid', { name: 'Notifications' })).toContainText('New event');
});

test('durable source backlog survives Agent and Backend restart and reconciles on reconnect', async ({ page, request }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const data = sourcePayload();
  const sourceUrl = `${required('FIELD_EVENTS_AGENT_URL')}/api/v1/source/events`;
  const headers = { 'X-Api-Key': required('DEMO_SOURCE_API_KEY') };
  try {
    await execute('docker', ['compose', 'stop', 'backend'], { cwd: workspace });
    const accepted = await request.post(sourceUrl, { headers, data });
    expect(accepted.status()).toBe(202);
    const receipt: unknown = await accepted.json();
    await execute('docker', ['compose', 'restart', 'agent'], { cwd: workspace });
    await expect(async () => {
      const ready = await request.get(`${required('FIELD_EVENTS_AGENT_URL')}/health/ready`);
      expect(ready.status()).toBe(200);
    }).toPass({ timeout: deadlines.agentRestart });
    const repeated = await request.post(sourceUrl, { headers, data });
    expect(repeated.status()).toBe(202);
    expect(await repeated.json()).toEqual(receipt);
    await execute('docker', ['compose', 'start', 'backend'], { cwd: workspace });
    await expect(page.getByText('Live updates connected', { exact: true })).toBeVisible({ timeout: deadlines.reconnect });
    await expect(page.getByRole('gridcell', { name: data.title, exact: true })).toBeVisible({ timeout: deadlines.reconnect });
    await page.getByRole('button', { name: 'Refresh events' }).click();
    await expect(page.getByRole('gridcell', { name: data.title, exact: true })).toHaveCount(1);
    await page.getByRole('gridcell', { name: data.title, exact: true }).click();
    await expect(page.getByRole('list', { name: 'Event history' })).toContainText('Created → New');
  } finally {
    await execute('docker', ['compose', 'start', 'backend'], { cwd: workspace });
  }
});

test('SQL outage rejects new intake and preserves committed backlog through recovery', async ({ page, request }) => {
  test.setTimeout(240_000);
  await signIn(page);
  const data = sourcePayload();
  const sourceUrl = `${required('FIELD_EVENTS_AGENT_URL')}/api/v1/source/events`;
  const headers = { 'X-Api-Key': required('DEMO_SOURCE_API_KEY') };
  const duringOutage = sourcePayload();
  try {
    // Hold delivery so the accepted report is still in the Agent database at the outage.
    await execute('docker', ['compose', 'stop', 'backend'], { cwd: workspace });
    const accepted = await request.post(sourceUrl, { headers, data });
    expect(accepted.status()).toBe(202);
    const receipt: unknown = await accepted.json();
    await execute('docker', ['compose', 'stop', 'sql-server'], { cwd: workspace });
    const rejected = await request.post(sourceUrl, { headers, data: duringOutage, timeout: deadlines.recovery });
    expect(rejected.status()).toBe(503);
    const ready = await request.get(`${required('FIELD_EVENTS_AGENT_URL')}/health/ready`, { timeout: deadlines.recovery });
    expect(ready.status()).toBe(503);
    await execute('docker', ['compose', 'start', 'sql-server'], { cwd: workspace });
    await expect(async () => {
      const recovered = await request.get(`${required('FIELD_EVENTS_AGENT_URL')}/health/ready`);
      expect(recovered.status()).toBe(200);
    }).toPass({ timeout: deadlines.recovery });
    const repeated = await request.post(sourceUrl, { headers, data });
    expect(repeated.status()).toBe(202);
    expect(await repeated.json()).toEqual(receipt);
    await execute('docker', ['compose', 'start', 'backend'], { cwd: workspace });
    await expect(page.getByText('Live updates connected', { exact: true })).toBeVisible({ timeout: deadlines.reconnect });
    await expect(page.getByRole('gridcell', { name: data.title, exact: true })).toBeVisible({ timeout: deadlines.recovery });
    await expect(page.getByRole('gridcell', { name: data.title, exact: true })).toHaveCount(1);
    await page.getByRole('button', { name: 'Refresh events' }).click();
    await expect(page.getByRole('gridcell', { name: data.title, exact: true })).toHaveCount(1);
    await expect(page.getByRole('gridcell', { name: duringOutage.title, exact: true })).toHaveCount(0);
    const retried = await request.post(sourceUrl, { headers, data: duringOutage });
    expect(retried.status()).toBe(202);
    await expect(page.getByRole('gridcell', { name: duringOutage.title, exact: true })).toBeVisible({ timeout: deadlines.delivery });
  } finally {
    await execute('docker', ['compose', 'start', 'sql-server'], { cwd: workspace });
    await execute('docker', ['compose', 'start', 'backend'], { cwd: workspace });
  }
});
