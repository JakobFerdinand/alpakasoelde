import { afterEach, describe, expect, test, vi } from 'vitest';
import { apiRequest } from '../src/utils/api';

const stubBrowser = (principal: unknown) => {
  const assign = vi.fn();
  const store = new Map<string, string>();
  vi.stubGlobal('window', {
    location: { pathname: '/abrechnung', search: '?tab=kassenbuch', assign },
  });
  vi.stubGlobal('sessionStorage', {
    getItem: (key: string) => store.get(key) ?? null,
    setItem: (key: string, value: string) => store.set(key, value),
  });
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      if (url === '/.auth/me') return new Response(JSON.stringify({ clientPrincipal: principal }));
      // An expired session redirects to GitHub, which fetch rejects (CORS).
      throw new TypeError('Failed to fetch');
    }),
  );
  return assign;
};

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('expired session', () => {
  test('sends a failed load to the login once and returns to the same page', async () => {
    const assign = stubBrowser(null);

    await apiRequest('/api/abrechnung?jahr=alle');
    await apiRequest('/api/abrechnung?jahr=alle');

    expect(assign).toHaveBeenCalledTimes(1);
    expect(assign).toHaveBeenCalledWith(
      '/.auth/login/github?post_login_redirect_uri=%2Fabrechnung%3Ftab%3Dkassenbuch',
    );
  });

  test('stays on the page while the user is still signed in', async () => {
    const assign = stubBrowser({ userDetails: 'alpaka' });

    await apiRequest('/api/abrechnung?jahr=alle');

    expect(assign).not.toHaveBeenCalled();
  });

  test('stays on the page when saving fails, so the input is kept', async () => {
    const assign = stubBrowser(null);

    await apiRequest('/api/abrechnung', { method: 'POST' });

    expect(assign).not.toHaveBeenCalled();
  });
});
