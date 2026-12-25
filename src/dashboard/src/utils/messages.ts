/**
 * Readers for the messages API. The answers arrive in camelCase; these
 * readers only fill gaps of truncated payloads with safe defaults.
 */

type MessageRaw = {
  id?: string;
  name?: string;
  email?: string;
  phone?: string;
  message?: string;
  timestamp?: string;
  isSpam?: boolean;
  isRead?: boolean;
  spamUnsicher?: boolean;
  anliegen?: string | null;
  dringend?: boolean;
};

export type Message = {
  id: string;
  name: string;
  email: string;
  phone: string;
  message: string;
  timestamp: string;
  isSpam: boolean;
  isRead: boolean;
  spamUnsicher: boolean;
  anliegen: string;
  dringend: boolean;
};

export type MessagePeriodBucket = { period: string; spam: number; legit: number };

export type MessageStats = {
  total: number;
  spam: number;
  legit: number;
  oldCount: number;
  series: MessagePeriodBucket[];
};

const asString = (raw: unknown): string => (typeof raw === 'string' ? raw : '');

const asCount = (raw: unknown): number => (typeof raw === 'number' ? raw : 0);

export const normalizeMessage = (raw: MessageRaw | null | undefined): Message => ({
  id: asString(raw?.id),
  name: asString(raw?.name),
  email: asString(raw?.email),
  phone: asString(raw?.phone),
  message: asString(raw?.message),
  timestamp: asString(raw?.timestamp),
  isSpam: raw?.isSpam === true,
  isRead: raw?.isRead === true,
  spamUnsicher: raw?.spamUnsicher === true,
  anliegen: asString(raw?.anliegen),
  dringend: raw?.dringend === true,
});

/** Ungelesen ist, was echt ist und noch nicht abgehakt wurde: Spam zählt nie. */
export const istUngelesen = (message: Message): boolean => !message.isSpam && !message.isRead;

export const anliegenOptionen = [
  { wert: 'gutschein', label: 'Gutschein' },
  { wert: 'besuch', label: 'Hofbesuch' },
  { wert: 'veranstaltung', label: 'Veranstaltung' },
  { wert: 'sonstiges', label: 'Sonstiges' },
] as const;

/** Anzeigetext eines Anliegens, leer bei fehlendem oder unbekanntem Wert. */
export const anliegenLabel = (anliegen: string): string =>
  anliegenOptionen.find((option) => option.wert === anliegen)?.label ?? '';

/** Filter nach Anliegen; ohne Auswahl passt jede Nachricht. */
export const hatAnliegen = (message: Message, auswahl: string): boolean =>
  auswahl === '' || message.anliegen === auswahl;

export const normalizeMessages = (raw: unknown): Message[] =>
  Array.isArray(raw) ? raw.map(normalizeMessage) : [];

const normalizeBucket = (bucket: unknown): MessagePeriodBucket => {
  const entry = bucket as MessagePeriodBucket | null;
  return {
    period: asString(entry?.period),
    spam: asCount(entry?.spam),
    legit: asCount(entry?.legit),
  };
};

export const normalizeMessageStats = (raw: unknown): MessageStats => {
  const payload = raw as MessageStats | null;
  return {
    total: asCount(payload?.total),
    spam: asCount(payload?.spam),
    legit: asCount(payload?.legit),
    oldCount: asCount(payload?.oldCount),
    series: Array.isArray(payload?.series) ? payload.series.map(normalizeBucket) : [],
  };
};

/** mailto:-Link für eine Absenderadresse, leer wenn sie nicht nutzbar aussieht. */
export const mailHref = (email: string): string => {
  const value = email.trim();
  return /^[^\s@]+@[^\s@]+$/.test(value) ? `mailto:${value}` : '';
};

/** tel:-Link für eine Telefonnummer, leer wenn keine Ziffern enthalten sind. */
export const telHref = (phone: string): string => {
  const value = phone.trim();
  const digits = value.replace(/\D/g, '');
  if (digits.length < 3) return '';
  return `tel:${value.startsWith('+') ? '+' : ''}${digits}`;
};

/** Absendername für Karten: leer wird zu einem Platzhalter, Whitespace wird verdichtet. */
export const anzeigeName = (name: string): string =>
  name.replace(/\s+/g, ' ').trim() || 'Unbekannt';
