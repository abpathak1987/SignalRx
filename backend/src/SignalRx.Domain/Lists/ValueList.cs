using SignalRx.Domain.Accounts;

namespace SignalRx.Domain.Lists;

public enum ListType
{
    Dropdown,
    Dependent,
    DrillDown,
}

/// <summary>The section that a list belongs to. The sections work the same, but do not share their lists.</summary>
public enum ListKind
{
    Standard,
    Powered,
}

/// <summary>A predefined set of allowed values. The product calls it a list.</summary>
public class ValueList
{
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 500;
    public const int MaxColumns = 10;
    public const int ColumnNameMaxLength = 100;
    public const int MaxRows = 1000;
    public const int ValueMaxLength = 200;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid WorkspaceId { get; init; }

    public ListKind Kind { get; init; }

    /// <summary>Unique within the workspace and kind, ignoring case.</summary>
    public required string Name { get; set; }

    public string? Description { get; set; }

    /// <summary>Fixed, because it decides how the values are organized.</summary>
    public ListType Type { get; init; }

    /// <summary>The column names. A dropdown has one column; the other types have a column for each level.</summary>
    public required List<string> Columns { get; set; }

    /// <summary>The allowed values. Each row has one for every column, and empty text where a level is not used.</summary>
    public required string[][] Rows { get; set; }

    public Guid CreatedById { get; init; }

    public User CreatedBy { get; init; } = null!;

    public DateTime CreatedAt { get; init; }

    public Guid UpdatedById { get; set; }

    public User UpdatedBy { get; init; } = null!;

    /// <summary>Also tells whether someone else has changed the list since it was read.</summary>
    public DateTime UpdatedAt { get; set; }
}
