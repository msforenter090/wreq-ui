// What Blazor's own box does when the connection to the server is lost; ours is in App.razor.
(() => {
    const box = document.getElementById('components-reconnect-modal');

    // The server is back but was restarted, so it does not know this page any more.
    box.addEventListener('components-reconnect-state-changed', event => event.detail.state === 'rejected' && location.reload());

    box.querySelector('button').addEventListener('click', async () => {
        try {
            if (!await Blazor.reconnect()) {
                location.reload();
            }
        } catch {
            // Still no answer: the box stays.
        }
    });
})();
