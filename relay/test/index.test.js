import { test, beforeEach, afterEach } from 'node:test';
import assert from 'node:assert/strict';
import { generateKeyPairSync, createVerify } from 'node:crypto';
import worker, { validate, appJwt, resetTokenCacheForTests } from '../src/index.js';

// A throwaway key in the same PKCS#1 format GitHub uses for App private keys.
const { privateKey, publicKey } = generateKeyPairSync('rsa', {
  modulusLength: 2048,
  privateKeyEncoding: { type: 'pkcs1', format: 'pem' },
  publicKeyEncoding: { type: 'spki', format: 'pem' },
});

const env = {
  GITHUB_OWNER: 'Marshmallow-Projects',
  GITHUB_REPO: 'Windows-Centered',
  ISSUE_LABEL: 'feature request',
  GITHUB_APP_ID: '123456',
  GITHUB_APP_PRIVATE_KEY: privateKey,
  FEEDBACK_LIMITER: { limit: async () => ({ success: true }) },
};

const realFetch = globalThis.fetch;
let githubCalls;

beforeEach(() => {
  resetTokenCacheForTests();
  githubCalls = [];
  globalThis.fetch = async (url, init) => {
    githubCalls.push({ url, init });
    if (url.endsWith('/repos/Marshmallow-Projects/Windows-Centered/installation')) {
      return Response.json({ id: 42 });
    }
    if (url.endsWith('/app/installations/42/access_tokens')) {
      return Response.json({ token: 'ghs_test', expires_at: new Date(Date.now() + 3600e3).toISOString() }, { status: 201 });
    }
    if (url.endsWith('/repos/Marshmallow-Projects/Windows-Centered/issues')) {
      return Response.json({ number: 7, html_url: 'https://github.com/Marshmallow-Projects/Windows-Centered/issues/7' }, { status: 201 });
    }
    return new Response('unexpected', { status: 500 });
  };
});

afterEach(() => {
  globalThis.fetch = realFetch;
});

function post(body, headers = { 'Content-Type': 'application/json' }) {
  return new Request('https://relay.example/feedback', {
    method: 'POST',
    headers,
    body: typeof body === 'string' ? body : JSON.stringify(body),
  });
}

const goodSuggestion = {
  title: 'Center on a chosen monitor',
  description: 'Let me pick which monitor to center the window on.',
  appVersion: '0.1.0',
  windowsVersion: '10.0.26300.0',
};

test('files a valid suggestion as a labelled issue', async () => {
  const response = await worker.fetch(post(goodSuggestion), env);
  assert.equal(response.status, 201);
  assert.deepEqual(await response.json(), {
    number: 7,
    url: 'https://github.com/Marshmallow-Projects/Windows-Centered/issues/7',
  });

  const issueCall = githubCalls.find((c) => c.url.endsWith('/issues'));
  assert.equal(issueCall.init.headers.Authorization, 'Bearer ghs_test');
  const sent = JSON.parse(issueCall.init.body);
  assert.equal(sent.title, 'Center on a chosen monitor');
  assert.deepEqual(sent.labels, ['feature request']);
  assert.match(sent.body, /Let me pick which monitor/);
  assert.match(sent.body, /version 0\.1\.0, Windows 10\.0\.26300\.0/);

  const tokenCall = githubCalls.find((c) => c.url.endsWith('/access_tokens'));
  assert.deepEqual(JSON.parse(tokenCall.init.body), { repositories: ['Windows-Centered'], permissions: { issues: 'write' } });
});

test('reuses the installation token between suggestions', async () => {
  await worker.fetch(post(goodSuggestion), env);
  await worker.fetch(post(goodSuggestion), env);
  assert.equal(githubCalls.filter((c) => c.url.endsWith('/access_tokens')).length, 1);
  assert.equal(githubCalls.filter((c) => c.url.endsWith('/issues')).length, 2);
});

test('rejects the wrong path and method', async () => {
  assert.equal((await worker.fetch(new Request('https://relay.example/'), env)).status, 404);
  const get = await worker.fetch(new Request('https://relay.example/feedback'), env);
  assert.equal(get.status, 405);
  assert.equal(get.headers.get('Allow'), 'POST');
});

test('rate limits per IP address', async () => {
  let key;
  const limited = { ...env, FEEDBACK_LIMITER: { limit: async (options) => { key = options.key; return { success: false }; } } };
  const request = post(goodSuggestion, { 'Content-Type': 'application/json', 'CF-Connecting-IP': '203.0.113.9' });
  const response = await worker.fetch(request, limited);
  assert.equal(response.status, 429);
  assert.equal(key, '203.0.113.9');
  assert.equal(githubCalls.length, 0);
});

test('rejects bad requests without calling GitHub', async () => {
  assert.equal((await worker.fetch(post('{not json'), env)).status, 400);
  assert.equal((await worker.fetch(post(goodSuggestion, { 'Content-Type': 'text/plain' }), env)).status, 400);
  assert.equal((await worker.fetch(post({ ...goodSuggestion, title: 'Hi' }), env)).status, 400);
  assert.equal((await worker.fetch(post({ ...goodSuggestion, description: 'x'.repeat(5001) }), env)).status, 400);
  assert.equal((await worker.fetch(post('x'.repeat(17 * 1024)), env)).status, 400);
  assert.equal(githubCalls.length, 0);
});

test('reports a generic error when GitHub fails', async () => {
  globalThis.fetch = async () => new Response('boom', { status: 500 });
  const response = await worker.fetch(post(goodSuggestion), env);
  assert.equal(response.status, 502);
  assert.doesNotMatch((await response.json()).error, /boom|GitHub/);
});

test('validate cleans text and stops @mentions from notifying people', () => {
  const { issue } = validate({
    title: '  Please   ask @octocat\nabout this ',
    description: 'Ping @someone and @org/team\u0007 please\r\nthanks',
    appVersion: '0.1.0<script>',
  });
  assert.equal(issue.title, 'Please ask @​octocat about this');
  assert.match(issue.body, /^Ping @​someone and @​org\/team please\nthanks/);
  assert.match(issue.body, /version 0\.1\.0script, Windows unknown/);
});

test('validate rejects non-objects', () => {
  assert.ok(validate(null).error);
  assert.ok(validate([]).error);
  assert.ok(validate('text').error);
});

test('appJwt signs a valid RS256 token with GitHub-compatible claims', async () => {
  const now = Date.UTC(2026, 11, 2, 12, 0, 0);
  const jwt = await appJwt('123456', privateKey, now);
  const [header, payload, signature] = jwt.split('.');

  const verifier = createVerify('RSA-SHA256');
  verifier.update(`${header}.${payload}`);
  assert.ok(verifier.verify(publicKey, Buffer.from(signature, 'base64url')), 'signature verifies');

  assert.deepEqual(JSON.parse(Buffer.from(header, 'base64url')), { alg: 'RS256', typ: 'JWT' });
  const claims = JSON.parse(Buffer.from(payload, 'base64url'));
  assert.equal(claims.iss, '123456');
  assert.equal(claims.iat, now / 1000 - 60);
  assert.ok(claims.exp - now / 1000 <= 600, 'expires within 10 minutes');
});

test('appJwt accepts a key pasted with literal \\n sequences', async () => {
  const oneLine = privateKey.trim().replace(/\n/g, '\\n');
  const jwt = await appJwt('1', oneLine);
  assert.equal(jwt.split('.').length, 3);
});
