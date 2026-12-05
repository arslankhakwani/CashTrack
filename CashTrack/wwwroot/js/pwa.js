// CashTrack PWA: service worker registration, last-page tracking, login returnUrl wiring, and Add/Uninstall App UI
(function () {
    const LAST_PAGE_KEY = 'ct_last_page';
    const INSTALLED_STATE_KEY = 'ct_pwa_installed';
    const IOS_ADDED_KEY = 'ct_ios_added';

    let deferredInstallPrompt = window.__ctDeferredInstallPrompt || null;
    let installedDialogShown = false;
    let installedFallbackTimer = null;
    let reinstallCheckTimer = null;
    let iosAddedMemoryFallback = false;

    function isStandaloneMode() {
        try {
            return (
                (window.matchMedia && window.matchMedia('(display-mode: standalone)').matches) ||
                window.navigator.standalone === true
            );
        } catch (_) {
            return window.navigator.standalone === true;
        }
    }

    function isIosDevice() {
        const ua = window.navigator.userAgent || '';
        return (
            /iPad|iPhone|iPod/i.test(ua) ||
            (window.navigator.platform === 'MacIntel' && window.navigator.maxTouchPoints > 1)
        );
    }

    function isIosSafari() {
        if (!isIosDevice()) {
            return false;
        }
        const ua = window.navigator.userAgent || '';
        const hasSafari = /Safari/i.test(ua);
        const isOtherIosBrowser = /CriOS|FxiOS|EdgiOS|OPiOS|YaBrowser|DuckDuckGo|GSA|FBAN|FBAV|Instagram/i.test(ua);
        return hasSafari && !isOtherIosBrowser;
    }

    function isAndroidDevice() {
        return /Android/i.test(window.navigator.userAgent || '');
    }

    function isEdgeBrowser() {
        return /Edg\//i.test(window.navigator.userAgent || '');
    }

    function getInstallPlatform() {
        if (isIosDevice()) {
            return isIosSafari() ? 'ios' : 'ios-other';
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

    function isIosAdded() {
        try {
            return window.localStorage.getItem(IOS_ADDED_KEY) === '1';
        } catch (_) {
            return iosAddedMemoryFallback;
        }
    }

    function setIosAdded(added) {
        iosAddedMemoryFallback = Boolean(added);
        try {
            if (added) {
                window.localStorage.setItem(IOS_ADDED_KEY, '1');
            } else {
                window.localStorage.removeItem(IOS_ADDED_KEY);
            }
        } catch (_) {
            // Fallback to in-memory flag if localStorage is blocked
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

    function showReinstallButtons(allowInStandalone) {
        if (isAndroidDevice() || (!allowInStandalone && isStandaloneMode())) {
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

        if (!isAndroidDevice()) {
            setMarkedInstalled(false);
        }
        showInstallButtons();
    }

    // iOS Safari Option B: sync the More/sidebar menu item without showing any automatic pop-ups
    function syncIosInstallState() {
        try {
            if (!isIosDevice()) {
                return;
            }

            const standalone = isStandaloneMode();

            // Installed iOS Home Screen app: always show "Uninstall App"
            if (standalone) {
                hideAllInstallUi();
                showReinstallButtons(true);
                return;
            }

            // Non-Safari iOS browsers (Chrome, Firefox, etc.): always show "Add to Home Screen"
            if (!isIosSafari()) {
                hideReinstallButtons();
                showInstallButtons();
                return;
            }

            // Normal Safari tab: use user-confirmed ct_ios_added flag
            if (isIosAdded()) {
                hideAllInstallUi();
                showReinstallButtons(false);
            } else {
                hideReinstallButtons();
                showInstallButtons();
            }
        } catch (_) {}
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

        // Show "I've added it" only in a normal iOS Safari tab when not yet marked added
        const showIosAddedBtn = isIosSafari() && !isStandaloneMode() && !isIosAdded();
        const iosAddedBtn = modalEl.querySelector('[data-pwa-ios-added-btn]');
        const dismissBtn = modalEl.querySelector('[data-pwa-guide-dismiss-btn]');
        if (iosAddedBtn) {
            iosAddedBtn.classList.toggle('d-none', !showIosAddedBtn);
        }
        if (dismissBtn) {
            dismissBtn.classList.toggle('btn-outline-secondary', showIosAddedBtn);
            dismissBtn.classList.toggle('btn-primary', !showIosAddedBtn);
        }

        window.bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }

    function openReinstallModal() {
        if (isAndroidDevice()) {
            return;
        }

        closeMobileMoreSheetIfOpen();

        const modalEl = document.getElementById('pwaReinstallModal');
        if (!modalEl || !window.bootstrap || !window.bootstrap.Modal) {
            return;
        }

        const platform = getReinstallPlatform();
        modalEl.querySelectorAll('[data-pwa-reinstall-guide]').forEach((block) => {
            block.classList.toggle('d-none', block.getAttribute('data-pwa-reinstall-guide') !== platform);
        });

        // On iOS Safari normal tab (ct_ios_added === "1"), show "I've removed it".
        // In iOS standalone mode we KNOW it is installed, so hide "I've removed it".
        const isIos = isIosDevice();
        const showIosRemovedBtn = isIosSafari() && !isStandaloneMode() && isIosAdded();
        const iosRemovedBtn = modalEl.querySelector('[data-pwa-ios-removed-btn]');
        const refreshBtn = modalEl.querySelector('[data-pwa-refresh-btn]');

        if (iosRemovedBtn) {
            iosRemovedBtn.classList.toggle('d-none', !showIosRemovedBtn);
        }
        if (refreshBtn) {
            refreshBtn.classList.toggle('d-none', isIos);
        }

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
        hideAllInstallUi();
        if (isAndroidDevice()) {
            hideReinstallButtons();
            return;
        }
        setMarkedInstalled(true);
        showReinstallButtons(false);
    }

    async function handleInstallTrigger() {
        closeMobileMoreSheetIfOpen();

        if (isIosDevice()) {
            openInstallGuideModal();
            return;
        }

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
                    // Fallback: keep URL visible in code element
                }
            });
        });
    }

    function wireIosConfirmButtons() {
        try {
            document.querySelectorAll('[data-pwa-ios-added-btn]').forEach((btn) => {
                btn.addEventListener('click', () => {
                    setIosAdded(true);
                    const modalEl = document.getElementById('pwaInstallModal');
                    if (modalEl && window.bootstrap && window.bootstrap.Modal) {
                        const modal = window.bootstrap.Modal.getInstance(modalEl);
                        if (modal) {
                            modal.hide();
                        }
                    }
                    syncIosInstallState();
                });
            });

            document.querySelectorAll('[data-pwa-ios-removed-btn]').forEach((btn) => {
                btn.addEventListener('click', () => {
                    setIosAdded(false);
                    const modalEl = document.getElementById('pwaReinstallModal');
                    if (modalEl && window.bootstrap && window.bootstrap.Modal) {
                        const modal = window.bootstrap.Modal.getInstance(modalEl);
                        if (modal) {
                            modal.hide();
                        }
                    }
                    syncIosInstallState();
                });
            });
        } catch (_) {}
    }

    function initInstallUi() {
        document.querySelectorAll('[data-pwa-install-btn]').forEach((btn) => {
            btn.addEventListener('click', handleInstallTrigger);
        });

        document.querySelectorAll('[data-pwa-reinstall-btn]').forEach((btn) => {
            btn.addEventListener('click', openReinstallModal);
        });

        wireCopyUrlButtons();
        wireIosConfirmButtons();

        // Android (Chrome, Samsung Internet, Edge): never show "Uninstall App" or uninstall steps.
        // Show "Add to Home Screen" only when not installed (beforeinstallprompt available); show nothing otherwise.
        if (isAndroidDevice()) {
            hideReinstallButtons();
            if (isStandaloneMode()) {
                hideAllInstallUi();
                return;
            }
            if (window.__ctDeferredInstallPrompt) {
                deferredInstallPrompt = window.__ctDeferredInstallPrompt;
            }
            if (deferredInstallPrompt) {
                showInstallUi();
            } else {
                hideAllInstallUi();
            }
            return;
        }

        // iOS (iPhone / iPad): handled strictly by Option B state machine (no automatic pop-ups)
        if (isIosDevice()) {
            syncIosInstallState();
            window.addEventListener('pageshow', syncIosInstallState);
            document.addEventListener('visibilitychange', () => {
                if (!document.hidden) {
                    syncIosInstallState();
                }
            });
            return;
        }

        // Laptop (Chrome/Edge): existing logic kept unchanged
        if (isStandaloneMode()) {
            setMarkedInstalled(true);
            hideAllInstallUi();
            hideReinstallButtons();
            return;
        }

        // Pick up any beforeinstallprompt captured in <head> before pwa.js loaded
        if (window.__ctDeferredInstallPrompt) {
            deferredInstallPrompt = window.__ctDeferredInstallPrompt;
        }

        if (deferredInstallPrompt) {
            showInstallUi();
        } else {
            hideAllInstallUi();
            // If beforeinstallprompt does not fire after load while SW is active or app was previously installed,
            // show the "Uninstall App" action in the sidebar / More menu.
            reinstallCheckTimer = window.setTimeout(() => {
                if (deferredInstallPrompt || window.__ctDeferredInstallPrompt || isStandaloneMode()) {
                    return;
                }
                const swActive = Boolean('serviceWorker' in navigator && navigator.serviceWorker.controller);
                if (isMarkedInstalled() || swActive) {
                    showReinstallButtons(false);
                }
            }, 1200);
        }
    }

    window.addEventListener('ct:install-available', () => {
        if (!isIosDevice() && window.__ctDeferredInstallPrompt) {
            deferredInstallPrompt = window.__ctDeferredInstallPrompt;
            showInstallUi();
        }
    });

    window.addEventListener('beforeinstallprompt', (event) => {
        event.preventDefault();
        deferredInstallPrompt = event;
        window.__ctDeferredInstallPrompt = event;
        if (!isIosDevice()) {
            showInstallUi();
        }
    });

    window.addEventListener('appinstalled', () => {
        if (!isIosDevice()) {
            markAppInstalled();
            openInstalledConfirmationModal();
        }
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
