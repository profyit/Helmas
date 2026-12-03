import type { APIRequestContext, BrowserContext, Response } from '@playwright/test';
import { chromium, expect, test } from '@playwright/test';
import { execFile } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { mkdir, readFile, stat, writeFile } from 'node:fs/promises';
import { release } from 'node:os';
import { resolve } from 'node:path';
import { promisify } from 'node:util';
import type { EventPage } from '../src/app/api/generated/model/eventPage';
import type { InboxItem } from '../src/app/api/generated/model/inboxItem';
import type { InboxPage } from '../src/app/api/generated/model/inboxPage';
import type { PushSubscriptionView } from '../src/app/api/generated/model/pushSubscriptionView';
import { limits } from '../src/app/infrastructure/limits';
import { create, login } from './notification-test-support';

const execute = promisify(execFile);
const acceptanceDirectory = resolve(__dirname, '../../artifacts/closed-browser-push');
const deadlines = { shutdown: 30_000, delivery: 120_000, click: 120_000, query: 30_000 };

interface EdgeSnapshot {
  observedAtUtc: string;
  processIds: number[];
}

interface ClosedBrowserEvidence {
  runId: string;
  windowsVersion: string;
  preflight: EdgeSnapshot;
  receiptEvidence: string;
  clickEvidence: string;
  browserReopenedByTest: boolean;
  edgeVersion?: string;
  provider?: { host: string; permission: NotificationPermission; userAgent: string };
  beforeDispatch?: EdgeSnapshot;
  submittedAtUtc?: string;
  eventId?: string;
  notificationId?: string;
  receiptConfirmedAtUtc?: string;
  clickConfirmedAtUtc?: string;
  atReceipt?: EdgeSnapshot;
  inboxAcknowledgementVerified?: boolean;
  authorizedEventVerified?: boolean;
  subscriptionCleanupStatus?: number;
  permissionBeforeEnable?: NotificationPermission;
  enrollmentDiagnostics?: {
    permission: NotificationPermission;
    secureContext: boolean;
    status: string | null;
  };
  enrollmentDiagnosticError?: string;
}

async function edgeSnapshot(): Promise<EdgeSnapshot> {
  const { stdout } = await execute(
    'powershell.exe',
    [
      '-NoLogo',
      '-NoProfile',
      '-NonInteractive',
      '-Command',
      'ConvertTo-Json -InputObject @(Get-Process -Name msedge -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Id) -Compress',
    ],
    { timeout: 10_000, windowsHide: true },
  );
  const value: unknown = JSON.parse(stdout);
  if (!Array.isArray(value) || !value.every((id: unknown) => typeof id === 'number'))
    throw new Error('Windows Edge process inventory returned an unexpected result.');
  return { observedAtUtc: new Date().toISOString(), processIds: value };
}

async function waitForObservation(
  file: string,
  challenge: string,
  since: number,
  timeout: number,
): Promise<string> {
  console.info(
    `Human observation command: Set-Content -LiteralPath '${file}' -Value '${challenge}'`,
  );
  await expect
    .poll(
      async () => {
        try {
          const [contents, metadata] = await Promise.all([readFile(file, 'utf8'), stat(file)]);
          return contents.trim() === challenge && metadata.mtimeMs >= since;
        } catch (error) {
          if (error instanceof Error && 'code' in error && error.code === 'ENOENT') return false;
          throw error;
        }
      },
      {
        timeout,
        intervals: [1000],
        message:
          "Waiting for this run's explicit human observation; elapsed time is not confirmation.",
      },
    )
    .toBe(true);
  return new Date().toISOString();
}

async function inboxItem(
  request: APIRequestContext,
  backend: string,
  authorization: string,
  eventId: string,
): Promise<InboxItem | undefined> {
  const response = await request.get(`${backend}/api/v1/notifications`, {
    headers: { Authorization: authorization },
    params: { take: limits.maxPageSize },
  });
  expect(response.status()).toBe(200);
  const page = (await response.json()) as InboxPage;
  return page.items.find((item) => item.eventId === eventId);
}

test.use({ trace: 'off', screenshot: 'off', video: 'off' });

