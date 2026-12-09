using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.Accounts;

/// <summary>An admin for each demo client, with a public password. Created and shown in Development only.</summary>
public static class DemoAccounts
{
    /// <summary>The demo login: an admin of Northwind Pharma.</summary>
    public const string Email = "demo@example.com";
    public const string Password = "Demo-Passw0rd!";

    /// <summary>Safe to run repeatedly: an existing account is left as it is.</summary>
    public static async Task SeedAsync(SignalRxDbContext db, AccountService accounts)
    {
        await AddAdminAsync("northwind", "Northwind Pharma", "Dana Demo", Email);
        await AddAdminAsync("contoso", "Contoso Health", "Carlos Vega", "admin@contoso.example");

        async Task AddAdminAsync(string slug, string client, string name, string email)
        {
            if (!await db.Users.AnyAsync(user => user.Email == email && user.PasswordHash != null))
            {
                db.Add(accounts.NewPasswordUser(await accounts.GetOrAddWorkspaceAsync(slug, client), Role.Admin, name, email, Password));
                await db.SaveChangesAsync();
            }
        }
    }
}
