// Theme switcher using Bootstrap 5 [data-bs-theme="dark" | "light"]
(function () {
    const STORAGE_KEY = 'cashtrack-theme';

    function applyThemeUI(theme) {
        const isDark = theme === 'dark';
        document.documentElement.setAttribute('data-bs-theme', isDark ? 'dark' : 'light');

        document.querySelectorAll('[data-theme-icon]').forEach(icon => {
            icon.classList.toggle('bi-sun', isDark);
            icon.classList.toggle('bi-moon-stars', !isDark);
        });

        document.querySelectorAll('[data-theme-label]').forEach(label => {
            label.textContent = isDark ? 'Light Mode' : 'Dark Mode';
        });
    }

    function initTheme() {
        const current = document.documentElement.getAttribute('data-bs-theme') || 'light';
        applyThemeUI(current);

        document.querySelectorAll('[data-theme-toggle]').forEach(btn => {
            btn.addEventListener('click', () => {
                const nowDark = document.documentElement.getAttribute('data-bs-theme') === 'dark';
                const next = nowDark ? 'light' : 'dark';
                localStorage.setItem(STORAGE_KEY, next);
                applyThemeUI(next);
            });
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initTheme);
    } else {
        initTheme();
    }
})();
