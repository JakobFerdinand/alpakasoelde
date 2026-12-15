/**
 * Offline-Shell für die installierte App (Homescreen): Die App öffnet immer,
 * auch ohne Netz — Navigationen laufen Netz-zuerst, statische Dateien
 * Cache-zuerst. API und Auth bleiben bewusst unangetastet, frische Daten und
 * die Session-Logik (src/utils/session.ts) übernehmen sie selbst.
 * Bei neuen Assets oder Shell-Änderungen die VERSION erhöhen.
 */

const VERSION = 'alpakasoelde-dashboard-v3';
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
