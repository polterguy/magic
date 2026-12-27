/*
 * Backend storage and JWT token handling.
 * Persists the connected backend in localStorage, and knows how to
 * parse JWT tokens to figure out when they expire.
 */

export interface StoredBackend {
  url: string;
  username: string;
  token: string | null;
}

/*
 * Several cloudlets can be signed into at once, each with its own token —
 * one of them is active at any time, and that's the one every request goes
 * to. The list survives switching, so moving between them doesn't mean
 * signing in again.
 */
const BACKENDS_KEY = 'magic2.backends';
const ACTIVE_KEY = 'magic2.active-backend';

// Where a single backend used to live, before several were supported.
const LEGACY_KEY = 'magic2.backend';

/*
 * Where the previous dashboard kept its backends. Same domain, so upgrading a
 * cloudlet leaves that key sitting in localStorage - importing it keeps the
 * user signed in to every cloudlet they had, instead of starting from nothing.
 */
const ANGULAR_KEY = 'magic.backends';

export function loadBackends(): StoredBackend[] {
  const raw = localStorage.getItem(BACKENDS_KEY);
  if (raw) {
    return JSON.parse(raw) as StoredBackend[];
  }
  // First run after the upgrade — carry the one backend across.
  const legacy = localStorage.getItem(LEGACY_KEY);
  if (legacy) {
    const backend = JSON.parse(legacy) as StoredBackend;
    localStorage.setItem(BACKENDS_KEY, JSON.stringify([backend]));
    localStorage.setItem(ACTIVE_KEY, backend.url);
    localStorage.removeItem(LEGACY_KEY);
    return [backend];
  }
  return importFromPreviousDashboard();
}

/*
 * Takes over the backends the previous dashboard stored, on the first load
 * after a cloudlet is upgraded. Its entries are {url, username?, password?,
 * token?} - the password is deliberately dropped, since credentials belong in
 * the browser's own manager rather than in ours.
 *
 * The old key is left where it is, so downgrading finds it untouched, and it
 * is read only this once - afterwards our own key answers first.
 */
function importFromPreviousDashboard(): StoredBackend[] {
  const raw = localStorage.getItem(ANGULAR_KEY);
  if (!raw) {
    return [];
  }
  // Untrusted: written by another application, so every field is checked before use.
  interface PreviousBackend {
    url?: unknown;
    username?: unknown;
    token?: unknown;
  }
  let previous: unknown;
  try {
    previous = JSON.parse(raw);
  } catch {
    return [];
  }
  if (!Array.isArray(previous)) {
    return [];
  }
  const list: StoredBackend[] = (previous as (PreviousBackend | null)[])
    .filter(
      (candidate): candidate is PreviousBackend & { url: string } =>
        typeof candidate?.url === 'string' && candidate.url !== '',
    )
    .map(candidate => ({
      url: withoutTrailingSlashes(candidate.url),
      username: typeof candidate.username === 'string' ? candidate.username : '',
      token: typeof candidate.token === 'string' ? candidate.token : null,
    }));
  if (list.length === 0) {
    return [];
  }
  persist(list);
  // Whichever is still signed in, so the user lands where they left off.
  const active = list.find(candidate => !!candidate.token) ?? list[0];
  localStorage.setItem(ACTIVE_KEY, active.url);
  return list;
}

/*
 * The URL itself when it is an http(s) URL, and an empty string otherwise.
 * Backend URLs are typed by the user and end up in hrefs, so this keeps
 * javascript: and data: URLs out of them.
 */
export function httpUrl(url: string | null | undefined): string {
  if (url?.startsWith('https://')) {
    return 'https://' + url.slice('https://'.length);
  }
  if (url?.startsWith('http://')) {
    // eslint-disable-next-line sonarjs/no-clear-text-protocols -- a local backend is served over plain http
    return 'http://' + url.slice('http://'.length);
  }
  return '';
}

/*
 * Strips trailing slashes. A loop rather than a /\/+$/ regex, which backtracks
 * quadratically on a long run of slashes that doesn't end the string.
 */
