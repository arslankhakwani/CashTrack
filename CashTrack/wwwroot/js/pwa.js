// CashTrack PWA: service worker registration, last-page tracking, and login returnUrl wiring
(function () {
    const LAST_PAGE_KEY = 'ct_last_page';

    function isExcludedPath(pathname) {
        const lower = (pathname || '').toLowerCase();
        if (!lower || lower === '/') {
            return true;
        }

        return (
            lower === '/identity' ||
            lower.startsWith('/identity/') ||
            lower.includes('logout') ||
            lower.includes('delete-account') ||
            lower.includes('deleteaccount') ||
            lower.includes('deletepersonaldata') ||
            lower.startsWith('/reports/export') ||
            lower.startsWith('/reports/download') ||
            lower.endsWith('.pdf') ||
            lower === '/offline.html' ||
            lower === '/home/error' ||
            lower.startsWith('/home/error/') ||
            lower === '/error' ||
            lower.startsWith('/error/')
        );
    }

    function getSafeRelativePath(candidate) {
        if (typeof candidate !== 'string') {
            return null;
        }

        const trimmed = candidate.trim();
        if (
            !trimmed.startsWith('/') ||
            trimmed.startsWith('//') ||
            trimmed.startsWith('/\\') ||
            trimmed.includes('\\') ||
            /[\r\n]/.test(trimmed)
        ) {
            return null;
        }

        try {
            const parsed = new URL(trimmed, window.location.origin);
            if (parsed.origin !== window.location.origin) {
                return null;
            }

            parsed.searchParams.delete('source');
            if (isExcludedPath(parsed.pathname)) {
                return null;
            }

            const query = parsed.searchParams.toString();
            return parsed.pathname + (query ? '?' + query : '');
        } catch (_) {
            return null;
        }
    }

    function stripPwaSourceFromCurrentUrl() {
        try {
            const url = new URL(window.location.href);
            if (url.searchParams.get('source') === 'pwa') {
                url.searchParams.delete('source');
                const query = url.searchParams.toString();
                const cleanUrl = url.pathname + (query ? '?' + query : '') + url.hash;
                window.history.replaceState(null, '', cleanUrl);
            }
        } catch (_) {}
    }

    function saveCurrentAuthenticatedPage() {
        const root = document.documentElement;
        const isAuthenticated = root.getAttribute('data-ct-auth') === 'true';
        const isErrorPage = root.getAttribute('data-ct-error') === 'true';

        if (!isAuthenticated || isErrorPage) {
            return;
        }

        // Remove source=pwa from the address bar if we stayed on this page after launch
        stripPwaSourceFromCurrentUrl();

        const currentPath = getSafeRelativePath(window.location.pathname + window.location.search);
        if (!currentPath) {
            return;
        }

        try {
            window.localStorage.setItem(LAST_PAGE_KEY, currentPath);
        } catch (_) {}
    }

    function attachSavedReturnUrlOnLogin() {
        const pathname = (window.location.pathname || '').toLowerCase();
        if (!pathname.startsWith('/identity/account/login')) {
            return;
        }

        const returnUrlInput = document.querySelector('input[data-ct-return-url]');
        if (!returnUrlInput) {
            return;
        }

        // Respect an explicit returnUrl (e.g. from [Authorize] redirect) when already provided
        const currentValue = (returnUrlInput.value || '').trim();
        if (currentValue && currentValue !== '/') {
            return;
        }

        try {
            const saved = getSafeRelativePath(window.localStorage.getItem(LAST_PAGE_KEY));
            if (saved) {
                returnUrlInput.value = saved;
            }
        } catch (_) {}
    }

    function registerServiceWorker() {
        if (!('serviceWorker' in navigator)) {
            return;
        }

        window.addEventListener('load', () => {
            navigator.serviceWorker.register('/service-worker.js', { scope: '/' }).catch(() => {
                // Keep app functional even if registration is blocked (e.g., private browsing or non-HTTPS).
            });
        });
    }

    function initPwa() {
        saveCurrentAuthenticatedPage();
        attachSavedReturnUrlOnLogin();
        registerServiceWorker();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initPwa);
    } else {
        initPwa();
    }
})();

