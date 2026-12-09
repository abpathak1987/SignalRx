using Microsoft.Extensions.DependencyInjection;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Tests;

public static class TestInvitations
{
    /// <summary>Invites someone to the client's workspace, which is created if needed, and returns the token.</summary>
    public static async Task<string> CreateAsync(IServiceProvider services, string slug, string email, Role role)
    {
        await using var scope = services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        var workspace = await accounts.GetOrAddWorkspaceAsync(slug, "Test Client");
        await scope.ServiceProvider.GetRequiredService<SignalRxDbContext>().SaveChangesAsync();
        var created = await scope.ServiceProvider.GetRequiredService<InvitationService>().CreateAsync(workspace, email, role);
        return created!.Value.Token;
    }
}
