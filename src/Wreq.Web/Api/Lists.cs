namespace Wreq.Web.Api;

/// <summary>The API puts each list into an object.</summary>
public sealed record ItemsOf<T>(IReadOnlyList<T> Items);

public static class Lists
{
    public static async Task<ApiResult<IReadOnlyList<T>>> ListAsync<T>(this ApiConnection api, string path, CancellationToken ct) =>
        (await api.GetAsync<ItemsOf<T>>(path, ct)).Select(list => list.Items);
}
