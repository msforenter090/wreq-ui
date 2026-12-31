namespace Wreq.Web.Api;

/// <summary>A token with which an AI agent reads for the user.</summary>
public sealed record AgentToken(Guid Id, string Name, DateTime CreatedAtUtc, DateTime? LastUsedAtUtc, DateTime ExpiresAtUtc);

/// <param name="Token">The token itself. The API shows it only this once.</param>
public sealed record NewAgentToken(string Name, DateTime ExpiresAtUtc, string Token);

/// <summary>The account of the user who is signed in.</summary>
public interface IAccountApi
{
    Task<ApiResult<Account>> GetAsync(CancellationToken ct);

    Task<ApiResult> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct);

    Task<ApiResult<IReadOnlyList<AgentToken>>> ListTokensAsync(CancellationToken ct);

    Task<ApiResult<NewAgentToken>> CreateTokenAsync(string name, int? days, CancellationToken ct);

    Task<ApiResult> WithdrawTokenAsync(Guid id, CancellationToken ct);
}

public sealed class AccountApi(ApiConnection api) : IAccountApi
{
    public Task<ApiResult<Account>> GetAsync(CancellationToken ct) => api.GetAsync<Account>("v1/account", ct);

    public Task<ApiResult> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct) =>
        api.PutAsync("v1/account/password", new { currentPassword, newPassword }, ct);

    public Task<ApiResult<IReadOnlyList<AgentToken>>> ListTokensAsync(CancellationToken ct) =>
        api.ListAsync<AgentToken>("v1/account/tokens", ct);

    public Task<ApiResult<NewAgentToken>> CreateTokenAsync(string name, int? days, CancellationToken ct) =>
        api.PostAsync<NewAgentToken>("v1/account/tokens", new { name, days }, ct);

    public Task<ApiResult> WithdrawTokenAsync(Guid id, CancellationToken ct) => api.DeleteAsync($"v1/account/tokens/{id}", ct);
}
