using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.Accounts;

public class InvitationService(SignalRxDbContext db)
{
    /// <summary>
    /// Invites someone to a saved workspace and returns the token for their link, which cannot be read again later.
    /// An earlier invitation for the same email stops working. Returns null if the person is already in the workspace.
    /// </summary>
    public async Task<(Invitation Invitation, string Token)?> CreateAsync(
        Workspace workspace, string email, Role role, CancellationToken cancellationToken = default)
    {
        email = User.NormalizeEmail(email);
        if (await db.Users.AnyAsync(u => u.WorkspaceId == workspace.Id && u.Email == email, cancellationToken))
        {
            return null;
        }

        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        for (var attempt = 1; ; attempt++)
        {
            await db.Invitations.Where(i => i.WorkspaceId == workspace.Id && i.Email == email).ExecuteDeleteAsync(cancellationToken);
            db.Attach(workspace);
            var invitation = new Invitation { Workspace = workspace, Email = email, Role = role, TokenHash = Hash(token) };
            db.Add(invitation);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return (invitation, token);
            }
            // Another admin invited the same person a moment ago. The later invitation wins.
            catch (DbUpdateException exception) when (attempt < 3 && exception.IsDuplicate())
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>Returns the invitation with its workspace if the token is valid and has not expired.</summary>
    public Task<Invitation?> FindAsync(string token, CancellationToken cancellationToken = default)
    {
        var hash = Hash(token);
        var now = DateTime.UtcNow;
        return db.Invitations.Include(i => i.Workspace)
            .SingleOrDefaultAsync(i => i.TokenHash == hash && i.ExpiresAt > now, cancellationToken);
    }

    public async Task<bool> RevokeAsync(Guid workspaceId, Guid id, CancellationToken cancellationToken = default) =>
        await db.Invitations.Where(i => i.WorkspaceId == workspaceId && i.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
