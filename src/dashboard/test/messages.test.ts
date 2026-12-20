import { describe, expect, test } from 'vitest';
import {
  istUngelesen,
  normalizeMessage,
  normalizeMessageStats,
  normalizeMessages,
} from '../src/utils/messages';

describe('normalizeMessage', () => {
  test('reads the camelCase answer of /api/messages', () => {
    const message = normalizeMessage({
      id: '10',
      name: 'Anna Muster',
      email: 'anna@example.at',
      phone: '+43 664 0000000',
      message: 'Guten Tag',
      timestamp: '2026-10-01T10:00:00Z',
      isSpam: true,
      isRead: true,
    });

    expect(message).toEqual({
      id: '10',
      name: 'Anna Muster',
      email: 'anna@example.at',
      phone: '+43 664 0000000',
      message: 'Guten Tag',
      timestamp: '2026-10-01T10:00:00Z',
      isSpam: true,
      isRead: true,
    });
  });

  test('defaults the fields of a truncated payload', () => {
    const message = normalizeMessage({ id: '11', name: 'Berta', isSpam: false });

    expect(message).toEqual({
      id: '11',
      name: 'Berta',
      email: '',
      phone: '',
      message: '',
      timestamp: '',
      isSpam: false,
      isRead: false,
    });
  });

  test('normalizeMessages skips anything that is not an array', () => {
    expect(normalizeMessages(null)).toEqual([]);
    expect(normalizeMessages([])).toEqual([]);
    expect(normalizeMessages({ id: '1' })).toEqual([]);
  });
});

describe('istUngelesen', () => {
  const nachricht = { ...normalizeMessage({ id: '1' }) };

  test('zählt eine neue Nachricht als ungelesen', () => {
    expect(istUngelesen(nachricht)).toBe(true);
  });

  test('zählt weder gelesene Nachrichten noch Spam', () => {
    expect(istUngelesen({ ...nachricht, isRead: true })).toBe(false);
    expect(istUngelesen({ ...nachricht, isSpam: true })).toBe(false);
  });
});

describe('normalizeMessageStats', () => {
  test('reads the answer incl. the series buckets', () => {
    const stats = normalizeMessageStats({
      total: 12,
      spam: 2,
      legit: 10,
      oldCount: 1,
      series: [
        { period: '2026-W40', spam: 1, legit: 4 },
        { period: '2026-W41', spam: 1, legit: 6 },
      ],
    });

    expect(stats).toEqual({
      total: 12,
      spam: 2,
      legit: 10,
      oldCount: 1,
      series: [
        { period: '2026-W40', spam: 1, legit: 4 },
        { period: '2026-W41', spam: 1, legit: 6 },
      ],
    });
  });

  test('defaults a truncated payload', () => {
    expect(normalizeMessageStats(null)).toEqual({
      total: 0,
      spam: 0,
      legit: 0,
      oldCount: 0,
      series: [],
    });
    expect(normalizeMessageStats({ total: 5, series: 'keine liste' })).toEqual({
      total: 5,
      spam: 0,
      legit: 0,
      oldCount: 0,
      series: [],
    });
  });
});
