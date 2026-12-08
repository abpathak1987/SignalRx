using SignalRx.Domain.Accounts;

namespace SignalRx.Domain.Patterns;

/// <summary>Says how the tracking codes of submissions are put together.</summary>
public class Pattern
{
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 500;
    public const int MaxElements = 20;

    /// <summary>What can stand between the elements. Empty text for nothing.</summary>
    public static readonly IReadOnlyList<string> Delimiters = ["", "-", "_", ".", ":", "|", "~"];

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid WorkspaceId { get; init; }

    /// <summary>Unique within the workspace, ignoring case.</summary>
    public required string Name { get; set; }

    public string? Description { get; set; }

    public required PatternElement[] Elements { get; set; }

    public required string Delimiter { get; set; }

    /// <summary>Whether people may change the code that the pattern gives their submission.</summary>
    public bool IsUnlocked { get; set; }

    /// <summary>Whether a code may be used only once across all templates.</summary>
    public bool RequiresUniqueness { get; set; }

    public Guid CreatedById { get; init; }

    public User CreatedBy { get; init; } = null!;

    public DateTime CreatedAt { get; init; }

    public Guid UpdatedById { get; set; }

    public User UpdatedBy { get; init; } = null!;

    /// <summary>Also tells whether someone else has changed the pattern since it was read.</summary>
    public DateTime UpdatedAt { get; set; }
}
