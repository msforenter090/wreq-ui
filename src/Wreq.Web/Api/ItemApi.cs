using System.Text.Json;

namespace Wreq.Web.Api;

/// <param name="Number">For people, such as <c>REQ-42</c>. Addresses use the id.</param>
/// <param name="Fields">The fields that have a value, in the order of the workflow: texts and whole numbers.</param>
public sealed record Item(
    Guid Id, string Number, string Type, string Path, string Status, IReadOnlyDictionary<string, JsonElement> Fields)
{
    /// <summary>The only field that every workflow has.</summary>
    public string Title => Fields["title"].GetString()!;
}

public interface IItemApi
{
    /// <summary>All items of a project. Those of one type are in the order of their numbers.</summary>
    Task<ApiResult<IReadOnlyList<Item>>> ListAsync(string project, CancellationToken ct);
}

public sealed class ItemApi(ApiConnection api) : IItemApi
{
    public Task<ApiResult<IReadOnlyList<Item>>> ListAsync(string project, CancellationToken ct) =>
        api.ListAsync<Item>($"{ProjectApi.PathOf(project)}/items", ct);
}
