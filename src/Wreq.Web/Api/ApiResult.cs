using System.Diagnostics.CodeAnalysis;

namespace Wreq.Web.Api;

public enum ApiErrorKind
{
    /// <summary>The API has understood the request, and says why it does not do it.</summary>
    Refused,

    NotFound,

    /// <summary>The user is not signed in any more, and did not want to sign in again.</summary>
    NotSignedIn,

    /// <summary>No useful answer: the API does not run, is too slow, or has failed.</summary>
    NoAnswer,
}

/// <param name="Message">In words for the user.</param>
/// <param name="Fields">What is wrong with single fields, by the name that the API gives them.</param>
public sealed record ApiError(
    ApiErrorKind Kind, string Message, string? Code = null, IReadOnlyDictionary<string, string[]>? Fields = null)
{
    /// <summary>Somebody else has changed the item since the user has seen it, so nothing was stored.</summary>
    public bool IsChangedElsewhere => Code
        is "item.staleRevision" or "item.concurrentUpdate" or "link.staleReview" or "link.concurrentUpdate";

    /// <summary>The item has a status in which it cannot be edited, and the page may not know that yet.</summary>
    public bool IsNotEditable => Code is "item.notDraft" or "item.obsolete";

    /// <summary>A link cannot be confirmed until the item it points to is approved.</summary>
    public bool IsTargetNotReady => Code == "link.targetNotReady";

    /// <summary>An item has to keep its last link of this type.</summary>
    public bool IsLastRequiredLink => Code == "link.required";

    /// <summary>For what only the UI can know, such as a password that was not typed twice in the same way.</summary>
    public static ApiError About(string field, string message, string problem) =>
        new(ApiErrorKind.Refused, message, Fields: new Dictionary<string, string[]> { [field] = [problem] });
}

/// <summary>What the API has answered. That it refuses something, or does not run, is expected and no exception.</summary>
public class ApiResult
{
    protected ApiResult(ApiError? error) => Error = error;

    public ApiError? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public static ApiResult Success { get; } = new(null);

    /// <summary>For a value whose type is an interface, which cannot be turned into a result by itself.</summary>
    public static ApiResult<T> Of<T>(T value) => value;

    public static implicit operator ApiResult(ApiError error) => new(error);
}

public sealed class ApiResult<T> : ApiResult
{
    private readonly T? _value;

    private ApiResult(T value)
        : base(null) => _value = value;

    private ApiResult(ApiError error)
        : base(error)
    {
    }

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"There is no value: {Error.Message}");

    public ApiResult<TOther> Select<TOther>(Func<T, TOther> select) => IsSuccess ? select(_value!) : Error;

    public static implicit operator ApiResult<T>(T value) => new(value);

    public static implicit operator ApiResult<T>(ApiError error) => new(error);
}
