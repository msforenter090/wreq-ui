using Wreq.Web.Auth;

namespace Wreq.Web.Api;

/// <summary>
/// The API for the user of one open page. When their sign-in has ended, the request waits while they sign in again, and is
/// then sent once more. So no page has to think of it.
/// </summary>
public sealed class ApiConnection(ApiClient client, UserSession session)
{
    public Task<ApiResult<T>> GetAsync<T>(string path, CancellationToken ct) => SendAsync<T>(HttpMethod.Get, path, null, ct);

    public Task<ApiResult<T>> PostAsync<T>(string path, object body, CancellationToken ct) =>
        SendAsync<T>(HttpMethod.Post, path, body, ct);

    public async Task<ApiResult> PutAsync(string path, object body, CancellationToken ct) =>
        await SendAsync<Nothing>(HttpMethod.Put, path, body, ct);

    public async Task<ApiResult> DeleteAsync(string path, CancellationToken ct) =>
        await SendAsync<Nothing>(HttpMethod.Delete, path, null, ct);

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        while (true)
        {
            var token = (await session.GetUserAsync()).Token;
            var result = await client.SendAsync<T>(method, path, token, body, ct);

            // A request with a token that is not valid any more has done nothing, so it can be sent again, whatever it is.
            if (result.Error?.Kind != ApiErrorKind.NotSignedIn)
            {
                return result;
            }

            if (!await session.SignInAgainAsync(token))
            {
                return new ApiError(ApiErrorKind.NotSignedIn, "You are not signed in any more, so this was not done.");
            }
        }
    }
}
