// Runs before the page is drawn, so that it never appears in the wrong colors. The colors are in app.css.
(() => {
  const key = "wreq-theme";
  const system = matchMedia("(prefers-color-scheme: dark)");

  // Until the user chooses, the UI follows the computer.
  const show = () => {
    document.documentElement.dataset.theme = localStorage.getItem(key) ?? (system.matches ? "dark" : "light");
  };

  show();
  system.addEventListener("change", show);

  // Only the other open tabs get this event.
  addEventListener("storage", show);
  document.addEventListener("click", event => {
    if (event.target.closest("[data-theme-button]")) {
      localStorage.setItem(key, document.documentElement.dataset.theme === "dark" ? "light" : "dark");
      show();
    }
  });
})();
