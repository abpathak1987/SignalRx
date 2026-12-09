namespace SignalRx.Domain.Accounts;

/// <summary>Lets one person create an account in a workspace. Deleted when it is used.</summary>
public class Invitation
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Workspace Workspace { get; init; }

    public Guid WorkspaceId { get; private set; }

    /// <summary>Stored in the form <see cref="User.NormalizeEmail"/> returns.</summary>
    public required string Email { get; init; }

    public Role Role { get; init; }

    /// <summary>The link holds the token itself, so reading the database is not enough to use an invitation.</summary>
    public required string TokenHash { get; init; }

    public DateTime ExpiresAt { get; init; } = DateTime.UtcNow + Lifetime;
}
