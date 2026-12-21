/**
 * Push-Mitteilungen der installierten App. Ein Gerät meldet sich mit seinem
 * Push-Abo beim Server an (`/api/push/...`); der Service Worker (`public/sw.js`)
 * zeigt die Mitteilungen. Auf iOS gibt es Push nur in der Homescreen-App
 * (iOS 16.4 oder neuer), und jede Push-Nachricht muss eine sichtbare
 * Mitteilung zeigen.
 */
import { apiRequest } from './api';
import { istInstalliert } from './pwa';

export type PushStatus =
  'nur-homescreen' | 'nicht-unterstuetzt' | 'nicht-eingerichtet' | 'blockiert' | 'aus' | 'an';

export type PushErgebnis = { ok: true } | { ok: false; message: string };

/** Der öffentliche VAPID-Schlüssel kommt als base64url und muss als Bytes an `subscribe`. */
export const base64UrlZuBytes = (wert: string): Uint8Array<ArrayBuffer> => {
  const auffuellung = '='.repeat((4 - (wert.length % 4)) % 4);
  const roh = atob((wert + auffuellung).replace(/-/g, '+').replace(/_/g, '/'));
  const bytes = new Uint8Array(roh.length);
  for (let i = 0; i < roh.length; i++) bytes[i] = roh.charCodeAt(i);
  return bytes;
};

const unterstuetzt = (): boolean =>
  typeof window !== 'undefined' &&
  'serviceWorker' in navigator &&
  'PushManager' in window &&
  'Notification' in window;

const aktuellesAbo = async (): Promise<PushSubscription | null> => {
  const registrierung = await navigator.serviceWorker.ready;
  return registrierung.pushManager.getSubscription();
};

const leseSchluessel = async (): Promise<string | null> => {
  const outcome = await apiRequest<{ publicKey?: string | null }>('/api/push/config');
  return outcome.ok && outcome.data?.publicKey ? outcome.data.publicKey : null;
};

export const ladePushStatus = async (): Promise<PushStatus> => {
  if (!unterstuetzt()) return istInstalliert ? 'nicht-unterstuetzt' : 'nur-homescreen';
  if (!(await leseSchluessel())) return 'nicht-eingerichtet';
  if (Notification.permission === 'denied') return 'blockiert';
  return (await aktuellesAbo()) ? 'an' : 'aus';
};

const fehler = (message: string): PushErgebnis => ({ ok: false, message });

/** Muss direkt aus einem Klick aufgerufen werden: iOS fragt die Erlaubnis nur dann. */
export const schaltePushEin = async (): Promise<PushErgebnis> => {
  const schluessel = await leseSchluessel();
  if (!schluessel) return fehler('Mitteilungen sind noch nicht eingerichtet.');

  if ((await Notification.requestPermission()) !== 'granted') {
    return fehler(
      'Mitteilungen sind nicht erlaubt. Das lässt sich in den iOS-Einstellungen ändern.',
    );
  }

  const registrierung = await navigator.serviceWorker.ready;
  let abo: PushSubscription;
  try {
    abo =
      (await registrierung.pushManager.getSubscription()) ??
      (await registrierung.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: base64UrlZuBytes(schluessel),
      }));
  } catch {
    return fehler('Das Gerät konnte nicht für Mitteilungen angemeldet werden.');
  }

  const json = abo.toJSON();
  const outcome = await apiRequest('/api/push/subscription', {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      endpoint: json.endpoint,
      p256dh: json.keys?.p256dh,
      auth: json.keys?.auth,
    }),
    fallback: 'Die Anmeldung konnte nicht gespeichert werden.',
  });
  if (!outcome.ok) {
    await abo.unsubscribe().catch(() => false);
    return fehler('message' in outcome ? outcome.message : 'Die Anmeldung wurde abgebrochen.');
  }
  return { ok: true };
};

export const schaltePushAus = async (): Promise<PushErgebnis> => {
  const abo = await aktuellesAbo();
  if (!abo) return { ok: true };

  const outcome = await apiRequest('/api/push/unsubscribe', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ endpoint: abo.endpoint }),
    fallback: 'Die Abmeldung konnte nicht gespeichert werden.',
  });
  if (!outcome.ok) return fehler('message' in outcome ? outcome.message : 'Abgebrochen.');
  await abo.unsubscribe().catch(() => false);
  return { ok: true };
};

export const sendeTestmitteilung = async (): Promise<PushErgebnis> => {
  const abo = await aktuellesAbo();
  if (!abo) return fehler('Dieses Gerät ist nicht für Mitteilungen angemeldet.');

  const outcome = await apiRequest('/api/push/test', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ endpoint: abo.endpoint }),
    fallback: 'Die Testmitteilung konnte nicht gesendet werden.',
  });
  return outcome.ok
    ? { ok: true }
    : fehler('message' in outcome ? outcome.message : 'Abgebrochen.');
};
