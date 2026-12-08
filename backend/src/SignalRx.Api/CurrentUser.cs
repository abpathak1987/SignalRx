using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;

namespace SignalRx.Api;

/// <summary>The signed-in user as the database has them now, loaded at most once for each request.</summary>
public class CurrentUser(IHttpContextAccessor http, AccountService accounts)
{
    private Task<User?>? _user;

    public Task<User?> FindAsync() => _user ??= LoadAsync();

    private async Task<User?> LoadAsync()
    {
        var context = http.HttpContext!;
        return Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? await accounts.FindAsync(id, context.RequestAborted)
            : null;
    }
}

/// <summary>Lets only workspace admins through: <c>[Authorize(Policy = AdminOnly.Policy)]</c>.</summary>
public class AdminOnly : IAuthorizationRequirement
{
    public const string Policy = "Admin";

    // Reads the database rather than the session, so that a change of role takes effect at once.
    public class Handler(CurrentUser currentUser) : AuthorizationHandler<AdminOnly>
    {
        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminOnly requirement)
        {
            if (await currentUser.FindAsync() is { Role: Role.Admin })
            {
                context.Succeed(requirement);
            }
        }
    }
}
