using Microsoft.AspNetCore.Components;

namespace Wreq.Web.Components.Shared;

/// <summary>A field with something that the user types or chooses.</summary>
/// <remarks>
/// An input is bound to <see cref="Text"/> with <c>@bind</c>, and never to <see cref="Value"/>. A form draws its fields once more
/// before the new value has come back to them. With the old value, the browser would overwrite the letters that were typed since.
/// </remarks>
public abstract class TypedField : FormField
{
    [Parameter]
    public string Value { get; set; } = "";

    [Parameter]
    public EventCallback<string> ValueChanged { get; set; }

    /// <inheritdoc cref="FieldNote.StoredInstead"/>
    [Parameter]
    public string? StoredInstead { get; set; }

    protected string Text { get; private set; } = "";

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        Text = Value;
    }

    protected Task TypeAsync(string? text)
    {
        Text = text ?? "";
        return ValueChanged.InvokeAsync(Text);
    }
}
