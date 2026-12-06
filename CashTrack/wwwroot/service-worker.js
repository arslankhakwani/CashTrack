const CACHE_VERSION = 'v5';
const CACHE_NAME = `cashtrack-static-${CACHE_VERSION}`;

const REQUIRED_PRECACHE_URLS = [
  '/offline.html',
  '/css/site.css'
];

const OPTIONAL_PRECACHE_URLS = [
  '/icons/icon-192.png',
  '/icons/icon-512.png',
  '/icons/apple-touch-icon.png',
  '/lib/bootstrap-icons/bootstrap-icons.min.css',
  '/lib/bootstrap-icons/fonts/bootstrap-icons.woff2',
  '/lib/bootstrap-icons/fonts/bootstrap-icons.woff',
  '/lib/chartjs/chart.umd.min.js'
];

const STATIC_PREFIXES = [
  '/css/',
  '/js/',
  '/lib/',
  '/icons/',
  '/images/'
];

const STATIC_EXACT_PATHS = new Set([
  '/favicon.ico',
  '/manifest.webmanifest',
  '/offline.html'
]);

function isNeverCachedPath(pathname) {
  const lower = pathname.toLowerCase();
  return (
    lower === '/service-worker.js' ||
    lower === '/identity' ||
    lower.startsWith('/identity/') ||
    lower.startsWith('/reports/export') ||
    lower.startsWith('/reports/download') ||
    lower.endsWith('.pdf') ||
    lower.endsWith('.json')
  );
}

function isStaticAssetRequest(request, url) {
  const pathname = url.pathname;
  if (isNeverCachedPath(pathname)) {
    return false;
  }

  const accept = (request.headers.get('accept') || '').toLowerCase();
  if (accept.includes('application/json') || accept.includes('application/pdf')) {
    return false;
  }

  const lower = pathname.toLowerCase();
  if (STATIC_EXACT_PATHS.has(lower)) {
    return true;
  }

  return STATIC_PREFIXES.some((prefix) => lower.startsWith(prefix));
}

function isCacheableStaticResponse(response, pathname) {
  if (!response || !response.ok || response.type !== 'basic') {
    return false;
  }

  const contentType = (response.headers.get('content-type') || '').toLowerCase();
  const contentDisposition = (response.headers.get('content-disposition') || '').toLowerCase();

  if (
    contentType.includes('application/json') ||
    contentType.includes('application/pdf') ||
    contentDisposition.includes('attachment')
  ) {
    return false;
  }

  if (contentType.includes('text/html') && pathname.toLowerCase() !== '/offline.html') {
    return false;
  }

  return true;
}

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE_NAME).then(async (cache) => {
      await cache.addAll(REQUIRED_PRECACHE_URLS);

      await Promise.allSettled(
        OPTIONAL_PRECACHE_URLS.map(async (url) => {
          const response = await fetch(url, { cache: 'no-cache' });
          if (response.ok) {
            await cache.put(url, response);
          }
        })
      );
    }).then(() => self.skipWaiting())
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(
        keys
          .filter((key) => key.startsWith('cashtrack-') && key !== CACHE_NAME)
          .map((key) => caches.delete(key))
      )
    ).then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (event) => {
  const { request } = event;

  // Never intercept or cache non-GET requests.
  if (request.method !== 'GET') {
    return;
  }

  const url = new URL(request.url);

  // Only handle same-origin requests.
  if (url.origin !== self.location.origin) {
    return;
  }

  // Page navigations: network-first, NEVER cached, fallback to /offline.html when offline.
  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request).catch(async () => {
        const fallback = await caches.match('/offline.html');
        return fallback || new Response("You're offline.", {
          status: 503,
          headers: { 'Content-Type': 'text/plain; charset=utf-8' }
        });
      })
    );
    return;
  }

  // Static files only: cache-first, with pathname fallback offline for versioned query URLs (?v=..., ?hash).
  if (isStaticAssetRequest(request, url)) {
    event.respondWith(
      caches.match(request).then(async (cached) => {
        if (cached) {
          return cached;
        }

        try {
          const networkResponse = await fetch(request);
          if (isCacheableStaticResponse(networkResponse, url.pathname)) {
            const cache = await caches.open(CACHE_NAME);
            await cache.put(request, networkResponse.clone());
          }
          return networkResponse;
        } catch (err) {
          const fallback = await caches.match(url.pathname);
          if (fallback) {
            return fallback;
          }
          throw err;
        }
      })
    );
  }
});

