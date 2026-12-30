using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Wreq.Web.Api;

namespace Wreq.Web.Session;

/// <summary>
/// The sign-in of one open page. When the API no longer accepts it, requests wait here until the user has signed in again in
/// the box over the page (<c>SignInAgain</c>), and are then sent once more. So nothing that was typed is lost.
/// </summary>
public sealed class ApiSession(AuthenticationStateProvider authentication, SignInHandover handover, IJSRuntime js)
{
    private string? _renewed;
    private TaskCompletionSource<bool>? _waiting;

    /// <summary><see cref="HasEnded"/> has changed.</summary>
    public event Action? Changed;

    public bool HasEnded => _waiting is not null;

    public async Task<string?> GetTokenAsync() => _renewed ?? SessionCookie.TokenOf(await GetPrincipalAsync());

    public async Task<(string Name, string Email)> GetUserAsync()
    {
        var user = await GetPrincipalAsync();
        return (user.Identity?.Name ?? "", user.FindFirstValue(ClaimTypes.Email) ?? "");
    }

    /// <summary>The API did not accept the token. Waits until there is another one.</summary>
    /// <returns>False when the user does not want to sign in again now.</returns>
    public async Task<bool> WaitForSignInAsync(string? refused)
    {
        if (await GetTokenAsync() != refused)
        {
            return true; // another request was faster
        }

        if (_waiting is null)
        {
            _waiting = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Changed?.Invoke();
        }

        return await _waiting.Task;
    }

    /// <summary>
    /// Goes on with a new sign-in, and gives the browser a new cookie. The cookie from before stays worthless, also for
    /// someone who has a copy of it.
    /// </summary>
    public async Task RenewAsync(SignIn signIn)
    {
        ArgumentNullException.ThrowIfNull(signIn);
        _renewed = signIn.Token;
        var (_, email) = await GetUserAsync();
        try
        {
            await js.InvokeVoidAsync("fetch", SessionCookie.RenewPath, new
            {
                method = "POST",
                headers = new Dictionary<string, string> { ["Content-Type"] = "application/json" },
                body = JsonSerializer.Serialize(new Renewal(handover.Add(signIn.ToPrincipal(email))), JsonSerializerOptions.Web),
            });
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException)
        {
            // This page goes on all the same; only after a reload the user is asked once more.
        }

        End(true);
    }

    public void GiveUp() => End(false);

    private void End(bool signedIn)
    {
        var waiting = _waiting;
        _waiting = null;
        Changed?.Invoke();
        waiting?.SetResult(signedIn);
    }

#pragma warning disable BL0013 // Nothing is kept here that could become old: the user of an open page never changes, only the token.
    private async Task<ClaimsPrincipal> GetPrincipalAsync() => (await authentication.GetAuthenticationStateAsync()).User;
#pragma warning restore BL0013
}
