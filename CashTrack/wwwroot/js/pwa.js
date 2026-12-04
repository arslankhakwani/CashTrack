// CashTrack PWA: service worker registration, last-page tracking, login returnUrl wiring, and Add/Reinstall App UI
(function () {
    const LAST_PAGE_KEY = 'ct_last_page';
    const BANNER_DISMISSED_KEY = 'ct_pwa_banner_dismissed_at';
    const INSTALLED_STATE_KEY = 'ct_pwa_installed';
    const BANNER_COOLDOWN_MS = 7 * 24 * 60 * 60 * 1000; // 7 days

    let deferredInstallPrompt = window.__ctDeferredInstallPrompt || null;
    let installedDialogShown = false;
    let installedFallbackTimer = null;
    let reinstallCheckTimer = null;

    function isStandaloneMode() {
        return (
            (window.matchMedia && window.matchMedia('(display-mode: standalone)').matches) ||
            window.navigator.standalone === true
        );
    }

    function isIosDevice() {
        const ua = window.navigator.userAgent || '';
        return (
            /iPad|iPhone|iPod/i.test(ua) ||
            (window.navigator.platform === 'MacIntel' && window.navigator.maxTouchPoints > 1)
        );
    }

    function isAndroidDevice() {
        return /Android/i.test(window.navigator.userAgent || '');
    }

    function isEdgeBrowser() {
        return /Edg\//i.test(window.navigator.userAgent || '');
    }

    function getInstallPlatform() {
        if (isIosDevice()) {
            return 'ios';
        }
        if (isAndroidDevice()) {
            return 'android';
        }
        return 'desktop';
    }

    function getReinstallPlatform() {
        if (isIosDevice()) {
            return 'ios';
        }
        if (isAndroidDevice()) {
            return 'android';
        }
        return isEdgeBrowser() ? 'edge' : 'chrome';
    }

    function isMarkedInstalled() {
        try {
            return window.localStorage.getItem(INSTALLED_STATE_KEY) === 'true';
        } catch (_) {
            return false;
        }
    }

    function setMarkedInstalled(installed) {
        try {
            if (installed) {
                window.localStorage.setItem(INSTALLED_STATE_KEY, 'true');
            } else {
                window.localStorage.removeItem(INSTALLED_STATE_KEY);
            }
        } catch (_) {}
    }

    function isBannerInCooldown() {
        try {
            const raw = window.localStorage.getItem(BANNER_DISMISSED_KEY);
            if (!raw) {
                return false;
            }
            const dismissedAt = parseInt(raw, 10);
            return !Number.isNaN(dismissedAt) && (Date.now() - dismissedAt) < BANNER_COOLDOWN_MS;
        } catch (_) {
            return false;
        }
    }

    function closeMobileMoreSheetIfOpen() {
        const moreSheet = document.getElementById('mobileMoreSheet');
        if (moreSheet && moreSheet.classList.contains('show') && window.bootstrap && window.bootstrap.Offcanvas) {
            const oc = window.bootstrap.Offcanvas.getInstance(moreSheet);
            if (oc) {
                oc.hide();
            }
        }
    }

    function hideReinstallButtons() {
        document.querySelectorAll('[data-pwa-reinstall-btn]').forEach((btn) => {
            btn.classList.add('d-none');
        });
    }

    function showReinstallButtons() {
        if (isStandaloneMode()) {
            hideReinstallButtons();
            return;
        }

        document.querySelectorAll('[data-pwa-reinstall-btn]').forEach((btn) => {
            btn.classList.remove('d-none');
        });
    }

    function hideAllInstallUi() {
        document.querySelectorAll('[data-pwa-install-btn]').forEach((btn) => {
            btn.classList.add('d-none');
        });
        const banner = document.getElementById('pwaInstallBanner');
        if (banner) {
            banner.classList.add('d-none');
        }
    }

    function showInstallButtons() {
        if (isStandaloneMode()) {
            hideAllInstallUi();
            hideReinstallButtons();
            return;
        }

        hideReinstallButtons();
        document.querySelectorAll('[data-pwa-install-btn]').forEach((btn) => {
            btn.classList.remove('d-none');
        });
    }

    function showInstallUi() {
        if (isStandaloneMode()) {
            hideAllInstallUi();
            hideReinstallButtons();
            return;
        }

        if (reinstallCheckTimer) {
            clearTimeout(reinstallCheckTimer);
            reinstallCheckTimer = null;
        }

        setMarkedInstalled(false);
        showInstallButtons();

        const banner = document.getElementById('pwaInstallBanner');
        if (banner && !isBannerInCooldown()) {
            banner.classList.remove('d-none');
        }
    }

    function openInstallGuideModal() {
        const modalEl = document.getElementById('pwaInstallModal');
        if (!modalEl || !window.bootstrap || !window.bootstrap.Modal) {
            return;
        }

        const platform = getInstallPlatform();
        modalEl.querySelectorAll('[data-pwa-guide]').forEach((block) => {
            block.classList.toggle('d-none', block.getAttribute('data-pwa-guide') !== platform);
        });

        window.bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }

    function openReinstallModal() {
        closeMobileMoreSheetIfOpen();

        const modalEl = document.getElementById('pwaReinstallModal');
        if (!modalEl || !window.bootstrap || !window.bootstrap.Modal) {
            return;
        }

        const platform = getReinstallPlatform();
        modalEl.querySelectorAll('[data-pwa-reinstall-guide]').forEach((block) => {
            block.classList.toggle('d-none', block.getAttribute('data-pwa-reinstall-guide') !== platform);
        });

        window.bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }

    function openInstalledConfirmationModal() {
        if (installedDialogShown) {
            return;
        }
        installedDialogShown = true;

        if (installedFallbackTimer) {
            clearTimeout(installedFallbackTimer);
            installedFallbackTimer = null;
        }

        const guideEl = document.getElementById('pwaInstallModal');
        if (guideEl && window.bootstrap && window.bootstrap.Modal) {
            const guideModal = window.bootstrap.Modal.getInstance(guideEl);
            if (guideModal) {
                guideModal.hide();
            }
        }

        const modalEl = document.getElementById('pwaInstalledModal');
        if (!modalEl || !window.bootstrap || !window.bootstrap.Modal) {
            return;
        }

        window.bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }

    function markAppInstalled() {
        deferredInstallPrompt = null;
        window.__ctDeferredInstallPrompt = null;
        setMarkedInstalled(true);
        hideAllInstallUi();
        showReinstallButtons();
    }

    async function handleInstallTrigger() {
        closeMobileMoreSheetIfOpen();

        const promptEvent = deferredInstallPrompt || window.__ctDeferredInstallPrompt;
        if (promptEvent) {
            deferredInstallPrompt = null;
            window.__ctDeferredInstallPrompt = null;
            try {
                await promptEvent.prompt();
                const choice = await promptEvent.userChoice;
                if (choice && choice.outcome === 'accepted') {
                    markAppInstalled();
                    // Show confirmation dialog when appinstalled fires (or after brief fallback if browser omits event)
                    installedFallbackTimer = window.setTimeout(openInstalledConfirmationModal, 1200);
                } else {
                    hideAllInstallUi();
                }
            } catch (_) {
                hideAllInstallUi();
            }
            return;
        }

        // Only iOS Safari lacks beforeinstallprompt; show 2-step guide there
        if (isIosDevice()) {
            openInstallGuideModal();
        }
    }

    function wireCopyUrlButtons() {
        document.querySelectorAll('[data-pwa-copy-url]').forEach((btn) => {
            btn.addEventListener('click', async () => {
                const textToCopy = btn.getAttribute('data-pwa-copy-url') || '';
                if (!textToCopy) {
                    return;
                }

                const originalHtml = btn.innerHTML;
                try {
                    if (navigator.clipboard && navigator.clipboard.writeText) {
                        await navigator.clipboard.writeText(textToCopy);
                    } else {
                        const tmp = document.createElement('textarea');
                        tmp.value = textToCopy;
                        tmp.style.position = 'fixed';
                        tmp.style.opacity = '0';
                        document.body.appendChild(tmp);
                        tmp.select();
                        document.execCommand('copy');
                        document.body.removeChild(tmp);
                    }

                    btn.innerHTML = '<i class="bi bi-check2 me-1"></i>Copied! Paste in address bar';
                    window.setTimeout(() => {
                        btn.innerHTML = originalHtml;
                    }, 2200);
                } catch (_) {
                    // Fallback: select nothing, keep URL visible in code element
                }
            });
        });
    }

    function initInstallUi() {
        if (isStandaloneMode()) {
            setMarkedInstalled(true);
            hideAllInstallUi();
            hideReinstallButtons();
            return;
        }

        document.querySelectorAll('[data-pwa-install-btn], [data-pwa-install-trigger]').forEach((btn) => {
            btn.addEventListener('click', handleInstallTrigger);
        });

        document.querySelectorAll('[data-pwa-reinstall-btn]').forEach((btn) => {
            btn.addEventListener('click', openReinstallModal);
        });

        document.querySelectorAll('[data-pwa-install-dismiss]').forEach((btn) => {
            btn.addEventListener('click', () => {
                const banner = document.getElementById('pwaInstallBanner');
                if (banner) {
                    banner.classList.add('d-none');
                }
                try {
                    window.localStorage.setItem(BANNER_DISMISSED_KEY, String(Date.now()));
                } catch (_) {}
            });
        });

        wireCopyUrlButtons();

        // Pick up any beforeinstallprompt captured in <head> before pwa.js loaded
        if (window.__ctDeferredInstallPrompt) {
            deferredInstallPrompt = window.__ctDeferredInstallPrompt;
        }

        if (deferredInstallPrompt || isIosDevice()) {
            showInstallUi();
        } else {
            hideAllInstallUi();
            // If beforeinstallprompt does not fire after load while SW is active or app was previously installed,
            // show the Approach B "Uninstall / Reinstall App" action in the sidebar / More menu.
            reinstallCheckTimer = window.setTimeout(() => {
                if (deferredInstallPrompt || window.__ctDeferredInstallPrompt || isStandaloneMode()) {
                    return;
                }
                const swActive = Boolean('serviceWorker' in navigator && navigator.serviceWorker.controller);
                if (isMarkedInstalled() || swActive) {
                    showReinstallButtons();
                }
            }, 1200);
        }
    }

    window.addEventListener('ct:install-available', () => {
        if (window.__ctDeferredInstallPrompt) {
            deferredInstallPrompt = window.__ctDeferredInstallPrompt;
            showInstallUi();
        }
    });

    window.addEventListener('beforeinstallprompt', (event) => {
        event.preventDefault();
        deferredInstallPrompt = event;
        window.__ctDeferredInstallPrompt = event;
        showInstallUi();
    });

    window.addEventListener('appinstalled', () => {
        markAppInstalled();
        openInstalledConfirmationModal();
    });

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
                // Keep app functional even if registration is blocked.
            });
        });
    }

    function initPwa() {
        saveCurrentAuthenticatedPage();
        attachSavedReturnUrlOnLogin();
        initInstallUi();
        registerServiceWorker();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initPwa);
    } else {
        initPwa();
    }
})();
