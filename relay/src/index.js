// Windows-Centered feedback relay (Cloudflare Worker).
//
// The desktop app POSTs a feature request to /feedback. This Worker files it as a GitHub issue
// on the app's repository, labelled "feature request", acting as the Windows-Centered Feedback
// GitHub App. The App's private key exists only here, as a Worker secret, never in the app,
// so people can send ideas without a GitHub account and nobody can pull a key out of the .exe.

const GITHUB_API = 'https://api.github.com';
const USER_AGENT = 'windows-centered-feedback-relay';
const MAX_REQUEST_BYTES = 16 * 1024;

export const LIMITS = {
  titleMin: 5,
  titleMax: 120,
  descriptionMin: 10,
  descriptionMax: 5000,
};

export default {
  async fetch(request, env) {
    const { pathname } = new URL(request.url);
    if (pathname !== '/feedback') {
      return json({ error: 'Not found.' }, 404);
    }
    if (request.method !== 'POST') {
      return json({ error: 'Use POST.' }, 405, { Allow: 'POST' });
    }

    if (env.FEEDBACK_LIMITER) {
      const ip = request.headers.get('CF-Connecting-IP') || 'unknown';
      const { success } = await env.FEEDBACK_LIMITER.limit({ key: ip });
      if (!success) {
        return json({ error: 'Too many suggestions at once. Please wait a minute and try again.' }, 429);
      }
    }

    let input;
    try {
      input = await readJson(request);
    } catch (error) {
      return json({ error: error.message }, 400);
    }

    const { issue, error } = validate(input);
    if (error) {
      return json({ error }, 400);
    }

    try {
      const token = await installationToken(env);
      const created = await createIssue(env, token, issue);
      return json({ number: created.number, url: created.html_url }, 201);
    } catch (failure) {
      console.error(failure);
      return json({ error: 'Your suggestion could not be posted right now. Please try again later.' }, 502);
    }
  },
};

/** Checks and cleans a request. Returns { issue: { title, body } } or { error }. */
export function validate(input) {
  if (!input || typeof input !== 'object' || Array.isArray(input)) {
    return { error: 'Expected a JSON object.' };
  }

  const title = neutralizeMentions(cleanText(input.title).replace(/\s+/g, ' '));
  const description = neutralizeMentions(cleanText(input.description));

  if (title.length < LIMITS.titleMin || title.length > LIMITS.titleMax) {
    return { error: `The title must be ${LIMITS.titleMin} to ${LIMITS.titleMax} characters.` };
  }
  if (description.length < LIMITS.descriptionMin || description.length > LIMITS.descriptionMax) {
    return { error: `The description must be ${LIMITS.descriptionMin} to ${LIMITS.descriptionMax} characters.` };
  }

  const appVersion = versionText(input.appVersion) || 'unknown';
  const windowsVersion = versionText(input.windowsVersion) || 'unknown';
  const body =
    `${description}\n\n` +
    `---\n` +
    `<sub>Suggested from the Windows-Centered app (version ${appVersion}, Windows ${windowsVersion}) ` +
    `by someone without a GitHub account.</sub>\n`;

  return { issue: { title, body } };
}

/** Trims, normalizes line endings and removes control characters (keeping tabs and newlines). */
function cleanText(value) {
  if (typeof value !== 'string') {
    return '';
  }
  return value
    .replace(/\r\n?/g, '\n')
    .replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F]/g, '')
    .trim();
}

/** Stops "@name" in a suggestion from notifying GitHub users or teams. */
function neutralizeMentions(text) {
  return text.replace(/@(?=[A-Za-z0-9])/g, '@​');
}

/** Version strings are informational only, so keep them short and plain. */
function versionText(value) {
  return typeof value === 'string' ? value.replace(/[^0-9A-Za-z.\-+ ]/g, '').trim().slice(0, 40) : '';
}

async function readJson(request) {
  const type = request.headers.get('Content-Type') || '';
  if (!type.toLowerCase().startsWith('application/json')) {
    throw new Error('Send the suggestion as JSON.');
  }
  const text = await request.text();
  if (new TextEncoder().encode(text).length > MAX_REQUEST_BYTES) {
    throw new Error('The suggestion is too long.');
  }
  try {
    return JSON.parse(text);
  } catch {
    throw new Error('The request is not valid JSON.');
  }
}

async function createIssue(env, token, issue) {
  return github(`/repos/${env.GITHUB_OWNER}/${env.GITHUB_REPO}/issues`, `Bearer ${token}`, 'POST', {
    title: issue.title,
    body: issue.body,
    labels: [env.ISSUE_LABEL || 'feature request'],
  });
}

