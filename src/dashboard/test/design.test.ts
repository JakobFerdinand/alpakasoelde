import { describe, expect, test } from 'vitest';
import { naechstesDesign } from '../src/utils/design';

describe('naechstesDesign', () => {
  test('wechselt automatisch, hell, dunkel und wieder zu automatisch', () => {
    expect(naechstesDesign('automatisch')).toBe('hell');
    expect(naechstesDesign('hell')).toBe('dunkel');
    expect(naechstesDesign('dunkel')).toBe('automatisch');
  });
});
