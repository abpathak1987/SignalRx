namespace SignalRx.Domain.FieldSets;

/// <summary>The fields that someone entered, tidied, with what is wrong with them.</summary>
/// <param name="Errors">The field is <c>fields</c> or one field, such as <c>fields[2]</c>.</param>
public record FieldSetContent(Field[] Fields, IReadOnlyList<(string Field, string Message)> Errors)
{
    /// <summary>
    /// Checks everything that does not need the database. Whether the lists and patterns exist is up to the caller.
    /// </summary>
    public static FieldSetContent Clean(Field?[] fields)
    {
        if (fields.Length > FieldSet.MaxFields)
        {
            return new([], [("fields", $"A field set can have at most {FieldSet.MaxFields} fields.")]);
        }

        Field[] clean = [.. fields.Select(field => (field ?? new()).Clean())];
        var errors = new Dictionary<int, string>();
        var numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < clean.Length; index++)
        {
            var name = clean[index].Name ?? "";
            var error =
                name == "" ? "Enter a name."
                : name.Length > Field.NameMaxLength ? $"Use {Field.NameMaxLength} characters or fewer for the name."
                : clean[index].Description?.Length > Field.DescriptionMaxLength ? $"Use {Field.DescriptionMaxLength} characters or fewer for the description."
                : !numbers.TryAdd(name, index) ? $"Another field is called “{name}” too. Give every field a different name."
                : clean[index].FindError();
            if (error is not null)
            {
                errors[index] = error;
            }
        }

        for (var index = 0; index < clean.Length; index++)
        {
            if (!errors.ContainsKey(index) && clean[index] is ConcatenationField join && FindJoinError(clean, join, numbers) is { } error)
            {
                errors[index] = error;
            }
        }

        return new(clean, [.. errors.OrderBy(error => error.Key).Select(error => ($"fields[{error.Key}]", error.Value))]);
    }

    private static string? FindJoinError(Field[] fields, ConcatenationField join, Dictionary<string, int> numbers)
    {
        if (join.Fields!.FirstOrDefault(name => !numbers.ContainsKey(name)) is { } missing)
        {
            return missing == "" ? "Choose the fields to join." : $"There is no field called “{missing}” in this field set.";
        }

        // A field that is made from itself, also through others, never has a value.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var waiting = new Stack<string>(join.Fields!);
        while (waiting.TryPop(out var name))
        {
            if (string.Equals(name, join.Name, StringComparison.OrdinalIgnoreCase))
            {
                return "A field cannot be joined from itself.";
            }

            if (seen.Add(name) && numbers.TryGetValue(name, out var number) && fields[number] is ConcatenationField { Fields: { } parts })
            {
                foreach (var part in parts)
                {
                    waiting.Push(part ?? "");
                }
            }
        }

        return null;
    }
}
