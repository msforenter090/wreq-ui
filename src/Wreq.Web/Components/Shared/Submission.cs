using Wreq.Web.Api;

namespace Wreq.Web.Components.Shared;

/// <summary>
/// A form that was sent. It is an event and not a function with a result, because only after an event does Blazor draw the
/// page around the form again.
/// </summary>
/// <param name="ct">Ends when the form is closed.</param>
public sealed class Submission(CancellationToken ct)
{
    public CancellationToken Ct => ct;

    /// <summary>What the API has against it. The form shows it.</summary>
    public ApiError? Error { get; set; }
}
