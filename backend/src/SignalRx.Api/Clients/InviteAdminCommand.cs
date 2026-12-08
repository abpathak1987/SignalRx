using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Clients;

/// <summary>Invites a client's first admin, who then invites everyone else. Someone who already has an account there becomes an admin. See the README.</summary>
public static class InviteAdminCommand
{
    public const string Name = "invite-admin";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        if (args is not [_, var slug, var email] || !email.Contains('@'))
        {
            Console.Error.WriteLine($"usage: {Name} <client slug> <email>");
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var clients = scope.ServiceProvider.GetRequiredService<ClientDirectory>();
        if (clients.All.SingleOrDefault(c => c.Slug == slug) is not { } client)
        {
            Console.Error.WriteLine($"There is no client '{slug}' in the configuration.");
            return 1;
        }

        var db = scope.ServiceProvider.GetRequiredService<SignalRxDbContext>();
        var workspace = await scope.ServiceProvider.GetRequiredService<AccountService>().GetOrAddWorkspaceAsync(client.Slug, client.Name);
        await db.SaveChangesAsync();

        var created = await scope.ServiceProvider.GetRequiredService<InvitationService>().CreateAsync(workspace, email, Role.Admin);
        if (created is not { } result)
        {
            var normalized = User.NormalizeEmail(email);
            await db.Users.Where(u => u.WorkspaceId == workspace.Id && u.Email == normalized)
                .ExecuteUpdateAsync(update => update.SetProperty(u => u.Role, Role.Admin));
            Console.WriteLine($"{email} already has an account at {client.Name} and is now an admin.");
            return 0;
        }

        Console.WriteLine($"Send this link to {email}. It works once, until {result.Invitation.ExpiresAt:u}:");
        Console.WriteLine($"{clients.Address(client)}/invite#{result.Token}");
        return 0;
    }
}
