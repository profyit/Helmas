import { createHash } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { createServer } from 'node:https';
import { extname, resolve, sep } from 'node:path';
import type { AddressInfo } from 'node:net';
import { expect, test } from '@playwright/test';

interface WorkerManifest {
  hashTable: Record<string, string>;
  appData?: { release: string };
}

test('a real service-worker deployment prompts before reloading into the new version', async ({ page }) => {
  const clientRoot = resolve(test.info().project.testDir, '..');
  const buildRoot = resolve(clientRoot, 'dist/field-event-management-client/browser');
  const certificateRoot = resolve(clientRoot, '../certs');
  const index = await readFile(resolve(buildRoot, 'index.html'), 'utf8');
  const manifestText = await readFile(resolve(buildRoot, 'ngsw.json'), 'utf8');
  let release = 'a';
  const mimeTypes = new Map([
    ['.html', 'text/html'], ['.js', 'application/javascript'], ['.css', 'text/css'],
    ['.json', 'application/json'], ['.ico', 'image/x-icon'],
  ]);
  const server = createServer({
    cert: await readFile(resolve(certificateRoot, 'server.crt')),
    key: await readFile(resolve(certificateRoot, 'server.key')),
  }, (request, response) => {
    const path = new URL(request.url ?? '/', 'https://localhost').pathname;
    const filename = path === '/' ? '/index.html' : path;
    response.setHeader('Cache-Control', 'no-cache, no-store, must-revalidate');
    response.setHeader('Content-Type', mimeTypes.get(extname(filename)) ?? 'application/octet-stream');
    const currentIndex = index.replace('</head>', `<meta name="fixture-release" content="${release}"></head>`);
    if (filename === '/index.html') {
      response.end(currentIndex);
      return;
    }
    if (filename === '/ngsw.json') {
      const manifest = JSON.parse(manifestText) as WorkerManifest;
      manifest.hashTable['/index.html'] = createHash('sha1').update(currentIndex).digest('hex');
      manifest.appData = { release };
      response.end(JSON.stringify(manifest));
      return;
    }
    const asset = resolve(buildRoot, '.' + filename);
    if (!asset.startsWith(buildRoot + sep)) {
      response.writeHead(403).end();
      return;
    }
    void readFile(asset).then(contents => { response.end(contents); }, () => { response.writeHead(404).end(); });
  });
  await new Promise<void>(resolveListening => { server.listen(0, 'localhost', resolveListening); });
  try {
    const address = server.address() as AddressInfo;
    await page.goto(`https://localhost:${String(address.port)}`);
    await page.evaluate(async () => { await navigator.serviceWorker.ready; });
    await page.reload();
    await expect(page.getByRole('heading', { name: 'Keep every event in view.' })).toBeVisible();
    release = 'b';
    await page.reload();
    // Navigation update checks use Angular's idle scheduler; wait for the observed state, not a fixed sleep.
    await expect(page.getByRole('status', { name: 'Application update' }))
      .toContainText('A new version is ready.', { timeout: 15_000 });
    await expect(page.locator('meta[name="fixture-release"]')).toHaveAttribute('content', 'a');
    await page.getByRole('button', { name: 'Reload', exact: true }).click();
    await expect(page.locator('meta[name="fixture-release"]')).toHaveAttribute('content', 'b');
    const cachedUrls = await page.evaluate(async () => {
      const requests = await Promise.all((await caches.keys()).map(async key => (await caches.open(key)).keys()));
      return requests.flat().map(request => new URL(request.url).pathname);
    });
    expect(cachedUrls).not.toContain('/runtime-config.json');
    expect(cachedUrls.some(path => path.startsWith('/api/') || path.startsWith('/connect/'))).toBe(false);
  } finally {
    server.closeAllConnections();
    await new Promise<void>((resolveClosed, reject) => {
      server.close(error => { if (error) reject(error); else resolveClosed(); });
    });
  }
});
