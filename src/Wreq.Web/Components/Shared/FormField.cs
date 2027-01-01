using Microsoft.AspNetCore.Components;
using Wreq.Web.Api;

namespace Wreq.Web.Components.Shared;

/// <summary>A part of an <see cref="ApiForm"/> that shows what the API says about it.</summary>
public abstract class FormField : ComponentBase, IDisposable
{
    [CascadingParameter]
    protected ApiForm Form { get; set; } = null!;

    [CascadingParameter]
    protected ApiError? Error { get; set; }

    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>The name that the API gives this field in its messages.</summary>
    [Parameter, EditorRequired]
    public string Name { get; set; } = "";

    /// <summary>It is only marked. That something is missing is said by the API.</summary>
    [Parameter]
    public bool IsRequired { get; set; }

    protected string Id { get; } = $"field-{Guid.NewGuid():N}";

    protected string NoteId => Id + "-note";

    protected IReadOnlyList<string> Messages { get; private set; } = [];

    protected string? LabelClass => IsRequired ? "required" : null;

    protected string? AriaRequired => IsRequired ? "true" : null;

    protected string? AriaInvalid => Messages.Count > 0 ? "true" : null;

    /// <summary>Whether a message of the API belongs here.</summary>
    public virtual bool IsAbout(string name) => name == Name || name.StartsWith(Name + ".", StringComparison.Ordinal);

    public void Dispose()
    {
        Form.Remove(this);
        GC.SuppressFinalize(this);
    }

    protected override void OnInitialized() => Form.Add(this);

    protected override void OnParametersSet() =>
        Messages = [.. Error?.Fields?.Where(entry => IsAbout(entry.Key)).SelectMany(entry => entry.Value) ?? []];
}
