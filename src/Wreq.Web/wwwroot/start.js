// What a page needs in the browser itself. Everything else runs on the server.
window.wreq = {
  // Where the cursor was before a box was opened. A second box can be over the first one.
  before: [],

  showDialog(dialog) {
    this.before.push(document.activeElement);
    dialog.showModal();
  },

  dialogIsGone() {
    this.before.pop()?.focus();
  },

  // An item that was selected in another way than by a click on it can be anywhere in the view.
  showSelected() {
    document.querySelector(".map [aria-pressed=true]")?.scrollIntoView({ block: "center", inline: "nearest" });
    document.querySelector(".listing tr:has([aria-current=true])")?.scrollIntoView({ block: "nearest" });
  },

  showPart(id) {
    document.getElementById(id)?.scrollIntoView();
  },

  // The answer changes the cookie. The ticket works only once, and the token is never here.
  async renewSignIn(path, header, ticket) {
    await fetch(path, { method: "POST", headers: { [header]: ticket } });
  },
};

document.addEventListener("click", async event => {
  const copy = event.target.closest("[data-copy]");
  if (copy) {
    await navigator.clipboard.writeText(copy.previousElementSibling.textContent);
    copy.textContent = "Copied";
    setTimeout(() => copy.textContent = "Copy", 2000);
  }

  // The page behind a menu changes without being loaded again, so the menu has to be closed.
  event.target.closest("[popover] a")?.closest("[popover]").hidePopover();
});

// The page tries to get back to its server for as long as it takes.
document.getElementById("components-reconnect-modal").addEventListener("components-reconnect-state-changed", event => {
  const box = event.currentTarget;
  if (event.detail.state === "show" && !box.open) {
    box.showModal();
  } else if (event.detail.state === "hide") {
    box.close();
  } else if (event.detail.state === "rejected") {
    // The server is back, but was started again and does not know this page.
    location.reload();
  }
});

Blazor.start({
  circuit: {
    reconnectionOptions: { maxRetries: Number.MAX_SAFE_INTEGER, retryIntervalMilliseconds: 2000 },
  },
});
