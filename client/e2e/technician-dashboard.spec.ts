import type { Page } from '@playwright/test';
import { expect, test } from '@playwright/test';
import { create, login, required } from './notification-test-support';

test.use({ trace: 'off', screenshot: 'off', video: 'off' });

async function assign(page: Page, name: string, reassign = false): Promise<void> {
  await page.getByRole('button', { name: reassign ? 'Reassign' : 'Assign', exact: true }).click();
  const dialog = page.getByRole('dialog');
  const id = await dialog
    .locator('option')
    .filter({ hasText: new RegExp(`^${name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')} ·`) })
    .getAttribute('value');
  if (!id) throw new Error('The assignment technician is unavailable.');
  await dialog.getByLabel('Technician', { exact: true }).selectOption(id);
  const response = page.waitForResponse(
    (value) => value.request().method() === 'POST' && value.url().endsWith('/commands'),
  );
  await dialog.getByRole('button', { name: 'Confirm assignment', exact: true }).click();
  expect((await response).status()).toBe(200);
}

test('technician dashboard rows open assigned events and reconcile reassignment and cancellation', async ({
  page,
  context,
  request,
}) => {
  test.setTimeout(150_000);
  await login(page);
  const title = await create(request);
  await page.getByRole('gridcell', { name: title, exact: true }).click();
  await expect(page.getByRole('heading', { name: title, exact: true, level: 2 })).toBeVisible();
  const first = required('DEMO_TECHNICIAN_EMAIL');
  const second = required('DEMO_SECOND_TECHNICIAN_EMAIL');
  await assign(page, first);
  const dashboard = await context.newPage();
  try {
    await login(dashboard);
    await dashboard.getByRole('link', { name: 'Technicians', exact: true }).click();
    await expect(dashboard.locator('app-technician-event-list')).toHaveCount(0);
    await dashboard.getByRole('button', { name: `Show events for ${first}`, exact: true }).click();
    const firstEvents = dashboard.getByRole('region', {
      name: `Active events for ${first}`,
      exact: true,
    });
    const eventLink = firstEvents.getByRole('link', { name: title, exact: true });
    await expect(eventLink).toBeVisible();
    await eventLink.click();
    await expect(
      dashboard.getByRole('heading', { name: title, exact: true, level: 2 }),
    ).toBeVisible();
    await dashboard.getByRole('link', { name: 'Technicians', exact: true }).click();
    await dashboard.getByRole('button', { name: `Show events for ${first}`, exact: true }).click();
    await expect(eventLink).toBeVisible();
    await assign(page, second, true);
    await expect(eventLink).toHaveCount(0);
    await dashboard.getByRole('button', { name: `Show events for ${second}`, exact: true }).click();
    await expect(firstEvents).toHaveCount(0);
    const secondEvents = dashboard.getByRole('region', {
      name: `Active events for ${second}`,
      exact: true,
    });
    await expect(secondEvents.getByRole('link', { name: title, exact: true })).toBeVisible();
    await dashboard.setViewportSize({ width: 390, height: 844 });
    expect(
      await dashboard.evaluate(
        () => document.documentElement.scrollWidth <= document.documentElement.clientWidth,
      ),
    ).toBe(true);
    await expect(secondEvents.getByRole('link', { name: title, exact: true })).toBeVisible();
    await page.getByRole('button', { name: 'Cancel', exact: true }).click();
    const cancelled = page.waitForResponse(
      (value) => value.request().method() === 'POST' && value.url().endsWith('/commands'),
    );
    await page
      .getByRole('dialog')
      .getByRole('button', { name: 'Confirm Cancel', exact: true })
      .click();
    expect((await cancelled).status()).toBe(200);
    await expect(secondEvents.getByRole('link', { name: title, exact: true })).toHaveCount(0);
    await dashboard.getByRole('button', { name: `Hide events for ${second}`, exact: true }).click();
    await expect(dashboard.locator('app-technician-event-list')).toHaveCount(0);
  } finally {
    await dashboard.close();
  }
});