// Installation tokens last an hour; reuse one while this Worker instance stays warm.
let cachedToken = null;

export function resetTokenCacheForTests() {
  cachedToken = null;
}

/** A short-lived token that lets the GitHub App write issues on just this one repository. */
export async function installationToken(env, now = Date.now()) {
  if (cachedToken && cachedToken.expiresAt - now > 5 * 60 * 1000) {
    return cachedToken.token;
  }

  const jwt = `Bearer ${await appJwt(env.GITHUB_APP_ID, env.GITHUB_APP_PRIVATE_KEY, now)}`;
  const installation = await github(`/repos/${env.GITHUB_OWNER}/${env.GITHUB_REPO}/installation`, jwt, 'GET');
  const created = await github(`/app/installations/${installation.id}/access_tokens`, jwt, 'POST', {
    repositories: [env.GITHUB_REPO],
    permissions: { issues: 'write' },
  });

  cachedToken = { token: created.token, expiresAt: Date.parse(created.expires_at) };
  return cachedToken.token;
}

async function github(path, authorization, method, body) {
  const response = await fetch(`${GITHUB_API}${path}`, {
    method,
    headers: {
      Accept: 'application/vnd.github+json',
      Authorization: authorization,
      'User-Agent': USER_AGENT,
      'X-GitHub-Api-Version': '2022-11-28',
      ...(body ? { 'Content-Type': 'application/json' } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  });
  if (!response.ok) {
    throw new Error(`GitHub ${method} ${path} failed with ${response.status}: ${await response.text()}`);
  }
  return response.json();
}

/** The JWT a GitHub App uses to authenticate as itself (RS256, valid for under 10 minutes). */
export async function appJwt(appId, privateKeyPem, now = Date.now()) {
  if (!appId || !privateKeyPem) {
    throw new Error('GITHUB_APP_ID and GITHUB_APP_PRIVATE_KEY secrets must be set.');
  }

  const issuedAt = Math.floor(now / 1000) - 60; // allow for clock drift, as GitHub recommends
  const header = base64Url(JSON.stringify({ alg: 'RS256', typ: 'JWT' }));
  const payload = base64Url(JSON.stringify({ iat: issuedAt, exp: issuedAt + 9 * 60, iss: String(appId) }));
  const signingInput = `${header}.${payload}`;

  const key = await importPrivateKey(privateKeyPem);
  const signature = await crypto.subtle.sign('RSASSA-PKCS1-v1_5', key, new TextEncoder().encode(signingInput));
  return `${signingInput}.${base64Url(new Uint8Array(signature))}`;
}

/** Accepts the key exactly as GitHub downloads it (PKCS#1) or already converted to PKCS#8. */
export async function importPrivateKey(pem) {
  const text = pem.replace(/\\n/g, '\n');
  const base64 = text.replace(/-----[^-]+-----/g, '').replace(/\s+/g, '');
  let der = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
  if (text.includes('BEGIN RSA PRIVATE KEY')) {
    der = pkcs1ToPkcs8(der);
  }
  return crypto.subtle.importKey('pkcs8', der, { name: 'RSASSA-PKCS1-v1_5', hash: 'SHA-256' }, false, ['sign']);
}

// PKCS#8 wraps the PKCS#1 key: SEQUENCE { INTEGER 0, SEQUENCE { OID rsaEncryption, NULL }, OCTET STRING { key } }.
function pkcs1ToPkcs8(pkcs1) {
  const version = [0x02, 0x01, 0x00];
  const rsaEncryption = [0x30, 0x0d, 0x06, 0x09, 0x2a, 0x86, 0x48, 0x86, 0xf7, 0x0d, 0x01, 0x01, 0x01, 0x05, 0x00];
  const key = [0x04, ...derLength(pkcs1.length), ...pkcs1];
  const content = [...version, ...rsaEncryption, ...key];
  return new Uint8Array([0x30, ...derLength(content.length), ...content]);
}

function derLength(length) {
  if (length < 0x80) {
    return [length];
  }
  const bytes = [];
  for (let n = length; n > 0; n >>= 8) {
    bytes.unshift(n & 0xff);
  }
  return [0x80 | bytes.length, ...bytes];
}

function base64Url(data) {
  const bytes = typeof data === 'string' ? new TextEncoder().encode(data) : data;
  let binary = '';
  for (const byte of bytes) {
    binary += String.fromCharCode(byte);
  }
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

function json(data, status, headers = {}) {
  return new Response(JSON.stringify(data), {
    status,
    headers: { 'Content-Type': 'application/json; charset=utf-8', ...headers },
  });
}
