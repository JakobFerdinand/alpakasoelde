/**
 * Zähler der ungelesenen Nachrichten: zeigt ihn in der Navigation und als
 * Badge am Homescreen-Icon (iOS 16.4+, Badging API). Der Server liefert die
 * Zahl auch in jeder Push-Mitteilung mit, damit das Badge stimmt, ohne dass die
 * App geöffnet wird.
 */
import { writable } from 'svelte/store';
import { apiRequest } from './api';

export const ungelesen = writable(0);

type BadgeNavigator = Navigator & {
  setAppBadge?: (anzahl: number) => Promise<void>;
  clearAppBadge?: () => Promise<void>;
};

export const setzeBadge = (anzahl: number): void => {
  const navigation = navigator as BadgeNavigator;
  try {
    const aufruf = anzahl > 0 ? navigation.setAppBadge?.(anzahl) : navigation.clearAppBadge?.();
    void Promise.resolve(aufruf).catch(() => {});
  } catch {
    // Ohne Badging API bleibt nur der Zähler in der App.
  }
};

/** Übernimmt einen bekannten Stand in Zähler und Badge. */
export const uebernimmUngelesen = (anzahl: number): void => {
  ungelesen.set(anzahl);
  setzeBadge(anzahl);
};

/** Fragt den Stand beim Server ab; ein Fehler lässt den letzten Stand stehen. */
export const ladeUngelesen = async (): Promise<void> => {
  const outcome = await apiRequest<{ count?: number }>('/api/messages/unread-count');
  if (outcome.ok && typeof outcome.data?.count === 'number') uebernimmUngelesen(outcome.data.count);
};