export function withoutTrailingSlashes(value: string) {
  let end = value.length;
  while (end > 0 && value[end - 1] === '/') {
    end--;
  }
  return value.slice(0, end);
}

function persist(list: StoredBackend[]) {
  localStorage.setItem(BACKENDS_KEY, JSON.stringify(list));
}

// The backend every request currently goes to.
export function loadBackend(): StoredBackend | null {
  const list = loadBackends();
  const active = localStorage.getItem(ACTIVE_KEY);
  /*
   * An empty string means "none deliberately", which is how adding another
   * backend gets to the login screen without disturbing the stored ones. A
   * missing key is different — it just predates this and falls back.
   */
  if (active === '') {
    return null;
  }
  return list.find(candidate => candidate.url === active) ?? list[0] ?? null;
}

// Stores a backend and makes it the active one.
export function saveBackend(backend: StoredBackend) {
  const list = loadBackends().filter(candidate => candidate.url !== backend.url);
  persist([backend, ...list]);
  localStorage.setItem(ACTIVE_KEY, backend.url);
}

/*
 * Signing out clears the active backend's token but keeps the backend, so
 * it stays in the list to sign back into.
 */
export function clearBackend() {
  const active = loadBackend();
  if (!active) {
    return;
  }
  persist(
    loadBackends().map(candidate =>
      candidate.url === active.url ? { ...candidate, token: null } : candidate,
    ),
  );
}

// Switches to another backend already in the list.
export function activateBackend(url: string): StoredBackend | null {
  const match = loadBackends().find(candidate => candidate.url === url);
  if (match) {
    localStorage.setItem(ACTIVE_KEY, url);
  }
  return match ?? null;
}

/*
 * The cloudlet named by a "?backend=<url>" link, or null when the link carries
 * no such parameter.
 *
 * The link is untrusted input, so anything that isn't an http(s) URL is
 * ignored, keeping javascript: and data: URLs out.
 */
function linkedUrl(): string | null {
  const target = new URLSearchParams(globalThis.location.search).get('backend');
  if (!target || !URL.canParse(target) || !/^https?:$/.test(new URL(target).protocol)) {
    return null;
  }
  return withoutTrailingSlashes(target);
}

/*
 * Whether a link may switch to this backend without asking. True for one the
 * user has signed in to, and for the one serving the dashboard itself.
 *
 * Being in the list is not enough - links used to add backends to it without
 * asking, and those entries have neither a username nor a token.
 */
function isKnownBackend(url: string): boolean {
  return (
    url === globalThis.location.origin ||
    loadBackends().some(
      candidate => candidate.url === url && !!(candidate.username || candidate.token),
    )
  );
}

/*
 * The backend a link names that the user has to approve first. Anybody can
 * make such a link, and whatever the user signs in with is sent to the backend
 * it names - including an OpenID sign-in, which that server could pass on to
 * the real backend to get the user's ticket.
 */
export function unknownBackendFromUrl(): string | null {
  const url = linkedUrl();
  return url && !isKnownBackend(url) ? url : null;
}

/*
 * Switches to the backend a link names, if it is a known one.
 *
 * Reuses the stored entry when that cloudlet is already signed in, so following
 * the link keeps its token. Read during initialisation rather than from an
 * effect - by the time an effect runs the login screen has already initialised
 * its field, and would keep whatever it guessed instead of the cloudlet the
 * link asked for.
 */
export function backendFromUrl(): StoredBackend | null {
  const url = linkedUrl();
  if (!url || !isKnownBackend(url)) {
    return null;
  }
  const stored = activateBackend(url);
  if (stored) {
    return stored;
  }
  const fresh: StoredBackend = { url, username: '', token: null };
  saveBackend(fresh);
  return fresh;
}

/*
 * Forgets a backend entirely. Removing the active one falls back to whatever
 * else is signed in, so the app doesn't end up pointing at nothing while
 * other backends are still available.
 */
export function forgetBackend(url: string): StoredBackend | null {
  const list = loadBackends().filter(candidate => candidate.url !== url);
  persist(list);
  if (localStorage.getItem(ACTIVE_KEY) === url) {
    const next = list.find(candidate => !!candidate.token) ?? list[0] ?? null;
    if (next) {
      localStorage.setItem(ACTIVE_KEY, next.url);
    } else {
      localStorage.removeItem(ACTIVE_KEY);
    }
    return next;
  }
  return loadBackend();
}

