using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Wreq.Web.Auth;

/// <param name="Token">Null without a sign-in. The API refuses such a request, and then the user is asked.</param>
public sealed record CurrentUser(string? Token, string Name, string Email);

/// <summary>
/// Who is signed in on one open page. It starts with what the cookie says. When that sign-in ends, it asks for a new one:
/// the box <c>SignInAgain</c> listens to <see cref="Changed"/>. All of it runs one after the other, as everything on a page does.
/// </summary>
public sealed class UserSession(AuthenticationStateProvider cookie)
{
    private CurrentUser? _user;
    private TaskCompletionSource<bool>? _question;

    /// <summary>The box over the page is open, and requests wait for the answer.</summary>
    public bool IsAsking => _question is not null;

    /// <summary>The user did not want to sign in again. The page can still be read.</summary>
    public bool HasEnded { get; private set; }

    public event Action? Changed;

    /// <summary>The cookie is read once: when it changes, for example in another window, this page stays with its user.</summary>
    public async Task<CurrentUser> GetUserAsync()
    {
        if (_user is null)
        {
#pragma warning disable BL0013 // A change of the cookie is ignored on purpose.
            var user = (await cookie.GetAuthenticationStateAsync()).User;
#pragma warning restore BL0013
            _user ??= new CurrentUser(Read(SignInCookie.TokenClaim), Read(ClaimTypes.Name) ?? "", Read(ClaimTypes.Email) ?? "");

            string? Read(string claim) => user.FindFirst(claim)?.Value;
        }

        return _user;
    }

    /// <param name="refusedToken">The token that the API did not accept.</param>
    /// <returns>Whether there is a new one.</returns>
    public async Task<bool> SignInAgainAsync(string? refusedToken)
    {
        if (refusedToken != (await GetUserAsync()).Token)
        {
            // Another request has asked in the meantime.
            return true;
        }

        if (_question is null)
        {
            _question = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Changed?.Invoke();
        }

        return await _question.Task;
    }

    public void SignedInAgain(string token)
    {
        _user = _user! with { Token = token };
        Answer(true);
    }

    public void NotNow() => Answer(false);

    private void Answer(bool isSignedIn)
    {
        var question = _question;
        _question = null;
        HasEnded = !isSignedIn;
        question?.SetResult(isSignedIn);
        Changed?.Invoke();
    }
}
