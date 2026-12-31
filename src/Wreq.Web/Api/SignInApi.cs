namespace Wreq.Web.Api;

public sealed record Account(Guid Id, string Name, string Email);

public sealed record SignedIn(string Token, SignedInUser User);

public sealed record SignedInUser(Guid Id, string Name);

/// <summary>What is needed before a page is open, or without one.</summary>
public interface ISignInApi
{
    Task<ApiResult<SignedIn>> SignInAsync(string? email, string? password, CancellationToken ct);

    Task<ApiResult> SignOutAsync(string token, CancellationToken ct);

    /// <summary>Whose token this is. <see cref="ApiErrorKind.NotSignedIn"/> when it is not valid any more.</summary>
    Task<ApiResult<Account>> GetAccountAsync(string token, CancellationToken ct);
}

public sealed class SignInApi(ApiClient client) : ISignInApi
{
    public Task<ApiResult<SignedIn>> SignInAsync(string? email, string? password, CancellationToken ct) =>
        client.SendAsync<SignedIn>(HttpMethod.Post, "v1/sign-in", token: null, new { email, password }, ct);

    public async Task<ApiResult> SignOutAsync(string token, CancellationToken ct) =>
        await client.SendAsync<Nothing>(HttpMethod.Post, "v1/sign-out", token, body: null, ct);

    public Task<ApiResult<Account>> GetAccountAsync(string token, CancellationToken ct) =>
        client.SendAsync<Account>(HttpMethod.Get, "v1/account", token, body: null, ct);
}
