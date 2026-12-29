// While a long text is edited beside its preview, the preview scrolls along. ItemForm.razor puts the two next to each other.
document.addEventListener('scroll', event => {
    const text = event.target;
    if (text.matches?.('.beside > textarea')) {
        const preview = text.nextElementSibling;
        const part = text.scrollTop / Math.max(1, text.scrollHeight - text.clientHeight);
        preview.scrollTop = part * (preview.scrollHeight - preview.clientHeight);
    }
}, true); // the scroll event of an element only reaches the document on its way down
