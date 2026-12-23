import { createServer, request as proxyRequest } from 'node:http';
import { readFile, realpath } from 'node:fs/promises';
import { extname, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const mimeTypes = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.ico': 'image/x-icon',
  '.woff2': 'font/woff2',
};

export function createWebServer({
  root = fileURLToPath(new URL('./dist/', import.meta.url)),
  apiOrigin = 'http://api:8080',
} = {}) {
  const api = new URL(apiOrigin);
  if (
    api.protocol !== 'http:' ||
    api.username ||
    api.password ||
    api.pathname !== '/'
  )
    throw new Error('Expected a credential-free HTTP API origin.');
  const rootDirectory = resolve(root);
  return createServer(async (request, response) => {
    response.setHeader('X-Content-Type-Options', 'nosniff');
    response.setHeader('X-Frame-Options', 'DENY');
    response.setHeader('Referrer-Policy', 'no-referrer');
    response.setHeader(
      'Content-Security-Policy',
      "default-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'",
    );
    const fail = (status, message) => {
      if (response.headersSent) {
        response.destroy();
        return;
      }
      response.writeHead(status, {
        'Content-Type': 'text/plain; charset=utf-8',
        'Cache-Control': 'no-store',
      });
      response.end(message);
    };
    const rawPath = request.url ?? '';
    if (!rawPath.startsWith('/') || rawPath.startsWith('//')) {
      fail(400, 'Invalid request.');
      return;
    }
    let pathname;
    try {
      pathname = decodeURIComponent(
        new URL(rawPath, 'http://localhost').pathname,
      );
    } catch {
      fail(400, 'Invalid request.');
      return;
    }
    if (pathname === '/api' || pathname.startsWith('/api/')) {
      const headers = {};
      for (const name of ['content-type', 'accept', 'idempotency-key'])
        if (request.headers[name]) headers[name] = request.headers[name];
      const upstream = proxyRequest(
        {
          hostname: api.hostname,
          port: api.port || 80,
          method: request.method,
          path: rawPath,
          headers,
        },
        (incoming) => {
          const safeHeaders = {};
          for (const name of ['content-type', 'location', 'cache-control'])
            if (incoming.headers[name])
              safeHeaders[name] = incoming.headers[name];
          response.writeHead(incoming.statusCode ?? 502, safeHeaders);
          incoming.on('error', () => response.destroy());
          incoming.pipe(response);
        },
      );
      upstream.setTimeout(10_000, () => {
        upstream.destroy();
        fail(502, 'API is unavailable.');
      });
      upstream.on('error', () => fail(502, 'API is unavailable.'));
      request.on('aborted', () => upstream.destroy());
      request.on('error', () => upstream.destroy());
      response.on('close', () => {
        if (!response.writableEnded) upstream.destroy();
      });
      request.pipe(upstream);
      return;
    }
    if (request.method !== 'GET' && request.method !== 'HEAD') {
      fail(405, 'Method not allowed.');
      return;
    }
    if (pathname === '/health/live') {
      response.writeHead(200, { 'Content-Type': 'text/plain' });
      response.end('Healthy');
      return;
    }
    const relative =
      pathname === '/' || pathname === '/index.html'
        ? 'index.html'
        : pathname.slice(1);
    if (
      relative !== 'index.html' &&
      (!relative.startsWith('assets/') ||
        relative.split('/').some((part) => part.startsWith('.')) ||
        !mimeTypes[extname(relative)])
    ) {
      fail(404, 'Not found.');
      return;
    }
    try {
      const file = await realpath(resolve(rootDirectory, relative));
      const realRoot = await realpath(rootDirectory);
      if (!file.startsWith(realRoot + sep)) {
        fail(404, 'Not found.');
        return;
      }
      const body = await readFile(file);
      response.writeHead(200, {
        'Content-Type': mimeTypes[extname(file)],
        'Content-Length': body.length,
        'Cache-Control':
          relative === 'index.html' ? 'no-cache' : 'public, max-age=3600',
      });
      response.end(request.method === 'HEAD' ? undefined : body);
    } catch {
      fail(404, 'Not found.');
    }
  });
}

if (
  process.argv[1] &&
  resolve(process.argv[1]) === fileURLToPath(import.meta.url)
) {
  createWebServer({
    apiOrigin: process.env.API_ORIGIN ?? 'http://api:8080',
  }).listen(8080, '0.0.0.0', () =>
    console.log('OrderFlow web listening on port 8080.'),
  );
}
