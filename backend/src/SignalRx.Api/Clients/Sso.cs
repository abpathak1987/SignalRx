using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;

namespace SignalRx.Api.Clients;

/// <summary>Single sign-on with each client's own identity provider.</summary>
public static class Sso
{
    /// <summary>Where the browser goes when single sign-on does not work out.</summary>
    public const string FailedUrl = "/login?error=sso";

    /// <summary>Where the browser goes when the company login worked, but the person has no account or invitation.</summary>
    public const string NotInvitedUrl = "/login?error=invitation";

    private const string InvitationToken = "invitation";

    public static AuthenticationProperties Properties(string? token)
    {
        var properties = new AuthenticationProperties { RedirectUri = "/app" };
        // Comes back with the callback, encrypted.
        properties.SetString(InvitationToken, token);
        return properties;
    }

    public static string Scheme(Client client) => $"sso-{client.Slug}";

    public static string CallbackPath(Client client) => $"/api/auth/sso/{client.Slug}/callback";

    public static AuthenticationBuilder AddClientSso(this AuthenticationBuilder builder, ClientDirectory clients, bool requireHttps)
    {
        foreach (var client in clients.All.Where(client => client.Sso is not null))
        {
            builder.AddOpenIdConnect(Scheme(client), options => Configure(options, client, requireHttps));
        }

        return builder;
    }

    private static void Configure(OpenIdConnectOptions options, Client client, bool requireHttps)
    {
        options.Authority = client.Sso!.Authority;
        options.ClientId = client.Sso.ClientId;
        options.ClientSecret = client.Sso.ClientSecret;
        options.RequireHttpsMetadata = requireHttps;
        options.CallbackPath = CallbackPath(client);
        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;

        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.MapInboundClaims = false;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");

        // The provider returns with an ordinary link, so these cookies need not be open to other sites.
        foreach (var cookie in new[] { options.CorrelationCookie, options.NonceCookie })
        {
            cookie.SameSite = SameSiteMode.Lax;
            cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        }

        options.Events.OnTokenValidated = async context =>
        {
            if (ReadIdentity(context.Principal!) is not { } identity)
            {
                context.Fail("The identity provider did not send a subject and an email address.");
                return;
            }

            var accounts = context.HttpContext.RequestServices.GetRequiredService<AccountService>();
            var user = await accounts.SignInWithSsoAsync(
                client.Slug, client.Name, identity, context.Properties!.GetString(InvitationToken),
                client.Sso.AnyoneCanJoin, context.HttpContext.RequestAborted);
            if (user is null)
            {
                context.Response.Redirect(NotInvitedUrl);
                context.HandleResponse();
                return;
            }

            context.Principal = Session.For(user);
        };

        // Includes a user who cancels. The handler has already logged the reason.
        options.Events.OnRemoteFailure = context =>
        {
            context.Response.Redirect(FailedUrl);
            context.HandleResponse();
            return Task.CompletedTask;
        };
    }

    public static SsoIdentity? ReadIdentity(ClaimsPrincipal principal)
    {
        var issuer = principal.FindFirstValue("iss");
        var subject = principal.FindFirstValue("sub");
        // Microsoft Entra ID sends the email claim only if asked to, but always the user name.
        var email = principal.FindFirstValue("email") ?? principal.FindFirstValue("preferred_username");
        if (string.IsNullOrEmpty(issuer) || string.IsNullOrEmpty(subject)
            || email is null || !email.Contains('@') || email.Length > User.EmailMaxLength)
        {
            return null;
        }

        var name = principal.FindFirstValue("name") is { Length: > 0 } given ? given : email;
        return new SsoIdentity(issuer, subject, name.Length > User.NameMaxLength ? name[..User.NameMaxLength] : name, email);
    }
}
