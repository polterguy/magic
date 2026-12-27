/*
 * Authentication context. Owns the connected backend, logs in and out,
 * and keeps the JWT token refreshed before it expires.
 */

import { ReactNode, useCallback, useEffect, useMemo, useRef, useState } from 'react';

import {
  authenticate,
  configureApi,
  getStatus,
  getVersion,
  refreshTicket,
  setUnauthorizedHandler,
  verifyTicket,
} from '../api';
import { showToast } from '../lib/toast';
import {
  activateBackend,
  backendFromUrl,
  clearBackend,
  deactivateBackend,
  forgetBackend,
  isRootToken,
  loadBackend,
  loadBackends,
  saveBackend,
  StoredBackend,
  tokenExpiration,
  tokenExpired,
  tokenUsername,
  unknownBackendFromUrl,
  withoutTrailingSlashes,
} from './backend';
import ConfirmBackend from './ConfirmBackend';
import { AuthContext } from './useAuth';

export function AuthProvider({ children }: Readonly<{ children: ReactNode }>) {
  // A backend a link asks for, which the user has to approve before it is used for anything.
  const [unknownBackend, setUnknownBackend] = useState(unknownBackendFromUrl);
  const [backend, setBackend] = useState<StoredBackend | null>(() => {
    /*
     * A "?backend=" link to a known cloudlet wins over whatever was last
     * active, since it is an explicit instruction to point at it. Resolved here rather
     * than from an effect because the login screen initialises its field on
     * the first render - from an effect it would already have guessed the
     * domain the dashboard itself was served from, and keep it.
     */
    const stored = backendFromUrl() ?? loadBackend();
    if (stored?.token && tokenExpired(stored.token)) {
      stored.token = null;
    }
    if (stored?.token && !stored.username) {
      stored.username = tokenUsername(stored.token);
    }
    configureApi(stored?.url ?? '', stored?.token ?? null);
    return stored;
  });
  const refreshTimer = useRef<number | null>(null);
  const [backends, setBackends] = useState<StoredBackend[]>(loadBackends);
  const [setupNeeded, setSetupNeeded] = useState<boolean | null>(null);
  const [version, setVersion] = useState('…');

  /*
   * Checked on every load that has a root token, not just after signing
   * in — the old dashboard only asked at login, so reloading with a stored
   * token skipped setup entirely.
   */
  const token = backend?.token ?? null;
  const isRoot = !!token && isRootToken(token);
  // Signing out of root forgets the answer, so the next root session asks again.
  if (!isRoot && setupNeeded !== null) {
    setSetupNeeded(null);
  }
  useEffect(() => {
    if (!isRoot) {
      return;
    }
    let cancelled = false;
    getStatus()
      .then(response => {
        if (!cancelled) {
          setSetupNeeded(!response.result);
        }
      })
      // An unreachable or older backend shouldn't trap anyone on setup.
      .catch(() => {
        if (!cancelled) {
          setSetupNeeded(false);
        }
      });
    return () => {
      cancelled = true;
    };
  }, [isRoot, token]);

  /*
   * The backend's version, fetched once per backend rather than once per
   * component that displays it. Keyed on the URL rather than the token,
   * since the answer belongs to the cloudlet, not to the session.
   *
   * Root only — the endpoint verifies root, and non-root sign-ins land on
   * the NoAccess screen, which deliberately calls nothing.
   */
  if ((!token || !isRoot) && version !== '…') {
    setVersion('…');
  }
  useEffect(() => {
    if (!token || !isRoot) {
      return;
    }
    let cancelled = false;
    getVersion()
      .then(response => {
        if (!cancelled) {
          setVersion(response.version);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setVersion('?');
        }
      });
    return () => {
      cancelled = true;
    };
  }, [backend?.url, token, isRoot]);

  /*
   * When the backend answers 401 to a request that carried the token, the
   * session is dead — the secret rotated, or the token aged out. Dropping
   * the token here, once, sends the user to the login screen instead of
   * every page raining its own 401 toasts.
   */
  useEffect(() => {
    setUnauthorizedHandler(() => {
      setBackend(current => {
        if (!current?.token) {
          return current;
        }
        const next = { ...current, token: null };
        configureApi(next.url, null);
        saveBackend(next);
        showToast('Your session is no longer valid — please sign in again', true);
        return next;
      });
    });
    return () => setUnauthorizedHandler(null);
  }, []);

  const applyBackend = useCallback((value: StoredBackend | null) => {
    configureApi(value?.url ?? '', value?.token ?? null);
    if (value) {
      saveBackend(value);
    } else {
      clearBackend();
    }
    setBackend(value);
    setBackends(loadBackends());
  }, []);

  // Moves to another backend already signed into, token and all.
  const switchBackend = useCallback((url: string) => {
    const stored = activateBackend(url);
    if (!stored) {
      return;
    }
    // An expired token is no better than none — fall through to the login.
    const next = stored.token && tokenExpired(stored.token) ? { ...stored, token: null } : stored;
    configureApi(next.url, next.token);
    setBackend(next);
    setBackends(loadBackends());
  }, []);

  const removeBackend = useCallback((url: string) => {
    const next = forgetBackend(url);
    configureApi(next?.url ?? '', next?.token ?? null);
    setBackend(next);
    setBackends(loadBackends());
  }, []);

  const addBackend = useCallback(() => {
    deactivateBackend();
    configureApi('', null);
    setBackend(null);
  }, []);

  /*
   * Once the "?backend=" parameter has been used, all that remains is taking
   * it out of the address bar - a reload should not repeat the switch, and the
   * address should not keep advertising it. It stays while the user is being
   * asked, so that a reload asks again.
   */
  useEffect(() => {
    if (unknownBackend) {
      return;
    }
    const params = new URLSearchParams(globalThis.location.search);
    if (!params.has('backend')) {
      return;
    }
    params.delete('backend');
    const query = params.toString();
    globalThis.history.replaceState(
      null,
      '',
      globalThis.location.pathname + (query ? '?' + query : ''),
    );
  }, [unknownBackend]);

  /*
   * A stored token that has not expired is still not necessarily good: the
   * backend rotates its signing secret during setup, and a token signed with
   * the previous one looks valid here while the server rejects everything.
   * Asking outright avoids walking into a dashboard that cannot load.
   *
   * Only an answer from the backend signs anybody out - an unreachable server
   * is not a reason to discard a working session.
   */
  useEffect(() => {
    if (!token) {
      return;
    }
    let cancelled = false;
    verifyTicket()
      .then(valid => {
        if (valid || cancelled) {
          return;
        }
        setBackend(current => {
          const next = current ? { ...current, token: null } : null;
          configureApi(next?.url ?? '', null);
          if (next) {
            saveBackend(next);
          }
          return next;
        });
      })
      .catch(() => {
        // Offline or unreachable, which says nothing about the token.
      });
    return () => {
      cancelled = true;
    };
  }, [token]);

  // Refreshes the JWT token one minute before it expires.
  useEffect(() => {
    if (refreshTimer.current) {
      clearTimeout(refreshTimer.current);
      refreshTimer.current = null;
    }
    if (!backend?.token) {
      return;
    }
    const exp = tokenExpiration(backend.token);
    if (!exp) {
      return;
    }
    const refresh = async () => {
      try {
        const response = await refreshTicket();
        applyBackend({ ...backend, token: response.ticket });
      } catch {
        /*
         * Only an answer from the backend invalidates a session — a laptop
         * waking from sleep or a restarting server is a network hiccup, not
         * a verdict on the token. A definitive 401 already dropped the token
         * app-wide (the unauthorized handler above); anything else retries
         * while the token still works.
         */
        if (!tokenExpired(backend.token!)) {
          refreshTimer.current = globalThis.setTimeout(refresh, 10000);
        }
      }
    };
    const millisecondsUntilRefresh = Math.max(0, (exp - 60) * 1000 - Date.now());
    refreshTimer.current = globalThis.setTimeout(refresh, millisecondsUntilRefresh);
    return () => {
      if (refreshTimer.current) {
        clearTimeout(refreshTimer.current);
      }
    };
  }, [backend, applyBackend]);

  const login = useCallback(
    async (url: string, username: string, password: string) => {
      url = withoutTrailingSlashes(url);
      const response = await authenticate(url, username, password);
      applyBackend({ url, username, token: response.ticket });
    },
    [applyBackend],
  );

  const loginWithTicket = useCallback(
    (url: string, ticket: string) => {
      url = withoutTrailingSlashes(url);
      // Whoever the ticket belongs to — the caller has no better source.
      applyBackend({ url, username: tokenUsername(ticket), token: ticket });
    },
    [applyBackend],
  );

  const logout = useCallback(() => {
    if (backend) {
      applyBackend({ ...backend, token: null });
    }
  }, [backend, applyBackend]);

  const setupCompleted = useCallback(() => setSetupNeeded(false), []);

  const value = useMemo(
    () => ({
      backend,
      authenticated: !!backend?.token,
      isRoot,
      setupNeeded,
      setupCompleted,
      version,
      login,
      loginWithTicket,
      logout,
      backends,
      switchBackend,
      removeBackend,
      addBackend,
    }),
    [
      backend,
      isRoot,
      setupNeeded,
      setupCompleted,
      version,
      login,
      loginWithTicket,
      logout,
      backends,
      switchBackend,
      removeBackend,
      addBackend,
    ],
  );

  if (unknownBackend) {
    return (
      <ConfirmBackend
        url={unknownBackend}
        onConnect={() => {
          applyBackend({ url: unknownBackend, username: '', token: null });
          setUnknownBackend(null);
        }}
        // Drops the whole link, since a sign in link also carries a token meant for that backend.
        onCancel={() => globalThis.location.replace('/')}
      />
    );
  }

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
