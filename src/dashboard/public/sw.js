/**
 * Offline-Shell für die installierte App (Homescreen): Die App öffnet immer,
 * auch ohne Netz — Navigationen laufen Netz-zuerst, statische Dateien
 * Cache-zuerst. API und Auth bleiben bewusst unangetastet, frische Daten und
 * die Session-Logik (src/utils/session.ts) übernehmen sie selbst.
 * Bei neuen Assets oder Shell-Änderungen die VERSION erhöhen.
 *
 * Zusätzlich zeigt er Push-Mitteilungen (neue Nachrichten über das Kontaktformular).
 * iOS verlangt, dass jede Push-Nachricht eine sichtbare Mitteilung zeigt.
 */

const VERSION = 'alpakasoelde-dashboard-v17';
const SEITEN = `${VERSION}-seiten`;
const ASSETS = `${VERSION}-assets`;

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches
      .open(SEITEN)
      .then((cache) => cache.addAll(['/']))
      .then(() => self.skipWaiting()),
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((keys) =>
        Promise.all(
          keys.filter((key) => !key.startsWith(VERSION)).map((key) => caches.delete(key)),
        ),
      )
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (event) => {
  const request = event.request;
  if (request.method !== 'GET') return;

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  if (url.pathname.startsWith('/api/') || url.pathname.startsWith('/.auth/')) {
    return;
  }

  // HTML: Netz zuerst, damit Updates immer durchkommen; Cache als Offline-Fall.
  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request)
        .then((response) => {
          const kopie = response.clone();
          caches.open(SEITEN).then((cache) => cache.put(request, kopie));
          return response;
        })
        .catch(() => caches.match(request).then((treffer) => treffer || caches.match('/'))),
    );
    return;
  }

  // Statische Dateien (CSS, JS, Fonts, Bilder): Cache zuerst.
  event.respondWith(
    caches.match(request).then(
      (treffer) =>
        treffer ||
        fetch(request).then((response) => {
          if (response.ok && response.type === 'basic') {
            const kopie = response.clone();
            caches.open(ASSETS).then((cache) => cache.put(request, kopie));
          }
          return response;
        }),
    ),
  );
});

// Push: Mitteilung zeigen, Badge am Homescreen-Icon setzen und offenen Fenstern den Zähler melden.
self.addEventListener('push', (event) => {
  let daten = {};
  try {
    daten = event.data ? event.data.json() : {};
  } catch {
    daten = { body: event.data ? event.data.text() : '' };
  }

  const zeigen = self.registration.showNotification(daten.title || 'Alpakasölde', {
    body: daten.body || '',
    icon: '/apple-touch-icon.png',
    data: { url: typeof daten.url === 'string' ? daten.url : '/' },
  });

  const aktualisieren = (async () => {
    if (typeof daten.unread !== 'number') return;
    try {
      if (daten.unread > 0) await self.navigator.setAppBadge?.(daten.unread);
      else await self.navigator.clearAppBadge?.();
    } catch {
      // Ohne Badging API bleibt es bei der Mitteilung.
    }
    const fenster = await self.clients.matchAll({ type: 'window' });
    fenster.forEach((client) => client.postMessage({ type: 'ungelesen', anzahl: daten.unread }));
  })();

  event.waitUntil(Promise.all([zeigen, aktualisieren]));
});

// Antippen: ein offenes Fenster nach vorn holen und zur Seite schicken, sonst die App öffnen.
self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const ziel = new URL(event.notification.data?.url || '/', self.location.origin).href;

  event.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then(async (fenster) => {
      const offen = fenster.find((client) => new URL(client.url).origin === self.location.origin);
      if (!offen) return self.clients.openWindow(ziel);
      await offen.focus();
      if (offen.url !== ziel && 'navigate' in offen) await offen.navigate(ziel).catch(() => null);
    }),
  );
});
