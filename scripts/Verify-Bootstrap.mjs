import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import https from 'node:https';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(fileURLToPath(new URL('..', import.meta.url)));
const ca = readFileSync(resolve(root, 'certs/ca.crt'));
const environment = readFileSync(resolve(root, '.env'), 'utf8');
const port = /^CLIENT_HTTPS_PORT=(\d+)$/m.exec(environment)?.[1] ?? '4200';
const clientOrigin = `https://localhost:${port}`;

function request(url, options = {}) {
  return new Promise((resolveResponse, reject) => {
    const req = https.get(url, { ca, rejectUnauthorized: true, ...options }, response => {
      response.resume();
      response.on('end', () => resolveResponse({ status: response.statusCode, headers: response.headers }));
    });
    req.setTimeout(10_000, () => req.destroy(new Error('Bootstrap probe timed out.')));
    req.on('error', reject);
  });
}

for (const [url, status] of [
  ['https://localhost:5001/health/live', 200],
  ['https://localhost:5001/health/ready', 200],
  ['https://localhost:5002/health/live', 200],
  ['https://localhost:5002/health/ready', 503],
  [`${clientOrigin}/dispatcher/events/deep-link`, 200],
  [`${clientOrigin}/ngsw.json`, 200],
]) {
  assert.equal((await request(url)).status, status, url);
  console.log(`PASS ${url} (${status})`);
}
const allowed = await request('https://localhost:5001/health/live', { headers: { Origin: clientOrigin } });
assert.equal(allowed.headers['access-control-allow-origin'], clientOrigin);
const foreign = await request('https://localhost:5001/health/live', { headers: { Origin: 'https://unapproved.invalid' } });
assert.equal(foreign.headers['access-control-allow-origin'], undefined);
console.log('PASS browser CORS origin visibility');
await assert.rejects(request('https://localhost:5001/health/live', { ca: [] }));
await assert.rejects(request('https://localhost:5001/health/live', { servername: 'wrong-host.invalid' }));
console.log('PASS untrusted and wrong-host TLS rejection');
console.log('Bootstrap only: no authentication, durable ingestion or business-flow acceptance claimed.');
