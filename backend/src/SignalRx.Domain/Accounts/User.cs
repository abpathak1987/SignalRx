namespace SignalRx.Domain.Accounts;

public class User
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 254;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    /// <summary>
    /// Always stored in the form <see cref="NormalizeEmail"/> returns. Unique among users with a password.
    /// It does not identify single sign-on users: their company controls that value, so it proves nothing to others.
    /// </summary>
    public required string Email { get; set; }

    /// <summary>Null for single sign-on users, who cannot log in with a password.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>With <see cref="SsoSubject"/>, identifies a single sign-on user within the workspace.</summary>
    public string? SsoIssuer { get; init; }

    public string? SsoSubject { get; init; }

    public Role Role { get; set; }

    public required Workspace Workspace { get; init; }

    public Guid WorkspaceId { get; private set; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