/*
 * Signals that the user wants to add another backend — the app shows the
 * login screen without touching any of the stored ones.
 */
export function deactivateBackend() {
  localStorage.setItem(ACTIVE_KEY, '');
}

/*
 * Backend URLs for the login screen's autocomplete, most recent first.
 * Only URLs are suggested — usernames and passwords are left to the
 * browser's own credential manager.
 */
export function backendUrls(): string[] {
  return loadBackends().map(backend => backend.url);
}

/*
 * An OpenID redirect leaves the app entirely and comes back to a freshly
 * loaded page, so both the backend being signed into and the page the user
 * was trying to reach have to survive the trip. Signing in with a password
 * needs neither — that never leaves the route.
 *
 * sessionStorage rather than a cookie: only the browser ever needs this, and
 * a cookie would be sent to the server on every request for nothing. It's
 * also per-tab and dies with the tab, which suits a half-finished login —
 * localStorage would leave it lying around indefinitely.
 */
const PENDING_OIDC_KEY = 'magic2.oidc-pending';

export interface PendingOidc {
  backendUrl: string;
  returnPath: string;
}

export function rememberPendingOidc(pending: PendingOidc) {
  sessionStorage.setItem(PENDING_OIDC_KEY, JSON.stringify(pending));
}

// Read once and clear, so an abandoned attempt can't be picked up later.
export function takePendingOidc(): PendingOidc | null {
  const raw = sessionStorage.getItem(PENDING_OIDC_KEY);
  sessionStorage.removeItem(PENDING_OIDC_KEY);
  return raw ? (JSON.parse(raw) as PendingOidc) : null;
}

/*
 * Whether the dashboard is being served by the backend it is talking to, as
 * it is in the all-in-one deployment where both come out of /etc/www.
 *
 * That folder then holds the dashboard itself, which is why a frontend
 * installed into it would land on top of the dashboard - and why the same
 * install is perfectly safe when the two are on separate hosts.
 */
export function servedByBackend(): boolean {
  const url = loadBackend()?.url;
  if (!url) {
    return false;
  }
  return new URL(url).origin === globalThis.location.origin;
}

/*
 * Returns the exp claim of a JWT token as a UNIX timestamp in seconds,
 * or null if the token can't be parsed.
 */
export function tokenExpiration(token: string): number | null {
  const payload = tokenClaims(token);
  return typeof payload?.exp === 'number' ? payload.exp : null;
}

/*
 * The decoded payload of a JWT, or null when the token doesn't have three parts.
 * The signature is never verified here; that is the backend's job.
 */
function tokenClaims(token: string): Record<string, unknown> | null {
  const parts = token.split('.');
  if (parts.length !== 3) {
    return null;
  }
  return JSON.parse(atob(parts[1].replaceAll('-', '+').replaceAll('_', '/'))) as Record<
    string,
    unknown
  >;
}

export function tokenExpired(token: string): boolean {
  const exp = tokenExpiration(token);
  return exp !== null && exp * 1000 < Date.now();
}

// The user a token belongs to, from its [unique_name] claim.
export function tokenUsername(token: string): string {
  const payload = tokenClaims(token);
  return typeof payload?.unique_name === 'string' ? payload.unique_name : '';
}

/*
 * Roles from the token's [role] claim. The claim is a bare string when the
 * user has one role and an array when they have several, so both shapes have
 * to be handled.
 */
export function tokenRoles(token: string): string[] {
  const role = tokenClaims(token)?.role;
  if (Array.isArray(role)) {
    return role as string[];
  }
  return typeof role === 'string' ? [role] : [];
}

/*
 * Whether a token can actually use the dashboard. Every dashboard endpoint
 * verifies root and nothing else, so anything less is signed in but unable to
 * do anything — regardless of how the user signed in.
 */
export function isRootToken(token: string): boolean {
  return tokenRoles(token).includes('root');
}
