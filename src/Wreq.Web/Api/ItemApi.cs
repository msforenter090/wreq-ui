using System.Text.Json;

namespace Wreq.Web.Api;

/// <summary>They are the same in every project.</summary>
public static class ItemStatus
{
    /// <summary>Every version of an item starts with it, and only now it can be edited.</summary>
    public const string Draft = "draft";

    public const string InReview = "in-review";

    /// <summary>Going back to draft from here starts the next version.</summary>
    public const string Approved = "approved";

    /// <summary>The end: the item can only be removed.</summary>
    public const string Obsolete = "obsolete";
}

/// <param name="Number">For people, such as <c>REQ-42</c>. Addresses use the id.</param>
/// <param name="Revision">Goes up with every change. A change has to say which one it is based on.</param>
/// <param name="Fields">The fields that have a value, in the order of the workflow: texts and whole numbers.</param>
public sealed record Item(
    Guid Id,
    string Number,
    string Type,
    string Path,
    int Version,
    int Revision,
    string Status,
    IReadOnlyDictionary<string, JsonElement> Fields,
    DateTime UpdatedAtUtc)
{
    public const string TitleField = "title";

    /// <summary>The only field that every workflow has.</summary>
    public string Title => Fields[TitleField].GetString()!;

    /// <summary>The value of a field as a text. Null when it has none.</summary>
    public string? TextOf(string field) => Fields.TextOf(field);
}

public static class FieldValues
{
    /// <summary>The value of a field as a text. Null when it has none.</summary>
    public static string? TextOf(this IReadOnlyDictionary<string, JsonElement> fields, string field) =>
        fields.TryGetValue(field, out var value) ? value.ToString() : null;
}

public interface IItemApi
{
    /// <summary>All items of a project. Those of one type are in the order of their numbers.</summary>
    Task<ApiResult<IReadOnlyList<Item>>> ListAsync(string project, CancellationToken ct);

    /// <param name="fields">Texts and whole numbers. Something else is refused by the API, with a message about its field.</param>
    /// <param name="links">The items that the new one links to, by the name of the link type.</param>
    Task<ApiResult<Item>> CreateAsync(
        string project,
        string type,
        string path,
        IReadOnlyDictionary<string, object> fields,
        IReadOnlyDictionary<string, IReadOnlyList<Guid>> links,
        CancellationToken ct);

    /// <param name="revision">The one that the change is based on. When the item was changed since then, nothing is stored.</param>
    /// <param name="fields">All fields. One that is left out has no value afterwards.</param>
    Task<ApiResult> UpdateAsync(
        string project, Guid item, int revision, string path, IReadOnlyDictionary<string, object> fields, CancellationToken ct);

    /// <param name="revision">The one that the user has seen. When the item was changed since then, nothing is stored.</param>
    Task<ApiResult> ChangeStatusAsync(string project, Guid item, int revision, string status, CancellationToken ct);

    /// <summary>Removes an obsolete item, and its links with it.</summary>
    /// <param name="revision">The one that the user has seen. When the item was changed since then, it stays.</param>
    Task<ApiResult> RemoveAsync(string project, Guid item, int revision, CancellationToken ct);
}

public sealed class ItemApi(ApiConnection api) : IItemApi
{
    public Task<ApiResult<IReadOnlyList<Item>>> ListAsync(string project, CancellationToken ct) =>
        api.ListAsync<Item>($"{ProjectApi.PathOf(project)}/items", ct);

    public Task<ApiResult<Item>> CreateAsync(
        string project,
        string type,
        string path,
        IReadOnlyDictionary<string, object> fields,
        IReadOnlyDictionary<string, IReadOnlyList<Guid>> links,
        CancellationToken ct) =>
        api.PostAsync<Item>($"{ProjectApi.PathOf(project)}/items", new { type, path, fields, links }, ct);

    public Task<ApiResult> UpdateAsync(
        string project, Guid item, int revision, string path, IReadOnlyDictionary<string, object> fields, CancellationToken ct) =>
        api.PutAsync($"{ProjectApi.PathOf(project)}/items/{item}", new { revision, path, fields }, ct);

    public Task<ApiResult> ChangeStatusAsync(string project, Guid item, int revision, string status, CancellationToken ct) =>
        api.PutAsync($"{ProjectApi.PathOf(project)}/items/{item}/status", new { revision, status }, ct);

    public Task<ApiResult> RemoveAsync(string project, Guid item, int revision, CancellationToken ct) =>
        api.DeleteAsync($"{ProjectApi.PathOf(project)}/items/{item}?revision={revision}", ct);
}
