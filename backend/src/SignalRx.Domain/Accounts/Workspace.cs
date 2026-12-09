namespace SignalRx.Domain.Accounts;

/// <summary>Owns all of a customer's data. Nothing is shared between workspaces.</summary>
public class Workspace
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    /// <summary>The client's short name in web addresses.</summary>
    public string? Slug { get; init; }
}
