/**
 * Sends the user through the login again once the Static Web Apps session has
 * expired, so a page does not stay stuck on a load error.
 */

const STORAGE_KEY = 'login-erneuert';
const RETRY_PAUSE_MS = 60_000;

/** True only if `/.auth/me` answers and reports nobody signed in. */
const sessionExpired = async (): Promise<boolean> => {
  try {
    const response = await fetch('/.auth/me', { cache: 'no-store' });
    if (!response.ok) return false;
    const data = await response.json();
    return data?.clientPrincipal === null;
  } catch {
    return false;
  }
};

/** At most one attempt per pause, so a failing login cannot loop. */
const claimAttempt = (): boolean => {
  try {
    const last = Number(sessionStorage.getItem(STORAGE_KEY));
    if (Date.now() - last < RETRY_PAUSE_MS) return false;
    sessionStorage.setItem(STORAGE_KEY, String(Date.now()));
    return true;
  } catch {
    return false;
  }
};

/**
 * Navigates to the login, returning to the current page afterwards. A plain
 * reload would not keep the page: `staticwebapp.config.json` redirects a 401 to
 * the referrer, not to the reloaded address.
 */
export const renewExpiredSession = async (): Promise<void> => {
  if (typeof window === 'undefined') return;
  if (!(await sessionExpired()) || !claimAttempt()) return;
  const { pathname, search } = window.location;
  window.location.assign(
    `/.auth/login/github?post_login_redirect_uri=${encodeURIComponent(pathname + search)}`,
  );
};
