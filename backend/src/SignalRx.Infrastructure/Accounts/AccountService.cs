using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.Accounts;

/// <summary>Who a client's identity provider says the user is.</summary>
public record SsoIdentity(string Issuer, string Subject, string Name, string Email);

public enum SignUpProblem
{
    None,
    InvalidInvitation,
    EmailTaken,
}

public class AccountService(SignalRxDbContext db, InvitationService invitations, IPasswordHasher<User> hasher)
{
    private static string? _unknownUserHash;

    /// <summary>Uses an invitation to create an account with a password.</summary>
    public async Task<(User? User, SignUpProblem Problem)> SignUpAsync(
        string token, string name, string password, CancellationToken cancellationToken = default)
    {
        var invitation = await invitations.FindAsync(token, cancellationToken);
        if (invitation is null)
        {
            return (null, SignUpProblem.InvalidInvitation);
        }

        var user = NewPasswordUser(invitation.Workspace, invitation.Role, name, invitation.Email, password);
        db.Add(user);
        db.Remove(invitation);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return (user, SignUpProblem.None);
        }
        // The invitation was used or revoked a moment ago, so it was no longer there to delete.
        catch (DbUpdateConcurrencyException)
        {
            return (null, SignUpProblem.InvalidInvitation);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return (null, SignUpProblem.EmailTaken);
        }
    }

    /// <summary>Returns the user if the email and password match, otherwise null.</summary>
    public async Task<User?> VerifyAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var normalized = User.NormalizeEmail(email);
        var user = await db.Users.Include(u => u.Workspace)
            .SingleOrDefaultAsync(u => u.Email == normalized && u.PasswordHash != null, cancellationToken);

        // Hash even for an unknown email, so response times do not reveal who has an account.
        var hash = user?.PasswordHash ?? (_unknownUserHash ??= hasher.HashPassword(null!, Guid.NewGuid().ToString()));
        var result = hasher.VerifyHashedPassword(user!, hash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    /// <summary>
    /// Returns the client's user for this identity. A new user needs an invitation to the client's workspace, unless
    /// the client lets everyone join; otherwise the result is null.
    /// Accounts are never matched by email, so a client's identity provider can only reach its own workspace.
    /// </summary>
    public async Task<User?> SignInWithSsoAsync(
        string clientSlug, string clientName, SsoIdentity identity, string? token, bool anyoneCanJoin,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            var invitation = token is null ? null : await invitations.FindAsync(token, cancellationToken);
            if (invitation?.Workspace.Slug != clientSlug)
            {
                invitation = null;
            }

            var user = await db.Users.Include(u => u.Workspace).SingleOrDefaultAsync(
                u => u.Workspace.Slug == clientSlug && u.SsoIssuer == identity.Issuer && u.SsoSubject == identity.Subject,
                cancellationToken);
            if (user is null)
            {
                if (invitation is null && !anyoneCanJoin)
                {
                    return null;
                }

                user = new User
                {
                    Name = identity.Name,
                    Email = User.NormalizeEmail(identity.Email),
                    SsoIssuer = identity.Issuer,
                    SsoSubject = identity.Subject,
                    Workspace = await GetOrAddWorkspaceAsync(clientSlug, clientName, cancellationToken),
                };
                db.Add(user);
            }
            else
            {
                user.Name = identity.Name;
                user.Email = User.NormalizeEmail(identity.Email);
            }

            if (invitation is not null)
            {
                // An invitation can make an existing member an admin, but never the reverse.
                user.Role = invitation.Role == Role.Admin ? Role.Admin : user.Role;
                db.Remove(invitation);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return user;
            }
            // Something we relied on was created or used up a moment ago, so look again.
            catch (DbUpdateException exception) when (attempt < 3 && (exception is DbUpdateConcurrencyException || exception.IsDuplicate()))
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    public Task<User?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Users.Include(u => u.Workspace).AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    /// <summary>Returns the client's workspace. A new one is saved with the next change.</summary>
    public async Task<Workspace> GetOrAddWorkspaceAsync(string clientSlug, string clientName, CancellationToken cancellationToken = default)
    {
        var workspace = await db.Workspaces.SingleOrDefaultAsync(w => w.Slug == clientSlug, cancellationToken);
        return workspace ?? db.Add(new Workspace { Name = clientName, Slug = clientSlug }).Entity;
    }

    public User NewPasswordUser(Workspace workspace, Role role, string name, string email, string password)
    {
        var user = new User { Workspace = workspace, Role = role, Name = name.Trim(), Email = User.NormalizeEmail(email) };
        user.PasswordHash = hasher.HashPassword(user, password);
        return user;
    }
}
