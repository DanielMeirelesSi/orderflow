import assert from 'node:assert/strict';
import { createServer, request } from 'node:http';
import { mkdtemp, writeFile, mkdir, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { after, before, test } from 'node:test';
import { createWebServer } from './server.mjs';

let root, web, upstream, origin, upstreamOrigin;
const listen = (server) =>
  new Promise((resolve) =>
    server.listen(0, '127.0.0.1', () =>
      resolve(`http://127.0.0.1:${server.address().port}`),
    ),
  );
const close = (server) => new Promise((resolve) => server.close(resolve));

before(async () => {
  root = await mkdtemp(join(tmpdir(), 'orderflow-web-'));
  await mkdir(join(root, 'assets'));
  await writeFile(
    join(root, 'index.html'),
    '<html><title>OrderFlow</title></html>',
  );
  await writeFile(join(root, 'assets', 'app.js'), 'console.log("OrderFlow")');
  await writeFile(join(root, '.env'), 'MUST_NOT_BE_SERVED');
  upstream = createServer((req, res) => {
    let body = '';
    req.on('data', (part) => {
      body += part;
    });
    req.on('end', () => {
      res.writeHead(201, {
        'Content-Type': 'application/json',
        Location: '/api/products/123',
      });
      res.end(
        JSON.stringify({
          method: req.method,
          path: req.url,
          body: JSON.parse(body || '{}'),
          ...(req.url.startsWith('/api/inventory/')
            ? {
                idempotencyKey: req.headers['idempotency-key'],
                authorization: req.headers.authorization ?? null,
                cookie: req.headers.cookie ?? null,
              }
            : {}),
        }),
      );
    });
  });
  upstreamOrigin = await listen(upstream);
  web = createWebServer({ root, apiOrigin: upstreamOrigin });
  origin = await listen(web);
});

after(async () => {
  await close(web);
  await close(upstream);
  await rm(root, { recursive: true, force: true });
});

test('serves the production entrypoint with browser security headers', async () => {
  const response = await fetch(origin);
  assert.equal(response.status, 200);
  assert.match(await response.text(), /OrderFlow/);
  assert.equal(response.headers.get('x-content-type-options'), 'nosniff');
  assert.match(
    response.headers.get('content-security-policy'),
    /default-src 'self'/,
  );
});

test('serves JS assets with a MIME type and supports HEAD', async () => {
  const response = await fetch(origin + '/assets/app.js', { method: 'HEAD' });
  assert.equal(response.status, 200);
  assert.match(response.headers.get('content-type'), /javascript/);
  assert.equal(await response.text(), '');
});

test('proxies method, JSON body, query string, status and Location to the fixed API', async () => {
  const response = await fetch(origin + '/api/products?x=1', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: '{"sku":"KEY-1"}',
  });
  assert.equal(response.status, 201);
  assert.equal(response.headers.get('location'), '/api/products/123');
  assert.deepEqual(await response.json(), {
    method: 'POST',
    path: '/api/products?x=1',
    body: { sku: 'KEY-1' },
  });
});

test('forwards Inventory idempotency keys while filtering unrelated sensitive headers', async () => {
  const response = await fetch(origin + '/api/inventory/reservations', {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      'Idempotency-Key': 'inventory-retry-1',
      Authorization: 'Bearer synthetic-test-value',
      Cookie: 'synthetic=test',
    },
    body: '{"quantity":2}',
  });
  assert.equal(response.status, 201);
  const body = await response.json();
  assert.equal(body.idempotencyKey, 'inventory-retry-1');
  assert.equal(body.authorization, null);
  assert.equal(body.cookie, null);
});

test('never exposes dotfiles, traversal, source files or unknown paths', async () => {
  for (const path of [
    '/.env',
    '/assets/../.env',
    '/assets/%2e%2e/%2eenv',
    '/server.mjs',
    '/package.json',
    '/missing',
    '/assets/missing.js',
  ]) {
    const response = await fetch(origin + path);
    assert.ok([400, 404].includes(response.status), path);
    assert.doesNotMatch(await response.text(), /MUST_NOT_BE_SERVED/);
  }
});

test('rejects absolute-form requests instead of becoming an open proxy', async () => {
  const status = await new Promise((resolve, reject) => {
    const req = request(
      origin,
      { path: upstreamOrigin + '/api/products' },
      (res) => {
        res.resume();
        resolve(res.statusCode);
      },
    );
    req.on('error', reject);
    req.end();
  });
  assert.equal(status, 400);
});

test('returns sanitized 502 when the API is unreachable', async () => {
  const unavailable = createWebServer({
    root,
    apiOrigin: 'http://127.0.0.1:1',
  });
  const address = await listen(unavailable);
  try {
    const response = await fetch(address + '/api/products');
    assert.equal(response.status, 502);
    assert.doesNotMatch(
      await response.text(),
      /127\.0\.0\.1|ECONNREFUSED|stack/,
    );
  } finally {
    await close(unavailable);
  }
});
