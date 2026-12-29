// Light or dark. Loaded before the page is drawn, so that it never shows in the wrong one first.
(() => {
    const root = document.documentElement;
    const isTheme = value => value === 'light' || value === 'dark';
    const show = theme => isTheme(theme) ? root.dataset.theme = theme : delete root.dataset.theme;
    const system = () => matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';

    try {
        show(localStorage.getItem('theme'));
    } catch {
        // The browser keeps nothing for this page: the computer's setting it is.
    }

    // ThemeButton.razor, on any page.
    document.addEventListener('click', event => {
        if (!event.target.closest('[data-toggle-theme]')) {
            return;
        }
        const theme = (root.dataset.theme ?? system()) === 'dark' ? 'light' : 'dark';
        show(theme);
        try {
            localStorage.setItem('theme', theme);
        } catch {
            // Then it lasts until the page is reloaded.
        }
    });

    // Other open tabs follow.
    addEventListener('storage', event => event.key === 'theme' && show(event.newValue));
})();