test(
  'Windows receives push after Edge exits, then physical click opens the event',
  {
    tag: ['@provider', '@closed-browser', '@manual'],
  },
  async ({ request }, testInfo) => {
    test.skip(process.platform !== 'win32', 'This acceptance targets Edge with Windows OS push.');
    test.setTimeout(540_000);
    const preflight = await edgeSnapshot();
    expect(
      preflight.processIds,
      'Save work and close all Edge windows normally. This test never terminates unrelated Edge processes.',
    ).toEqual([]);
    const baseURL = testInfo.project.use.baseURL;
    if (!baseURL) throw new Error('Closed-browser acceptance requires the configured client URL.');
    await mkdir(acceptanceDirectory, { recursive: true });
    const challenge = randomUUID();
    const evidence: ClosedBrowserEvidence = {
      runId: challenge,
      windowsVersion: release(),
      preflight,
      receiptEvidence: 'pending human observation',
      clickEvidence: 'pending human observation',
      browserReopenedByTest: false,
    };
    let context: BrowserContext | undefined;
    let authorization: string | undefined;
    let backend: string | undefined;
    let subscriptionId: string | undefined;
    try {
      await test.step('Enroll in a retained, isolated Edge profile', async () => {
        context = await chromium.launchPersistentContext(
          resolve(acceptanceDirectory, 'edge-profile'),
          {
            baseURL,
            channel: 'msedge',
            headless: false,
            ignoreDefaultArgs: ['--disable-background-networking', '--no-service-autorun'],
          },
        );
        const version = context.browser()?.version();
        if (version) evidence.edgeVersion = version;
        // Use the real permission prompt: a DevTools permission override belongs to
        // the automation context and is not evidence of permission after browser exit.
        const page = context.pages()[0] ?? (await context.newPage());
        const authenticatedRead = page.waitForRequest(
          (outgoing) =>
            new URL(outgoing.url()).pathname === '/api/v1/events' &&
            outgoing.headers()['authorization']?.startsWith('Bearer ') === true,
        );
        await login(page);
        const outgoing = await authenticatedRead;
        authorization = outgoing.headers()['authorization'];
        backend = new URL(outgoing.url()).origin;
        await page.evaluate(async () => {
          await navigator.serviceWorker.ready;
        });
        const enrollment: { response?: Response } = {};
        page.on('response', (response) => {
          if (
            response.request().method() === 'POST' &&
            new URL(response.url()).pathname === '/api/v1/push/subscriptions'
          )
            enrollment.response = response;
        });
        await page.bringToFront();
        await expect(
          page.getByRole('button', { name: 'Enable push for this session', exact: true }),
        ).toBeEnabled();
        const permission = await page.evaluate(() => Notification.permission);
        evidence.permissionBeforeEnable = permission;
        if (permission === 'granted') {
          await page
            .getByRole('button', { name: 'Enable push for this session', exact: true })
            .click();
        } else {
          console.info(
            'In the foreground Edge window, click Enable push for this session yourself, then choose Allow.',
          );
        }
        await expect
          .poll(() => page.evaluate(() => Notification.permission), {
            timeout: deadlines.delivery,
            message:
              'Allow notifications in the real Edge site permission prompt; no DevTools permission override is used.',
          })
          .toBe('granted');
        await expect
          .poll(() => enrollment.response?.status(), { timeout: deadlines.query })
          .toBe(200);
        const response = enrollment.response;
        if (!response) throw new Error('No subscription enrollment response was received.');
        expect(response.status()).toBe(200);
        subscriptionId = ((await response.json()) as PushSubscriptionView).id;
        await expect(page.getByRole('region', { name: 'Browser push settings' })).toContainText(
          'Push is enabled for this browser and session.',
        );
        evidence.provider = await page.evaluate(async () => {
          const registration = await navigator.serviceWorker.ready;
          const subscription = await registration.pushManager.getSubscription();
          if (!subscription) throw new Error('Missing native push subscription.');
          for (const notification of await registration.getNotifications()) notification.close();
          return {
            host: new URL(subscription.endpoint).hostname,
            permission: Notification.permission,
            userAgent: navigator.userAgent,
          };
        });
        await context.close();
        context = undefined;
      });

      await test.step('Verify every Edge process exited before sending', async () => {
        await expect
          .poll(async () => (await edgeSnapshot()).processIds.length, {
            timeout: deadlines.shutdown,
            message:
              'Edge must exit completely; no blank tab or background process may remain before dispatch.',
          })
          .toBe(0);
        const snapshot = await edgeSnapshot();
        evidence.beforeDispatch = snapshot;
        expect(snapshot.processIds).toEqual([]);
      });
      if (!authorization || !backend) throw new Error('Missing authenticated acceptance context.');
      const token = authorization;
      const api = backend;
      const submittedAt = Date.now();
      evidence.submittedAtUtc = new Date(submittedAt).toISOString();
      const title = await create(request);
      let eventId: string | undefined;
      await expect
        .poll(
          async () => {
            const response = await request.get(`${api}/api/v1/events`, {
              headers: { Authorization: token },
              params: { search: title, take: 1 },
            });
            expect(response.status()).toBe(200);
            const events = (await response.json()) as EventPage;
            eventId = events.items.find((item) => item.title === title)?.id;
            return eventId;
          },
          { timeout: deadlines.query },
        )
        .toBeTruthy();
      if (!eventId) throw new Error('Source report did not reach Backend.');
      const id = eventId;
      evidence.eventId = id;
      let notice: InboxItem | undefined;
      await expect
        .poll(
          async () => {
            notice = await inboxItem(request, api, token, id);
            return notice?.id;
          },
          { timeout: deadlines.query },
        )
        .toBeTruthy();
      if (!notice) throw new Error('Missing dispatcher notification.');
      expect(notice.acknowledgedAtUtc).toBeNull();
      evidence.notificationId = notice.id;

      await test.step('Human observes a fresh Windows toast before opening Edge', async () => {
        console.info(
          'Wait for the NEW Windows "Field event update" toast. Do not open Edge manually. Confirm only after seeing it.',
        );
        evidence.receiptConfirmedAtUtc = await waitForObservation(
          resolve(acceptanceDirectory, `received-${challenge}.txt`),
          challenge,
          submittedAt,
          deadlines.delivery,
        );
        evidence.receiptEvidence = 'human confirmed Windows presentation before physical click';
        evidence.atReceipt = await edgeSnapshot();
      });
      await test.step('Human clicks that toast and reaches the authenticated event', async () => {
        console.info(
          'Click the actual Windows notification, complete sign-in if requested, and confirm after the related event detail opens.',
        );
        evidence.clickConfirmedAtUtc = await waitForObservation(
          resolve(acceptanceDirectory, `opened-${challenge}.txt`),
          challenge,
          submittedAt,
          deadlines.click,
        );
        evidence.clickEvidence =
          'human confirmed physical notification click and related event navigation';
        await expect
          .poll(async () => (await inboxItem(request, api, token, id))?.acknowledgedAtUtc, {
            timeout: deadlines.query,
            message:
              'The workspace notification feed must ACK the correlated notice after the click.',
          })
          .toBeTruthy();
        const detail = await request.get(`${api}/api/v1/events/${id}`, {
          headers: { Authorization: token },
        });
        expect(detail.status()).toBe(200);
        evidence.inboxAcknowledgementVerified = true;
        evidence.authorizedEventVerified = true;
      });
    } finally {
      try {
        if (context) {
          try {
            const page = context.pages()[0];
            if (
              page &&
              !page.isClosed() &&
              new URL(page.url()).origin === new URL(baseURL).origin
            ) {
              const state = await page.evaluate(() => ({
                permission: Notification.permission,
                secureContext: isSecureContext,
              }));
              const settings = page.getByRole('region', { name: 'Browser push settings' });
              const status = await settings
                .getByRole('status')
                .textContent()
                .catch(() => null);
              evidence.enrollmentDiagnostics = { ...state, status };
              console.info(
                'Enrollment diagnostics:',
                JSON.stringify(evidence.enrollmentDiagnostics),
              );
              if (await settings.isVisible())
                await settings.screenshot({ path: testInfo.outputPath('push-settings.png') });
            }
          } catch (error) {
            evidence.enrollmentDiagnosticError =
              error instanceof Error ? error.name : 'UnknownError';
          } finally {
            await context.close();
          }
        }
        // Disable only this isolated test subscription; retain the profile and all user data.
        if (authorization && backend && subscriptionId) {
          const response = await request.delete(
            `${backend}/api/v1/push/subscriptions/${subscriptionId}`,
            {
              headers: { Authorization: authorization },
            },
          );
          evidence.subscriptionCleanupStatus = response.status();
          expect([200, 404]).toContain(response.status());
        }
      } finally {
        const file = testInfo.outputPath('closed-browser-evidence.json');
        await writeFile(file, JSON.stringify(evidence, null, 2));
        await testInfo.attach('closed-browser-evidence', {
          path: file,
          contentType: 'application/json',
        });
      }
    }
  },
);
