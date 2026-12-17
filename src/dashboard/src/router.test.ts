import { describe, expect, it } from 'vitest';
import { sollSpaNavigationÜbernehmen, titelFürPfad } from './router';

const current = new URL('https://dashboard.example/alpakas');

describe('sollSpaNavigationÜbernehmen', () => {
  it('übernimmt interne Seitenwechsel', () => {
    expect(
      sollSpaNavigationÜbernehmen(current, new URL('https://dashboard.example/gutscheine')),
    ).toBe(true);
  });

  it('übernimmt Query-Änderungen auf derselben Route', () => {
    expect(
      sollSpaNavigationÜbernehmen(
        new URL('https://dashboard.example/alpakas/detail?id=1'),
        new URL('https://dashboard.example/alpakas/detail?id=2'),
      ),
    ).toBe(true);
  });

  it('lässt reine Hash-Sprünge dem Browser', () => {
    expect(
      sollSpaNavigationÜbernehmen(current, new URL('https://dashboard.example/alpakas#main-content')),
    ).toBe(false);
  });

  it('lässt API-, Auth- und externe Links unverändert', () => {
    expect(sollSpaNavigationÜbernehmen(current, new URL('https://dashboard.example/api/alpakas'))).toBe(false);
    expect(sollSpaNavigationÜbernehmen(current, new URL('https://dashboard.example/.auth/me'))).toBe(false);
    expect(sollSpaNavigationÜbernehmen(current, new URL('https://other.example/alpakas'))).toBe(false);
  });

  it('lässt statische Dateien unverändert', () => {
    expect(sollSpaNavigationÜbernehmen(current, new URL('https://dashboard.example/docs/handbuch.pdf'))).toBe(false);
  });
});

describe('titelFürPfad', () => {
  it('liefert bekannte Seitentitel und einen Fallback', () => {
    expect(titelFürPfad('/website/messages')).toBe('Nachrichten');
    expect(titelFürPfad('/nicht-vorhanden')).toBe('Alpakasölde Dashboard');
  });
});
