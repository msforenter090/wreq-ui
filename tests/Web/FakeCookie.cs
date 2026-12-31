using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Wreq.Web.Auth;

namespace Wreq.Web.Tests;

/// <summary>What an open page knows from the cookie.</summary>
public sealed class FakeCookie(string? token) : AuthenticationStateProvider
{
    public static readonly CurrentUser Ana = new("old-token", "Ana", "ana@example.org");

    public string? Token { get; set; } = token;

    public static UserSession Session() => new(new FakeCookie(Ana.Token));

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        Claim[] claims = Token is null
            ? []
            : [new(SignInCookie.TokenClaim, Token), new(ClaimTypes.Name, Ana.Name), new(ClaimTypes.Email, Ana.Email)];
        return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, Token is null ? null : "test"))));
    }
}
