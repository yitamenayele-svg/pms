/* EPMS BSC service worker — app-shell caching + offline actuals queue sync.
   Static assets cached; API reads fall back to cache; POST /api/v1/actuals while offline
   is queued by site.js (IndexedDB/localStorage epmsOfflineQueue) and replayed on 'online'. */
const CACHE = 'epms-bsc-v1';
const SHELL = ['/', '/css/site.css', '/js/site.js', '/lib/devextreme/css/dx.common.css', '/lib/devextreme/css/dx.light.css'];

self.addEventListener('install', (e) => {
    e.waitUntil(caches.open(CACHE).then((c) => c.addAll(SHELL)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (e) => {
    e.waitUntil(caches.keys().then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k)))).then(() => self.clients.claim()));
});

self.addEventListener('fetch', (e) => {
    const url = new URL(e.request.url);
    if (e.request.method !== 'GET') return; // writes handled by offline queue, not SW interception
    e.respondWith(
        fetch(e.request).then((resp) => {
            const copy = resp.clone();
            caches.open(CACHE).then((c) => c.put(e.request, copy));
            return resp;
        }).catch(() => caches.match(e.request).then((m) => m || caches.match('/')))
    );
});
