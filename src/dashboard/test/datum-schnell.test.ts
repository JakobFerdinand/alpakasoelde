import { describe, expect, test } from 'vitest';
import { parseGermanDate } from '../src/utils/formatters';

describe('parseGermanDate', () => {
  test('drei Ziffern = Tag + Monat des Jahres', () => {
    expect(parseGermanDate('412', 2026)).toBe('2026-12-04');
    expect(parseGermanDate('101', 2026)).toBe('2026-01-01');
  });

  test('vier Ziffern = TTMM', () => {
    expect(parseGermanDate('1511', 2026)).toBe('2026-11-15');
    expect(parseGermanDate('3112', 2025)).toBe('2025-12-31');
  });

  test('sechs Ziffern = TTMMJJ', () => {
    expect(parseGermanDate('151125', 2026)).toBe('2025-11-15');
  });

  test('deutsches Datum mit Punkten', () => {
    expect(parseGermanDate('04.12.', 2026)).toBe('2026-12-04');
    expect(parseGermanDate('4.1.25', 2026)).toBe('2025-01-04');
  });

  test('ISO bleibt ISO', () => {
    expect(parseGermanDate('2026-12-04', 2026)).toBe('2026-12-04');
  });

  test('unmögliche Eingaben bleiben unparst', () => {
    expect(parseGermanDate('413', 2026)).toBeNull();
    expect(parseGermanDate('2902', 2026)).toBeNull();
    expect(parseGermanDate('4', 2026)).toBeNull();
    expect(parseGermanDate('abc', 2026)).toBeNull();
    expect(parseGermanDate('', 2026)).toBeNull();
  });
});
