import { expect, test } from 'vitest';
import { EVENT_TYPE_ICON_KEYS, type Ereignis } from '../src/utils/ereignisse';

test('ein Ereignis trägt die Felder des Alpaka-Detail-Endpunkts', () => {
  const ereignis: Ereignis = {
    id: 'e1',
    eventType: 'Entwurmen',
    eventDate: '2025-04-01',
    comment: 'Frühjahrskur',
    cost: 42,
  };

  expect(ereignis.eventType).toBe('Entwurmen');
  expect(ereignis.cost).toBe(42);
});

test('jeder Icon-Schlüssel mapped einen kleingeschriebenen Ereignistyp', () => {
  // Lookups happen on lowercased event types, so an uppercase key would never hit.
  for (const eventType of Object.keys(EVENT_TYPE_ICON_KEYS)) {
    expect(eventType).toBe(eventType.toLowerCase());
  }
});
