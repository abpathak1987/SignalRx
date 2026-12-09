using SignalRx.Domain.Accounts;

namespace SignalRx.Domain.FieldSets;

/// <summary>The columns that a submission's dataset can have, with what each one holds.</summary>
public class FieldSet
{
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 500;
    public const int MaxFields = 200;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid WorkspaceId { get; init; }

    /// <summary>Unique within the workspace, ignoring case.</summary>
    public required string Name { get; set; }

    public string? Description { get; set; }

    /// <summary>In the order of the dataset's columns.</summary>
    public required Field[] Fields { get; set; }

    public Guid CreatedById { get; init; }

    public User CreatedBy { get; init; } = null!;

    public DateTime CreatedAt { get; init; }

    public Guid UpdatedById { get; set; }

    public User UpdatedBy { get; init; } = null!;

    /// <summary>Also tells whether someone else has changed the field set since it was read.</summary>
    public DateTime UpdatedAt { get; set; }
}
