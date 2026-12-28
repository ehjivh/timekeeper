/*
 * Time Keeper PWA service worker.
 * Caches the whole app (pages, scripts, styles, themes, font, icons, chimes)
 * so it can start and run offline after the first online visit.
 * Bump CACHE_VERSION whenever cached files change.
 */
'use strict';

var CACHE_VERSION = 'timekeeper-v1';

var APP_SHELL = [
    './',
    './index.html',
    './display.html',
    './manifest.webmanifest',
    './favicon.svg',
    './icon/favicon-180.png',
    './icon/favicon-192.png',
    './icon/favicon-512.png',
    './bootstrap/css/bootstrap.min.css',
    './bootstrap/js/bootstrap.min.js',
    './bootstrap/fonts/glyphicons-halflings-regular.woff2',
    './bootstrap/fonts/glyphicons-halflings-regular.woff',
    './bootstrap/fonts/glyphicons-halflings-regular.ttf',
    './css/timekeeper.css',
    './theme/default.css',
    './theme/example.css',
    './theme/traffic.css',
    './font/Roboto-fancyColon-Medium.woff',
    './js/jquery-1.11.3.min.js',
    './js/jquery.timer.js',
    './js/purify.min.js',
    './js/timekeeper-core.js',
    './js/timekeeper.js',
    './js/display.js',
    './wav/chime1.mp3',
    './wav/chime2.mp3',
    './wav/chime3.mp3'
];

self.addEventListener('install', function (event) {
    event.waitUntil(
        caches.open(CACHE_VERSION)
            .then(function (cache) { return cache.addAll(APP_SHELL); })
            .then(function () { return self.skipWaiting(); })
    );
});

self.addEventListener('activate', function (event) {
    event.waitUntil(
        caches.keys()
            .then(function (keys) {
                return Promise.all(keys.map(function (key) {
                    return key === CACHE_VERSION ? null : caches.delete(key);
                }));
            })
            .then(function () { return self.clients.claim(); })
    );
});

self.addEventListener('fetch', function (event) {
    var request = event.request;
    if (request.method !== 'GET') {
        return;
    }
    var url = new URL(request.url);
    if (url.origin !== self.location.origin) {
        return;
    }

    if (request.mode === 'navigate') {
        // Pages: network first so updates apply, cache fallback when offline.
        event.respondWith(
            fetch(request)
                .then(function (response) {
                    var copy = response.clone();
                    caches.open(CACHE_VERSION).then(function (cache) {
                        cache.put(request, copy);
                    });
                    return response;
                })
                .catch(function () {
                    return caches.match(request, { ignoreSearch: true })
                        .then(function (cached) {
                            return cached || caches.match('./index.html');
                        });
                })
        );
        return;
    }

    // Static assets: cache first, refresh in the background.
    event.respondWith(
        caches.match(request, { ignoreSearch: true }).then(function (cached) {
            var network = fetch(request).then(function (response) {
                if (response && response.ok) {
                    var copy = response.clone();
                    caches.open(CACHE_VERSION).then(function (cache) {
                        cache.put(request, copy);
                    });
                }
                return response;
            }).catch(function () { return cached; });
            return cached || network;
        })
    );
});
