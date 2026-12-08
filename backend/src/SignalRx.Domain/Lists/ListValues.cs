namespace SignalRx.Domain.Lists;

/// <summary>The columns and rows that someone entered, tidied, with what is wrong with them.</summary>
public class ListValues
{
    private const int MaxErrors = 10;

    private ListValues()
    {
    }

    public List<string> Columns { get; private init; } = [];

    /// <summary>Without empty rows. Only for use when there are no errors.</summary>
    public string[][] Rows { get; private init; } = [];

    /// <summary>The first few errors. The field is <c>columns</c>, <c>rows</c>, or a row as it was entered, such as <c>rows[2]</c>.</summary>
    public IReadOnlyList<(string Field, string Message)> Errors { get; private init; } = [];

    public static ListValues Clean(ListType type, string?[] columns, string?[]?[] rows)
    {
        List<string> names = [.. columns.Select(Trim)];
        if (FindColumnError(type, names) is { } columnError)
        {
            return new() { Errors = [("columns", columnError)] };
        }

        if (rows.Length > ValueList.MaxRows)
        {
            return new() { Errors = [("rows", $"A list can have at most {ValueList.MaxRows:N0} rows.")] };
        }

        var kept = new List<string[]>();
        var errors = new List<(string, string)>();
        var numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < rows.Length && errors.Count < MaxErrors; index++)
        {
            string[] row = [.. (rows[index] ?? []).Select(Trim)];
            if (row.All(value => value == ""))
            {
                continue;
            }

            var number = index + 1;
            if (FindRowError(names, row) is { } rowError)
            {
                errors.Add(($"rows[{index}]", $"Row {number} {rowError}"));
                continue;
            }

            row = [.. row, .. Enumerable.Repeat("", names.Count - row.Length)];
            var key = string.Join('\n', row);
            if (!numbers.TryAdd(key, number))
            {
                errors.Add(($"rows[{index}]", $"Row {number} is the same as row {numbers[key]}."));
                continue;
            }

            kept.Add(row);
        }

        return new() { Columns = names, Rows = [.. kept], Errors = errors };
    }

    private static string? FindColumnError(ListType type, List<string> names)
    {
        if (type == ListType.Dropdown && names.Count != 1)
        {
            return "A dropdown list has one column. Delete the others, or choose another type.";
        }

        if (type != ListType.Dropdown && names.Count is < 2 or > ValueList.MaxColumns)
        {
            return $"This type of list has 2 to {ValueList.MaxColumns} columns.";
        }

        if (names.Contains(""))
        {
            return "Enter a name for every column.";
        }

        if (names.Any(name => name.Length > ValueList.ColumnNameMaxLength))
        {
            return $"Use {ValueList.ColumnNameMaxLength} characters or fewer for a column name.";
        }

        return names.Distinct(StringComparer.OrdinalIgnoreCase).Count() < names.Count
            ? "Give every column a different name."
            : null;
    }

    private static string? FindRowError(List<string> columns, string[] row)
    {
        if (row.Length > columns.Count)
        {
            return "has more values than there are columns.";
        }

        if (row.Any(value => value.Length > ValueList.ValueMaxLength))
        {
            return $"has a value of more than {ValueList.ValueMaxLength} characters.";
        }

        var empty = Array.IndexOf(row, "");
        return empty >= 0 && row.Skip(empty).Any(value => value != "")
            ? $"needs a value in “{columns[empty]}”, because a later column has one."
            : null;
    }

    private static string Trim(string? text) => text?.Trim() ?? "";
}
