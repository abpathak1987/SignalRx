using SignalRx.Domain.Accounts;

namespace SignalRx.Domain.Lists;

public enum ListType
{
    Dropdown,
    Dependent,
    DrillDown,
}

/// <summary>A predefined set of allowed values. The product calls it a list.</summary>
public class ValueList
{
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 500;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid WorkspaceId { get; init; }

    /// <summary>Unique within the workspace, ignoring case.</summary>
    public required string Name { get; set; }

    public string? Description { get; set; }

    /// <summary>Fixed, because it decides how the values are organized.</summary>
    public ListType Type { get; init; }

    public Guid CreatedById { get; init; }

    public User CreatedBy { get; init; } = null!;

    public DateTime CreatedAt { get; init; }

    public Guid UpdatedById { get; set; }

    public User UpdatedBy { get; init; } = null!;

    public DateTime UpdatedAt { get; set; }
}
