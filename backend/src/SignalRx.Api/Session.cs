using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using SignalRx.Domain.Accounts;

namespace SignalRx.Api;

/// <summary>What the session cookie says about the user. It is the same however they logged in.</summary>
public static class Session
{
    public static ClaimsPrincipal For(User user) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim("workspace", user.WorkspaceId.ToString()),
        ],
        CookieAuthenticationDefaults.AuthenticationScheme));
}
