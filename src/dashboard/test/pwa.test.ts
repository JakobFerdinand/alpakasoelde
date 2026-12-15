import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { beiRueckkehr } from '../src/utils/pwa';

const MINUTE = 60_000;

const stubBrowser = (online = true) => {
  const listeners = new Set<() => void>();
  const document = {
    hidden: false,
    addEventListener: (_: string, listener: () => void) => listeners.add(listener),
    removeEventListener: (_: string, listener: () => void) => listeners.delete(listener),
  };
  vi.stubGlobal('document', document);
  vi.stubGlobal('navigator', { onLine: online });
  const wechseln = (hidden: boolean) => {
    document.hidden = hidden;
    listeners.forEach((listener) => listener());
  };
  return { wechseln, listeners };
};

beforeEach(() => {
  vi.useFakeTimers();
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe('beiRueckkehr', () => {
  test('ruft nach längerer Pause im Hintergrund auf', () => {
    const { wechseln } = stubBrowser();
    const callback = vi.fn();
    beiRueckkehr(callback);

    wechseln(true);
    vi.advanceTimersByTime(6 * MINUTE);
    wechseln(false);

    expect(callback).toHaveBeenCalledTimes(1);
  });

  test('ignoriert kurze Pausen', () => {
    const { wechseln } = stubBrowser();
    const callback = vi.fn();
    beiRueckkehr(callback);

    wechseln(true);
    vi.advanceTimersByTime(MINUTE);
    wechseln(false);

    expect(callback).not.toHaveBeenCalled();
  });

  test('lädt nicht ohne Netz, damit geladene Daten bleiben', () => {
    const { wechseln } = stubBrowser(false);
    const callback = vi.fn();
    beiRueckkehr(callback);

    wechseln(true);
    vi.advanceTimersByTime(10 * MINUTE);
    wechseln(false);

    expect(callback).not.toHaveBeenCalled();
  });

  test('meldet sich wieder ab', () => {
    const { wechseln, listeners } = stubBrowser();
    const callback = vi.fn();
    const abmelden = beiRueckkehr(callback);

    abmelden();
    wechseln(true);
    vi.advanceTimersByTime(10 * MINUTE);
    wechseln(false);

    expect(listeners.size).toBe(0);
    expect(callback).not.toHaveBeenCalled();
  });
});
