namespace SignalRx.Domain.Patterns;

/// <summary>The elements and delimiter that someone entered, tidied, with what is wrong with them.</summary>
/// <param name="Errors">The field is <c>delimiter</c>, <c>elements</c>, or one element, such as <c>elements[2]</c>.</param>
public record PatternContent(PatternElement[] Elements, string Delimiter, IReadOnlyList<(string Field, string Message)> Errors)
{
    public static PatternContent Clean(PatternElement?[] elements, string? delimiter)
    {
        List<(string, string)> errors = [];
        if (!Pattern.Delimiters.Contains(delimiter ?? ""))
        {
            errors.Add(("delimiter", "Choose one of the delimiters."));
        }

        if (elements.Length is 0 or > Pattern.MaxElements)
        {
            errors.Add(("elements", elements.Length == 0
                ? "Add at least one element."
                : $"A pattern can have at most {Pattern.MaxElements} elements."));
            return new([], delimiter ?? "", errors);
        }

        PatternElement[] clean = [.. elements.Select(element => (element ?? new()).Clean())];
        for (var index = 0; index < clean.Length; index++)
        {
            if (clean[index].FindError() is { } error)
            {
                errors.Add(($"elements[{index}]", error));
            }
        }

        return new(clean, delimiter ?? "", errors);
    }
}
