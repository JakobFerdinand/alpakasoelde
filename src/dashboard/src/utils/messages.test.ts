import { describe, expect, it } from 'vitest';
import { anzeigeName, mailHref, telHref } from './messages';

describe('mailHref', () => {
  it('builds mailto links for plausible addresses', () => {
    expect(mailHref(' a@b.at ')).toBe('mailto:a@b.at');
  });
  it('returns empty for unusable values', () => {
    expect(mailHref('')).toBe('');
    expect(mailHref('keine adresse')).toBe('');
  });
});

describe('telHref', () => {
  it('strips formatting and keeps a leading plus', () => {
    expect(telHref('+43 (660) 123 45-67')).toBe('tel:+436601234567');
    expect(telHref('0660 1234567')).toBe('tel:06601234567');
  });
  it('returns empty without digits', () => {
    expect(telHref('')).toBe('');
    expect(telHref('–')).toBe('');
  });
});

describe('anzeigeName', () => {
  it('collapses whitespace and falls back', () => {
    expect(anzeigeName('  Max \n  Muster ')).toBe('Max Muster');
    expect(anzeigeName('   ')).toBe('Unbekannt');
  });
});
